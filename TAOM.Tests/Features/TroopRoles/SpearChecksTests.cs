using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The check line and the counters of the two spear traits (#1652 slice 10) and their facts in the roles battle's verdict. The line is plain numbers in, so
// its pass shape and its skip are pinned with a fake outcome log; the five counts are one Interlocked add each, so the telemetry needs no engine. The
// manifest the main session writes reads these exact detail strings.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SpearChecksTests
{
    private const string Key = "m7";

    private IOutcomeLog _log = null!;

    [TestInitialize]
    public void Setup() => _log = Substitute.For<IOutcomeLog>();

    private static TroopRoleSnapshot Spears() => new TroopRoleSnapshot
    {
        SetBlows = 12,
        RearRolls = 40,
        Rears = 9,
        ReachThrusts = 25,
        ReachAsks = 22,
        ReachKnockbacks = 31,
        NonTipBlows = 7,
    };

    [TestMethod]
    public void Id_IsAValidOutcomeId()
    {
        StringAssert.Matches(TroopRoleChecks.SpearId, new Regex("^[a-z0-9]+(\\.[a-z0-9-]+)+$"));
        Assert.AreEqual("taom.troop-roles.spear", TroopRoleChecks.SpearId);
    }

    [TestMethod]
    public void Spear_SetBlowsAndReachKnockbacks_Pass_WithAllSevenFacts()
    {
        TroopRoleChecks.Spear(_log, Key, Spears());

        _log.Received(1).Pass(TroopRoleChecks.SpearId, Key, "set_blows=12 rear_rolls=40 rears=9 reach_thrusts=25 reach_asks=22 reach_knockbacks=31 nontip_blows=7 ai_braces=0 ai_screens=0");
        Assert.AreEqual(1, _log.ReceivedCalls().Count());
    }

    [DataTestMethod]
    [DataRow("set_blows")]
    [DataRow("reach_knockbacks")]
    public void Spear_EitherFiredCountAlone_IsEnoughToPass(string only)
    {
        var s = new TroopRoleSnapshot
        {
            SetBlows = only == "set_blows" ? 1 : 0,
            ReachKnockbacks = only == "reach_knockbacks" ? 1 : 0,
        };

        TroopRoleChecks.Spear(_log, Key, s);

        _log.Received(1).Pass(TroopRoleChecks.SpearId, Key, Arg.Is<string>(d => d.Contains(only + "=1")));
        Assert.AreEqual(1, _log.ReceivedCalls().Count());
    }

    [TestMethod]
    public void Spear_NothingHappened_SkipsWithNoSpearBlows_AndEveryCountZero()
    {
        TroopRoleChecks.Spear(_log, Key, new TroopRoleSnapshot());

        _log.Received(1).Skip(TroopRoleChecks.SpearId, Key, "reason=no-spear-blows set_blows=0 rear_rolls=0 rears=0 reach_thrusts=0 reach_asks=0 reach_knockbacks=0 nontip_blows=0 ai_braces=0 ai_screens=0");
        Assert.AreEqual(1, _log.ReceivedCalls().Count());
    }

    [DataTestMethod]
    [DataRow(3L, 0L)]
    [DataRow(0L, 5L)]
    [DataRow(3L, 5L)]
    public void Spear_ThrustsOrAsksButNothingFired_SkipsWithNoneFired_AndKeepsTheCounts(long thrusts, long asks)
    {
        var s = new TroopRoleSnapshot { ReachThrusts = thrusts, ReachAsks = asks, NonTipBlows = 2, RearRolls = 4 };

        TroopRoleChecks.Spear(_log, Key, s);

        _log.Received(1).Skip(TroopRoleChecks.SpearId, Key, $"reason=none-fired set_blows=0 rear_rolls=4 rears=0 reach_thrusts={thrusts} reach_asks={asks} reach_knockbacks=0 nontip_blows=2 ai_braces=0 ai_screens=0");
        Assert.AreEqual(1, _log.ReceivedCalls().Count());
    }

    [TestMethod]
    public void Spear_OnlyRearsAndNonTipBlows_NoLongerPass()
    {
        TroopRoleChecks.Spear(_log, Key, new TroopRoleSnapshot { RearRolls = 6, Rears = 2, NonTipBlows = 9 });

        _log.DidNotReceive().Pass(TroopRoleChecks.SpearId, Arg.Any<string>(), Arg.Any<string>());
        _log.Received(1).Skip(TroopRoleChecks.SpearId, Key, Arg.Is<string>(d => d.StartsWith("reason=no-spear-blows ")));
    }

    [TestMethod]
    public void Spear_PassAndSkipDetails_MatchTheManifestRegexes()
    {
        const string pass = @"^set_blows=[0-9]+ rear_rolls=[0-9]+ rears=[0-9]+ reach_thrusts=[0-9]+ reach_asks=[0-9]+ reach_knockbacks=[0-9]+ nontip_blows=[0-9]+ ai_braces=[0-9]+ ai_screens=[0-9]+$";
        const string skip = @"^reason=(no-spear-blows|none-fired) set_blows=[0-9]+ rear_rolls=[0-9]+ rears=[0-9]+ reach_thrusts=[0-9]+ reach_asks=[0-9]+ reach_knockbacks=[0-9]+ nontip_blows=[0-9]+ ai_braces=[0-9]+ ai_screens=[0-9]+$";
        var details = new System.Collections.Generic.List<(string kind, string detail)>();
        var log = Substitute.For<IOutcomeLog>();
        log.When(l => l.Pass(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())).Do(c => details.Add(("pass", (string)c[2])));
        log.When(l => l.Skip(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())).Do(c => details.Add(("skip", (string)c[2])));

        TroopRoleChecks.Spear(log, Key, Spears());
        TroopRoleChecks.Spear(log, Key, new TroopRoleSnapshot());
        TroopRoleChecks.Spear(log, Key, new TroopRoleSnapshot { ReachThrusts = 4 });

        Assert.AreEqual(3, details.Count);
        foreach (var (kind, detail) in details)
            StringAssert.Matches(detail, new Regex(kind == "pass" ? pass : skip));
    }

    [TestMethod]
    public void AtMissionEnd_WritesTheSpearLine_AfterThePoisonLine_WhenTheGateWasLive()
    {
        TroopRoleChecks.AtMissionEnd(_log, Key, live: true, Spears(), slot => "x");

        var calls = _log.ReceivedCalls().Select(c => (string)c.GetArguments()[0]!).ToList();
        Assert.IsTrue(calls.Contains(TroopRoleChecks.PoisonId));
        Assert.AreEqual(calls.IndexOf(TroopRoleChecks.PoisonId) + 1, calls.IndexOf(TroopRoleChecks.SpearId));
        _log.Received(1).Pass(TroopRoleChecks.SpearId, Key, "set_blows=12 rear_rolls=40 rears=9 reach_thrusts=25 reach_asks=22 reach_knockbacks=31 nontip_blows=7 ai_braces=0 ai_screens=0");
    }

    [TestMethod]
    public void AtMissionEnd_AClosedGate_WritesNoSpearLine()
    {
        TroopRoleChecks.AtMissionEnd(_log, Key, live: false, Spears(), slot => "x");

        _log.DidNotReceive().Pass(TroopRoleChecks.SpearId, Arg.Any<string>(), Arg.Any<string>());
        _log.DidNotReceive().Skip(TroopRoleChecks.SpearId, Arg.Any<string>(), Arg.Any<string>());
    }

    // ---- the counters ----

    [TestMethod]
    public void Telemetry_CountsTheBlowsASpearRuleChanged_AndTheRearAndReachCounts()
    {
        var telemetry = new TroopRoleTelemetry();

        telemetry.CountBlow(DamageRules.SetSpear, changed: true);
        telemetry.CountBlow(DamageRules.SetSpear | DamageRules.NonTip, changed: true);
        telemetry.CountBlow(DamageRules.NonTip, changed: true);
        telemetry.CountRearRoll(rears: true);
        telemetry.CountRearRoll(rears: false);
        telemetry.CountRearRoll(rears: false);
        telemetry.CountReachKnockback();
        telemetry.CountReachThrust();
        telemetry.CountReachThrust();
        telemetry.CountReachAsk();

        var s = telemetry.Snapshot();
        Assert.AreEqual(2, s.ReachThrusts);
        Assert.AreEqual(1, s.ReachAsks);
        Assert.AreEqual(2, s.SetBlows);
        Assert.AreEqual(2, s.NonTipBlows);
        Assert.AreEqual(3, s.RearRolls);
        Assert.AreEqual(1, s.Rears);
        Assert.AreEqual(1, s.ReachKnockbacks);
    }

    [TestMethod]
    public void Telemetry_ABlowNoSpearRuleChanged_CountsNone()
    {
        var telemetry = new TroopRoleTelemetry();

        telemetry.CountBlow(DamageRules.Might | DamageRules.Bane, changed: true);

        var s = telemetry.Snapshot();
        Assert.AreEqual(0, s.SetBlows + s.NonTipBlows + s.RearRolls + s.Rears + s.ReachKnockbacks + s.ReachThrusts + s.ReachAsks);
    }

    [TestMethod]
    public void Telemetry_Reset_ClearsTheSevenCounts()
    {
        var telemetry = new TroopRoleTelemetry();
        telemetry.CountBlow(DamageRules.SetSpear | DamageRules.NonTip, changed: true);
        telemetry.CountRearRoll(rears: true);
        telemetry.CountReachKnockback();
        telemetry.CountReachThrust();
        telemetry.CountReachAsk();

        telemetry.Reset();

        var s = telemetry.Snapshot();
        Assert.AreEqual(0, s.SetBlows + s.NonTipBlows + s.RearRolls + s.Rears + s.ReachKnockbacks + s.ReachThrusts + s.ReachAsks);
    }

    // ---- the roles battle's facts ----

    [TestMethod]
    public void Facts_CarryTheThreeSpearFacts_RightAfterPoisonHealth()
    {
        var facts = RolesTrialRules.Facts(new RolesReading(true, Spears()), new RolesFight(0f, false, 0, 0, 0, 0, 0));

        StringAssert.Contains(facts, " poison_health=0.0 set_blows=12 rears=9 reach_knockbacks=31 ward_rolls=");
        Assert.IsFalse(facts.Contains("nontip_blows"), "the verdict line carries the three the brief names");
        Assert.IsFalse(facts.Contains("rear_rolls"), "the verdict line carries the three the brief names");
    }
}
