// Authored with LLM assistance, changes must be reviewed and owned by a human.
// Initial version review pending; intended owner @Isaiahfeldt.
using Dalamud.Plugin.Ipc.Exceptions;
using Dalamud.Plugin.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Questionable.Controller;
using Questionable.Controller.Steps;
using Questionable.External;
using Questionable.Model.Common;
using Questionable.Model.Questing;
using Xunit;

namespace Questionable.Tests.Steps;

public sealed class RotationSolverModuleTests : IDisposable
{
    private readonly Configuration _configuration = new();
    private readonly List<RotationSolverModule.EMode> _modes = [];
    private readonly RotationSolverModule _module;
    private bool _loaded = true;
    private bool _active;
    private bool _fail;

    private static readonly CombatController.CombatData Fight = new()
    {
        ElementId = null,
        Sequence = 0,
        CompletionQuestVariablesFlags = [],
        SpawnType = EEnemySpawnType.OverworldEnemies,
        KillEnemyDataIds = [],
        ComplexCombatDatas = [],
        CombatItemUse = null,
    };

    public RotationSolverModuleTests()
    {
        NoPluginsInstalled.Ensure();
        _configuration.General.CombatModule = ECombatModule.RotationSolverReborn;
        _module = new(_configuration, Substitute.For<IFramework>(), NullLogger<RotationSolverModule>.Instance)
        {
            IsLoaded = () => _loaded,
        };
        _module.IsActive = () => _active;
        _module.ChangeMode = mode =>
        {
            if (_fail)
                throw new IpcNotReadyError("RotationSolverReborn.ChangeOperatingMode");
            _modes.Add(mode);
            _active = mode != RotationSolverModule.EMode.Off;
        };
    }

    public void Dispose() => _module.Dispose();

    [Fact]
    public void Fight_TurnsOnThenOff()
    {
        Assert.True(_module.Start(Fight));
        Assert.True(_module.Stop());

        Assert.Equal([RotationSolverModule.EMode.Henched, RotationSolverModule.EMode.Off], _modes);
    }

    [Fact]
    public void Stop_WithoutFight_LeavesItAlone()
    {
        Assert.True(_module.Stop());
        Assert.Empty(_modes);
    }

    [Fact]
    public void Pause_AttacksAgainAfterResume()
    {
        _module.Start(Fight);

        Assert.True(_module.Pause());
        Assert.False(_active);
        Assert.True(_module.Resume());
        Assert.True(_active);
    }

    [Fact]
    public void TurnedOff_IsTurnedOnAgain()
    {
        _module.Start(Fight);
        _active = false;

        Thread.Sleep(1050);
        _module.VerifyActive();

        Assert.True(_active);
    }

    [Fact]
    public void Paused_StaysOff()
    {
        _module.Start(Fight);
        _module.Pause();

        Thread.Sleep(1050);
        _module.VerifyActive();

        Assert.False(_active);
    }

    [Fact]
    public void FailedStop_IsRetried()
    {
        _module.Start(Fight);
        _fail = true;
        Assert.False(_module.Stop());

        _fail = false;
        Assert.True(_module.Stop());
        Assert.False(_active);
    }

    [Fact]
    public void Unloaded_NeedsPlayerAndStops()
    {
        _module.Start(Fight);
        _loaded = false;

        Assert.Throws<NeedsPlayerException>(_module.VerifyActive);
        Assert.True(_module.Stop());
    }

    [Theory]
    [InlineData(ECombatModule.RotationSolverReborn, true, true)]
    [InlineData(ECombatModule.RotationSolverReborn, false, false)]
    [InlineData(ECombatModule.WrathCombo, true, false)]
    public void TakesFight_WhenPickedAndLoaded(ECombatModule picked, bool loaded, bool expected)
    {
        _configuration.General.CombatModule = picked;
        _loaded = loaded;

        Assert.Equal(expected, _module.CanHandleFight(Fight));
    }
}
