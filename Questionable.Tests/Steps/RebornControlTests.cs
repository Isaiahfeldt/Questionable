// Authored with LLM assistance, changes must be reviewed and owned by a human.
// Initial version review pending; intended owner @Isaiahfeldt.
using Dalamud.Plugin.Ipc.Exceptions;
using Dalamud.Plugin.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Questionable.Controller.Steps;
using Questionable.External;
using Questionable.Model.Common;
using Xunit;

namespace Questionable.Tests.Steps;

public sealed class RebornControlTests : IDisposable
{
    private readonly ICommandManager _commands = Substitute.For<ICommandManager>();
    private readonly IQuestBattleRotation _wrath = Substitute.For<IQuestBattleRotation>();
    private readonly Dictionary<string, string> _overrides = [];
    private readonly RebornControl.Endpoints _current;
    private readonly RebornControl.Endpoints _old;
    private readonly RebornControl _reborn;
    private IQuestBattleRotation? _picked;
    private bool _loaded = true;
    private bool _enabled;
    private bool _failClear;
    private string? _rejected;

    public RebornControlTests()
    {
        NoPluginsInstalled.Ensure();
        _current = new("BossModReborn");
        _old = new("BossMod");
        _picked = _wrath;
        _wrath.IsReady().Returns(true);
        _wrath.StartRotation().Returns(true);
        _wrath.StopRotation().Returns(true);
        _reborn = new(_commands, NullLogger.Instance, _current, _old) { IsLoaded = () => _loaded, PickRotation = () => _picked };
    }

    public void Dispose() => _reborn.Dispose();

    [Fact]
    public void Fight_MovesWithoutTargeting()
    {
        UseCurrent();

        _reborn.Start(questBattle: false);

        Assert.True(_enabled);
        Assert.Equal("true", _overrides["ai.FollowTarget"]);
        Assert.Equal("true", _overrides["ai.FollowOutOfCombat"]);
        Assert.Equal("false", _overrides["ai.AllowActions"]);
        Assert.DoesNotContain("zonemodules.EnableQuestBattles", _overrides);
        _wrath.DidNotReceive().StartRotation();
    }

    [Fact]
    public void Stop_RestoresEverything()
    {
        UseCurrent();
        _reborn.Start(questBattle: true);

        Assert.True(_reborn.Stop());

        Assert.False(_enabled);
        Assert.Empty(_overrides);
        Assert.False(_reborn.IsActive);
        _wrath.Received(1).StopRotation();
    }

    [Fact]
    public void Stop_KeepsMovementUserTurnedOn()
    {
        UseCurrent();
        _enabled = true;
        _reborn.Start(questBattle: false);

        Assert.True(_reborn.Stop());

        Assert.True(_enabled);
        Assert.Empty(_overrides);
    }

    [Fact]
    public void QuestBattle_TargetsAndAttacks()
    {
        UseCurrent();

        _reborn.Start(questBattle: true);

        Assert.True(_reborn.HasQuestBattle);
        Assert.Equal("true", _overrides["zonemodules.EnableQuestBattles"]);
        Assert.Equal("true", _overrides["ai.TargetQuestBattles"]);
        Assert.Equal("true", _overrides["ai.AllowActions"]);
        _wrath.Received(1).StartRotation();
    }

    [Fact]
    public void QuestBattle_NeedsWrath()
    {
        UseCurrent();
        _wrath.StartRotation().Returns(false);

        Assert.Throws<NeedsPlayerException>(() => _reborn.Start(questBattle: true));

        Assert.False(_reborn.IsActive);
        Assert.False(_enabled);
        Assert.Empty(_overrides);
        _wrath.IsReady().Returns(false);
        Assert.False(_reborn.CanRunQuestBattle());
    }

    [Fact]
    public void QuestBattle_StopsRotationItStarted()
    {
        UseCurrent();
        _reborn.Start(questBattle: true);
        _picked = Substitute.For<IQuestBattleRotation>();

        Assert.True(_reborn.Stop());

        _wrath.Received(1).StopRotation();
        _picked.DidNotReceive().StopRotation();
    }

    [Fact]
    public void OldVersion_FightsButNoQuestBattles()
    {
        Use(_old);
        _reborn.Start(questBattle: false);
        Assert.True(_reborn.Stop());

        _commands.Received(1).ProcessCommand("/bmrai on");
        _commands.Received(1).ProcessCommand("/bmrai off");
        Assert.Empty(_overrides);
        Assert.False(_reborn.CanRunQuestBattle());
        Assert.Throws<NeedsPlayerException>(() => _reborn.Start(questBattle: true));
        Assert.False(_reborn.IsActive);
    }

    [Fact]
    public void NoAnswer_NeedsPlayer()
    {
        Assert.Throws<NeedsPlayerException>(() => _reborn.Start(questBattle: false));
        Assert.False(_reborn.IsActive);
    }

    [Fact]
    public void RejectedSetting_UndoesOthers()
    {
        UseCurrent();
        _rejected = "ai.AllowActions";

        Assert.Throws<TaskException>(() => _reborn.Start(questBattle: false));

        Assert.Empty(_overrides);
        Assert.False(_reborn.IsActive);
    }

    [Fact]
    public void FailedStop_IsRetried()
    {
        UseCurrent();
        _reborn.Start(questBattle: false);
        _failClear = true;

        Assert.False(_reborn.Stop());
        Assert.True(_reborn.HasPendingCleanup);
        Assert.Throws<TaskException>(_reborn.Verify);

        _failClear = false;
        Assert.True(_reborn.Stop());
        Assert.False(_reborn.HasPendingCleanup);
        Assert.Empty(_overrides);
    }

    [Fact]
    public void Unloaded_StopsWithoutCleanup()
    {
        UseCurrent();
        _reborn.Start(questBattle: true);
        _loaded = false;

        Assert.Throws<NeedsPlayerException>(_reborn.Verify);

        Assert.False(_reborn.IsActive);
        _wrath.Received(1).StopRotation();
    }

    [Theory]
    [InlineData(false, true, ECombatModule.BossMod, true)]
    [InlineData(true, true, ECombatModule.WrathCombo, false)]
    [InlineData(true, false, ECombatModule.BossMod, false)]
    [InlineData(true, false, ECombatModule.WrathCombo, true)]
    [InlineData(true, false, ECombatModule.RotationSolverReborn, true)]
    [InlineData(true, false, ECombatModule.None, true)]
    public void Start_AllowedWithPlugins(bool reborn, bool bossMod, ECombatModule picked, bool allowed) =>
        Assert.Equal(allowed, BossModIpc.RebornProblem(reborn, bossMod, picked) == null);

    private void UseCurrent()
    {
        Use(_current);
        _current.IsEnabled = () => _enabled;
        _current.SetEnabled = value =>
        {
            _enabled = value;
            return true;
        };
    }

    private void Use(RebornControl.Endpoints endpoints)
    {
        endpoints.Get = _ => "Full";
        endpoints.SetTemporary = (owner, path, value) =>
        {
            Assert.Equal("Questionable", owner);
            if (path == _rejected)
                return false;
            _overrides[path] = value;
            return true;
        };
        endpoints.ClearTemporary = _ =>
        {
            if (_failClear)
                throw new IpcNotReadyError("BossModReborn.Config.ClearTemporary");
            int count = _overrides.Count;
            _overrides.Clear();
            return count;
        };
    }
}
