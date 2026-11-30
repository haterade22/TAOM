using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.Diplomacy;
using TAOM.Features.Diplomacy.Models;
using TAOM.Features.WarOfTheRingMomentum;
using TAOM.Features.WarOfTheRingMomentum.Domain;

namespace TAOM.Tests.Features.WarOfTheRingMomentum;

[TestClass]
public class MomentumVictoryServiceTests
{
    private IMomentumSettingsProvider _settings = null!;
    private IPlayerMomentumService _playerService = null!;
    private IWarOfTheRingService _wotrService = null!;
    private IAllianceAdapter _allianceAdapter = null!;
    private IModLogger _logger = null!;
    private MomentumWarState _state = null!;
    private MomentumVictoryService _sut = null!;

    private const int FullWarDay = 44;
    private const int MinimumWarDays = 168;
    private const double EarliestDay = FullWarDay + MinimumWarDays;
    private const double LateDay = 1000;

    [TestInitialize]
    public void Setup()
    {
        _settings = Substitute.For<IMomentumSettingsProvider>();
        _playerService = Substitute.For<IPlayerMomentumService>();
        _wotrService = Substitute.For<IWarOfTheRingService>();
        _allianceAdapter = Substitute.For<IAllianceAdapter>();
        _logger = Substitute.For<IModLogger>();

        _settings.VictoryEnabled.Returns(true); // most tests exercise victory; endless-war has its own test
        _settings.VictoryThreshold.Returns(500);
        _settings.RequireParticipationForVictory.Returns(true);
        _playerService.HasPlayerMetVictoryRequirement().Returns(true);
        _settings.MinimumWarDaysForVictory.Returns(MinimumWarDays);
        _wotrService.GetEffectivePhaseDay(WarPhase.FullWar).Returns(FullWarDay);

        _outcomes = Substitute.For<IOutcomeLog>();

        _state = new MomentumWarState();
        _state.MarkWarStarted();
        _state.NoteWarStartDay(FullWarDay + 1); // momentum enrolls on the tick after the phase turns
        _state.Free.AddKingdom("empire_w");
        _state.Free.AddKingdom("vlandia");
        _state.Evil.AddKingdom("empire_s");

        _sut = new MomentumVictoryService(_settings, _playerService, _wotrService, _allianceAdapter, _logger, _outcomes);
    }

    private IOutcomeLog _outcomes = null!;

    private MomentumWarState StartedWarWithNoStartDay()
    {
        var state = new MomentumWarState();
        state.MarkWarStarted();
        state.Free.AddKingdom("empire_w");
        state.Evil.AddKingdom("empire_s");
        state.Free.EditMomentum(5000 * MomentumWarState.MomentumScale);
        return state;
    }

    /// <summary>+500 internal = +50000 raw.</summary>
    private void SetInternalMomentum(int internalValue)
    {
        if (internalValue >= 0)
            _state.Free.EditMomentum(internalValue * MomentumWarState.MomentumScale);
        else
            _state.Evil.EditMomentum(-internalValue * MomentumWarState.MomentumScale);
    }

    // ---- Endless-war mode (victory disabled) ----

    [TestMethod]
    public void CheckAndApplyVictory_VictoryDisabled_ReturnsNoneEvenPastThreshold()
    {
        _settings.VictoryEnabled.Returns(false);
        SetInternalMomentum(5000); // far past threshold

        Assert.AreEqual(WarOutcome.None, _sut.CheckAndApplyVictory(_state, LateDay));
        Assert.IsFalse(_state.HasWarEnded);
        _wotrService.DidNotReceive().EndWar(Arg.Any<WarOutcome>());
    }

    [TestMethod]
    public void CheckAndApplyVictory_VictoryDisabled_NoEliminationWinEither()
    {
        _settings.VictoryEnabled.Returns(false);
        _state.Evil.RemoveKingdom("empire_s"); // Evil eliminated

        Assert.AreEqual(WarOutcome.None, _sut.CheckAndApplyVictory(_state, LateDay));
        Assert.IsFalse(_state.HasWarEnded);
    }

    // ---- Threshold wins ----

    [TestMethod]
    public void CheckAndApplyVictory_FreeAtThreshold_FreeVictory()
    {
        SetInternalMomentum(500);

        var outcome = _sut.CheckAndApplyVictory(_state, LateDay);

        Assert.AreEqual(WarOutcome.FreeVictory, outcome);
        Assert.IsTrue(_state.HasWarEnded);
        Assert.AreEqual(WarOutcome.FreeVictory, _state.Victor);
    }

    [TestMethod]
    public void CheckAndApplyVictory_EvilAtThreshold_EvilVictory()
    {
        SetInternalMomentum(-500);

        var outcome = _sut.CheckAndApplyVictory(_state, LateDay);

        Assert.AreEqual(WarOutcome.EvilVictory, outcome);
    }

    [TestMethod]
    public void CheckAndApplyVictory_BelowThreshold_None()
    {
        SetInternalMomentum(499);

        Assert.AreEqual(WarOutcome.None, _sut.CheckAndApplyVictory(_state, LateDay));
        Assert.IsFalse(_state.HasWarEnded);
        _wotrService.DidNotReceive().EndWar(Arg.Any<WarOutcome>());
    }

    // ---- Elimination wins ----

    [TestMethod]
    public void CheckAndApplyVictory_EvilEliminated_FreeVictory()
    {
        _state.Evil.RemoveKingdom("empire_s");

        Assert.AreEqual(WarOutcome.FreeVictory, _sut.CheckAndApplyVictory(_state, LateDay));
    }

    [TestMethod]
    public void CheckAndApplyVictory_FreeEliminated_EvilVictory()
    {
        _state.Free.RemoveKingdom("empire_w");
        _state.Free.RemoveKingdom("vlandia");

        Assert.AreEqual(WarOutcome.EvilVictory, _sut.CheckAndApplyVictory(_state, LateDay));
    }

    // ---- Player gate (BOTH sides — LOTRAOM parity) ----

    [TestMethod]
    public void CheckAndApplyVictory_PlayerGateUnmet_BlocksFreeVictory()
    {
        _playerService.HasPlayerMetVictoryRequirement().Returns(false);
        SetInternalMomentum(600);

        Assert.AreEqual(WarOutcome.None, _sut.CheckAndApplyVictory(_state, LateDay));
        Assert.IsFalse(_state.HasWarEnded);
    }

    [TestMethod]
    public void CheckAndApplyVictory_PlayerGateUnmet_BlocksEvilVictoryToo()
    {
        _playerService.HasPlayerMetVictoryRequirement().Returns(false);
        SetInternalMomentum(-600);

        Assert.AreEqual(WarOutcome.None, _sut.CheckAndApplyVictory(_state, LateDay));
    }

    [TestMethod]
    public void CheckAndApplyVictory_GateDisabled_WinsWithoutPlayerEvents()
    {
        _settings.RequireParticipationForVictory.Returns(false);
        _playerService.HasPlayerMetVictoryRequirement().Returns(false);
        SetInternalMomentum(500);

        Assert.AreEqual(WarOutcome.FreeVictory, _sut.CheckAndApplyVictory(_state, LateDay));
    }

    // ---- Lifecycle guards ----

    [TestMethod]
    public void CheckAndApplyVictory_WarNotStarted_None()
    {
        var fresh = new MomentumWarState();
        Assert.AreEqual(WarOutcome.None, _sut.CheckAndApplyVictory(fresh, LateDay));
    }

    // ---- Minimum war length: Full War day + MinimumWarDaysForVictory ----

    [TestMethod]
    public void CheckAndApplyVictory_ThresholdBeforeEarliestDay_None()
    {
        SetInternalMomentum(5000);

        Assert.AreEqual(WarOutcome.None, _sut.CheckAndApplyVictory(_state, EarliestDay - 0.5));
        Assert.IsFalse(_state.HasWarEnded);
        _wotrService.DidNotReceive().EndWar(Arg.Any<WarOutcome>());
        _allianceAdapter.DidNotReceiveWithAnyArgs().MakePeace(default, default);
    }

    [TestMethod]
    public void CheckAndApplyVictory_EliminationBeforeEarliestDay_None()
    {
        _state.Evil.RemoveKingdom("empire_s");

        Assert.AreEqual(WarOutcome.None, _sut.CheckAndApplyVictory(_state, EarliestDay - 0.5));
        Assert.IsFalse(_state.HasWarEnded);
    }

    [TestMethod]
    public void CheckAndApplyVictory_OnEarliestDay_Wins()
    {
        SetInternalMomentum(500);

        Assert.AreEqual(WarOutcome.FreeVictory, _sut.CheckAndApplyVictory(_state, EarliestDay));
    }

    [TestMethod]
    public void CheckAndApplyVictory_EarliestDayFollowsTheFullWarDay()
    {
        _wotrService.GetEffectivePhaseDay(WarPhase.FullWar).Returns(100);
        SetInternalMomentum(500);

        Assert.AreEqual(WarOutcome.None, _sut.CheckAndApplyVictory(_state, EarliestDay));
        Assert.AreEqual(WarOutcome.FreeVictory, _sut.CheckAndApplyVictory(_state, 100 + MinimumWarDays));
    }

    [TestMethod]
    public void CheckAndApplyVictory_MinimumWarDaysZero_WinsOnTheFullWarDay()
    {
        _settings.MinimumWarDaysForVictory.Returns(0);
        SetInternalMomentum(500);

        Assert.AreEqual(WarOutcome.FreeVictory, _sut.CheckAndApplyVictory(_state, FullWarDay));
    }

    [TestMethod]
    public void CheckAndApplyVictory_ElapsedDaysNaN_None()
    {
        SetInternalMomentum(5000);

        Assert.AreEqual(WarOutcome.None, _sut.CheckAndApplyVictory(_state, double.NaN));
        Assert.IsFalse(_state.HasWarEnded);
    }

    [TestMethod]
    public void CheckAndApplyVictory_EliminationHeldBack_WinsOnTheEarliestDay()
    {
        _state.Evil.RemoveKingdom("empire_s");

        Assert.AreEqual(WarOutcome.None, _sut.CheckAndApplyVictory(_state, EarliestDay - 1));
        Assert.AreEqual(WarOutcome.FreeVictory, _sut.CheckAndApplyVictory(_state, EarliestDay));
    }

    // ---- The day the war really started (#1665): a late start must not shorten the minimum ----

    [TestMethod]
    public void CheckAndApplyVictory_WarStartedLate_CountsFromTheRealStart()
    {
        var state = StartedWarWithNoStartDay();

        Assert.AreEqual(WarOutcome.None, _sut.CheckAndApplyVictory(state, 300));
        Assert.AreEqual(300d, state.WarStartDay);
        Assert.AreEqual(WarOutcome.None, _sut.CheckAndApplyVictory(state, 299 + MinimumWarDays - 0.5));
        Assert.AreEqual(WarOutcome.FreeVictory, _sut.CheckAndApplyVictory(state, 299 + MinimumWarDays));
    }

    [TestMethod]
    public void CheckAndApplyVictory_VictoryDisabled_StillNotesTheStartDay()
    {
        _settings.VictoryEnabled.Returns(false);
        var state = StartedWarWithNoStartDay();

        _sut.CheckAndApplyVictory(state, 300);

        Assert.AreEqual(300d, state.WarStartDay);
    }

    [TestMethod]
    public void CheckAndApplyVictory_WarNotStarted_NotesNoStartDay()
    {
        var fresh = new MomentumWarState();

        _sut.CheckAndApplyVictory(fresh, 300);

        Assert.IsNull(fresh.WarStartDay);
    }

    [TestMethod]
    public void CheckAndApplyVictory_NaNDay_NotesNoStartDay()
    {
        var state = StartedWarWithNoStartDay();

        _sut.CheckAndApplyVictory(state, double.NaN);

        Assert.IsNull(state.WarStartDay);
    }

    [TestMethod]
    public void CheckAndApplyVictory_ConfiguredDayLaterThanTheStart_TheConfiguredDayRules()
    {
        _wotrService.GetEffectivePhaseDay(WarPhase.FullWar).Returns(100);
        SetInternalMomentum(500);

        Assert.AreEqual(WarOutcome.None, _sut.CheckAndApplyVictory(_state, 100 + MinimumWarDays - 0.5));
        Assert.AreEqual(WarOutcome.FreeVictory, _sut.CheckAndApplyVictory(_state, 100 + MinimumWarDays));
    }

    [TestMethod]
    public void CheckAndApplyVictory_OldSaveStartDayZero_TheConfiguredDayRules()
    {
        var state = StartedWarWithNoStartDay();
        state.NoteWarStartDay(0);

        Assert.AreEqual(WarOutcome.None, _sut.CheckAndApplyVictory(state, EarliestDay - 0.5));
        Assert.AreEqual(WarOutcome.FreeVictory, _sut.CheckAndApplyVictory(state, EarliestDay));
    }

    [TestMethod]
    [DataRow(double.PositiveInfinity)]
    [DataRow(double.NegativeInfinity)]
    [DataRow(double.NaN)]
    public void CheckAndApplyVictory_DayNotFinite_NoneAndNoCheckLine(double day)
    {
        SetInternalMomentum(5000);

        Assert.AreEqual(WarOutcome.None, _sut.CheckAndApplyVictory(_state, day));
        Assert.IsFalse(_state.HasWarEnded);
        _outcomes.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
    }

    [TestMethod]
    public void CheckAndApplyVictory_StartNotedLateInTheDay_CountsWholeDays()
    {
        var state = StartedWarWithNoStartDay();
        _sut.NoteWarStart(state, 300.9);

        Assert.AreEqual(WarOutcome.FreeVictory, _sut.CheckAndApplyVictory(state, 299 + MinimumWarDays + 0.1));
    }

    // ---- NoteWarStart: the session-launch sweep can start the war with no victory check ----

    [TestMethod]
    public void NoteWarStart_StartedWar_NotesTheWholeDay()
    {
        var state = StartedWarWithNoStartDay();

        _sut.NoteWarStart(state, 400.7);

        Assert.AreEqual(400d, state.WarStartDay);
    }

    [TestMethod]
    public void NoteWarStart_WarNotStarted_NotesNothing()
    {
        var fresh = new MomentumWarState();

        _sut.NoteWarStart(fresh, 400);

        Assert.IsNull(fresh.WarStartDay);
    }

    [TestMethod]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    public void NoteWarStart_DayNotFinite_NotesNothing(double day)
    {
        var state = StartedWarWithNoStartDay();

        _sut.NoteWarStart(state, day);

        Assert.IsNull(state.WarStartDay);
    }

    // ---- In-game check lines ----

    [TestMethod]
    public void CheckAndApplyVictory_WinHeldBack_WritesTheHeldCheck()
    {
        SetInternalMomentum(500);

        _sut.CheckAndApplyVictory(_state, EarliestDay - 1);

        _outcomes.Received(1).Pass(MomentumVictoryService.MinWarDaysCheckId, "held",
            Arg.Is<string>(d => d.Contains("earliest=212")));
        _outcomes.DidNotReceive().Pass(MomentumVictoryService.MinWarDaysCheckId, "allowed", Arg.Any<string>());
    }

    [TestMethod]
    public void CheckAndApplyVictory_WinAllowed_WritesTheAllowedCheck()
    {
        SetInternalMomentum(500);

        _sut.CheckAndApplyVictory(_state, EarliestDay);

        _outcomes.Received(1).Pass(MomentumVictoryService.MinWarDaysCheckId, "allowed",
            Arg.Is<string>(d => d.Contains("day=212") && d.Contains("earliest=212")));
    }

    [TestMethod]
    public void CheckAndApplyVictory_NoWinDue_WritesNoCheck()
    {
        SetInternalMomentum(100);

        _sut.CheckAndApplyVictory(_state, EarliestDay - 1);

        _outcomes.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
    }

    [TestMethod]
    public void CheckAndApplyVictory_NoFullWarDay_None()
    {
        _wotrService.GetEffectivePhaseDay(WarPhase.FullWar).Returns((int?)null);
        SetInternalMomentum(5000);

        Assert.AreEqual(WarOutcome.None, _sut.CheckAndApplyVictory(_state, LateDay));
    }

    [TestMethod]
    public void CheckAndApplyVictory_AlreadyEnded_NoneAndNoSideEffects()
    {
        SetInternalMomentum(500);
        _sut.CheckAndApplyVictory(_state, LateDay);
        _wotrService.ClearReceivedCalls();
        _allianceAdapter.ClearReceivedCalls();

        var outcome = _sut.CheckAndApplyVictory(_state, LateDay);

        Assert.AreEqual(WarOutcome.None, outcome);
        _wotrService.DidNotReceive().EndWar(Arg.Any<WarOutcome>());
        _allianceAdapter.DidNotReceiveWithAnyArgs().MakePeace(default, default);
    }

    // ---- Victory application: ordering + peace-out ----

    [TestMethod]
    public void CheckAndApplyVictory_Victory_EndsWarBeforeMakingPeace()
    {
        // MakePeaceAction is blocked until the phase leaves FullWar — order is load-bearing.
        SetInternalMomentum(500);
        _allianceAdapter.AreAtWar("empire_w", "empire_s").Returns(true);

        _sut.CheckAndApplyVictory(_state, LateDay);

        Received.InOrder(() =>
        {
            _wotrService.EndWar(WarOutcome.FreeVictory);
            _allianceAdapter.MakePeace("empire_w", "empire_s");
        });
    }

    [TestMethod]
    public void CheckAndApplyVictory_Victory_PeacesOutOnlyCrossSideAtWarPairs()
    {
        SetInternalMomentum(500);
        _allianceAdapter.AreAtWar("empire_w", "empire_s").Returns(true);
        _allianceAdapter.AreAtWar("vlandia", "empire_s").Returns(false);

        _sut.CheckAndApplyVictory(_state, LateDay);

        _allianceAdapter.Received(1).MakePeace("empire_w", "empire_s");
        _allianceAdapter.DidNotReceive().MakePeace("vlandia", "empire_s");
        // Same-side pairs are never touched.
        _allianceAdapter.DidNotReceive().MakePeace("empire_w", "vlandia");
        _allianceAdapter.DidNotReceive().MakePeace("vlandia", "empire_w");
    }

    [TestMethod]
    public void CheckAndApplyVictory_Victory_FreezesStateBeforeEndWar()
    {
        SetInternalMomentum(500);
        bool stateWasFrozenWhenEndWarRan = false;
        _wotrService.When(s => s.EndWar(Arg.Any<WarOutcome>()))
            .Do(_ => stateWasFrozenWhenEndWarRan = _state.HasWarEnded);

        _sut.CheckAndApplyVictory(_state, LateDay);

        Assert.IsTrue(stateWasFrozenWhenEndWarRan);
    }
}
