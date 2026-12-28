// Authored with LLM assistance, changes must be reviewed and owned by a human.
// Initial version review pending; intended owner @Isaiahfeldt.
namespace Questionable.External;

/// <summary>
/// Rotation Solver Reborn attacks the target Questionable picked, and Questionable walks to it.
/// Boss Mod and Boss Mod Reborn are left alone.
/// </summary>
[RegisterSingleton<ICombatModule, RotationSolverModule>(Duplicate = DuplicateStrategy.Append)]
internal sealed class RotationSolverModule : ICombatModule, IDisposable
{
    internal const string PluginName = "RotationSolver";
    private static readonly TimeSpan RetryEvery = TimeSpan.FromSeconds(1);

    // Rotation Solver's StateCommandType. Henched attacks without picking targets, and stays on after a fight.
    internal enum EMode : byte
    {
        Off = 0,
        Henched = 5,
    }

    [EzIPC("ChangeOperatingMode")] internal Action<EMode> ChangeMode = null!;
    [EzIPC("AutorotationActive")] internal Func<bool> IsActive = null!;

    private readonly Configuration _configuration;
    private readonly IFramework _framework;
    private readonly ILogger<RotationSolverModule> _logger;
    private readonly EzIPCDisposalToken[] _tokens;
    private readonly Stopwatch _sinceChange = new();
    private bool _started;
    private bool _paused;
    private bool _stopFailureLogged;

    public RotationSolverModule(Configuration configuration, IFramework framework, ILogger<RotationSolverModule> logger)
    {
        _configuration = configuration;
        _framework = framework;
        _logger = logger;
        _tokens = EzIPC.Init(this, "RotationSolverReborn", SafeWrapper.None);
    }

    internal Func<bool> IsLoaded { get; init; } = () => Ipc.IsPluginLoaded(PluginName);

    public string Name => "Rotation Solver Reborn";

    public bool CanHandleFight(CombatController.CombatData combatData) =>
        _configuration.General.CombatModule == ECombatModule.RotationSolverReborn && IsLoaded() &&
        IpcInvoke.SafeFunc(() =>
        {
            _ = IsActive();
            return true;
        }, fallback: false);

    public bool Start(CombatController.CombatData combatData)
    {
        _paused = false;
        _stopFailureLogged = false;
        _started = true; // A throwing IPC can still have turned it on.
        return SetMode(EMode.Henched);
    }

    public bool Pause() => _paused = SetMode(EMode.Off);

    public bool Resume()
    {
        if (!SetMode(EMode.Henched))
            return false;
        _paused = false;
        return true;
    }

    public bool Stop()
    {
        if (!_started)
            return true;
        if (IsLoaded() && !SetMode(EMode.Off))
            return false;
        _started = _paused = false;
        return true;
    }

    public void VerifyActive()
    {
        if (!IsLoaded())
            throw NeedsPlayerException.PluginMissing(PluginName, _LE("combat"));
        // Its own settings turn it off on death, in cutscenes and between areas.
        if (_paused || _sinceChange.Elapsed < RetryEvery)
            return;
        try
        {
            if (!IsActive())
                SetMode(EMode.Henched);
        }
        catch (Exception e)
        {
            throw NeedsPlayerException.PluginMissing(PluginName, _LE("combat"), e);
        }
    }

    public void Update(IGameObject nextTarget)
    {
    }

    public bool CanAttack(IBattleNpc target) => true;

    public void Dispose()
    {
        IpcInvoke.TryOnFrameworkThread(_framework, () => Stop(), _logger);
        Ipc.DisposeAll(_tokens);
    }

    private bool SetMode(EMode mode)
    {
        try
        {
            ChangeMode(mode);
            _sinceChange.Restart();
            return true;
        }
        catch (Exception e)
        {
            if (!_stopFailureLogged)
                _logger.LogWarning(e, "Could not switch Rotation Solver to {Mode}", mode);
            _stopFailureLogged = true;
            return false;
        }
    }
}
