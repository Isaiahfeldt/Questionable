// Authored with LLM assistance, changes must be reviewed and owned by a human.
// Initial version review pending; intended owner @Isaiahfeldt.
global using Questionable.External;
global using static Questionable.External.Localization;
using Dalamud.Plugin.Ipc;

namespace Dalamud.Plugin.Ipc
{
    // Minimal transport substitutes. Generic signatures are checked when registered;
    // production BossModIpc.cs is compiled unchanged into this harness.
    public interface ICallGateSubscriber<R> { bool HasFunction { get; } R InvokeFunc(); }
    public interface ICallGateSubscriber<T, R> { bool HasFunction { get; } R InvokeFunc(T arg); }
    public interface ICallGateSubscriber<T, U, R> { bool HasFunction { get; } R InvokeFunc(T arg, U arg2); }
    public sealed class Gate<R> : ICallGateSubscriber<R>
    {
        public Func<R>? Function;
        public bool HasFunction => Function != null;
        public R InvokeFunc() => Function!();
    }
    public sealed class Gate<T, R> : ICallGateSubscriber<T, R>
    {
        public Func<T, R>? Function;
        public bool HasFunction => Function != null;
        public R InvokeFunc(T arg) => Function!(arg);
    }
    public sealed class Gate<T, U, R> : ICallGateSubscriber<T, U, R>
    {
        public Func<T, U, R>? Function;
        public bool HasFunction => Function != null;
        public R InvokeFunc(T arg, U arg2) => Function!(arg, arg2);
    }
}
namespace Questionable.Model.Questing
{
    public record ElementId(uint Value);
    public sealed class SinglePlayerDutyOptions { public int Index; public bool Enabled = true; }
}
namespace Questionable.External
{
    [AttributeUsage(AttributeTargets.Class)] public sealed class RegisterSingletonAttribute : Attribute;
    public static class Localization { public static string _LF(string text, params object[] args) => string.Format(text, args); }
    public static class IPCUtils { }
    public abstract class Ipc
    {
        public abstract string InternalName { get; }
        public abstract Version? GetVersion();
        public abstract bool IsReady();
    }
    public static class IpcInvoke
    {
        public static T SafeFunc<T>(Func<T> action, T fallback) { try { return action(); } catch { return fallback; } }
    }
    public sealed class Configuration
    {
        public AdvancedOptions Advanced = new();
        public DutyOptions SinglePlayerDuties = new();
        public sealed class AdvancedOptions { public bool BMRestoreMovement; }
        public sealed class DutyOptions
        {
            public bool RunSoloInstancesWithBossMod = true;
            public HashSet<uint> BlacklistedSinglePlayerDutyCfcIds = [];
            public HashSet<uint> WhitelistedSinglePlayerDutyCfcIds = [];
        }
    }
    public sealed class TerritoryData
    {
        public sealed record ContentFinderConditionData(uint ContentFinderConditionId);
        public bool TryGetContentFinderConditionForSoloInstance(Questionable.Model.Questing.ElementId quest, int index, out ContentFinderConditionData data)
        { data = new(123); return true; }
    }
    public sealed class ICommandManager
    {
        public List<string> Commands = [];
        public bool ProcessCommand(string command) { Commands.Add(command); return true; }
    }
    public record ExposedPlugin(string InternalName, bool IsLoaded, Version Version);
    public sealed class IDalamudPluginInterface
    {
        public List<ExposedPlugin> InstalledPlugins = [];
        private readonly Dictionary<(string, Type), object> gates = [];
        public Gate<R> GetIpcSubscriber<R>(string name) => Get<Gate<R>>(name);
        public Gate<T, R> GetIpcSubscriber<T, R>(string name) => Get<Gate<T, R>>(name);
        public Gate<T, U, R> GetIpcSubscriber<T, U, R>(string name) => Get<Gate<T, U, R>>(name);
        private T Get<T>(string name) where T : new()
        {
            var key = (name, typeof(T));
            if (!gates.TryGetValue(key, out var gate)) gates[key] = gate = new T();
            return (T)gate;
        }
    }
}
