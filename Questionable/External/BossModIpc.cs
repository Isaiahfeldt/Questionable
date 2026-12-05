using System.Collections.ObjectModel;
using Dalamud.Plugin.Ipc;
using Questionable.Model.Questing;
using static Questionable.External.IPCUtils;
namespace Questionable.External;

[RegisterSingleton]
internal sealed class BossModIpc
(
    IDalamudPluginInterface pluginInterface,
    Configuration configuration,
    TerritoryData territoryData,
    ICommandManager commandManager) : Ipc
{
    // Both implementations publish BossMod.* IPC. Never select one while both are loaded.
    internal static string? SelectProvider(bool originalLoaded, bool rebornLoaded) =>
        (originalLoaded, rebornLoaded) switch
        {
            (true, false) => "BossMod",
            (false, true) => "BossModReborn",
            _ => null
        };

    private bool IsProviderLoaded(string name) => pluginInterface.InstalledPlugins.Any(p => p.InternalName == name && p.IsLoaded);

    private string? Provider => SelectProvider(
        IsProviderLoaded("BossMod"), IsProviderLoaded("BossModReborn"));
    public bool RebornSelected => Provider == "BossModReborn";
    public bool ConflictingProviders => IsProviderLoaded("BossMod") && IsProviderLoaded("BossModReborn");
    public override string InternalName => Provider ?? PluginName;
    public override Version? GetVersion() => pluginInterface.InstalledPlugins
        .FirstOrDefault(p => p.InternalName == Provider && p.IsLoaded)?.Version;
    public override bool IsReady() => IpcInvoke.SafeFunc(() =>
        {
            if (!IsSupported()) return false;
            var _ = _getActivePreset.InvokeFunc();
            return GetVersion() != null;
        }, fallback: false);
    public enum EPreset
    {
        Overworld,
        QuestBattle,
        NormalMovement
    }

    private const string PluginName = "BossMod";

    private static readonly ReadOnlyDictionary<EPreset, PresetDefinition> PresetDefinitions = new Dictionary<EPreset, PresetDefinition>
    {
        { EPreset.Overworld, new("Questionable", "Overworld") },
        { EPreset.QuestBattle, new("Questionable - Quest Battles", "QuestBattle") },
        { EPreset.NormalMovement, new("Questionable - Normal Movement", "NormalMovement") }
    }.AsReadOnly();
    private readonly ICallGateSubscriber<bool> _clearPreset = pluginInterface.GetIpcSubscriber<bool>($"{PluginName}.Presets.ClearActive");

    private readonly ICallGateSubscriber<string, bool, bool> _createPreset = pluginInterface.GetIpcSubscriber<string, bool, bool>($"{PluginName}.Presets.Create");
    private readonly ICallGateSubscriber<string?> _getActivePreset = pluginInterface.GetIpcSubscriber<string?>($"{PluginName}.Presets.GetActive");
    private readonly ICallGateSubscriber<string, string?> _getPreset = pluginInterface.GetIpcSubscriber<string, string?>($"{PluginName}.Presets.Get");
    private readonly ICallGateSubscriber<string, bool> _setPreset = pluginInterface.GetIpcSubscriber<string, bool>($"{PluginName}.Presets.SetActive");
    private readonly ICallGateSubscriber<string, bool> _deletePreset = pluginInterface.GetIpcSubscriber<string, bool>($"{PluginName}.Presets.Delete");
    private readonly ICallGateSubscriber<IReadOnlyList<string>, bool, IReadOnlyList<string>> _configuration =
        pluginInterface.GetIpcSubscriber<IReadOnlyList<string>, bool, IReadOnlyList<string>>($"{PluginName}.Configuration");

    private bool _soloDutyZoneConfigured;
    private string? _soloDutyProvider;
    private bool _enableQuestBattlesOverridden;
    private bool? _rebornClearPresetOnCombatEnd;
    private readonly ICallGateSubscriber<List<string>, bool, List<string>> _rebornConfiguration =
        pluginInterface.GetIpcSubscriber<List<string>, bool, List<string>>("BossMod.Configuration");
    private readonly ICallGateSubscriber<bool> _clearTempMap =
        pluginInterface.GetIpcSubscriber<bool>("BossMod.ObstacleMap.ClearTempMap");

    public bool IsSupported() => IpcInvoke.SafeFunc(() => Provider != null
        && _getPreset.HasFunction && _createPreset.HasFunction && _getActivePreset.HasFunction
        && _setPreset.HasFunction && _clearPreset.HasFunction && _deletePreset.HasFunction
        && (RebornSelected ? _rebornConfiguration.HasFunction : _configuration.HasFunction), fallback: false);

    private void RequireProvider()
    {
        if (!IsSupported())
            throw new InvalidOperationException("Load exactly one supported Boss Mod or BossMod Reborn plugin before starting combat.");
    }

    internal static string AiOffCommand(bool reborn) => reborn ? "/bmrai off" : "/vbmai off";

    private PresetDefinition ForProvider(PresetDefinition definition) => RebornSelected
        ? new PresetDefinition(definition.Name + " - Reborn", definition.FileName)
        : definition;

    public PresetDefinition AddPreset(EPreset preset) => AddPreset(PresetDefinitions[preset]);
    public PresetDefinition AddPreset(PresetDefinition definition, bool bulk = false)
    {
        RequireProvider();
        definition = ForProvider(definition);
        if (!bulk)
            ClearObstacleMaps();
        if (_getPreset.InvokeFunc(definition.Name) == null && !_createPreset.InvokeFunc(definition.Content, true))
            throw new InvalidOperationException($"Unable to create BossMod preset '{definition.Name}'.");
        return definition;
    }

    public void AddAllPresets(bool delete = false)
    {
        ClearObstacleMaps();
        foreach (PresetDefinition definition in PresetDefinitions.Values)
        {
            if (delete)
                DeletePreset(definition);
            AddPreset(definition, bulk: true);
        }
    }

    public bool DeletePreset(EPreset preset) => DeletePreset(PresetDefinitions[preset]);

    public bool DeletePreset(PresetDefinition definition)
    {
        RequireProvider();
        return _deletePreset.InvokeFunc(ForProvider(definition).Name);
    }

    public void SetActivePreset(EPreset preset)
    {
        PresetDefinition definition = AddPreset(preset);
        commandManager.ProcessCommand(AiOffCommand(RebornSelected));
        if (!_setPreset.InvokeFunc(definition.Name))
            throw new InvalidOperationException($"Unable to activate BossMod preset '{definition.Name}'.");
    }

    public void SetPresetForSoloDuty(EPreset preset)
    {
        UnsetBasicSettings();
        ConfigureZoneForQuestBattle();
        SetActivePreset(preset);
    }

    // i guess we're doing plugin subtweeting now
    public void UnsetBasicSettings()
    {
        if (configuration.Advanced.BMRestoreMovement && IsSupported())
        {
            if (RebornSelected)
                _rebornConfiguration.InvokeFunc(["ActionTweaksConfig", "PreventMovingWhileCasting", "false"], false);
            else
                _configuration.InvokeFunc(["ActionTweaksConfig", "PreventMovingWhileCasting", "false"], false);
        }
    }

    public void LoadPresets()
    {
        ClearActivePresets();
    }

    public void ClearActivePresets()
    {
        if (!IsSupported()) return;
        string? activePreset = _getActivePreset.InvokeFunc();
        if (activePreset == null)
            return;

        foreach (PresetDefinition definition in PresetDefinitions.Values)
        {
            if (ForProvider(definition).Name.Equals(activePreset, StringComparison.Ordinal))
            {
                _clearPreset.InvokeFunc();
                return;
            }
        }
    }

    public void DisableSoloDutyPreset()
    {
        ReleaseSoloDutyZone();
        ClearActivePresets();
    }

    public void Cleanup()
    {
        if (!IsSupported()) return;
        // Do not shut down an unrelated Reborn session when Questionable is disposed.
        if (!RebornSelected || PresetDefinitions.Values.Any(definition =>
                ForProvider(definition).Name == _getActivePreset.InvokeFunc())
            || (_soloDutyZoneConfigured && _soloDutyProvider == Provider))
            commandManager.ProcessCommand(AiOffCommand(RebornSelected));
        ReleaseSoloDutyZone();
        ClearActivePresets();
    }

    public void ClearObstacleMaps()
    {
        if (!IsSupported()) return;
        if (RebornSelected)
        {
            // Reborn has no clear-maps chat command; use its temporary-map API.
            if (_clearTempMap.HasFunction)
                _clearTempMap.InvokeFunc();
        }
        else
            commandManager.ProcessCommand("/vbm clear-maps");
    }

    private void ConfigureZoneForQuestBattle()
    {
        RequireProvider();
        if (_soloDutyProvider != Provider)
        {
            _soloDutyZoneConfigured = false;
            _enableQuestBattlesOverridden = false;
            _rebornClearPresetOnCombatEnd = null;
            _soloDutyProvider = Provider;
        }
        if (!_soloDutyZoneConfigured)
        {
            if (RebornSelected)
            {
                _rebornClearPresetOnCombatEnd = ReadRebornSetting("AutorotationConfig", "ClearPresetOnCombatEnd");
                SetRebornSetting("AutorotationConfig", "ClearPresetOnCombatEnd", false);
            }
            else
                commandManager.ProcessCommand("/vbm cfg Autorotation ClearPresetOnCombatEnd false");
            _soloDutyZoneConfigured = true;
        }

        bool? enableQuestBattles = TryGetEnableQuestBattles();
        if (enableQuestBattles is not true)
            SetEnableQuestBattles(enabled: true);
        _enableQuestBattlesOverridden |= enableQuestBattles == false;
    }

    private void ReleaseSoloDutyZone()
    {
        // Settings captured from one implementation must never be written to the other.
        if (!IsSupported() || _soloDutyProvider != Provider)
        {
            _soloDutyZoneConfigured = false;
            _enableQuestBattlesOverridden = false;
            _rebornClearPresetOnCombatEnd = null;
            _soloDutyProvider = null;
            return;
        }
        if (_enableQuestBattlesOverridden)
        {
            SetEnableQuestBattles(enabled: false);
            _enableQuestBattlesOverridden = false;
        }

        if (RebornSelected && _rebornClearPresetOnCombatEnd is { } original)
            SetRebornSetting("AutorotationConfig", "ClearPresetOnCombatEnd", original);
        _rebornClearPresetOnCombatEnd = null;
        _soloDutyZoneConfigured = false;
        _soloDutyProvider = null;
    }

    private bool ReadRebornSetting(string config, string field)
    {
        var result = _rebornConfiguration.InvokeFunc([config, field], false);
        if (result.Count == 1 && bool.TryParse(result[0], out bool value)) return value;
        throw new InvalidOperationException($"Unable to read Reborn setting {config}.{field}: {string.Join("; ", result)}");
    }

    private void SetRebornSetting(string config, string field, bool value)
    {
        var result = _rebornConfiguration.InvokeFunc([config, field, value ? "true" : "false"], false);
        if (result.Count != 0)
            throw new InvalidOperationException($"Unable to set Reborn setting {config}.{field}: {string.Join("; ", result)}");
    }

    private bool? TryGetEnableQuestBattles()
    {
        if (RebornSelected)
            return ReadRebornSetting("ZoneModuleConfig", "EnableQuestBattles");
        if (!_configuration.HasFunction)
            return null;

        return IpcInvoke.SafeFunc(() =>
        {
            IReadOnlyList<string> result = _configuration.InvokeFunc(
                ["cfg", "ZoneModuleConfig", "EnableQuestBattles"], false);
            if (result.Count == 0)
                return (bool?)null;

            return bool.TryParse(result[0], out bool value) ? value : null;
        }, fallback: null);
    }

    private void SetEnableQuestBattles(bool enabled)
    {
        if (RebornSelected)
            SetRebornSetting("ZoneModuleConfig", "EnableQuestBattles", enabled);
        else
            commandManager.ProcessCommand(enabled
                ? "/vbm cfg ZoneModuleConfig EnableQuestBattles true"
                : "/vbm cfg ZoneModuleConfig EnableQuestBattles false");
    }

    public bool IsConfiguredToRunSoloInstance(ElementId questId, SinglePlayerDutyOptions? dutyOptions)
    {
        if (!IsSupported())
            return false;

        if (!configuration.SinglePlayerDuties.RunSoloInstancesWithBossMod)
            return false;

        dutyOptions ??= new();
        if (!territoryData.TryGetContentFinderConditionForSoloInstance(questId, dutyOptions.Index, out TerritoryData.ContentFinderConditionData? cfcData))
            return false;

        if (configuration.SinglePlayerDuties.BlacklistedSinglePlayerDutyCfcIds.Contains(cfcData.ContentFinderConditionId))
            return false;

        if (configuration.SinglePlayerDuties.WhitelistedSinglePlayerDutyCfcIds.Contains(cfcData.ContentFinderConditionId))
            return true;

        return dutyOptions.Enabled;
    }

    public sealed class PresetDefinition(string name, string fileName)
    {
        public string Name { get; } = name;
        public string FileName { get; } = fileName;
        public string Content { get; } = RenamePreset(LoadPreset(fileName), name);

        private static string RenamePreset(string content, string presetName)
        {
            var json = System.Text.Json.Nodes.JsonNode.Parse(content)!;
            json[nameof(Name)] = presetName;
            return json.ToJsonString();
        }

        public static string LoadPreset(string name)
        {
            Stream stream =
                typeof(BossModIpc).Assembly.GetManifestResourceStream(
                    $"Questionable.Controller.CombatModules.BossModPreset.{name}") ??
                throw new InvalidOperationException(_LF("Preset {0} was not found", name));
            using StreamReader reader = new(stream);
            return reader.ReadToEnd();
        }
    }
}
