using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.Enlistment;
using TAOM.Features.Enlistment.Content;
using TAOM.Features.Enlistment.Domain;
using TAOM.Features.Enlistment.Presentation;

namespace TAOM.Tests.Features.Enlistment;

/// <summary>
/// #578: the three thresholds that model what the player experiences (reading a loot screen,
/// using a settlement stop, a retry budget) hold their tuned real-time length at every multiplier
/// the Extra Fast Forward slider allows (1 to 128). Campaign.TickMapTime advances 1080 x multiplier
/// campaign seconds per real second, so one real second is 0.3 x multiplier campaign hours.
/// </summary>
[TestClass]
public class EnlistmentRealTimeThresholdTests
{
    private const double CampaignHoursPerRealSecondAtX1 = 0.3;

    private readonly FakeRealTime _clock = new FakeRealTime();

    /// <summary>Lets <paramref name="realSeconds"/> pass on the fake clock and returns the campaign hours that elapse meanwhile.</summary>
    private double Hours(double realSeconds, int multiplier)
    {
        _clock.ElapsedSeconds += realSeconds;
        return realSeconds * CampaignHoursPerRealSecondAtX1 * multiplier;
    }

    // ---- stale battle latch (EnlistmentReconciler) ----------------------------------------------

    private EnlistmentStore _store = null!;
    private IEncounterAdapter _encounter = null!;
    private EnlistmentReconciler _reconciler = null!;

    private void SetUpLatch()
    {
        var logger = Substitute.For<IModLogger>();
        _store = new EnlistmentStore(logger);
        var machine = new EnlistmentStateMachine(_store, logger);
        var commander = Substitute.For<ICommanderLordAdapter>();
        var partyAdapter = Substitute.For<IMobilePartyAttachmentAdapter>();
        partyAdapter.ParkNear(Arg.Any<string>()).Returns(true);
        var attachment = new ServiceAttachmentService(partyAdapter, Substitute.For<IGameMenuAdapter>(), _clock, logger);
        var discharge = new DischargeService(_store, machine, partyAdapter, Substitute.For<IEncounterAdapter>(),
            new EncounterOwnershipPolicy(), Substitute.For<ICommanderLordAdapter>(), Substitute.For<IGameMenuAdapter>(),
            Substitute.For<IServiceDiplomacyService>(), Substitute.For<IArmyMembershipAdapter>(),
            Substitute.For<IDesertionPenaltyService>(), logger, Substitute.For<IServiceHistoryService>());
        _encounter = Substitute.For<IEncounterAdapter>();
        _reconciler = new EnlistmentReconciler(_store, machine, attachment, commander, discharge,
            new EnlistmentConfigProvider(), _encounter, new EncounterOwnershipPolicy(),
            Substitute.For<IEnlistmentDiagnosticsSettingsProvider>(), EnlistmentTestDoubles.FeatureOn(),
            Substitute.For<IInquiryAdapter>(), Substitute.For<IArmyMembershipAdapter>(),
            Substitute.For<IServiceDiplomacyService>(), _clock, logger);

        _store.Record.State = EnlistmentState.EnlistedBattle;
        _store.Record.EnlistedHeroId = "main_hero";
        _store.Record.CommanderHeroId = "lord_1_1";
        _store.Record.EnlistedAtDay = 100.0;
        _store.Record.ContractEndDay = 465.0;
        commander.GetSnapshot("lord_1_1").Returns(new CommanderSnapshot(
            exists: true, isAlive: true, isPrisoner: false, partyId: "lord_party_1", partyIsActive: true,
            partyIsInMapEvent: true, name: "Lord Test"));
        partyAdapter.GetPresence(Arg.Any<string>()).Returns(new PlayerPresenceSnapshot(
            mainPartyExists: true, isActive: true, isVisible: true, isInMapEvent: false, hasPlayerEncounter: true));
        _encounter.HasCurrent.Returns(true);
        _encounter.Finish(Arg.Any<bool>()).Returns(true);
        _encounter.GetOwnership(Arg.Any<string>()).Returns(new EncounterOwnershipSnapshot(
            hasEncounter: true, hasEncounteredMobileParty: true, encounteredPartyId: "enemy_lord_party",
            encounteredPartyIsCommanderRelated: false, playerInMapEvent: false, playerInsideSettlement: false));
    }

    [DataTestMethod]
    [DataRow(1)]
    [DataRow(4)]
    [DataRow(128)]
    public void StaleBattleLatch_AfterOneRealSecond_IsNotYetBroken(int multiplier)
    {
        SetUpLatch();
        const double start = 200.0;

        _reconciler.ReconcileHourly(start);
        _reconciler.ReconcileHourly(start + Hours(1.0, multiplier) / 24.0);

        _encounter.DidNotReceive().Finish(Arg.Any<bool>());
        Assert.AreEqual(EnlistmentState.EnlistedBattle, _store.Record.State);
    }

    [DataTestMethod]
    [DataRow(1)]
    [DataRow(4)]
    [DataRow(128)]
    public void StaleBattleLatch_AfterFiveRealSeconds_IsBroken(int multiplier)
    {
        SetUpLatch();
        const double start = 200.0;

        _reconciler.ReconcileHourly(start);
        _reconciler.ReconcileHourly(start + Hours(5.0, multiplier) / 24.0);

        _encounter.Received(1).Finish(true);
        Assert.AreEqual(EnlistmentState.EnlistedAttached, _store.Record.State);
    }

    // ---- settlement dwell (ServiceAttachmentService) --------------------------------------------

    private ServiceAttachmentService NewAttachment() =>
        new ServiceAttachmentService(Substitute.For<IMobilePartyAttachmentAdapter>(),
            Substitute.For<IGameMenuAdapter>(), _clock, Substitute.For<IModLogger>());

    [DataTestMethod]
    [DataRow(1)]
    [DataRow(4)]
    [DataRow(128)]
    public void SettlementDwell_TenRealSecondsAfterEntry_IsStillHeld(int multiplier)
    {
        var sut = NewAttachment();
        sut.StampSettlementEntry(1000.0);

        Assert.IsTrue(sut.IsWithinSettlementDwell(1000.0 + Hours(10.0, multiplier)));
    }

    [DataTestMethod]
    [DataRow(1)]
    [DataRow(4)]
    [DataRow(128)]
    public void SettlementDwell_AfterTwentyFiveRealSeconds_IsReleased(int multiplier)
    {
        var sut = NewAttachment();
        sut.StampSettlementEntry(1000.0);

        Assert.IsFalse(sut.IsWithinSettlementDwell(1000.0 + Hours(25.0, multiplier)));
    }

    // ---- shared join retry budget (ServiceMaintenanceService) -----------------------------------

    private ServiceMaintenanceService NewPump(out int[] raised)
    {
        var logger = Substitute.For<IModLogger>();
        var store = new EnlistmentStore(logger);
        var machine = new EnlistmentStateMachine(store, logger);
        var attachment = Substitute.For<IServiceAttachmentService>();
        var commander = Substitute.For<ICommanderLordAdapter>();
        var gameMenu = Substitute.For<IGameMenuAdapter>();
        var encounter = Substitute.For<IEncounterAdapter>();
        encounter.GetOwnership(Arg.Any<string>()).Returns(new EncounterOwnershipSnapshot(hasEncounter: false));
        store.Record.State = EnlistmentState.EnlistedAttached;
        store.Record.EnlistedHeroId = "main_hero";
        store.Record.CommanderHeroId = "lord_1_1";
        commander.GetTickSnapshot(Arg.Any<string>()).Returns(new CommanderTickSnapshot(
            exists: true, isAlive: true, isPrisoner: false, partyId: "lord_party_1", partyIsActive: true,
            partyIsInMapEvent: true, mapEventToken: 7));
        attachment.GetPresenceFlags().Returns(new PlayerPresenceFlags(
            mainPartyExists: true, isActive: false, isVisible: false));
        var sut = new ServiceMaintenanceService(store, machine, attachment, commander, gameMenu,
            Substitute.For<IEnlistmentMenuService>(), Substitute.For<IServiceStatusService>(),
            Substitute.For<IArmyMembershipAdapter>(), encounter, new EncounterOwnershipPolicy(),
            Substitute.For<IEnlistmentReconciler>(), Substitute.For<IEnlistmentWaitMenuPresenter>(),
            new SitOutLedger(), new BattleMeritAccumulator(), EnlistmentTestDoubles.ContractRenewal(), _clock, logger);
        var count = new int[1];
        sut.BattleJoinRequested += _ => count[0]++;
        raised = count;
        return sut;
    }

    [DataTestMethod]
    [DataRow(1)]
    [DataRow(4)]
    [DataRow(128)]
    public void JoinRetry_OneRealSecondAfterAnAttempt_DoesNotRetry(int multiplier)
    {
        var sut = NewPump(out var raised);

        sut.Pump(0.25f, 100.0);
        sut.Pump(0.25f, 100.0 + Hours(1.0, multiplier));

        Assert.AreEqual(1, raised[0]);
    }

    [DataTestMethod]
    [DataRow(1)]
    [DataRow(4)]
    [DataRow(128)]
    public void JoinRetry_FiveRealSecondsAfterAnAttempt_Retries(int multiplier)
    {
        var sut = NewPump(out var raised);

        sut.Pump(0.25f, 100.0);
        sut.Pump(0.25f, 100.0 + Hours(5.0, multiplier));

        Assert.AreEqual(2, raised[0]);
    }
}
