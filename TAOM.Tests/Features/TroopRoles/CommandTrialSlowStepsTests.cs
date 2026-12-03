using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.SeatOfSeeing.Trial;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.TroopRoles;
using TAOM.Tests.Features.SeatOfSeeing;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// The roles_slow probe of the command trial (#1690) against the stand-in: it holds, writes the slows once, charges with the limiter on, holds, charges with it off, slows the free group while it gallops, restores the limiter, and times the refresh.
/// It passes when the measurement is complete and valid, and whether the slow works is for the numbers to say. The game is the only proof of the speeds themselves.
/// </summary>
[TestClass]
public class CommandTrialSlowStepsTests
{
    private const float Frame = 1f / 30f;
    private const string Step = "roles_slow";

    private CommandTrialWorld _world = null!;
    private ListLogger _log = null!;
    private List<string> _finished = null!;

    [TestInitialize]
    public void Setup()
    {
        _world = new CommandTrialWorld();
        _log = new ListLogger();
        _finished = new List<string>();
    }

    private bool Run(params string[] steps)
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose(string.Join(",", steps), out var chosen, out var error), error);
        var script = new CommandTrialScript(_world, chosen, _log, _finished.Add);
        _world.Run(script, 600f, Frame);
        return script.IsDone;
    }

    private string Line() => _log.Lines.Single(l => l.StartsWith("[SeatTrial] step=" + Step + " ", StringComparison.Ordinal));

    private List<string> Lines(string kind) => _log.Lines.Where(l => l.Contains("[SeatTrial] " + kind + " ")).ToList();

    private static string Fact(string line, string key)
    {
        var match = Regex.Match(line, @"\b" + key + @"=(\S+)");
        Assert.IsTrue(match.Success, key + " is not in: " + line);
        return match.Groups[1].Value;
    }

    private static double Number(string line, string key) => double.Parse(Fact(line, key), CultureInfo.InvariantCulture);

    private string Row(string phase, int group) => Lines("slow_row").Single(l => l.Contains("phase=" + phase + " group=" + group + " "));

    // ---- a run that measured ----

    [TestMethod]
    public void TheRun_OnAFullFieldOfRiders_PassesWithEightRowsAndNoWriteOutsideTheMissionTick()
    {
        Assert.IsTrue(Run(Step));

        StringAssert.Contains(Line(), "result=PASS", Line());
        StringAssert.Contains(Line(), "rows=8 valid=8");
        CollectionAssert.AreEqual(new[] { "final" }, _finished);
        Assert.AreEqual(0, _world.WritesOutsideTheMissionTick.Count, string.Join(", ", _world.WritesOutsideTheMissionTick));
    }

    [TestMethod]
    public void TheRun_GivesOneLineForEachGroupAndPhase_TheBrakeAndTheRefresh()
    {
        Run(Step);

        var rows = Lines("slow_row");
        CollectionAssert.AreEqual(
            new[] { "limiter_on 0", "limiter_on 1", "limiter_on 2", "limiter_on 3", "limiter_off 0", "limiter_off 1", "limiter_off 2", "limiter_off 3" },
            rows.Select(l => Fact(l, "phase") + " " + Fact(l, "group")).ToArray());
        Assert.AreEqual(1, Lines("slow_brake").Count);
        var refresh = Lines("slow_refresh").Single();
        Assert.AreEqual(60d, Number(refresh, "count"));
    }

    [TestMethod]
    public void TheSlows_AreWrittenOnceEach_TheFreeGroupOnlyAtTheBrake_AndAfterTheTwoCharges()
    {
        Run(Step);

        CollectionAssert.AreEqual(new[] { (3, 50), (2, 30), (1, 20), (0, 50) }, _world.SlowWriteLog);
        CollectionAssert.AreEqual(new[] { "15", "15", "15", "15" }, Lines("slow_write").Select(l => Fact(l, "written")).ToArray());
        Assert.IsTrue(_world.SlowWriteTimes[3] > _world.SlowWriteTimes[2] + 2 * SlowTrialRules.ChargeSeconds + SlowTrialRules.StopSeconds, "the brake comes after both charges and the second hold");
        Assert.AreEqual(1, _world.SlowRefreshCalls);
    }

    [TestMethod]
    public void TheCeilingRatios_AreOneMinusThePercent_InBothPhases()
    {
        Run(Step);

        foreach (var phase in new[] { "limiter_off", "limiter_on" })
        {
            Assert.AreEqual(1d, Number(Row(phase, 0), "ceiling_ratio"), 0.001);
            Assert.AreEqual(0.8d, Number(Row(phase, 1), "ceiling_ratio"), 0.001);
            Assert.AreEqual(0.7d, Number(Row(phase, 2), "ceiling_ratio"), 0.001);
            Assert.AreEqual(0.5d, Number(Row(phase, 3), "ceiling_ratio"), 0.001);
        }
    }

    [TestMethod]
    public void TheCeilingsAtAStand_AreReadBeforeTheFirstCharge_AndGiveTheRatioWithoutTheSlope()
    {
        Run(Step);

        var rest = Lines("slow_rest");
        CollectionAssert.AreEqual(new[] { 1d, 0.8d, 0.7d, 0.5d }, rest.Select(l => Number(l, "ceiling_ratio")).ToArray());
        Assert.AreEqual(14d, Number(rest[0], "ceiling"));
        Assert.IsTrue(_log.Lines.ToList().FindIndex(l => l.Contains("slow_rest")) < _log.Lines.ToList().FindIndex(l => l.Contains("slow_row")));
    }

    [TestMethod]
    public void TheSpeedInTheLastSecond_ShowsTheCeilings_AndTheMetresGrowThroughTheMarks()
    {
        Run(Step);

        var free = Row("limiter_off", 0);
        Assert.AreEqual(14d, Number(free, "speed_mean"), 0.2);
        Assert.AreEqual(7d, Number(Row("limiter_off", 3), "speed_mean"), 0.2);
        Assert.IsTrue(Number(free, "moved_2s") < Number(free, "moved_4s") && Number(free, "moved_4s") < Number(free, "moved_8s"), free);
        Assert.AreEqual(0d, Number(free, "speed_start"), 0.3, "the charge starts from a stand");
        Assert.IsTrue(Number(free, "moved_8s") > Number(Row("limiter_off", 3), "moved_8s"), "the slowed group moved less");
    }

    [TestMethod]
    public void TheLimiter_IsOnForTheFirstCharge_FromTheFormedLine_AndOffForTheSecondAndTheBrake()
    {
        Run(Step);

        CollectionAssert.AreEqual(new[] { false, true }, _world.SlowLimiterCalls);
        var states = _world.SlowReadLimiter.Select(r => r.Limiter).ToList();
        var firstOff = states.IndexOf(false);
        Assert.IsTrue(firstOff > 0, "the first charge was read with the limiter on");
        Assert.IsFalse(states.Take(firstOff).Contains(false));
        Assert.IsFalse(states.Skip(firstOff).Contains(true), "the second charge and the brake are read with it off");
        Assert.IsTrue(_world.SlowLimiterOn, "the step puts it back");
    }

    [TestMethod]
    public void TheBrake_IsTheTimeFromTheWriteToTheSpeedAtTheNewCeiling()
    {
        _world.SlowBrakeDecel = 10f;

        Run(Step);

        var brake = Lines("slow_brake").Single();
        Assert.AreEqual(50d, Number(brake, "percent"));
        var ms = Number(brake, "brake_ms");
        var drop = Number(brake, "speed_before") - Number(brake, "target") * SlowTrialRules.CeilingMargin;
        Assert.AreEqual(drop / 10d * 1000d, ms, 120d, brake);
        StringAssert.Contains(Line(), "brake_ms=" + ms.ToString("F0", CultureInfo.InvariantCulture));
    }

    [TestMethod]
    public void TheBrake_OfAGroupThatNeverSlowsDown_ReadsNone_AndStillPasses()
    {
        _world.SlowBrakeDecel = 0.0001f;

        Run(Step);

        var brake = Lines("slow_brake").Single();
        StringAssert.Contains(brake, "brake_ms=none");
        StringAssert.Contains(brake, "ceiling=7.00", "the write arrived and the horses kept their speed");
        Assert.AreEqual(14d, Number(brake, "speed"), 0.2);
        StringAssert.Contains(Line(), "result=PASS");
    }

    [TestMethod]
    public void TheBrake_OfAWriteThatDoesNotReachTheCeiling_ReadsNoneBesideTheOldCeiling()
    {
        _world.SlowBrakeWriteHasNoEffect = true;

        Run(Step);

        StringAssert.Contains(Lines("slow_brake").Single(), "target=7.00 ceiling=14.00 speed=14.00 alive=15 lost=0 brake_ms=none");
        StringAssert.Contains(Line(), "result=PASS");
    }

    [TestMethod]
    public void AMountThatLosesItsSlowInTheBrake_FailsTheRun()
    {
        _world.SlowLostMountsAtTheBrake = 1;

        Run(Step);

        StringAssert.Contains(Line(), "result=FAIL");
        StringAssert.Contains(Line(), "why=brake_group_lost");
    }

    [TestMethod]
    public void TheBrake_ReadsTheLiveCeiling_SoAGroupThatLeavesAClimbStillHasATime()
    {
        _world.SlowSlopeAfterBrake = 1.2f;

        Run(Step);

        Assert.AreEqual((14d - 7d * 1.2d * SlowTrialRules.CeilingMargin) / 10d * 1000d, Number(Lines("slow_brake").Single(), "brake_ms"), 120d);
    }

    [TestMethod]
    public void ThePass_DoesNotDependOnTheSpeeds_ALimiterThatHidesEverySlowStillPasses()
    {
        _world.SlowLimiterCap = 5f;

        Run(Step);

        StringAssert.Contains(Line(), "result=PASS");
        Assert.AreEqual(14d, Number(Lines("slow_brake").Single(), "speed_before"), 0.2, "the brake starts from the free gallop, not from the limiter's speed");
        Assert.AreEqual(1d, Number(Row("limiter_on", 3), "speed_mean") / Number(Row("limiter_on", 0), "speed_mean"), 0.05, "the limiter evened the groups out");
    }

    // ---- a run that could not measure ----

    [TestMethod]
    public void TooFewRiders_FailsAtOnceWithTheirCount_AndTouchesNoLimiterOrMount()
    {
        _world.SlowRidersAvailable = 39;

        Run(Step);

        StringAssert.Contains(Line(), "result=FAIL");
        StringAssert.Contains(Line(), "reason=no-riders riders=39 needed=40");
        CollectionAssert.AreEqual(Array.Empty<bool>(), _world.SlowLimiterCalls);
        Assert.AreEqual(0, _world.SlowWriteLog.Count);
    }

    [TestMethod]
    public void AWriteThatReachesNoMount_FailsTheRunAndNamesTheGroup()
    {
        _world.SlowAlivePerGroup = 0;

        Run(Step);

        StringAssert.Contains(Line(), "result=FAIL");
        StringAssert.Contains(Line(), "reason=not-written group=1");
        CollectionAssert.AreEqual(Array.Empty<bool>(), _world.SlowLimiterCalls);
    }

    [TestMethod]
    public void AMountThatLostItsSlow_FailsTheRun_BecauseItsRowWouldReadLikeAWriteWithNoEffect()
    {
        _world.SlowLostMounts = 1;

        Run(Step);

        StringAssert.Contains(Line(), "result=FAIL");
        StringAssert.Contains(Line(), "why=slow_lost phase=limiter_on group=2");
    }

    [TestMethod]
    public void AGroupThatIsAlreadyAtItsNewCeiling_HasNoBrakingTime_AndFailsTheRun()
    {
        _world.SlowAcceleration = 0.8f;

        Run(Step);

        StringAssert.Contains(Line(), "result=FAIL");
        StringAssert.Contains(Line(), "why=brake_not_fast");
    }

    [TestMethod]
    public void NineRidersAliveInAGroup_FailTheRunWithTheFirstRowThatIsInvalid()
    {
        _world.SlowAlivePerGroup = 9;

        Run(Step);

        StringAssert.Contains(Line(), "result=FAIL");
        StringAssert.Contains(Line(), "why=row_invalid phase=limiter_on group=0");
    }

    [TestMethod]
    public void AnEnemyWithin40Metres_FailsTheRun()
    {
        _world.SlowEnemyMetres = 35f;

        Run(Step);

        StringAssert.Contains(Line(), "result=FAIL");
        StringAssert.Contains(Line(), "why=row_invalid");
        StringAssert.Contains(Line(), "enemy_min=35.0");
    }

    [TestMethod]
    public void AReadThatThrowsInTheChargeWithoutTheLimiter_PutsItBack_AndEndsTheRunAsAFailedScript()
    {
        _world.SlowReadThrowsAfterOffReads = 10;

        Assert.IsTrue(Run(Step));

        CollectionAssert.AreEqual(new[] { false, true }, _world.SlowLimiterCalls, "off for the charge, back on when the step unwinds");
        Assert.IsTrue(_world.SlowLimiterOn);
        CollectionAssert.AreEqual(new[] { "script_failed" }, _finished);
        Assert.IsTrue(_log.Lines.Any(l => l.Contains("the script failed in step roles_slow")));
    }

    // ---- the table ----

    [TestMethod]
    public void TheRow_IsKnown_HasAHandler_AndRunsAloneOrBesideEnter()
    {
        CollectionAssert.Contains(CommandTrialScript.HandlerNames.ToList(), RolesTrialRows.Slow);
        Assert.AreEqual(Step, RolesTrialRows.Slow);
        Assert.IsTrue(SeatTrialSteps.TryChoose("enter," + Step, out _, out _));
        Assert.IsFalse(SeatTrialSteps.TryChoose(Step + ",roles_screen", out _, out var error), "two roles steps never share a battle");
        StringAssert.Contains(error, "roles_slow");
        Assert.IsFalse(SeatTrialSteps.TryChoose(Step + ",stamina_gate", out _, out _));
        Assert.AreEqual(SlowTrialRules.BudgetSeconds, SeatTrialSteps.Known.Single(s => s.Name == Step).BudgetSeconds);
    }

    [TestMethod]
    public void TheArmies_AreTheScreenStepsRidersAndItsAiSide_WithItsSwappedCultures()
    {
        foreach (var steps in new[] { Step, "enter," + Step, " Roles_Slow " })
        {
            Assert.AreSame(SeatTrialRoster.ScreenPlayer, SeatTrialRoster.PlayerFor(steps), steps);
            Assert.AreSame(SeatTrialRoster.ScreenEnemy, SeatTrialRoster.EnemyFor(steps), steps);
            Assert.AreEqual(SeatTrialRoster.PlayerCultureFor("roles_screen"), SeatTrialRoster.PlayerCultureFor(steps), steps);
            Assert.AreEqual(SeatTrialRoster.EnemyCultureFor("roles_screen"), SeatTrialRoster.EnemyCultureFor(steps), steps);
        }

        Assert.AreEqual(SlowTrialRules.Percents.Count * SlowTrialRules.GroupSize, SeatTrialRoster.ScreenPlayer.Sum(g => g.Count));
    }

    [TestMethod]
    public void TheOtherRolesSteps_AreNotTheSlowProbe()
    {
        Assert.IsFalse(RolesTrialRows.SlowNamedIn("roles_screen"));
        Assert.IsFalse(RolesTrialRows.SlowNamedIn(null));
        Assert.IsTrue(RolesTrialRows.SlowNamedIn(" Roles_Slow,enter"));
        Assert.IsTrue(RolesTrialRows.ScreenArmiesNamedIn("roles_screen") && RolesTrialRows.ScreenArmiesNamedIn("roles_slow"));
        Assert.IsFalse(RolesTrialRows.ScreenArmiesNamedIn("roles_spears"));
    }
}
