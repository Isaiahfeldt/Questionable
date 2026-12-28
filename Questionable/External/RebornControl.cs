// Authored with LLM assistance, changes must be reviewed and owned by a human.
// Initial version review pending; intended owner @Isaiahfeldt.
namespace Questionable.External;

/// <summary>Attacks while Boss Mod Reborn moves and targets in a quest battle.</summary>
internal interface IQuestBattleRotation
{
    string Name { get; }
    bool IsReady();
    bool StartRotation();
    bool StopRotation();
    void VerifyRotation();
}

/// <summary>
/// Lets Boss Mod Reborn move the player. Reborn has no combat rotations, so the picked combat plugin attacks.
/// Every setting is a temporary override, which Reborn never saves and drops by owner.
/// </summary>
internal sealed class RebornControl : IDisposable
{
    internal const string PluginName = "BossModReborn";
    internal const string Owner = "Questionable";
    private static readonly TimeSpan RefreshEvery = TimeSpan.FromSeconds(1);

    private static readonly (string Path, string Value)[] MoveSettings =
    [
        ("ai.MovementMode", "Full"),
        ("ai.ForbidMovement", "false"),
        ("ai.FollowTarget", "true"),
        ("ai.FollowDuringCombat", "true"),
        ("ai.FollowDuringActiveBossModule", "true"),
        ("ai.FollowOutOfCombat", "true"),
    ];

    // Questionable picks the targets outside quest battles.
    private static readonly (string Path, string Value)[] FightSettings =
    [
        .. MoveSettings,
        ("ai.AllowActions", "false"),
    ];

    private static readonly (string Path, string Value)[] QuestBattleSettings =
    [
        .. MoveSettings,
        ("ai.AllowActions", "true"),
        ("ai.PickTargets", "false"),
        ("ai.AutoAFK", "false"),
        ("ai.AutoTarget", "true"),
        ("ai.TargetQuestBattles", "true"),
        ("ai.Retarget", "Always"),
        ("zonemodules.EnableQuestBattles", "true"),
    ];

    private readonly ICommandManager _commandManager;
    private readonly ILogger _logger;
    private readonly Endpoints _current;
    private readonly Endpoints _old;
    private readonly Stopwatch _sinceRefresh = new();
    private Session? _session;

    public RebornControl(ICommandManager commandManager, ILogger logger)
        : this(commandManager, logger, new Endpoints(PluginName), new Endpoints("BossMod"))
    {
    }

    // Reborn up to 7.5.8.39 answers under Boss Mod's names, later versions under their own.
    internal RebornControl(ICommandManager commandManager, ILogger logger, Endpoints current, Endpoints old)
    {
        _commandManager = commandManager;
        _logger = logger;
        _current = current;
        _old = old;
    }

    internal Func<bool> IsLoaded { get; init; } = () => Ipc.IsPluginLoaded(PluginName);

    /// <summary>The rotation for the combat plugin picked right now; a running quest battle keeps its own.</summary>
    internal Func<IQuestBattleRotation?> PickRotation { get; init; } = () => null;

    public bool IsActive => _session != null;
    public bool HasQuestBattle => _session is { QuestBattle: true };
    public bool HasPendingCleanup => _session is { Stopping: true };
    public LocalText? Reason => _session?.Reason;

    public bool CanRunQuestBattle() => _current.Answers() && PickRotation()?.IsReady() == true;

    public void Start(bool questBattle)
    {
        if (HasPendingCleanup)
            throw new TaskException(Reason ?? _LE("Waiting for Boss Mod Reborn cleanup."));
        if (_session is { } running && (running.QuestBattle || !questBattle))
        {
            Verify();
            return;
        }
        if (_session != null && !Stop())
            throw new TaskException(Reason ?? _LE("Waiting for Boss Mod Reborn cleanup."));

        Endpoints endpoints = _current.Answers() ? _current
            : _old.Answers() ? _old
            : throw new NeedsPlayerException(_LE("Boss Mod Reborn isn't answering. Update it, turn it off and on again in /xlplugins, then restart Questionable."));
        if (questBattle && endpoints != _current)
            throw new NeedsPlayerException(_LE("This version of Boss Mod Reborn can't run quest battles for Questionable. Update it, or do this one yourself."));

        Session session = _session = new(endpoints, questBattle, questBattle ? PickRotation() : null);
        try
        {
            session.WasEnabled = endpoints == _current && endpoints.IsEnabled();
            Apply(session);
            if (questBattle && session.Rotation?.StartRotation() != true)
                throw new NeedsPlayerException(_LE("With Boss Mod Reborn, quest battles need Rotation Solver Reborn or Wrath Combo to attack, and it didn't start. Check it on the Plugins page."));
        }
        catch (Exception e)
        {
            session.Reason = TaskException.TextOf(e);
            Stop();
            if (e is TaskException)
                throw;
            throw new TaskException(_LE("Boss Mod Reborn refused to start."), e);
        }
    }

    public void Verify()
    {
        if (_session is not { } session)
            throw new TaskException(_LE("Boss Mod Reborn is no longer controlled by Questionable."));
        if (session.Stopping)
            throw new TaskException(session.Reason ?? _LE("Waiting for Boss Mod Reborn cleanup."));
        try
        {
            if (!IsLoaded())
                throw new NeedsPlayerException(_LE("Boss Mod Reborn was turned off during a fight. Turn it on, then restart Questionable."));
            // Reborn turns its movement off by itself, and a reload forgets the overrides.
            if (_sinceRefresh.Elapsed >= RefreshEvery)
                Apply(session);
            session.Rotation?.VerifyRotation();
        }
        catch (Exception e)
        {
            session.Reason = TaskException.TextOf(e);
            Stop();
            if (e is TaskException)
                throw;
            throw new TaskException(_LE("Boss Mod Reborn stopped answering."), e);
        }
    }

    public bool Stop()
    {
        if (_session is not { } session)
            return true;
        session.Stopping = true;
        bool released = session.Rotation?.StopRotation() != false;
        try
        {
            // An unloaded Reborn took its overrides with it.
            if (IsLoaded())
            {
                if (session.Endpoints == _current)
                {
                    if (!session.WasEnabled && session.Endpoints.IsEnabled())
                        session.Endpoints.SetEnabled(false);
                }
                else
                    _commandManager.ProcessCommand("/bmrai off");
                session.Endpoints.ClearTemporary(Owner);
            }
        }
        catch (Exception e)
        {
            _logger.LogWarning(e, "Could not release Boss Mod Reborn");
            session.Reason ??= _LE("Waiting for Boss Mod Reborn cleanup.");
            return false;
        }

        if (!released)
        {
            session.Reason ??= _LE("Waiting for {0} to stop.", session.Rotation!.Name);
            return false;
        }

        _session = null;
        return true;
    }

    public void Forget() => _session = null;

    public void ClearObstacleMaps() => IpcInvoke.SafeFunc(() => (_current.Answers() ? _current : _old).ClearTempMap(), fallback: false);

    private void Apply(Session session)
    {
        foreach ((string path, string value) in session.QuestBattle ? QuestBattleSettings : FightSettings)
        {
            if (!session.Endpoints.SetTemporary(Owner, path, value))
                throw new TaskException(_LE("Boss Mod Reborn rejected setting {0}.", path));
        }

        if (session.Endpoints == _current)
        {
            if (!session.Endpoints.IsEnabled())
                session.Endpoints.SetEnabled(true);
        }
        else if (!session.CommandSent)
        {
            _commandManager.ProcessCommand("/bmrai on");
            session.CommandSent = true;
        }
        _sinceRefresh.Restart();
    }

    public void Dispose()
    {
        _current.Dispose();
        _old.Dispose();
    }

    private sealed class Session(Endpoints endpoints, bool questBattle, IQuestBattleRotation? rotation)
    {
        public Endpoints Endpoints { get; } = endpoints;
        public bool QuestBattle { get; } = questBattle;
        public IQuestBattleRotation? Rotation { get; } = rotation;
        public bool WasEnabled { get; set; }
        public bool CommandSent { get; set; }
        public bool Stopping { get; set; }
        public LocalText? Reason { get; set; }
    }

    internal sealed class Endpoints : IDisposable
    {
        private readonly EzIPCDisposalToken[] _tokens;

        [EzIPC("Config.Get")] internal Func<string, string?> Get = null!;
        [EzIPC("Config.SetTemporary")] internal Func<string, string, string, bool> SetTemporary = null!;
        [EzIPC("Config.ClearTemporary")] internal Func<string, int> ClearTemporary = null!;
        [EzIPC("AI.IsEnabled")] internal Func<bool> IsEnabled = null!;
        [EzIPC("AI.SetEnabled")] internal Func<bool, bool> SetEnabled = null!;
        [EzIPC("ObstacleMap.ClearTempMap")] internal Func<bool> ClearTempMap = null!;

        public Endpoints(string prefix) => _tokens = EzIPC.Init(this, prefix, SafeWrapper.None);

        public bool Answers() => IpcInvoke.SafeFunc(() => Get("ai.MovementMode") != null, fallback: false);

        public void Dispose() => Ipc.DisposeAll(_tokens);
    }
}
