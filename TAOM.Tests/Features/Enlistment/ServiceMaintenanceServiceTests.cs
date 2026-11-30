using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.Enlistment;
using TAOM.Features.Enlistment.Content;
using TAOM.Features.Enlistment.Domain;
using TAOM.Features.Enlistment.Presentation;

namespace TAOM.Tests.Features.Enlistment;

[TestClass]
public class ServiceMaintenanceServiceTests
{
    private const float Interval = 0.25f;

    private IModLogger _logger = null!;
    private EnlistmentStore _store = null!;
    private EnlistmentStateMachine _machine = null!;
    private IServiceAttachmentService _attachment = null!;
    private ICommanderLordAdapter _commander = null!;
    private IGameMenuAdapter _gameMenu = null!;
    private IEnlistmentMenuService _menuService = null!;
    private IServiceStatusService _status = null!;
    private IArmyMembershipAdapter _army = null!;
    private IEncounterAdapter _encounter = null!;
    private IEnlistmentReconciler _reconciler = null!;
    private IEnlistmentWaitMenuPresenter _presenter = null!;
    private SitOutLedger _sitOutLedger = null!;
    private BattleMeritAccumulator _accumulator = null!;
    private ServiceMaintenanceService _pump = null!;
    private readonly FakeRealTime _clock = new FakeRealTime();

    [TestInitialize]
    public void Setup()
    {
        _logger = Substitute.For<IModLogger>();
        _store = new EnlistmentStore(_logger);
        _machine = new EnlistmentStateMachine(_store, _logger);
        _attachment = Substitute.For<IServiceAttachmentService>();
        _commander = Substitute.For<ICommanderLordAdapter>();
        _gameMenu = Substitute.For<IGameMenuAdapter>();
        _menuService = Substitute.For<IEnlistmentMenuService>();
        _gameMenu.EnsureMenuOpen(Arg.Any<string>()).Returns(true);
        _menuService.IsRedirectable(Arg.Any<string>()).Returns(true);

        _status = Substitute.For<IServiceStatusService>();
        _army = Substitute.For<IArmyMembershipAdapter>();
        _reconciler = Substitute.For<IEnlistmentReconciler>();
        _presenter = Substitute.For<IEnlistmentWaitMenuPresenter>();
        _sitOutLedger = new SitOutLedger();
        _accumulator = new BattleMeritAccumulator();
        _encounter = Substitute.For<IEncounterAdapter>();
        _encounter.Finish(Arg.Any<bool>()).Returns(true);
        Encounter(none: true);

        _pump = new ServiceMaintenanceService(
            _store, _machine, _attachment, _commander, _gameMenu, _menuService,
            _status, _army, _encounter, new EncounterOwnershipPolicy(),
            _reconciler, _presenter, _sitOutLedger, _accumulator, EnlistmentTestDoubles.ContractRenewal(), _clock, _logger);

        Commander(followable: true);
        Presence(parked: true);
    }

    private void MakeEnlisted(EnlistmentState state = EnlistmentState.EnlistedAttached)
    {
        _store.Record.State = state;
        _store.Record.EnlistedHeroId = "main_hero";
        _store.Record.CommanderHeroId = "lord_1_1";
    }

    private void Commander(bool followable = true, bool inMapEvent = false, int token = 0,
        bool raiding = false, bool raidEvent = false)
    {
        _commander.GetTickSnapshot(Arg.Any<string>()).Returns(new CommanderTickSnapshot(
            exists: followable, isAlive: followable, isPrisoner: false,
            partyId: followable ? "lord_party_1" : null, partyIsActive: followable,
            partyIsInMapEvent: inMapEvent, mapEventToken: token,
            partyIsRaiding: raiding, partyIsInRaidEvent: raidEvent));
    }

    private void OnTheServiceWaitMenu(bool on = true) =>
        _gameMenu.CurrentMenuId.Returns(on ? EnlistmentMenuService.ServiceWaitMenuId : "town");

    private void Presence(bool parked = true, bool inMapEvent = false, bool encounter = false,
        string settlementId = null)
    {
        _attachment.GetPresenceFlags().Returns(new PlayerPresenceFlags(
            mainPartyExists: true, isActive: !parked, isVisible: !parked,
            isInMapEvent: inMapEvent, hasPlayerEncounter: encounter, settlementId: settlementId));
    }

    /// <summary>
    /// What <c>IEncounterAdapter.GetOwnership</c> reports. <paramref name="none"/> is the steady
    /// state; a settlement encounter is the shape shore leave opens (no encountered mobile party),
    /// and a party encounter is someone else's.
    /// </summary>
    private void Encounter(bool none = false, bool partyShaped = false, bool playerInMapEvent = false)
    {
        _encounter.GetOwnership(Arg.Any<string>()).Returns(new EncounterOwnershipSnapshot(
            hasEncounter: !none,
            conversationInProgress: false,
            hasEncounteredMobileParty: partyShaped,
            encounteredPartyId: partyShaped ? "lord_party_1" : null,
            encounteredPartyIsCommanderRelated: partyShaped,
            playerInMapEvent: playerInMapEvent));
    }

    /// <summary>Pump enough to cross the throttle and reach the expensive tier.</summary>
    private void PumpExpensive(double nowHours = 100.0) => _pump.Pump(Interval, nowHours);

    // ---- per-session cache lifetime -----------------------------------------------------

    /// <summary>
    /// This method is the one place that knows how long the feature's per-session state lives, so
    /// every collaborator cache is dropped from here rather than being wired separately into the
    /// load hook.
    ///
    /// The army adapter's is the one that hurts if it is missed: it holds a live <c>Army</c>
    /// REFERENCE on a singleton whose container outlives the campaign. After a reload that handle
    /// names either a dead campaign's object or an instance this world no longer contains, and the
    /// identity test in <c>LeaveArmy</c> can then never match again for the rest of the process —
    /// so the army raised for a battle would never be disbanded. A bare-ctor army carries a null
    /// <c>AiBehaviorObject</c>, which crashes <c>Army.GetLongTermBehaviorTextForAILeadedParty</c>
    /// from the map party tooltip and the kingdom Armies tab, and survives every later reload.
    /// </summary>
    [TestMethod]
    public void ResetSessionCaches_AlsoDropsTheArmyAdapterHandle()
    {
        _pump.ResetSessionCaches();

        _army.Received(1).ResetSessionCaches();
        _attachment.Received(1).ResetForNewSession();   // also drops the cached commander party
        _status.Received(1).Invalidate();
        _reconciler.Received(1).ResetForNewSession();
    }

    [TestMethod]
    public void ResetSessionCaches_AlsoDropsTheSitOutVerdictAndTheUnconsumedMeritSample()
    {
        // Both are singletons that outlive a campaign. A verdict left over from a previous world would
        // mis-pay the first simulated battle of the next one, and an unconsumed sample would be paid
        // to the wrong battle.
        _sitOutLedger.Record(SitOutVerdict.OverwhelmingCost);
        _accumulator.Submit(new MeritSample { Kills = 3 });

        _pump.ResetSessionCaches();

        Assert.AreEqual(SitOutVerdict.Unchanged, _sitOutLedger.Consume());
        Assert.IsNull(_accumulator.Consume());
    }

    [TestMethod]
    public void ResetSessionCaches_AlsoDropsTheReconcilersStaleBattleLatchAnchor()
    {
        // Issue #551. The reconciler is Reuse.Singleton and its latch anchor is an ABSOLUTE campaign
        // day, so a campaign that ended while latched leaves it behind. Load a later save and the
        // elapsed time is enormous: the recovery fires on the first latched tick and finishes an
        // encounter with no real waiting, which defeats the margin the threshold exists to give.
        //
        // Asserted separately from the army handle above so that deleting either wiring names which
        // one broke.
        _pump.ResetSessionCaches();

        _reconciler.Received(1).ResetForNewSession();
    }

    [TestMethod]
    public void Pump_DoesNotResetTheReconcilerAnchor()
    {
        // Same reasoning as the army handle: this is a LOAD-time action. Clearing the anchor on an
        // ordinary pump would restart the clock every tick and the recovery could never elapse.
        MakeEnlisted();

        PumpExpensive();

        _reconciler.DidNotReceive().ResetForNewSession();
    }

    [TestMethod]
    public void Pump_DoesNotResetTheArmyAdapterCache()
    {
        // The reset is a LOAD-time action. Dropping the handle on an ordinary pump would orphan an
        // army raised moments earlier for a battle still in progress.
        MakeEnlisted();

        PumpExpensive();

        _army.DidNotReceive().ResetSessionCaches();
    }

    [TestMethod]
    public void ResetSessionCaches_AlsoDropsTheDwellAnchorAndTheOfferLatch()
    {
        // Both hold absolute campaign-hour state on singletons. Asserted here, on the one
        // reset point, so a new collaborator reset cannot be wired into a hook instead.
        _pump.ResetSessionCaches();

        _attachment.Received(1).ResetForNewSession();
        _presenter.Received(1).ResetForNewSession();
    }

    [TestMethod]
    public void Pump_DoesNotResetTheDwellAnchorOrTheOfferLatch()
    {
        // Session resets only. Clearing the dwell anchor on an ordinary pump would bring back
        // the enter-and-leave strobe the dwell exists to stop.
        MakeEnlisted();

        PumpExpensive();

        _attachment.DidNotReceive().ResetForNewSession();
        _presenter.DidNotReceive().ResetForNewSession();
    }

    // ---- gating -------------------------------------------------------------------------

    [TestMethod]
    public void Pump_NotEnlisted_DoesNothing()
    {
        _pump.Pump(1f, 100.0);

        _attachment.DidNotReceive().SyncPositionCached(Arg.Any<string>(), Arg.Any<string>());
        _commander.DidNotReceive().GetTickSnapshot(Arg.Any<string>());
    }

    [TestMethod]
    public void Pump_CheapTierSyncsEveryPass_EvenBelowTheThrottle()
    {
        MakeEnlisted();

        _pump.Pump(0.001f, 100.0);
        _pump.Pump(0.001f, 100.0);

        _attachment.Received(2).SyncPositionCached("lord_1_1", Arg.Any<string>());
        _commander.DidNotReceive().GetTickSnapshot(Arg.Any<string>());   // expensive tier not reached
    }

    // ---- a raid join waits for the wait-menu frame (#954 open risk 1, #841) ---------------------
    // A join raised from TickEvent or the hourly tick runs before MapEventManager.Tick in the same frame, and
    // raids update even when they are the player's own event, so one simulation session could run with the
    // soldier inside. The wait-menu frame is the safe point: the join's switch to the encounter menu sets Stop.

    [TestMethod]
    public void RaidJoin_FromThePumpOnTheServiceWaitMenu_IsDeferredToTheNextMenuFrame()
    {
        MakeEnlisted();
        OnTheServiceWaitMenu();
        Commander(inMapEvent: true, token: 7, raidEvent: true);
        var raised = 0;
        _pump.BattleJoinRequested += _ => raised++;

        PumpExpensive();
        Assert.AreEqual(0, raised, "not from the tick path");

        _pump.OnWaitMenuFrame(0.2, 0.016f, 100.0);   // time running: flush, no pump
        Assert.AreEqual(1, raised);
    }

    [TestMethod]
    public void RaidJoin_FromTheReconcilersPath_IsDeferredToo()
    {
        MakeEnlisted();
        OnTheServiceWaitMenu();
        Commander(inMapEvent: true, token: 7, raidEvent: true);
        var raised = 0;
        _pump.BattleJoinRequested += _ => raised++;

        _pump.RequestBattleJoin("lord_1_1");
        Assert.AreEqual(0, raised);

        _pump.OnWaitMenuFrame(0.2, 0.016f, 100.0);
        Assert.AreEqual(1, raised);
    }

    [TestMethod]
    public void FieldBattleJoin_IsNotDeferred()
    {
        MakeEnlisted();
        OnTheServiceWaitMenu();
        Commander(inMapEvent: true, token: 7, raidEvent: false);
        var raised = 0;
        _pump.BattleJoinRequested += _ => raised++;

        PumpExpensive();

        Assert.AreEqual(1, raised);
    }

    [TestMethod]
    public void RaidJoin_NotOnTheServiceWaitMenu_IsNotDeferred_SoNobodyIsStranded()
    {
        MakeEnlisted();
        OnTheServiceWaitMenu(on: false);
        Commander(inMapEvent: true, token: 7, raidEvent: true);
        var raised = 0;
        _pump.BattleJoinRequested += _ => raised++;

        PumpExpensive();

        Assert.AreEqual(1, raised);
    }

    [TestMethod]
    public void RaidJoin_PumpedFromTheMenuFrame_IsNotDeferred()
    {
        MakeEnlisted();
        OnTheServiceWaitMenu();
        Commander(inMapEvent: true, token: 7, raidEvent: true);
        var raised = 0;
        _pump.BattleJoinRequested += _ => raised++;

        _pump.OnWaitMenuFrame(0.0, Interval, 100.0);   // time stopped: the frame pumps, and it is the safe point

        Assert.AreEqual(1, raised);
    }

    [TestMethod]
    public void PendingRaidJoin_IsDropped_WhenTheEventEnds_TheCommanderLeaves_TheServiceEnds_OrTheSessionResets()
    {
        var scenarios = new System.Action[]
        {
            () => Commander(inMapEvent: true, token: 8, raidEvent: true),    // a different event now
            () => Commander(inMapEvent: false, token: 0, raidEvent: false),  // the event ended
            () => Commander(followable: false),                              // the commander left
            () => _store.Record.State = EnlistmentState.NotEnlisted,         // the service ended
            () => _pump.ResetSessionCaches(),                                // a new session
        };
        foreach (var change in scenarios)
        {
            Setup();
            MakeEnlisted();
            OnTheServiceWaitMenu();
            Commander(inMapEvent: true, token: 7, raidEvent: true);
            var raised = 0;
            _pump.BattleJoinRequested += _ => raised++;
            PumpExpensive();

            change();
            _pump.OnWaitMenuFrame(0.2, 0.016f, 100.0);

            Assert.AreEqual(0, raised);
        }
    }

    [TestMethod]
    public void PendingRaidJoin_IsDropped_WhenThePlayerIsAlreadyInAMapEvent()
    {
        MakeEnlisted();
        OnTheServiceWaitMenu();
        Commander(inMapEvent: true, token: 7, raidEvent: true);
        var raised = 0;
        _pump.BattleJoinRequested += _ => raised++;
        PumpExpensive();

        Presence(inMapEvent: true);
        _pump.OnWaitMenuFrame(0.2, 0.016f, 100.0);

        Assert.AreEqual(0, raised);
    }

    [TestMethod]
    public void PendingRaidJoin_IsDropped_WhenTheSoldierIsEnlistedButNoLongerAttached()
    {
        MakeEnlisted();
        OnTheServiceWaitMenu();
        Commander(inMapEvent: true, token: 7, raidEvent: true);
        var raised = 0;
        _pump.BattleJoinRequested += _ => raised++;
        PumpExpensive();

        _store.Record.State = EnlistmentState.EnlistedBattle;
        _pump.OnWaitMenuFrame(0.2, 0.016f, 100.0);

        Assert.AreEqual(0, raised);
    }

    [TestMethod]
    public void PendingRaidJoin_IsDropped_WhenTheCommanderIsNotFollowableInTheSameRaid()
    {
        MakeEnlisted();
        OnTheServiceWaitMenu();
        Commander(inMapEvent: true, token: 7, raidEvent: true);
        var raised = 0;
        _pump.BattleJoinRequested += _ => raised++;
        PumpExpensive();

        _commander.GetTickSnapshot(Arg.Any<string>()).Returns(new CommanderTickSnapshot(
            exists: true, isAlive: true, isPrisoner: true, partyId: "lord_party_1", partyIsActive: true,
            partyIsInMapEvent: true, mapEventToken: 7, partyIsInRaidEvent: true));
        _pump.OnWaitMenuFrame(0.2, 0.016f, 100.0);

        Assert.AreEqual(0, raised);
    }

    [TestMethod]
    public void PendingRaidJoin_IsPerformedOnce()
    {
        MakeEnlisted();
        OnTheServiceWaitMenu();
        Commander(inMapEvent: true, token: 7, raidEvent: true);
        var raised = 0;
        _pump.BattleJoinRequested += _ => raised++;
        PumpExpensive();

        _pump.OnWaitMenuFrame(0.2, 0.016f, 100.0);
        _pump.OnWaitMenuFrame(0.2, 0.016f, 100.0);

        Assert.AreEqual(1, raised);
    }

    [TestMethod]
    public void OnWaitMenuFrame_PumpsOnlyWhenTheCampaignDeltaIsExactlyZero()
    {
        MakeEnlisted();

        _pump.OnWaitMenuFrame(0.2, Interval, 100.0);
        _commander.DidNotReceive().GetTickSnapshot(Arg.Any<string>());

        _pump.OnWaitMenuFrame(double.NaN, Interval, 100.0);
        _commander.DidNotReceive().GetTickSnapshot(Arg.Any<string>());

        _pump.OnWaitMenuFrame(0.0, Interval, 100.0);
        _commander.Received(1).GetTickSnapshot("lord_1_1");
    }

    [TestMethod]
    public void OnWaitMenuFrame_FlushesAPendingJoin_BeforeItPumps()
    {
        MakeEnlisted();
        OnTheServiceWaitMenu();
        Commander(inMapEvent: true, token: 7, raidEvent: true);
        PumpExpensive();
        var pumpedBeforeTheJoin = true;
        _pump.BattleJoinRequested += _ =>
            pumpedBeforeTheJoin = _attachment.ReceivedCalls().Count(c => c.GetMethodInfo().Name == "SyncPositionCached") > 1;

        _pump.OnWaitMenuFrame(0.0, Interval, 100.0);

        Assert.IsFalse(pumpedBeforeTheJoin, "the join is the first thing the frame does");
    }

    [TestMethod]
    public void Pump_OneLargeStep_FiresEachTierOnce_AndCarriesNothing()
    {
        // Why the wait-menu hook needs no clamp of its own: both budgets reset to zero when a tier
        // fires, so a post-stall step (alt-tab, load) can fire each tier at most once (#841).
        MakeEnlisted();

        _pump.Pump(30f, 100.0);

        _commander.Received(1).GetTickSnapshot("lord_1_1");
        _status.Received(1).RefreshIfChanged();

        _pump.Pump(0.001f, 100.0);

        _commander.Received(1).GetTickSnapshot("lord_1_1");
        _status.Received(1).RefreshIfChanged();
    }

    [TestMethod]
    public void Pump_ExpensiveTierMakesExactlyOneCommanderLookupPerPass()
    {
        MakeEnlisted();

        PumpExpensive();

        _commander.Received(1).GetTickSnapshot("lord_1_1");
        _commander.DidNotReceive().GetSnapshot(Arg.Any<string>());   // the allocating read is forbidden here
    }

    [TestMethod]
    public void Pump_NaNDt_ContributesNothingToBudget()
    {
        // A NaN would otherwise poison the accumulator permanently: NaN propagates through every
        // later addition and every comparison against it is false, so the expensive tier would
        // never fire again for the rest of the campaign.
        MakeEnlisted();

        for (var i = 0; i < 1000; i++)
            _pump.Pump(float.NaN, 100.0);

        _commander.DidNotReceive().GetTickSnapshot(Arg.Any<string>());
    }

    [TestMethod]
    public void Pump_InfiniteDt_ContributesNothingToBudget()
    {
        MakeEnlisted();

        _pump.Pump(float.PositiveInfinity, 100.0);

        _commander.DidNotReceive().GetTickSnapshot(Arg.Any<string>());
    }

    // ---- battle latch -------------------------------------------------------------------

    [TestMethod]
    public void Pump_StaleBattleLatchWithNothingInProgress_DemotesToAttached()
    {
        MakeEnlisted(EnlistmentState.EnlistedBattle);
        Commander(followable: true, inMapEvent: false);
        Presence(parked: true, inMapEvent: false, encounter: false);

        PumpExpensive();

        Assert.AreEqual(EnlistmentState.EnlistedAttached, _store.Record.State);
    }

    [TestMethod]
    public void Pump_BattleStateWithOpenEncounter_DoesNotDemote()
    {
        // An encounter that outlived its map event is still open — demoting would re-park mid-battle.
        MakeEnlisted(EnlistmentState.EnlistedBattle);
        Presence(parked: false, inMapEvent: false, encounter: true);

        PumpExpensive();

        Assert.AreEqual(EnlistmentState.EnlistedBattle, _store.Record.State);
    }

    // ---- join request -------------------------------------------------------------------

    [TestMethod]
    public void Pump_CommanderInBattlePlayerNot_RaisesJoinRequest()
    {
        MakeEnlisted();
        Commander(followable: true, inMapEvent: true, token: 7);
        string requested = null;
        _pump.BattleJoinRequested += id => requested = id;

        PumpExpensive();

        Assert.AreEqual("lord_1_1", requested);
        Assert.IsTrue(_store.Record.PendingCommanderAttachment);
    }

    [TestMethod]
    public void Pump_CommanderRaiding_DoesNotRaiseOrArmTheRetry()
    {
        // #831: a village raid is not a battle to join.
        MakeEnlisted();
        Commander(followable: true, inMapEvent: true, token: 7, raiding: true);
        var raised = 0;
        _pump.BattleJoinRequested += _ => raised++;

        PumpExpensive();

        Assert.AreEqual(0, raised);
        Assert.IsFalse(_store.Record.PendingCommanderAttachment);
        Assert.IsNull(_store.Record.NextAttachRetryAtHours);
    }

    [TestMethod]
    public void Pump_RaidFlagClearsOnTheSameEventToken_RaisesTheJoin()
    {
        // #954: no MapEventStarted fires when a lord joins the running raid, so the pump must pick
        // the flip up on the token it already saw.
        MakeEnlisted();
        var raised = 0;
        _pump.BattleJoinRequested += _ => raised++;

        Commander(followable: true, inMapEvent: true, token: 7, raiding: true);
        PumpExpensive();
        Assert.AreEqual(0, raised);

        Commander(followable: true, inMapEvent: true, token: 7, raiding: false);
        PumpExpensive();
        Assert.AreEqual(1, raised);
    }

    [TestMethod]
    public void Pump_CommanderInABattleThatIsNotARaid_StillRaisesTheJoin()
    {
        MakeEnlisted();
        Commander(followable: true, inMapEvent: true, token: 7, raiding: false);
        string requested = null;
        _pump.BattleJoinRequested += id => requested = id;

        PumpExpensive();

        Assert.AreEqual("lord_1_1", requested);
    }

    [TestMethod]
    public void Pump_PlayerAlreadyInMapEvent_DoesNotRaise()
    {
        MakeEnlisted();
        Commander(followable: true, inMapEvent: true, token: 7);
        Presence(parked: false, inMapEvent: true);
        var raised = 0;
        _pump.BattleJoinRequested += _ => raised++;

        PumpExpensive();

        Assert.AreEqual(0, raised);
    }

    [TestMethod]
    public void Pump_SameBattleWithinBudget_DoesNotRaiseTwice()
    {
        MakeEnlisted();
        Commander(followable: true, inMapEvent: true, token: 7);
        var raised = 0;
        _pump.BattleJoinRequested += _ => raised++;

        PumpExpensive(100.0);
        PumpExpensive(100.1);   // same battle, budget not expired

        Assert.AreEqual(1, raised);
    }

    [TestMethod]
    public void Pump_SameBattleAfterBudgetExpires_RaisesAgain()
    {
        MakeEnlisted();
        Commander(followable: true, inMapEvent: true, token: 7);
        var raised = 0;
        _pump.BattleJoinRequested += _ => raised++;

        PumpExpensive(100.0);
        _clock.ElapsedSeconds += 10.0;
        PumpExpensive(200.0);   // well past the 1-hour budget

        Assert.AreEqual(2, raised);
    }

    [TestMethod]
    public void Pump_DifferentBattle_RaisesImmediatelyRegardlessOfBudget()
    {
        MakeEnlisted();
        Commander(followable: true, inMapEvent: true, token: 7);
        var raised = 0;
        _pump.BattleJoinRequested += _ => raised++;
        PumpExpensive(100.0);

        Commander(followable: true, inMapEvent: true, token: 8);   // a genuinely new fight
        PumpExpensive(100.1);

        Assert.AreEqual(2, raised);
    }

    [TestMethod]
    public void Pump_CommanderNotFollowable_DoesNotRaise()
    {
        MakeEnlisted();
        _commander.GetTickSnapshot(Arg.Any<string>()).Returns(new CommanderTickSnapshot(
            exists: true, isAlive: true, isPrisoner: true, partyId: "p", partyIsActive: true,
            partyIsInMapEvent: true, mapEventToken: 7));
        var raised = 0;
        _pump.BattleJoinRequested += _ => raised++;

        PumpExpensive();

        Assert.AreEqual(0, raised);
    }

    [TestMethod]
    public void Pump_JoinSubscriberThrows_DoesNotPropagate()
    {
        MakeEnlisted();
        Commander(followable: true, inMapEvent: true, token: 7);
        _pump.BattleJoinRequested += _ => throw new System.InvalidOperationException("boom");

        PumpExpensive();   // must not throw

        _logger.Received().LogError(Arg.Is<string>(s => s.Contains("subscriber threw")));
    }

    // ---- the running-battle edge --------------------------------------------------------

    [TestMethod]
    public void PartyJoinedRunningMapEvent_CommanderMatches_ArmsAnImmediateRetry()
    {
        // MapEventStarted cannot see this: it is dispatched exactly once, at the end of
        // MapEvent.Initialize, so a commander joining a fight in progress is otherwise invisible.
        MakeEnlisted();
        Commander(followable: true, inMapEvent: false);
        PumpExpensive();                     // caches the commander party id
        _store.Record.NextAttachRetryAtHours = 500.0;

        _pump.OnPartyJoinedRunningMapEvent("lord_party_1");

        Assert.IsTrue(_store.Record.PendingCommanderAttachment);
        Assert.IsNull(_store.Record.NextAttachRetryAtHours, "a real edge must clear the retry budget");
    }

    [TestMethod]
    public void PartyJoinedRunningMapEvent_SomeoneElse_IsIgnored()
    {
        MakeEnlisted();
        PumpExpensive();

        _pump.OnPartyJoinedRunningMapEvent("some_other_party");

        Assert.IsFalse(_store.Record.PendingCommanderAttachment);
    }

    [TestMethod]
    public void PartyJoinedRunningMapEvent_NotEnlisted_IsIgnored()
    {
        _pump.OnPartyJoinedRunningMapEvent("lord_party_1");

        Assert.IsFalse(_store.Record.PendingCommanderAttachment);
    }

    // ---- menu -----------------------------------------------------------------------------

    [TestMethod]
    public void Pump_ParkedAndOffTheWaitMenu_RestoresIt()
    {
        MakeEnlisted();
        _gameMenu.CurrentMenuId.Returns((string)null);

        PumpExpensive();

        _gameMenu.Received(1).EnsureMenuOpen(EnlistmentMenuService.ServiceWaitMenuId);
    }

    [TestMethod]
    public void Pump_EnlistedBattle_DoesNotTouchTheMenu()
    {
        // Load-bearing: "encounter" and "join_encounter" are in the redirect list, so asserting the
        // wait menu during battle would eat the battle, loot and aftermath menus.
        MakeEnlisted(EnlistmentState.EnlistedBattle);
        Presence(parked: false, inMapEvent: true);
        _gameMenu.CurrentMenuId.Returns("encounter");

        PumpExpensive();

        _gameMenu.DidNotReceive().EnsureMenuOpen(Arg.Any<string>());
    }

    [TestMethod]
    public void Pump_AttachedInAMapEvent_LeavesTheBattleMenu()
    {
        // #1099: this state is reachable, and the wait menu would stop the battle from ever closing.
        MakeEnlisted();
        Presence(parked: true, inMapEvent: true, encounter: true);
        _gameMenu.CurrentMenuId.Returns("encounter");

        PumpExpensive();

        _gameMenu.DidNotReceive().EnsureMenuOpen(EnlistmentMenuService.ServiceWaitMenuId);
    }

    [TestMethod]
    public void Pump_OnAMenuWeDoNotOwn_LeavesItAlone()
    {
        MakeEnlisted();
        _gameMenu.CurrentMenuId.Returns("some_quest_menu");
        _menuService.IsRedirectable("some_quest_menu").Returns(false);

        PumpExpensive();

        _gameMenu.DidNotReceive().EnsureMenuOpen(Arg.Any<string>());
    }

    [TestMethod]
    public void Pump_AlreadyOnWaitMenu_DoesNotReopen()
    {
        MakeEnlisted();
        _gameMenu.CurrentMenuId.Returns(EnlistmentMenuService.ServiceWaitMenuId);

        PumpExpensive();

        _gameMenu.DidNotReceive().EnsureMenuOpen(Arg.Any<string>());
    }

    [TestMethod]
    public void Pump_MenuKeepsFailing_BacksOffInsteadOfSpinning()
    {
        MakeEnlisted();
        _gameMenu.CurrentMenuId.Returns((string)null);
        _gameMenu.EnsureMenuOpen(Arg.Any<string>()).Returns(false);

        for (var i = 0; i < 10; i++)
            PumpExpensive();

        _gameMenu.Received(3).EnsureMenuOpen(EnlistmentMenuService.ServiceWaitMenuId);
        _logger.Received().LogError(Arg.Is<string>(s => s.Contains("backing off")));
    }

    [TestMethod]
    public void Pump_NotParked_DoesNotForceTheMenu()
    {
        MakeEnlisted();
        Presence(parked: false);
        _gameMenu.CurrentMenuId.Returns((string)null);

        PumpExpensive();

        _gameMenu.DidNotReceive().EnsureMenuOpen(Arg.Any<string>());
    }

    // ---- cross-authority pins -------------------------------------------------------------

    [TestMethod]
    public void Pump_NeverExecutesDischarge()
    {
        // Ownership contract: the hourly reconciler is the ONLY terminal authority. The pump must
        // not even be ABLE to discharge, so assert on its constructor surface rather than on
        // behaviour that a future edit could add.
        var takesDischarge = typeof(ServiceMaintenanceService)
            .GetConstructors()
            .SelectMany(c => c.GetParameters())
            .Any(p => p.ParameterType == typeof(IDischargeService));

        Assert.IsFalse(takesDischarge,
            "ServiceMaintenanceService must not inject IDischargeService — terminal decisions belong to the hourly reconciler.");
    }
    // ---- the wait-menu board while the commander is lost ----

    [TestMethod]
    public void Pump_CommanderUnavailable_RefreshesTheStatusBoard()
    {
        // ServiceStatusTextWriter has returned "You have lost the column. Await word of your
        // commander." for this case since it was written, registered and translated into all 12
        // languages — and RefreshStatusBoard's `!= EnlistedAttached` early return was the only
        // reason it could never render. A player whose commander's party was destroyed got no
        // message anywhere while the message already existed.
        MakeEnlisted(EnlistmentState.CommanderUnavailable);
        Commander(followable: false);

        _pump.Pump(5f, 0.0);

        _status.Received().RefreshIfChanged();
    }

    [TestMethod]
    public void Pump_PlayerCaptive_DoesNotRefreshTheStatusBoard()
    {
        // The guard on the fix. Widening to IsEnlisted would have been the obvious move and is
        // wrong: ServiceStatusService.ResolveActivity reads the COMMANDER's activity, so a captive
        // player whose commander is fine would be told "You march with X's company" from a cell.
        // Exactly one state was added, not a predicate.
        MakeEnlisted(EnlistmentState.EnlistedPlayerCaptive);

        _pump.Pump(5f, 0.0);

        _status.DidNotReceive().RefreshIfChanged();
    }

    // ---- Shore leave revoke closes the encounter the pass opened (issue #510) ----------------
    // TakeTownLeave establishes a settlement PlayerEncounter so the vanilla town menu is safe.
    // Nothing else will ever close it: EncounterOwnershipPolicy R3 returns SkipNotOurs for an
    // encounter with no encountered MOBILE party, which is exactly a settlement encounter's shape,
    // so the reconciler's stranded-encounter sweep deliberately walks past it. A leak here blocks
    // every future main-party encounter for the rest of the term.

    [TestMethod]
    public void Pump_ShoreLeaveRevoked_FinishesTheEncounterThePassOpened()
    {
        MakeEnlisted();
        _store.Record.OnTownLeave = true;
        Presence(parked: false, settlementId: null);
        Encounter(); // settlement shape: live, no encountered mobile party

        PumpExpensive();

        Assert.IsFalse(_store.Record.OnTownLeave);
        _encounter.Received(1).Finish(false);
    }

    [TestMethod]
    public void Pump_ShoreLeaveStillValid_LeavesTheEncounterAlone()
    {
        MakeEnlisted();
        _store.Record.OnTownLeave = true;
        Presence(parked: false, encounter: true, settlementId: "town_EW1");
        Encounter();

        PumpExpensive();

        Assert.IsTrue(_store.Record.OnTownLeave);
        _encounter.DidNotReceive().Finish(Arg.Any<bool>());
    }

    /// <summary>
    /// Leave is revoked for EVERY reason that is not attached-and-in-a-settlement, and one of them
    /// is "a battle started". At that moment the live encounter is the one ServiceBattleService
    /// seeded, and destroying it freezes the map event: MapEventManager.Tick skips the player's own
    /// event and only PlayerEncounter.Update advances it. The revoke goes through the ownership
    /// policy for exactly this case.
    /// </summary>
    [TestMethod]
    public void Pump_ShoreLeaveRevokedDuringABattle_DoesNotDestroyTheBattleEncounter()
    {
        MakeEnlisted(EnlistmentState.EnlistedBattle);
        _store.Record.OnTownLeave = true;
        Presence(parked: false, inMapEvent: true, encounter: true, settlementId: null);
        Encounter(partyShaped: true, playerInMapEvent: true);

        PumpExpensive();

        Assert.IsFalse(_store.Record.OnTownLeave);
        _encounter.DidNotReceive().Finish(Arg.Any<bool>());
    }

    /// <summary>
    /// The revoke also fires on a STATE change, not only when the column marches, so it can run
    /// while the player is still standing in the town. Vanilla `PlayerEncounter.Finish` always
    /// stops time and calls `GameMenu.ExitToLast()`, and only walks the player out when
    /// forcePlayerOutFromSettlement is true. Passing false there strands them inside a settlement
    /// with no menu, which `MobileParty.DoUpdatePosition` will not move.
    /// </summary>
    [TestMethod]
    public void Pump_ShoreLeaveRevokedWhileStillInsideTheSettlement_ForcesThePlayerOut()
    {
        MakeEnlisted(EnlistmentState.CommanderUnavailable);
        _store.Record.OnTownLeave = true;
        Presence(parked: false, settlementId: "town_EW1");
        _encounter.IsInsideSettlement.Returns(true);
        Encounter();

        PumpExpensive();

        Assert.IsFalse(_store.Record.OnTownLeave);
        _encounter.Received(1).Finish(true);
    }

    /// <summary>
    /// The force flag must come from the ENGINE's predicate, not ours. Vanilla's
    /// <c>PlayerEncounter.InsideSettlement</c> is <c>MainParty.IsActive &amp;&amp; CurrentSettlement != null</c>;
    /// <c>PlayerPresenceFlags.IsInSettlement</c> carries only the settlement id. Enlistment parks
    /// the party INACTIVE without leaving the settlement, so the two disagree, and in that shape
    /// vanilla's eject is unreachable no matter what we pass. Asking the engine keeps the argument
    /// honest instead of asserting a walk-out that silently will not happen.
    /// </summary>
    [TestMethod]
    public void Pump_ShoreLeaveRevokedWhileParkedInactiveInsideASettlement_DoesNotClaimToEjectThem()
    {
        MakeEnlisted(EnlistmentState.CommanderUnavailable);
        _store.Record.OnTownLeave = true;
        Presence(parked: true, settlementId: "town_EW1");   // TAOM says inside...
        _encounter.IsInsideSettlement.Returns(false);        // ...the engine says no, party inactive
        Encounter();

        PumpExpensive();

        _encounter.Received(1).Finish(false);
    }

    [TestMethod]
    public void Pump_NoShoreLeave_NeverFinishesAnEncounter()
    {
        // The revoke owns exactly one encounter: the one the pass opened. An encounter the player
        // or the battle service owns is not this pump's to close.
        MakeEnlisted();
        Presence(parked: true, encounter: true);
        Encounter();

        PumpExpensive();

        _encounter.DidNotReceive().Finish(Arg.Any<bool>());
    }

    // ---- A pass that ends with the player outside re-attaches at once (player case, 14 Nov 2026) ----
    // Vanilla's town "Leave" puts the player on the map active and visible. Nothing re-parks him
    // until the hourly reconcile, and the cheap tier moves that visible party onto the commander
    // every pass, so it shows beside the lord's party until then.

    [TestMethod]
    public void Pump_ShoreLeaveEndedOutsideTheSettlement_ReconcilesAtOnce()
    {
        MakeEnlisted();
        _store.Record.OnTownLeave = true;
        Presence(parked: false, settlementId: null);
        Encounter(none: true);

        PumpExpensive(nowHours: 48.0);

        Assert.IsFalse(_store.Record.OnTownLeave);
        _reconciler.Received(1).ReconcileNow(2.0, Arg.Any<string>());
    }

    [TestMethod]
    public void Pump_ShoreLeaveStillValid_DoesNotReconcile()
    {
        MakeEnlisted();
        _store.Record.OnTownLeave = true;
        Presence(parked: false, encounter: true, settlementId: "town_EW1");
        Encounter();

        PumpExpensive();

        _reconciler.DidNotReceive().ReconcileNow(Arg.Any<double>(), Arg.Any<string>());
    }

    [TestMethod]
    public void Pump_ShoreLeaveEndedByAStateChangeInsideTheSettlement_DoesNotReconcile()
    {
        // Revoked by the state, not by walking out: Finish(true) walks the player out itself, and
        // the reconciler has its own rules for a lost commander.
        MakeEnlisted(EnlistmentState.CommanderUnavailable);
        _store.Record.OnTownLeave = true;
        Presence(parked: false, settlementId: "town_EW1");
        _encounter.IsInsideSettlement.Returns(true);
        Encounter();

        PumpExpensive();

        _reconciler.DidNotReceive().ReconcileNow(Arg.Any<double>(), Arg.Any<string>());
    }

    [TestMethod]
    public void Pump_ShoreLeaveEndedByABattle_DoesNotReconcile()
    {
        MakeEnlisted(EnlistmentState.EnlistedBattle);
        _store.Record.OnTownLeave = true;
        Presence(parked: false, inMapEvent: true, encounter: true, settlementId: null);
        Encounter(partyShaped: true, playerInMapEvent: true);

        PumpExpensive();

        _reconciler.DidNotReceive().ReconcileNow(Arg.Any<double>(), Arg.Any<string>());
    }

    [TestMethod]
    public void Pump_NoShoreLeave_DoesNotReconcile()
    {
        MakeEnlisted();
        Presence(parked: false, settlementId: null);

        PumpExpensive();

        _reconciler.DidNotReceive().ReconcileNow(Arg.Any<double>(), Arg.Any<string>());
    }

    // ---- The player's own walk-out ends the pass at once (tester log, 14 Nov 2026) ----------------
    // Vanilla's Leave stops time, TickEvent is silent at dt 0, and a click from the gate re-entered
    // the town before the pump's revoke ran, carrying the pass back inside.

    [TestMethod]
    public void OnPlayerLeftSettlement_OnAPass_EndsItAtOnce()
    {
        MakeEnlisted();
        _store.Record.OnTownLeave = true;

        _pump.OnPlayerLeftSettlement();

        Assert.IsFalse(_store.Record.OnTownLeave);
        _encounter.DidNotReceive().Finish(Arg.Any<bool>());   // vanilla's Leave finishes it itself
    }

    [TestMethod]
    public void OnPlayerLeftSettlement_ThenReEnteredBeforeThePump_ThePassStaysEnded()
    {
        MakeEnlisted();
        _store.Record.OnTownLeave = true;
        _pump.OnPlayerLeftSettlement();

        Presence(parked: false, encounter: true, settlementId: "town_ES1");   // clicked back in
        Encounter();                                                          // the new entry's encounter
        PumpExpensive();

        Assert.IsFalse(_store.Record.OnTownLeave);
        _encounter.DidNotReceive().Finish(Arg.Any<bool>());
        _reconciler.DidNotReceive().ReconcileNow(Arg.Any<double>(), Arg.Any<string>());
    }

    [TestMethod]
    public void OnPlayerLeftSettlement_StillOutsideAtThePump_FinishesTheRevoke()
    {
        MakeEnlisted();
        _store.Record.OnTownLeave = true;
        _pump.OnPlayerLeftSettlement();

        Presence(parked: false, settlementId: null);
        Encounter();   // a settlement-shaped encounter still open
        PumpExpensive(nowHours: 48.0);

        _encounter.Received(1).Finish(false);
        _reconciler.Received(1).ReconcileNow(2.0, Arg.Any<string>());
    }

    [TestMethod]
    public void OnPlayerLeftSettlement_NoPass_ChangesNothing()
    {
        MakeEnlisted();
        _pump.OnPlayerLeftSettlement();

        Presence(parked: false, settlementId: null);
        Encounter();
        PumpExpensive();

        _encounter.DidNotReceive().Finish(Arg.Any<bool>());
        _reconciler.DidNotReceive().ReconcileNow(Arg.Any<double>(), Arg.Any<string>());
    }

    [TestMethod]
    public void OnPlayerLeftSettlement_NotEnlisted_ChangesNothing()
    {
        _store.Record.OnTownLeave = true;

        _pump.OnPlayerLeftSettlement();

        Assert.IsTrue(_store.Record.OnTownLeave);
    }

    [TestMethod]
    public void ResetSessionCaches_DropsAWalkOutWaitingForThePump()
    {
        MakeEnlisted();
        _store.Record.OnTownLeave = true;
        _pump.OnPlayerLeftSettlement();
        _pump.ResetSessionCaches();

        Presence(parked: false, settlementId: null);
        Encounter();
        PumpExpensive();

        _encounter.DidNotReceive().Finish(Arg.Any<bool>());
    }
}
