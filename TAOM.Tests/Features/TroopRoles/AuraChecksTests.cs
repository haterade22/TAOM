using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The check line and the counts of the auras of #1652 slice 7. The rally line is unchanged (TroopRoleChecksTests); this one is new:
// taom.troop-roles.aura. The counts are the hooks' (one Interlocked add each); the line is plain numbers in, so its pass shape, its skip and its
// failure are pinned with a fake outcome log. The manifest the main session writes reads these exact detail strings.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class AuraChecksTests
{
    private const string Key = "m7";

    private IOutcomeLog _log = null!;

    [TestInitialize]
    public void Setup() => _log = Substitute.For<IOutcomeLog>();

    private static TroopRoleSnapshot Auras() => new TroopRoleSnapshot
    {
        AuraSources = 3,
        AuraBearers = 1,
        AuraPulses = 120,
        AuraMorale = 30.46,
        AuraMeleeBlows = 12,
        AuraChargeBlows = 3,
        AuraStaminaBoosts = 40,
        AuraMaxStrength = 8.04,
        AuraSlowestMs = 0.1234,
        AuraTotalMs = 4.56,
    };

    [TestMethod]
    public void Id_IsAValidOutcomeId()
    {
        Assert.AreEqual("taom.troop-roles.aura", TroopRoleChecks.AuraId);
        Assert.IsTrue(OutcomeLog.IsValidId(TroopRoleChecks.AuraId), "an invalid id is counted as an error and writes no line");
    }

    [TestMethod]
    public void Aura_WithSources_PassesWithEveryCountAndTheTiming()
    {
        TroopRoleChecks.Aura(_log, Key, Auras());

        _log.Received(1).Pass(TroopRoleChecks.AuraId, Key,
            "sources=3 bearers=1 pulses=120 morale=30.5 melee_blows=12 charge_blows=3 stamina_boosts=40 max_strength=8.0 slowest_ms=0.123 total_ms=4.6 rows_dropped=0");
        Assert.AreEqual(1, _log.ReceivedCalls().Count());
    }

    [TestMethod]
    public void Aura_ASourceThatDidNothingYet_StillPasses_SourcesAreWhatTheLineIsAbout()
    {
        TroopRoleChecks.Aura(_log, Key, new TroopRoleSnapshot { AuraSources = 1 });

        _log.Received(1).Pass(TroopRoleChecks.AuraId, Key,
            "sources=1 bearers=0 pulses=0 morale=0.0 melee_blows=0 charge_blows=0 stamina_boosts=0 max_strength=0.0 slowest_ms=0.000 total_ms=0.0 rows_dropped=0");
    }

    [TestMethod]
    public void Aura_NoSources_SkipsWithItsReason()
    {
        TroopRoleChecks.Aura(_log, Key, new TroopRoleSnapshot { AuraMeleeBlows = 5 });

        _log.Received(1).Skip(TroopRoleChecks.AuraId, Key, "reason=no-sources");
        Assert.AreEqual(1, _log.ReceivedCalls().Count());
    }

    [TestMethod]
    public void Aura_TheRallyAloneIsNotAnAuraSource_TheRallyLineCountsIt()
    {
        TroopRoleChecks.Aura(_log, Key, new TroopRoleSnapshot { RallySources = 9, RallyPulses = 800, RallyAllies = 2000 });

        _log.Received(1).Skip(TroopRoleChecks.AuraId, Key, "reason=no-sources");
    }

    [TestMethod]
    public void Aura_StoodDown_Fails_WhateverElseItDid()
    {
        var snapshot = Auras();
        snapshot.RallyStoodDown = true;

        TroopRoleChecks.Aura(_log, Key, snapshot);

        _log.Received(1).Fail(TroopRoleChecks.AuraId, Key, "sources=3 bearers=1 pulses=120 morale=30.5");
        Assert.AreEqual(1, _log.ReceivedCalls().Count());
    }

    [TestMethod]
    public void Aura_StoodDownWithNoSources_StillFails_ThePulseIsOneForTheRallyToo()
    {
        TroopRoleChecks.Aura(_log, Key, new TroopRoleSnapshot { RallyStoodDown = true });

        _log.Received(1).Fail(TroopRoleChecks.AuraId, Key, Arg.Any<string>());
    }

    [TestMethod]
    public void Aura_NumbersAreInvariant_UnderAnotherCulture()
    {
        var previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            TroopRoleChecks.Aura(_log, Key, Auras());
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }

        _log.Received(1).Pass(TroopRoleChecks.AuraId, Key, Arg.Is<string>(s => s.Contains("morale=30.5") && s.Contains("max_strength=8.0") && !s.Contains(",")));
    }

    [TestMethod]
    public void TheRallyLine_IsExactlyWhatItWas_WithTheAuraNumbersPresent()
    {
        var snapshot = Auras();
        snapshot.RallySources = 2;
        snapshot.RallyPulses = 14;
        snapshot.RallyAllies = 30;
        snapshot.RallyMorale = 45.46;
        snapshot.RallySlowestMs = 0.4567;
        snapshot.RallySlowestAt = 33.26;
        snapshot.RallyTotalMs = 12.34;

        TroopRoleChecks.AtMissionEnd(_log, Key, live: true, snapshot, i => "S" + i);

        _log.Received(1).Pass(TroopRoleChecks.RallyId, Key, "sources=2 pulses=14 allies=30 morale=45.5 slowest_ms=0.457 slowest_at=33.3 total_ms=12.3 first_ms=0.000 nearby=0");
    }

    [TestMethod]
    public void AtMissionEnd_NotLive_WritesNoAuraLine()
    {
        TroopRoleChecks.AtMissionEnd(_log, Key, live: false, Auras(), i => "S" + i);

        Assert.AreEqual(0, _log.ReceivedCalls().Count());
    }

    // ---- the counts the damage hook and Stamina make ----

    [TestMethod]
    public void Telemetry_ABlowAMeleeBoostChanged_CountsOnceInMeleeBlows_AndScaled()
    {
        var sut = new TroopRoleTelemetry();

        sut.CountBlow(DamageRules.AuraMelee, changed: true);

        var s = sut.Snapshot();
        Assert.AreEqual(1, s.AuraMeleeBlows);
        Assert.AreEqual(0, s.AuraChargeBlows);
        Assert.AreEqual(1, s.Scaled);
        Assert.AreEqual(0, s.Might, "an aura blow is its own count, not a might blow");
    }

    [TestMethod]
    public void Telemetry_ABlowAChargeBoostChanged_CountsInChargeBlows_BesideTheChargeCount()
    {
        var sut = new TroopRoleTelemetry();

        sut.CountBlow(DamageRules.Charge | DamageRules.AuraCharge, changed: true);

        var s = sut.Snapshot();
        Assert.AreEqual(1, s.AuraChargeBlows);
        Assert.AreEqual(1, s.Charge);
        Assert.AreEqual(0, s.AuraMeleeBlows);
    }

    [TestMethod]
    public void Telemetry_ABlowBothBoostsChanged_CountsInBoth()
    {
        var sut = new TroopRoleTelemetry();

        sut.CountBlow(DamageRules.AuraMelee | DamageRules.AuraCharge, changed: true);

        Assert.AreEqual(1, sut.Snapshot().AuraMeleeBlows);
        Assert.AreEqual(1, sut.Snapshot().AuraChargeBlows);
    }

    [TestMethod]
    public void Telemetry_ABlowNoBoostChanged_CountsNone()
    {
        var sut = new TroopRoleTelemetry();

        sut.CountBlow(DamageRules.Might, changed: true);

        Assert.AreEqual(0, sut.Snapshot().AuraMeleeBlows);
        Assert.AreEqual(0, sut.Snapshot().AuraChargeBlows);
    }

    [TestMethod]
    public void Telemetry_AStaminaBoost_CountsOneForEachLookItChangedARecoveryRate()
    {
        var sut = new TroopRoleTelemetry();

        sut.CountStaminaBoost();
        sut.CountStaminaBoost();

        Assert.AreEqual(2, sut.Snapshot().AuraStaminaBoosts);
    }

    [TestMethod]
    public void Telemetry_TheCountsFromManyThreads_AreExact()
    {
        var sut = new TroopRoleTelemetry();

        System.Threading.Tasks.Parallel.For(0, 1000, _ =>
        {
            sut.CountBlow(DamageRules.AuraMelee | DamageRules.AuraCharge, true);
            sut.CountStaminaBoost();
        });

        var s = sut.Snapshot();
        Assert.AreEqual(1000, s.AuraMeleeBlows);
        Assert.AreEqual(1000, s.AuraChargeBlows);
        Assert.AreEqual(1000, s.AuraStaminaBoosts);
    }

    [TestMethod]
    public void Telemetry_Reset_ClearsTheAuraCounts_SoOneMissionsNumbersNeverReachTheNext()
    {
        var sut = new TroopRoleTelemetry();
        sut.CountBlow(DamageRules.AuraMelee | DamageRules.AuraCharge, true);
        sut.CountStaminaBoost();

        sut.Reset();

        var s = sut.Snapshot();
        Assert.AreEqual(0, s.AuraMeleeBlows);
        Assert.AreEqual(0, s.AuraChargeBlows);
        Assert.AreEqual(0, s.AuraStaminaBoosts);
    }
}
