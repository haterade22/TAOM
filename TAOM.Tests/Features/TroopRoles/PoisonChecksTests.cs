using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The check line of the bane and the poison (#1652 slices 8 and 9) and their facts in the roles battle's verdict. The line is plain numbers in, so its pass
// shape and its skip are pinned with a fake outcome log; the bane is one more count at the end of the damage line. The manifest the main session writes
// reads these exact detail strings.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class PoisonChecksTests
{
    private const string Key = "m6";

    private IOutcomeLog _log = null!;

    [TestInitialize]
    public void Setup() => _log = Substitute.For<IOutcomeLog>();

    private static TroopRoleSnapshot Poisoned() => new TroopRoleSnapshot
    {
        PoisonHits = 41,
        PoisonBlades = 19,
        PoisonVictims = 33,
        PoisonTicks = 120,
        PoisonHealth = 355.25,
        PoisonMax = 1.5f,
    };

    [TestMethod]
    public void Id_IsAValidOutcomeId()
    {
        Assert.AreEqual("taom.troop-roles.poison", TroopRoleChecks.PoisonId);
        Assert.IsTrue(OutcomeLog.IsValidId(TroopRoleChecks.PoisonId), "an invalid id is counted as an error and writes no line");
    }

    [TestMethod]
    public void Poison_AnyHit_PassesWithEveryCount()
    {
        TroopRoleChecks.Poison(_log, Key, Poisoned());

        _log.Received(1).Pass(TroopRoleChecks.PoisonId, Key, "hits=41 blades=19 victims=33 ticks=120 health=355.3 max=1.5");
        Assert.AreEqual(1, _log.ReceivedCalls().Count());
    }

    [TestMethod]
    public void Poison_OnlyBladeHits_PassesWithZeroMissileHits()
    {
        TroopRoleChecks.Poison(_log, Key, new TroopRoleSnapshot { PoisonBlades = 7, PoisonVictims = 5, PoisonTicks = 14, PoisonHealth = 21.0, PoisonMax = 1.5f });

        _log.Received(1).Pass(TroopRoleChecks.PoisonId, Key, "hits=0 blades=7 victims=5 ticks=14 health=21.0 max=1.5");
    }

    [TestMethod]
    public void Poison_EffectsStoodDown_FailsEvenWhenCountsAreZero()
    {
        TroopRoleChecks.Poison(_log, Key, new TroopRoleSnapshot { EffectsStoodDown = true, PoisonHits = 2, PoisonBlades = 3 });

        _log.Received(1).Fail(TroopRoleChecks.PoisonId, Key, "reason=stood-down hits=2 blades=3");
        Assert.AreEqual(1, _log.ReceivedCalls().Count());
    }

    [TestMethod]
    public void Poison_NoHit_SkipsWithReasonNone()
    {
        TroopRoleChecks.Poison(_log, Key, new TroopRoleSnapshot { PoisonVictims = 4, PoisonTicks = 9 });

        _log.Received(1).Skip(TroopRoleChecks.PoisonId, Key, "reason=none");
        Assert.AreEqual(1, _log.ReceivedCalls().Count());
    }

    [TestMethod]
    public void Poison_AHitThatLoweredNothing_StillPassesWithZeros()
    {
        TroopRoleChecks.Poison(_log, Key, new TroopRoleSnapshot { PoisonHits = 1, PoisonVictims = 1 });

        _log.Received(1).Pass(TroopRoleChecks.PoisonId, Key, "hits=1 blades=0 victims=1 ticks=0 health=0.0 max=0.0");
    }

    [TestMethod]
    public void Poison_ACultureThatIsNotEnglish_StillWritesAPointNotAComma()
    {
        var before = System.Threading.Thread.CurrentThread.CurrentCulture;
        try
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");

            TroopRoleChecks.Poison(_log, Key, Poisoned());
        }
        finally
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = before;
        }

        _log.Received(1).Pass(TroopRoleChecks.PoisonId, Key, "hits=41 blades=19 victims=33 ticks=120 health=355.3 max=1.5");
    }

    [TestMethod]
    public void AtMissionEnd_WritesThePoisonLineBesideTheOthers_WhenTheGateWasLive()
    {
        TroopRoleChecks.AtMissionEnd(_log, Key, live: true, Poisoned(), slot => "x");

        _log.Received(1).Pass(TroopRoleChecks.PoisonId, Key, Arg.Any<string>());
    }

    [TestMethod]
    public void AtMissionEnd_AClosedGate_WritesNoPoisonLine()
    {
        TroopRoleChecks.AtMissionEnd(_log, Key, live: false, Poisoned(), slot => "x");

        _log.DidNotReceiveWithAnyArgs().Skip(default!, default!, default!);
        _log.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
    }

    [TestMethod]
    public void Damage_TheBaneCount_EndsTheLineAfterDynamic()
    {
        TroopRoleChecks.Damage(_log, Key, new TroopRoleSnapshot { Calls = 40, Seconds = 12.3, Scaled = 10, Charge = 4, Bonus = 5, Weak = 1, Might = 3, Resist = 2, Dynamic = 1, Bane = 7 });

        _log.Received(1).Pass(TroopRoleChecks.DamageId, Key, "calls=40 seconds=12.3 scaled=10 charge=4 bonus=5 weak=1 might=3 resist=2 dynamic=1 bane=7 ram=0 mountweak=0");
    }

    [TestMethod]
    public void Telemetry_ABlowTheBaneChanged_CountsOnceInBaneAndOnceInScaled()
    {
        var telemetry = new TroopRoleTelemetry();

        telemetry.CountBlow(DamageRules.Bane, changed: true);
        telemetry.CountBlow(DamageRules.Bane | DamageRules.Might, changed: true);
        telemetry.CountBlow(DamageRules.None, changed: false);

        var s = telemetry.Snapshot();
        Assert.AreEqual(2, s.Bane);
        Assert.AreEqual(2, s.Scaled);
        Assert.AreEqual(1, s.Might);
    }

    [TestMethod]
    public void Telemetry_Reset_ClearsTheBaneCount()
    {
        var telemetry = new TroopRoleTelemetry();
        telemetry.CountBlow(DamageRules.Bane, changed: true);

        telemetry.Reset();

        Assert.AreEqual(0, telemetry.Snapshot().Bane);
    }

    [TestMethod]
    public void TheTrialFacts_CarryTheBaneAfterDynamic_AndThePoisonAfterAuraCharge()
    {
        var snapshot = new TroopRoleSnapshot { Calls = 5, Dynamic = 3, Bane = 9, AuraChargeBlows = 4, PoisonHits = 12, PoisonBlades = 7, PoisonHealth = 61.34 };

        var facts = RolesTrialRules.Facts(new RolesReading(true, snapshot), new RolesFight(1f, false, 1, 1, 1, 1, 0));

        StringAssert.Contains(facts, " dynamic=3 bane=9 knock=");
        StringAssert.Contains(facts, " aura_charge=4 poison_hits=12 poison_blades=7 poison_health=61.3 set_blows=0 rears=0 reach_knockbacks=0 ward_rolls=");
    }
}
