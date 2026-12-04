// Authored with LLM assistance, changes must be reviewed and owned by a human.
// Initial version review pending; intended owner @Isaiahfeldt.
using System.Text.Json.Nodes;
using Questionable.Model.Questing;

var passed = 0;
void Check(string name, Action action) { action(); Console.WriteLine($"PASS {name}"); passed++; }
void Require(bool value) { if (!value) throw new Exception("Assertion failed"); }
void Throws(Action action) { try { action(); } catch (InvalidOperationException) { return; } throw new Exception("Expected rejection"); }

Check("Original-only and Reborn-only resolve; absent and conflicting providers do not", () =>
{
    Require(BossModIpc.SelectProvider(true, false) == "BossMod");
    Require(BossModIpc.SelectProvider(false, true) == "BossModReborn");
    Require(BossModIpc.SelectProvider(true, true) == null);
    Require(BossModIpc.SelectProvider(false, false) == null);
});
Check("Reborn readiness uses loaded internal name and available endpoints", () =>
{
    var f = new Fixture(true); Require(f.Ipc.IsReady()); Require(f.Ipc.InternalName == "BossModReborn");
    f.Plugin.InstalledPlugins.Clear(); Require(!f.Ipc.IsReady());
});
Check("Both providers block preset activation and solo duty automation", () =>
{
    var f = new Fixture(true); f.Plugin.InstalledPlugins.Add(new("BossMod", true, new(1, 0)));
    Require(!f.Ipc.IsSupported()); Require(f.Ipc.ConflictingProviders);
    Require(!f.Ipc.IsConfiguredToRunSoloInstance(new ElementId(1), null));
    Throws(() => f.Ipc.SetActivePreset(BossModIpc.EPreset.QuestBattle));
    Require(f.Commands.Commands.Count == 0);
});
Check("Reborn creates all three distinctly named presets and stops the correct AI", () =>
{
    var f = new Fixture(true); f.Ipc.AddAllPresets();
    Require(f.Presets.Count == 3);
    foreach (var preset in Enum.GetValues<BossModIpc.EPreset>()) f.Ipc.SetActivePreset(preset);
    Require(f.Presets.Keys.All(x => x.EndsWith(" - Reborn", StringComparison.Ordinal)));
    Require(f.Commands.Commands.All(x => x == "/bmrai off"));
    Require(f.MapClears > 0);
});
Check("Original provider retains its commands and preset names", () =>
{
    var f = new Fixture(false); f.Ipc.SetActivePreset(BossModIpc.EPreset.Overworld);
    Require(f.Active == "Questionable");
    Require(f.Commands.Commands.SequenceEqual(new[] { "/vbm clear-maps", "/vbmai off" }));
});
Check("Multiple solo-duty phase changes preserve original settings for cleanup", () =>
{
    var f = new Fixture(true);
    f.Ipc.SetPresetForSoloDuty(BossModIpc.EPreset.QuestBattle);
    f.Ipc.SetPresetForSoloDuty(BossModIpc.EPreset.NormalMovement);
    Require(f.Settings["ZoneModuleConfig.EnableQuestBattles"]);
    Require(!f.Settings["AutorotationConfig.ClearPresetOnCombatEnd"]);
    f.Ipc.Cleanup(); f.Ipc.Cleanup();
    Require(!f.Settings["ZoneModuleConfig.EnableQuestBattles"]);
    Require(f.Settings["AutorotationConfig.ClearPresetOnCombatEnd"]);
    Require(f.Active == null);
});
Check("Initially enabled quest battles stay enabled", () =>
{
    var f = new Fixture(true); f.Settings["ZoneModuleConfig.EnableQuestBattles"] = true;
    f.Ipc.SetPresetForSoloDuty(BossModIpc.EPreset.QuestBattle); f.Ipc.DisableSoloDutyPreset();
    Require(f.Settings["ZoneModuleConfig.EnableQuestBattles"]);
});
Check("Cleanup leaves unrelated active presets intact", () =>
{
    var f = new Fixture(true); f.Active = "AutoDuty Passive"; f.Ipc.Cleanup();
    Require(f.Active == "AutoDuty Passive"); Require(f.Commands.Commands.Count == 0);
});
Check("Failed preset creation and activation are reported", () =>
{
    var f = new Fixture(true); f.RejectCreate = true;
    Throws(() => f.Ipc.SetActivePreset(BossModIpc.EPreset.Overworld));
    f.RejectCreate = false; f.RejectActivate = true;
    Throws(() => f.Ipc.SetActivePreset(BossModIpc.EPreset.Overworld));
});
Check("Invalid Reborn configuration response stops solo duty setup", () =>
{
    var f = new Fixture(true); f.Settings.Remove("AutorotationConfig.ClearPresetOnCombatEnd");
    Throws(() => f.Ipc.SetPresetForSoloDuty(BossModIpc.EPreset.QuestBattle));
    Require(f.Active == null);
});
Check("Switching providers does not restore Reborn settings into original Boss Mod", () =>
{
    var f = new Fixture(true); f.Ipc.SetPresetForSoloDuty(BossModIpc.EPreset.QuestBattle);
    f.Plugin.InstalledPlugins.Clear(); f.Plugin.InstalledPlugins.Add(new("BossMod", true, new(1, 0)));
    f.Commands.Commands.Clear(); f.Ipc.DisableSoloDutyPreset(); Require(f.Commands.Commands.Count == 0);
});
Check("Missing optional temporary-map API does not send an unsupported chat command", () =>
{
    var f = new Fixture(true); f.Plugin.GetIpcSubscriber<bool>("BossMod.ObstacleMap.ClearTempMap").Function = null;
    f.Ipc.ClearObstacleMaps(); Require(f.Commands.Commands.Count == 0);
});
Console.WriteLine($"{passed} compatibility checks passed.");

sealed class Fixture
{
    public readonly IDalamudPluginInterface Plugin = new();
    public readonly ICommandManager Commands = new();
    public readonly Dictionary<string, string> Presets = [];
    public readonly Dictionary<string, bool> Settings = new()
    {
        ["ZoneModuleConfig.EnableQuestBattles"] = false,
        ["AutorotationConfig.ClearPresetOnCombatEnd"] = true,
        ["ActionTweaksConfig.PreventMovingWhileCasting"] = true
    };
    public string? Active;
    public bool RejectCreate, RejectActivate;
    public int MapClears;
    public readonly BossModIpc Ipc;
    public Fixture(bool reborn)
    {
        Plugin.InstalledPlugins.Add(new(reborn ? "BossModReborn" : "BossMod", true, new(1, 0)));
        Plugin.GetIpcSubscriber<string, string?>("BossMod.Presets.Get").Function = name => Presets.GetValueOrDefault(name);
        Plugin.GetIpcSubscriber<string, bool, bool>("BossMod.Presets.Create").Function = (json, overwrite) =>
        {
            if (RejectCreate) return false;
            var name = JsonNode.Parse(json)!["Name"]!.GetValue<string>(); Presets[name] = json; return true;
        };
        Plugin.GetIpcSubscriber<string, bool>("BossMod.Presets.Delete").Function = name => Presets.Remove(name);
        Plugin.GetIpcSubscriber<string?>("BossMod.Presets.GetActive").Function = () => Active;
        Plugin.GetIpcSubscriber<string, bool>("BossMod.Presets.SetActive").Function = name =>
        { if (RejectActivate) return false; Active = name; return true; };
        Plugin.GetIpcSubscriber<bool>("BossMod.Presets.ClearActive").Function = () => { Active = null; return true; };
        Plugin.GetIpcSubscriber<bool>("BossMod.ObstacleMap.ClearTempMap").Function = () => { MapClears++; return true; };
        Plugin.GetIpcSubscriber<List<string>, bool, List<string>>("BossMod.Configuration").Function = (args, save) =>
        {
            if (save) throw new Exception("Reborn overrides must not persist to disk");
            var key = string.Join('.', args.Take(2));
            if (!Settings.ContainsKey(key)) return ["Unknown setting"];
            if (args.Count == 2) return [Settings[key].ToString()];
            Settings[key] = bool.Parse(args[2]); return [];
        };
        Plugin.GetIpcSubscriber<IReadOnlyList<string>, bool, IReadOnlyList<string>>("BossMod.Configuration").Function = (_, _) => ["False"];
        Ipc = new(Plugin, new Configuration(), new TerritoryData(), Commands);
    }
}
