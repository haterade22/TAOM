using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.CultureConversion;
using TAOM.Features.CultureConversion.Domain;
using TAOM.Features.CultureConversion.GarrisonSwap;
using TAOM.Features.TroopProgression;
using static TAOM.Tests.Infrastructure.RepoPaths;

namespace TAOM.Tests.Features.CultureConversion;

[TestClass]
public class CultureConversionServiceTests
{
    private const string Town = "town_ES1";

    private ICultureConversionAdapter _adapter = null!;
    private ICultureConversionSettingsProvider _settings = null!;
    private IVolunteerRecruitmentService _recruitment = null!;
    private IGarrisonCultureSwapService _garrisonSwap = null!;
    private IModLogger _logger = null!;
    private CultureConversionStore _store = null!;
    private CultureConversionService _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _adapter = Substitute.For<ICultureConversionAdapter>();
        _settings = Substitute.For<ICultureConversionSettingsProvider>();
        _recruitment = Substitute.For<IVolunteerRecruitmentService>();
        _garrisonSwap = Substitute.For<IGarrisonCultureSwapService>();
        _logger = Substitute.For<IModLogger>();
        _store = new CultureConversionStore(_logger);
        _sut = new CultureConversionService(_store, _adapter, _settings, _recruitment, _garrisonSwap, _logger);

        // Sensible defaults: feature on, 45-day hold, no loyalty gate, convert everyone, all cultures recruitable.
        _settings.IsEnabled.Returns(true);
        _settings.RequiredHoldDays.Returns(45);
        _settings.RequireStableLoyalty.Returns(false);
        _settings.MinLoyaltyToConvert.Returns(50f);
        _settings.ConvertPlayerOwnedSettlements.Returns(true);
        _settings.ReplaceNotablesOnConversion.Returns(true);
        _recruitment.HasCulturePool(Arg.Any<string>()).Returns(true);
        _adapter.GetBoundVillageSettlementIds(Arg.Any<string>()).Returns(new List<string>());
        _adapter.IsFortification(Arg.Any<string>()).Returns(true);
        _adapter.IsPlayerOwned(Arg.Any<string>()).Returns(false);
        _adapter.SetSettlementCulture(Arg.Any<string>(), Arg.Any<string>()).Returns(true);
        _adapter.GetNotables(Arg.Any<string>()).Returns(new List<ConvertibleNotable>());
        _adapter.ReplaceNotable(Arg.Any<string>()).Returns(true);
    }

    // Gondor town conquered by a Mordor clan.
    private void GivenCrossCultureConquest(string original = "gondor", string owner = "mordor")
    {
        _adapter.GetCurrentCultureId(Town).Returns(original);
        _adapter.GetOwnerCultureId(Town).Returns(owner);
    }

    // --- OnSettlementConquered: queueing ---

    [TestMethod]
    public void OnSettlementConquered_CrossCulture_QueuesPendingTowardOwnerCulture()
    {
        GivenCrossCultureConquest();

        _sut.OnSettlementConquered(Town, 100.0);

        Assert.IsTrue(_store.TryGet(Town, out var record));
        Assert.IsTrue(record.HasPending);
        Assert.AreEqual("mordor", record.PendingTargetCultureId);
        Assert.AreEqual(100.0, record.PendingStartDays.Value, 0.0001);
        Assert.AreEqual("gondor", record.OriginalCultureId);
        Assert.IsFalse(record.IsConverted, "Queuing must not apply the override yet (gradual).");
    }

    [TestMethod]
    public void OnSettlementConquered_SameCulture_DoesNotQueue()
    {
        GivenCrossCultureConquest(original: "gondor", owner: "gondor");

        _sut.OnSettlementConquered(Town, 100.0);

        Assert.AreEqual(0, _store.Count);
    }

    [TestMethod]
    public void OnSettlementConquered_NotFortification_NoOp()
    {
        _adapter.IsFortification(Town).Returns(false);
        GivenCrossCultureConquest();

        _sut.OnSettlementConquered(Town, 100.0);

        Assert.AreEqual(0, _store.Count);
    }

    [TestMethod]
    public void OnSettlementConquered_NullOwnerCulture_NoOp()
    {
        _adapter.GetCurrentCultureId(Town).Returns("gondor");
        _adapter.GetOwnerCultureId(Town).Returns((string)null);

        _sut.OnSettlementConquered(Town, 100.0);

        Assert.AreEqual(0, _store.Count);
    }

    [TestMethod]
    public void OnSettlementConquered_TargetCultureHasNoRecruitmentPool_DoesNotQueue()
    {
        GivenCrossCultureConquest(original: "gondor", owner: "looters");
        _recruitment.HasCulturePool("looters").Returns(false);

        _sut.OnSettlementConquered(Town, 100.0);

        Assert.AreEqual(0, _store.Count);
    }

    [TestMethod]
    public void OnSettlementConquered_OwnerCultureContainsPipeDelimiter_DoesNotQueue()
    {
        // The save format is '|'-delimited; an id containing '|' would corrupt a stored record. Reject it.
        _adapter.GetCurrentCultureId(Town).Returns("gondor");
        _adapter.GetOwnerCultureId(Town).Returns("mor|dor");

        _sut.OnSettlementConquered(Town, 100.0);

        Assert.AreEqual(0, _store.Count);
    }

    [TestMethod]
    public void OnSettlementConquered_PlayerOwned_ConvertDisabled_DoesNotQueue()
    {
        _settings.ConvertPlayerOwnedSettlements.Returns(false);
        _adapter.IsPlayerOwned(Town).Returns(true);
        GivenCrossCultureConquest();

        _sut.OnSettlementConquered(Town, 100.0);

        Assert.AreEqual(0, _store.Count);
    }

    [TestMethod]
    public void OnSettlementConquered_PlayerOwned_ConvertEnabled_Queues()
    {
        _settings.ConvertPlayerOwnedSettlements.Returns(true);
        _adapter.IsPlayerOwned(Town).Returns(true);
        GivenCrossCultureConquest();

        _sut.OnSettlementConquered(Town, 100.0);

        Assert.IsTrue(_store.TryGet(Town, out var record) && record.HasPending);
    }

    [TestMethod]
    public void OnSettlementConquered_FeatureDisabled_NoOp()
    {
        _settings.IsEnabled.Returns(false);
        GivenCrossCultureConquest();

        _sut.OnSettlementConquered(Town, 100.0);

        Assert.AreEqual(0, _store.Count);
    }

    [TestMethod]
    public void OnSettlementConquered_ReconquestToThirdCulture_RestartsTimer()
    {
        GivenCrossCultureConquest(original: "gondor", owner: "mordor");
        _sut.OnSettlementConquered(Town, 100.0);

        // A different culture takes it before the first timer completes.
        _adapter.GetOwnerCultureId(Town).Returns("isengard");
        _sut.OnSettlementConquered(Town, 130.0);

        Assert.IsTrue(_store.TryGet(Town, out var record));
        Assert.AreEqual("isengard", record.PendingTargetCultureId);
        Assert.AreEqual(130.0, record.PendingStartDays.Value, 0.0001);
        Assert.IsFalse(record.IsConverted);
    }

    [TestMethod]
    public void OnSettlementConquered_SameTargetOwnerChange_DoesNotRestartTimer()
    {
        // A fief grant, barter, or same-culture recapture mid-hold must NOT reset the clock —
        // castle_E6 was queued toward khuzait 16 times without ever converting (play-test 2026-07-07).
        GivenCrossCultureConquest(original: "gondor", owner: "mordor");
        _sut.OnSettlementConquered(Town, 100.0);

        _sut.OnSettlementConquered(Town, 130.0); // same owner culture, different owner clan

        Assert.IsTrue(_store.TryGet(Town, out var record));
        Assert.AreEqual(100.0, record.PendingStartDays.Value, 0.0001, "Timer must continue from the first conquest.");

        // 46 days after the ORIGINAL capture (only 16 after the re-grant) → converts.
        _sut.RunHourlyCheck(146.0);
        _adapter.Received().SetSettlementCulture(Town, "mordor");
    }

    [TestMethod]
    public void OnSettlementConquered_GrantDoubleFire_KeepsOriginalStartDay()
    {
        // Vanilla fires OnSettlementOwnerChanged twice per conquest: capture, then the fief grant.
        GivenCrossCultureConquest();
        _sut.OnSettlementConquered(Town, 100.0);
        _sut.OnSettlementConquered(Town, 100.01);

        Assert.IsTrue(_store.TryGet(Town, out var record));
        Assert.AreEqual(100.0, record.PendingStartDays.Value, 0.0001);
    }

    // --- RunHourlyCheck: completion ---

    [TestMethod]
    public void RunHourlyCheck_BeforeHoldElapsed_DoesNotConvert()
    {
        GivenCrossCultureConquest();
        _sut.OnSettlementConquered(Town, 100.0);

        _sut.RunHourlyCheck(120.0); // 20 days < 45

        _adapter.DidNotReceive().SetSettlementCulture(Town, Arg.Any<string>());
        Assert.IsTrue(_store.TryGet(Town, out var record) && record.HasPending && !record.IsConverted);
    }

    [TestMethod]
    public void RunHourlyCheck_AfterHoldElapsed_Converts()
    {
        GivenCrossCultureConquest();
        _sut.OnSettlementConquered(Town, 100.0);

        _sut.RunHourlyCheck(150.0); // 50 days >= 45

        _adapter.Received().SetSettlementCulture(Town, "mordor");
        _adapter.Received().ResetVolunteers(Town);
        Assert.IsTrue(_store.TryGet(Town, out var record));
        Assert.IsTrue(record.IsConverted);
        Assert.AreEqual("mordor", record.AppliedCultureId);
        Assert.IsFalse(record.HasPending);
    }

    [TestMethod]
    public void RunHourlyCheck_ConvertsBoundVillagesWithParent()
    {
        GivenCrossCultureConquest();
        _adapter.GetBoundVillageSettlementIds(Town).Returns(new List<string> { "village_ES1_1", "village_ES1_2" });
        _sut.OnSettlementConquered(Town, 100.0);

        _sut.RunHourlyCheck(150.0);

        _adapter.Received().SetSettlementCulture("village_ES1_1", "mordor");
        _adapter.Received().SetSettlementCulture("village_ES1_2", "mordor");
        _adapter.Received().ResetVolunteers("village_ES1_1");
    }

    [TestMethod]
    public void RunHourlyCheck_LoyaltyGateBelowThreshold_WaitsThenConverts()
    {
        _settings.RequireStableLoyalty.Returns(true);
        _settings.MinLoyaltyToConvert.Returns(50f);
        GivenCrossCultureConquest();
        _sut.OnSettlementConquered(Town, 100.0);

        _adapter.GetLoyalty(Town).Returns(30f);
        _sut.RunHourlyCheck(150.0);
        _adapter.DidNotReceive().SetSettlementCulture(Town, "mordor");

        _adapter.GetLoyalty(Town).Returns(60f);
        _sut.RunHourlyCheck(151.0);
        _adapter.Received().SetSettlementCulture(Town, "mordor");
    }

    [TestMethod]
    public void RunHourlyCheck_OwnerNoLongerMatchesTarget_DropsStaleTimer()
    {
        GivenCrossCultureConquest(original: "gondor", owner: "mordor");
        _sut.OnSettlementConquered(Town, 100.0);

        // Owner reverted to the original culture's clan without an event reaching us.
        _adapter.GetOwnerCultureId(Town).Returns("gondor");
        _sut.RunHourlyCheck(150.0);

        _adapter.DidNotReceive().SetSettlementCulture(Town, Arg.Any<string>());
        Assert.AreEqual(0, _store.Count, "An un-converted fief whose timer is dropped leaves no record.");
    }

    // --- R6: reconquest back to the original culture removes the override ---

    [TestMethod]
    public void ReconquestBackToOriginalCulture_RemovesOverride()
    {
        // 1. Gondor town conquered by Mordor → converts.
        GivenCrossCultureConquest(original: "gondor", owner: "mordor");
        _sut.OnSettlementConquered(Town, 100.0);
        _sut.RunHourlyCheck(150.0);
        Assert.IsTrue(_store.IsConverted(Town));

        // 2. Gondor retakes it (record now exists; effective culture is mordor).
        _adapter.GetOwnerCultureId(Town).Returns("gondor");
        _sut.OnSettlementConquered(Town, 200.0);
        Assert.IsTrue(_store.TryGet(Town, out var queued) && queued.PendingTargetCultureId == "gondor");

        // 3. Hold elapses → reverts to gondor and the override is dropped entirely.
        _sut.RunHourlyCheck(250.0);
        _adapter.Received().SetSettlementCulture(Town, "gondor");
        Assert.AreEqual(0, _store.Count, "Restoring the original culture must remove the record.");
    }

    // --- Notable replacement at conversion ---

    [TestMethod]
    public void RunHourlyCheck_AfterHold_ReplacesForeignNotablesInTownAndVillages()
    {
        GivenCrossCultureConquest();
        _adapter.GetBoundVillageSettlementIds(Town).Returns(new List<string> { "village_ES1_1" });
        _adapter.GetNotables(Town).Returns(new List<ConvertibleNotable>
        {
            new ConvertibleNotable("merchant_1", "gondor", isAlive: true),
        });
        _adapter.GetNotables("village_ES1_1").Returns(new List<ConvertibleNotable>
        {
            new ConvertibleNotable("headman_1", "gondor", isAlive: true),
        });
        _sut.OnSettlementConquered(Town, 100.0);

        _sut.RunHourlyCheck(150.0);

        _adapter.Received().ReplaceNotable("merchant_1");
        _adapter.Received().ReplaceNotable("headman_1");
    }

    [TestMethod]
    public void RunHourlyCheck_CultureFlipsBeforeNotablesReplaced()
    {
        // Replacements draw templates from Settlement.Culture — the flip MUST land first.
        GivenCrossCultureConquest();
        _adapter.GetNotables(Town).Returns(new List<ConvertibleNotable>
        {
            new ConvertibleNotable("merchant_1", "gondor", isAlive: true),
        });
        _sut.OnSettlementConquered(Town, 100.0);

        _sut.RunHourlyCheck(150.0);

        Received.InOrder(() =>
        {
            _adapter.SetSettlementCulture(Town, "mordor");
            _adapter.ReplaceNotable("merchant_1");
        });
    }

    [TestMethod]
    public void RunHourlyCheck_NotableAlreadyTargetCulture_NotReplaced()
    {
        GivenCrossCultureConquest();
        _adapter.GetNotables(Town).Returns(new List<ConvertibleNotable>
        {
            new ConvertibleNotable("orc_merchant", "mordor", isAlive: true),
        });
        _sut.OnSettlementConquered(Town, 100.0);

        _sut.RunHourlyCheck(150.0);

        _adapter.DidNotReceive().ReplaceNotable(Arg.Any<string>());
    }

    [TestMethod]
    public void RunHourlyCheck_DeadNotable_NotReplaced()
    {
        GivenCrossCultureConquest();
        _adapter.GetNotables(Town).Returns(new List<ConvertibleNotable>
        {
            new ConvertibleNotable("dead_merchant", "gondor", isAlive: false),
        });
        _sut.OnSettlementConquered(Town, 100.0);

        _sut.RunHourlyCheck(150.0);

        _adapter.DidNotReceive().ReplaceNotable(Arg.Any<string>());
    }

    [TestMethod]
    public void RunHourlyCheck_ReplaceNotablesToggleOff_ConvertsWithoutReplacing()
    {
        _settings.ReplaceNotablesOnConversion.Returns(false);
        GivenCrossCultureConquest();
        _adapter.GetNotables(Town).Returns(new List<ConvertibleNotable>
        {
            new ConvertibleNotable("merchant_1", "gondor", isAlive: true),
        });
        _sut.OnSettlementConquered(Town, 100.0);

        _sut.RunHourlyCheck(150.0);

        _adapter.Received().SetSettlementCulture(Town, "mordor");
        _adapter.DidNotReceive().ReplaceNotable(Arg.Any<string>());
    }

    [TestMethod]
    public void RunHourlyCheck_ReplaceNotableFails_LogsAndContinues_ConversionStillApplied()
    {
        GivenCrossCultureConquest();
        _adapter.GetNotables(Town).Returns(new List<ConvertibleNotable>
        {
            new ConvertibleNotable("merchant_1", "gondor", isAlive: true),
            new ConvertibleNotable("merchant_2", "gondor", isAlive: true),
        });
        _adapter.ReplaceNotable("merchant_1").Returns(false);
        _sut.OnSettlementConquered(Town, 100.0);

        _sut.RunHourlyCheck(150.0);

        _adapter.Received().ReplaceNotable("merchant_2");
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("merchant_1")));
        Assert.IsTrue(_store.TryGet(Town, out var record) && record.IsConverted,
            "A skipped notable must not block the conversion itself.");
    }

    [TestMethod]
    public void ReconquestBackToOriginalCulture_AlsoReplacesNotables()
    {
        // Symmetry: Gondor retaking a mordor-converted town replaces the orc notables too.
        GivenCrossCultureConquest(original: "gondor", owner: "mordor");
        _sut.OnSettlementConquered(Town, 100.0);
        _sut.RunHourlyCheck(150.0);

        _adapter.GetOwnerCultureId(Town).Returns("gondor");
        _adapter.GetNotables(Town).Returns(new List<ConvertibleNotable>
        {
            new ConvertibleNotable("orc_merchant", "mordor", isAlive: true),
        });
        _sut.OnSettlementConquered(Town, 200.0);
        _sut.RunHourlyCheck(250.0);

        _adapter.Received().ReplaceNotable("orc_merchant");
    }

    // --- ReapplyConvertedCultures (save-load) ---

    [TestMethod]
    public void ReapplyConvertedCultures_ReappliesAppliedOverrideToTownAndVillages()
    {
        _store.Put(new SettlementConversionRecord(Town, "gondor", appliedCultureId: "mordor"));
        _adapter.GetBoundVillageSettlementIds(Town).Returns(new List<string> { "village_ES1_1" });

        _sut.ReapplyConvertedCultures();

        _adapter.Received().SetSettlementCulture(Town, "mordor");
        _adapter.Received().SetSettlementCulture("village_ES1_1", "mordor");
    }

    [TestMethod]
    public void ReapplyConvertedCultures_PendingOnlyRecord_NotReapplied()
    {
        // A fief mid-first-conversion (pending, not yet applied) must NOT have its culture changed on load.
        _store.Put(new SettlementConversionRecord(Town, "gondor", pendingStartDays: 100.0, pendingTargetCultureId: "mordor"));

        _sut.ReapplyConvertedCultures();

        _adapter.DidNotReceive().SetSettlementCulture(Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public void ReapplyConvertedCultures_UnresolvableCulture_RemovesStaleRecord()
    {
        // If a converted-to culture was removed in a later mod version, SetSettlementCulture fails (culture
        // can't resolve). Leaving the record would keep IsConverted==true while Settlement.Culture stayed at
        // the XML original, sending recruitment down the converted branch with the wrong pool. Purge instead.
        _store.Put(new SettlementConversionRecord(Town, "gondor", appliedCultureId: "removed_culture"));
        _adapter.SetSettlementCulture(Town, "removed_culture").Returns(false);
        _adapter.GetBoundVillageSettlementIds(Town).Returns(new List<string> { "village_ES1_1" });

        _sut.ReapplyConvertedCultures();

        Assert.AreEqual(0, _store.Count, "A conversion whose culture no longer resolves must be purged.");
        // Villages are not re-applied once the town's re-apply fails.
        _adapter.DidNotReceive().SetSettlementCulture("village_ES1_1", Arg.Any<string>());
    }

    [TestMethod]
    public void ReapplyConvertedCultures_FeatureDisabled_StillReappliesExistingConversions()
    {
        // MCM contract (TaomSettings hint): "Disabling stops NEW conversions; already-converted settlements
        // stay converted." ReapplyConvertedCultures must run regardless of IsEnabled — guard this promise.
        _settings.IsEnabled.Returns(false);
        _store.Put(new SettlementConversionRecord(Town, "gondor", appliedCultureId: "mordor"));

        _sut.ReapplyConvertedCultures();

        _adapter.Received().SetSettlementCulture(Town, "mordor");
    }

    [TestMethod]
    public void ReapplyConvertedCultures_DoesNotResetVolunteers()
    {
        // Re-apply only restores Settlement.Culture; it must NOT clear volunteer slots. Hero.VolunteerTypes
        // is save-persisted (already reset+repopulated at conversion time), so a reset on every load would
        // needlessly wipe recruits. Guards against a copy-paste of ApplyConversion's ResetVolunteers call.
        _store.Put(new SettlementConversionRecord(Town, "gondor", appliedCultureId: "mordor"));

        _sut.ReapplyConvertedCultures();

        _adapter.DidNotReceive().ResetVolunteers(Arg.Any<string>());
    }

    [TestMethod]
    public void ReapplyConvertedCultures_DoesNotReplaceNotables()
    {
        // Replacement is a one-shot at conversion time; a save-load re-apply must never repeat it.
        _store.Put(new SettlementConversionRecord(Town, "gondor", appliedCultureId: "mordor"));
        _adapter.GetNotables(Town).Returns(new List<ConvertibleNotable>
        {
            new ConvertibleNotable("merchant_1", "gondor", isAlive: true),
        });

        _sut.ReapplyConvertedCultures();

        _adapter.DidNotReceive().ReplaceNotable(Arg.Any<string>());
    }

    // --- Garrison + militia swap ---

    [TestMethod]
    public void RunHourlyCheck_Converts_SwapsTroopsInTheTownAndEveryBoundVillage()
    {
        GivenCrossCultureConquest();
        _adapter.GetBoundVillageSettlementIds(Town).Returns(new List<string> { "village_ES1_1", "village_ES1_2" });
        _sut.OnSettlementConquered(Town, 0.0);

        _sut.RunHourlyCheck(50.0);

        _garrisonSwap.Received(1).SwapSettlementTroops(Town, "gondor", "mordor", false);
        _garrisonSwap.Received(1).SwapSettlementTroops("village_ES1_1", "gondor", "mordor", false);
        _garrisonSwap.Received(1).SwapSettlementTroops("village_ES1_2", "gondor", "mordor", false);
    }

    [TestMethod]
    public void RunHourlyCheck_Converts_PassesThePreConversionCultureAsTheSource()
    {
        // The militia swap matches slot-for-slot against the OLD culture's four militia troops, and
        // SetSettlementCulture has already overwritten Settlement.Culture by then. Getting this
        // wrong would silently reduce every militia swap to the garrison ladder.
        _store.Put(new SettlementConversionRecord(Town, "gondor", appliedCultureId: "mordor"));
        _adapter.GetCurrentCultureId(Town).Returns("mordor");
        _adapter.GetOwnerCultureId(Town).Returns("isengard");
        _sut.OnSettlementConquered(Town, 0.0);

        _sut.RunHourlyCheck(50.0);

        _garrisonSwap.Received(1).SwapSettlementTroops(Town, "mordor", "isengard", Arg.Any<bool>());
    }

    [TestMethod]
    public void RunHourlyCheck_Converts_TellsTheSwapWhetherThePlayerOwnsTheFief()
    {
        GivenCrossCultureConquest();
        _adapter.IsPlayerOwned(Town).Returns(true);
        _sut.OnSettlementConquered(Town, 0.0);

        _sut.RunHourlyCheck(50.0);

        _garrisonSwap.Received(1).SwapSettlementTroops(Town, "gondor", "mordor", true);
    }

    [TestMethod]
    public void RunHourlyCheck_RestoreToOriginalCulture_SwapsBackSymmetrically()
    {
        // A fief retaken by its original culture reverts, notables included — the garrison should
        // follow the same way rather than staying orcish under a Gondor banner.
        _store.Put(new SettlementConversionRecord(Town, "gondor", appliedCultureId: "mordor"));
        _adapter.GetCurrentCultureId(Town).Returns("mordor");
        _adapter.GetOwnerCultureId(Town).Returns("gondor");
        _sut.OnSettlementConquered(Town, 0.0);

        _sut.RunHourlyCheck(50.0);

        _garrisonSwap.Received(1).SwapSettlementTroops(Town, "mordor", "gondor", Arg.Any<bool>());
    }

    [TestMethod]
    public void ReapplyConvertedCultures_DoesNotSwapGarrison()
    {
        // The swap is a one-shot at conversion time. Repeating it on every load would re-man a
        // garrison the player has since rebuilt by hand, and is also what would silently retrofit
        // fiefs converted in older saves — which was explicitly not wanted.
        _store.Put(new SettlementConversionRecord(Town, "gondor", appliedCultureId: "mordor"));

        _sut.ReapplyConvertedCultures();

        _garrisonSwap.DidNotReceive().SwapSettlementTroops(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>());
    }

    [TestMethod]
    public void RunHourlyCheck_StaleTimerDropped_DoesNotSwapGarrison()
    {
        GivenCrossCultureConquest();
        _sut.OnSettlementConquered(Town, 0.0);
        _adapter.GetOwnerCultureId(Town).Returns("isengard"); // owner changed without an event

        _sut.RunHourlyCheck(50.0);

        _garrisonSwap.DidNotReceive().SwapSettlementTroops(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>());
    }

    // --- Hourly single-settlement pacing ---

    private void GivenConquest(string settlementId, string original, string owner, double day)
    {
        _adapter.GetCurrentCultureId(settlementId).Returns(original);
        _adapter.GetOwnerCultureId(settlementId).Returns(owner);
        _sut.OnSettlementConquered(settlementId, day);
    }

    [TestMethod]
    public void RunHourlyCheck_MultipleMatured_ConvertsAtMostOnePerCallOldestFirst()
    {
        GivenConquest("town_c", "gondor", "mordor", 102.0);
        GivenConquest("town_a", "gondor", "mordor", 100.0);
        GivenConquest("town_b", "gondor", "mordor", 101.0);

        _sut.RunHourlyCheck(150.0);

        _adapter.Received(1).SetSettlementCulture("town_a", "mordor");
        _adapter.DidNotReceive().SetSettlementCulture("town_b", Arg.Any<string>());
        _adapter.DidNotReceive().SetSettlementCulture("town_c", Arg.Any<string>());

        _sut.RunHourlyCheck(150.05);
        _adapter.Received(1).SetSettlementCulture("town_b", "mordor");
        _adapter.DidNotReceive().SetSettlementCulture("town_c", Arg.Any<string>());

        _sut.RunHourlyCheck(150.10);
        _adapter.Received(1).SetSettlementCulture("town_c", "mordor");
    }

    [TestMethod]
    public void RunHourlyCheck_EqualStartDays_UsesStableOrdinalOrder()
    {
        GivenConquest("town_z", "gondor", "mordor", 100.0);
        GivenConquest("town_a", "gondor", "mordor", 100.0);
        GivenConquest("town_m", "gondor", "mordor", 100.0);

        _sut.RunHourlyCheck(150.0);
        _adapter.Received(1).SetSettlementCulture("town_a", "mordor");
        _adapter.DidNotReceive().SetSettlementCulture("town_m", Arg.Any<string>());
        _adapter.DidNotReceive().SetSettlementCulture("town_z", Arg.Any<string>());

        _sut.RunHourlyCheck(150.05);
        _adapter.Received(1).SetSettlementCulture("town_m", "mordor");
        _adapter.DidNotReceive().SetSettlementCulture("town_z", Arg.Any<string>());

        _sut.RunHourlyCheck(150.10);
        _adapter.Received(1).SetSettlementCulture("town_z", "mordor");
    }

    [TestMethod]
    public void RunHourlyCheck_DisabledMidBurst_StopsAndResumesWhenReEnabled()
    {
        GivenConquest("town_1", "gondor", "mordor", 100.0);
        GivenConquest("town_2", "gondor", "mordor", 101.0);

        _sut.RunHourlyCheck(150.0);
        _adapter.Received(1).SetSettlementCulture("town_1", "mordor");
        _adapter.DidNotReceive().SetSettlementCulture("town_2", Arg.Any<string>());

        _settings.IsEnabled.Returns(false);
        _sut.RunHourlyCheck(150.05);
        _adapter.DidNotReceive().SetSettlementCulture("town_2", Arg.Any<string>());

        _settings.IsEnabled.Returns(true);
        _sut.RunHourlyCheck(150.10);
        _adapter.Received(1).SetSettlementCulture("town_2", "mordor");
    }

    [TestMethod]
    public void RunHourlyCheck_SaveAndLoadMidBurst_ContinuesRemainingRecords()
    {
        GivenConquest("town_1", "gondor", "mordor", 100.0);
        GivenConquest("town_2", "gondor", "mordor", 101.0);

        _sut.RunHourlyCheck(150.0);
        _adapter.Received(1).SetSettlementCulture("town_1", "mordor");

        var saved = _store.Serialize();
        var reloadedStore = new CultureConversionStore(_logger);
        reloadedStore.Deserialize(saved);
        var reloadedService = new CultureConversionService(
            reloadedStore, _adapter, _settings, _recruitment, _garrisonSwap, _logger);

        reloadedService.RunHourlyCheck(150.05);
        _adapter.Received(1).SetSettlementCulture("town_2", "mordor");
    }

    [TestMethod]
    public void RunHourlyCheck_StaleOwnerMidBurst_DropsStaleAndConvertsNextInSameTick()
    {
        GivenConquest("town_1", "gondor", "mordor", 100.0);
        GivenConquest("town_2", "gondor", "mordor", 101.0);
        _adapter.GetOwnerCultureId("town_1").Returns("gondor");

        _sut.RunHourlyCheck(150.0);

        _adapter.DidNotReceive().SetSettlementCulture("town_1", Arg.Any<string>());
        Assert.IsFalse(_store.TryGet("town_1", out _));
        _adapter.Received(1).SetSettlementCulture("town_2", "mordor");
    }

    [TestMethod]
    public void RunHourlyCheck_LoyaltyFailsOnOldest_DoesNotBlockNextAndConvertsWhenLoyaltyRises()
    {
        _settings.RequireStableLoyalty.Returns(true);
        _settings.MinLoyaltyToConvert.Returns(50f);
        GivenConquest("town_low", "gondor", "mordor", 100.0);
        GivenConquest("town_ready", "gondor", "mordor", 101.0);
        _adapter.GetLoyalty("town_low").Returns(20f);
        _adapter.GetLoyalty("town_ready").Returns(70f);

        _sut.RunHourlyCheck(150.0);

        _adapter.DidNotReceive().SetSettlementCulture("town_low", Arg.Any<string>());
        _adapter.Received(1).SetSettlementCulture("town_ready", "mordor");
        Assert.IsTrue(_store.TryGet("town_low", out var waiting) && waiting.HasPending);

        _adapter.GetLoyalty("town_low").Returns(60f);
        _sut.RunHourlyCheck(150.05);
        _adapter.Received(1).SetSettlementCulture("town_low", "mordor");
    }

    [TestMethod]
    public void RunHourlyCheck_NaNLoyalty_FailsLoyaltyGate()
    {
        _settings.RequireStableLoyalty.Returns(true);
        _settings.MinLoyaltyToConvert.Returns(50f);
        GivenConquest(Town, "gondor", "mordor", 100.0);
        _adapter.GetLoyalty(Town).Returns(float.NaN);

        _sut.RunHourlyCheck(150.0);

        _adapter.DidNotReceive().SetSettlementCulture(Town, Arg.Any<string>());
    }

    [TestMethod]
    public void RunHourlyCheck_NaNNowDays_FailsHoldGate()
    {
        GivenConquest(Town, "gondor", "mordor", 100.0);

        _sut.RunHourlyCheck(double.NaN);

        _adapter.DidNotReceive().SetSettlementCulture(Town, Arg.Any<string>());
    }

    [TestMethod]
    public void RunHourlyCheck_ConvertsBoundVillagesOfChosenFortificationOnly()
    {
        GivenConquest("town_1", "gondor", "mordor", 100.0);
        GivenConquest("town_2", "gondor", "mordor", 101.0);
        _adapter.GetBoundVillageSettlementIds("town_1").Returns(new List<string> { "v_1a", "v_1b" });
        _adapter.GetBoundVillageSettlementIds("town_2").Returns(new List<string> { "v_2a" });

        _sut.RunHourlyCheck(150.0);

        _adapter.Received(1).SetSettlementCulture("town_1", "mordor");
        _adapter.Received(1).SetSettlementCulture("v_1a", "mordor");
        _adapter.Received(1).SetSettlementCulture("v_1b", "mordor");
        _adapter.DidNotReceive().SetSettlementCulture("town_2", Arg.Any<string>());
        _adapter.DidNotReceive().SetSettlementCulture("v_2a", Arg.Any<string>());
    }

    [TestMethod]
    public void CultureConversionBehavior_SubscribesToHourlyTickEvent_NotDailyTickEvent()
    {
        var source = File.ReadAllText(RepoPath("Main", "Features", "CultureConversion", "Hooks", "CultureConversionBehavior.cs"));

        StringAssert.Contains(source, "CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnHourlyTick);");
        Assert.IsFalse(source.Contains("CampaignEvents.DailyTickEvent.AddNonSerializedListener"),
            "CultureConversionBehavior must pace conversions on HourlyTickEvent, not DailyTickEvent.");
    }
}
