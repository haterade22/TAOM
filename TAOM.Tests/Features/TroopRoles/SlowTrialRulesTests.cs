using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// The arithmetic of the roles_slow probe (#1690): the four groups of the riders, the ratios, the validity rule and the text of each line. The game is the only proof of the speeds themselves.
/// </summary>
[TestClass]
public class SlowTrialRulesTests
{
    private static SlowRow Row(string phase = SlowTrialRules.LimiterOff, int group = 1, int alive = 15, double enemy = 80d, int lost = 0) =>
        new(phase, group, alive, lost, 11.2d, 0.8d, 0.04d, 9.5d, 10.25d, 12d, 25d, 38d, enemy);

    private static readonly SlowBraking GoodBrake = new(Fast: true, Kept: true, EnemyMin: 90d, Ms: 250);

    private static List<SlowRow> EightValidRows() =>
        new[] { SlowTrialRules.LimiterOff, SlowTrialRules.LimiterOn }.SelectMany(phase => Enumerable.Range(0, 4).Select(group => Row(phase, group))).ToList();

    // ---- the groups ----

    [TestMethod]
    public void TheGroups_AreFourOfFifteen_DealtOutInTurn_WithTheSlowsOfTheBrief()
    {
        CollectionAssert.AreEqual(new[] { 0, 20, 30, 50 }, SlowTrialRules.Percents.ToArray());
        Assert.AreEqual(60, SlowTrialRules.Percents.Count * SlowTrialRules.GroupSize);
        var groups = Enumerable.Range(0, 60).Select(SlowTrialRules.GroupOf).ToList();
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 0, 1 }, groups.Take(6).ToArray(), "each rank holds men of every group");
        Assert.IsTrue(groups.GroupBy(g => g).All(g => g.Count() == 15));
        Assert.AreEqual(50, SlowTrialRules.PercentOf(3));
        Assert.AreEqual(0, SlowTrialRules.PercentOf(0));
    }

    [TestMethod]
    public void TheSlowFactor_IsOneMinusThePercent_AndTheFreeGroupGetsNoWrite()
    {
        Assert.AreEqual(0.7f, SlowTrialRules.Factor(30), 1e-6f);
        Assert.AreEqual(0.5f, SlowTrialRules.Factor(50), 1e-6f);
        Assert.AreEqual(1f, SlowTrialRules.Factor(0), 1e-6f);
    }

    // ---- the numbers ----

    [TestMethod]
    public void TheRatio_IsTheCeilingOverTheFreeGroups_AndNanWhenThatIsNotAPositiveNumber()
    {
        Assert.AreEqual(0.7d, SlowTrialRules.Ratio(9.8d, 14d), 1e-9);
        Assert.IsTrue(double.IsNaN(SlowTrialRules.Ratio(9.8d, 0d)));
        Assert.IsTrue(double.IsNaN(SlowTrialRules.Ratio(9.8d, double.NaN)));
        Assert.IsTrue(double.IsNaN(SlowTrialRules.Ratio(double.NaN, 14d)));
    }

    [TestMethod]
    public void TheMeanTopAndPercentile_OfAList()
    {
        var values = Enumerable.Range(1, 20).Select(i => (double)i).ToList();

        Assert.AreEqual(10.5d, SlowTrialRules.Mean(values), 1e-9);
        Assert.AreEqual(20d, SlowTrialRules.Top(values), 1e-9);
        Assert.AreEqual(19d, SlowTrialRules.Percentile95(values), 1e-9);
        Assert.AreEqual(7d, SlowTrialRules.Percentile95(new[] { 7d }), 1e-9);
        Assert.AreEqual(3d, SlowTrialRules.Percentile95(new[] { 3d, 1d, 2d }), 1e-9, "unsorted input is sorted first");
    }

    [TestMethod]
    public void AnEmptyList_HasNoMeanTopOrPercentile()
    {
        Assert.IsTrue(double.IsNaN(SlowTrialRules.Mean(Array.Empty<double>())));
        Assert.IsTrue(double.IsNaN(SlowTrialRules.Top(Array.Empty<double>())));
        Assert.IsTrue(double.IsNaN(SlowTrialRules.Percentile95(Array.Empty<double>())));
    }

    [TestMethod]
    public void TheMarksAreDue_At2_4_And8Seconds_AndTheLastSecondStartsAtSeven()
    {
        CollectionAssert.AreEqual(new[] { 2f, 4f, 8f }, SlowTrialRules.Marks.ToArray());
        Assert.IsFalse(SlowTrialRules.MarkDue(1.99f, 0));
        Assert.IsTrue(SlowTrialRules.MarkDue(2f, 0));
        Assert.IsFalse(SlowTrialRules.MarkDue(3.9f, 1));
        Assert.IsTrue(SlowTrialRules.MarkDue(8.01f, 2));
        Assert.IsFalse(SlowTrialRules.MarkDue(float.NaN, 0));
        Assert.IsFalse(SlowTrialRules.InLastSecond(6.99f));
        Assert.IsTrue(SlowTrialRules.InLastSecond(7f));
    }

    // ---- the braking time ----

    [TestMethod]
    public void TheBrakingTarget_IsTheCeilingBeforeTheWriteTimesTheFactor_AndTheGroupMustGallopOverIt()
    {
        Assert.AreEqual(7.1d, SlowTrialRules.BrakeTarget(14.2d, 50), 1e-9);
        Assert.IsTrue(SlowTrialRules.BrakeFast(14d, 7.1d));
        Assert.IsFalse(SlowTrialRules.BrakeFast(7.4d, 7.1d), "at the new ceiling before the write there is no braking time");
        Assert.IsFalse(SlowTrialRules.BrakeFast(double.NaN, 7.1d));
    }

    [TestMethod]
    public void TheBrake_IsReached_WhenTheCeilingFellAndTheSpeedIsAtTheLiveOne()
    {
        Assert.IsTrue(SlowTrialRules.BrakeReached(14d, Reading(ceiling: 7d, speed: 7d), 50));
        Assert.IsTrue(SlowTrialRules.BrakeReached(14d, Reading(ceiling: 8.4d, speed: 8.5d), 50), "flat ground after a climb: the live ceiling is over the ceiling before times the factor");
        Assert.IsFalse(SlowTrialRules.BrakeReached(14d, Reading(ceiling: 7d, speed: 7.4d), 50), "more than 5 percent over it");
        Assert.IsFalse(SlowTrialRules.BrakeReached(14d, Reading(ceiling: 14d, speed: 14d), 50), "the write did not reach the ceiling");
        Assert.IsFalse(SlowTrialRules.BrakeReached(14d, Reading(ceiling: 7d, speed: double.NaN), 50), "a speed that is no number never reaches the ceiling");
        Assert.IsFalse(SlowTrialRules.BrakeReached(14d, Reading(ceiling: double.NaN, speed: 3d), 50));
    }

    [TestMethod]
    public void TheBrakingTime_IsTheMissionTimeAfterTheWrite_InWholeMilliseconds()
    {
        Assert.AreEqual(250, SlowTrialRules.BrakeMs(10f, 10.25f));
        Assert.AreEqual(0, SlowTrialRules.BrakeMs(10f, 10f));
    }

    // ---- the validity ----

    [TestMethod]
    public void ARow_IsValid_WithTenRidersAndTheEnemyOverFortyMetres()
    {
        Assert.IsTrue(SlowTrialRules.RowValid(Row(alive: 10, enemy: 40.01d)));
        Assert.IsFalse(SlowTrialRules.RowValid(Row(alive: 9)), "nine riders");
        Assert.IsFalse(SlowTrialRules.RowValid(Row(lost: 1)), "a mount whose stats were rebuilt is not slowed any more");
        Assert.IsFalse(SlowTrialRules.RowValid(Row(enemy: 40d)), "exactly 40 m is not over it");
        Assert.IsFalse(SlowTrialRules.RowValid(Row(enemy: double.NaN)), "no distance is no proof");
        Assert.IsFalse(SlowTrialRules.RowValid(Row(enemy: double.PositiveInfinity)), "nor is the infinity of a reading with no enemy");
        foreach (var empty in new[] { 0d, double.NaN })
        {
            Assert.IsFalse(SlowTrialRules.RowValid(Row() with { CeilingRatio = empty }), "no ceiling");
            Assert.IsFalse(SlowTrialRules.RowValid(Row() with { SpeedMean = empty }), "nobody gallops in the last second");
            Assert.IsFalse(SlowTrialRules.RowValid(Row() with { Moved8 = empty }), "nobody moved");
        }
    }

    [TestMethod]
    public void TheProblem_IsNullForEightValidRowsAndAReadBrake_AndNamesTheFirstThatIsNot()
    {
        Assert.IsNull(SlowTrialRules.FirstProblem(EightValidRows(), 60, GoodBrake));

        var few = EightValidRows();
        few.RemoveAt(7);
        StringAssert.StartsWith(SlowTrialRules.FirstProblem(few, 60, GoodBrake)!, "rows_missing");

        var thin = EightValidRows();
        thin[2] = Row(SlowTrialRules.LimiterOff, 2, alive: 4);
        StringAssert.StartsWith(SlowTrialRules.FirstProblem(thin, 60, GoodBrake)!, "row_invalid");
        StringAssert.Contains(SlowTrialRules.FirstProblem(thin, 60, GoodBrake)!, "limiter_off");

        var near = EightValidRows();
        near[5] = Row(SlowTrialRules.LimiterOn, 1, enemy: 12d);
        StringAssert.Contains(SlowTrialRules.FirstProblem(near, 60, GoodBrake)!, "limiter_on");

        var lost = EightValidRows();
        lost[6] = Row(SlowTrialRules.LimiterOn, 2, lost: 3);
        StringAssert.StartsWith(SlowTrialRules.FirstProblem(lost, 60, GoodBrake)!, "slow_lost phase=limiter_on group=2");

        StringAssert.StartsWith(SlowTrialRules.FirstProblem(EightValidRows(), 0, GoodBrake)!, "no_refresh");
        StringAssert.StartsWith(SlowTrialRules.FirstProblem(EightValidRows(), 60, GoodBrake with { EnemyMin = 30d })!, "brake_enemy_near");
        StringAssert.StartsWith(SlowTrialRules.FirstProblem(EightValidRows(), 60, GoodBrake with { EnemyMin = double.PositiveInfinity })!, "brake_enemy_near");
        StringAssert.StartsWith(SlowTrialRules.FirstProblem(EightValidRows(), 60, GoodBrake with { Fast = false })!, "brake_not_fast");
        StringAssert.StartsWith(SlowTrialRules.FirstProblem(EightValidRows(), 60, GoodBrake with { Kept = false })!, "brake_group_lost");
    }

    [TestMethod]
    public void TheBrakeGroup_IsKept_WithTenRidersAndNoMountThatLostItsSlow()
    {
        Assert.IsTrue(SlowTrialRules.BrakeKept(Reading(alive: 10)));
        Assert.IsFalse(SlowTrialRules.BrakeKept(Reading(alive: 9)));
        Assert.IsFalse(SlowTrialRules.BrakeKept(Reading(lost: 1)));
    }

    // ---- the text ----

    [TestMethod]
    public void TheRowLine_HoldsEveryMemberOfTheBrief_AndIsNoStepLine()
    {
        var line = SlowTrialRules.RowLine(Row(SlowTrialRules.LimiterOn, 2, 14, 61.234d));

        Assert.AreEqual(
            "[SeatTrial] slow_row phase=limiter_on group=2 percent=30 alive=14 lost=0 ceiling=11.20 ceiling_ratio=0.800 speed_start=0.04 speed_mean=9.50 speed_top=10.25 moved_2s=12.0 moved_4s=25.0 moved_8s=38.0 enemy_min=61.2", line);
        Assert.IsFalse(line.StartsWith("[SeatTrial] step=", StringComparison.Ordinal), "the runner reads only step lines");
    }

    [TestMethod]
    public void ANumberThatIsNoNumber_ReadsNanInTheLine()
    {
        var line = SlowTrialRules.RowLine(Row() with { SpeedMean = double.NaN, EnemyMin = double.PositiveInfinity });

        StringAssert.Contains(line, "speed_mean=nan");
        StringAssert.Contains(line, "enemy_min=nan");
    }

    [TestMethod]
    public void TheWriteLine_AndTheFailureOfAWriteThatReachedNoMount()
    {
        Assert.AreEqual("[SeatTrial] slow_write group=2 percent=30 written=15", SlowTrialRules.WriteLine(2, 30, 15));
        Assert.AreEqual("reason=not-written group=3", SlowTrialRules.NotWritten(3));
        Assert.AreEqual("[SeatTrial] slow_rest group=3 percent=50 ceiling=7.00 ceiling_ratio=0.500", SlowTrialRules.RestLine(3, 7d, 14d));
    }

    [TestMethod]
    public void TheBrakeLine_ReadsMillisecondsOrNone_AndTheRefreshLineCountMeanAndP95()
    {
        Assert.AreEqual("[SeatTrial] slow_brake percent=50 speed_before=10.20 target=7.10 ceiling=7.05 speed=7.30 alive=14 lost=0 brake_ms=250",
            SlowTrialRules.BrakeLine(50, 10.2d, 7.1d, Reading(alive: 14, ceiling: 7.05d, speed: 7.3d), 250));
        Assert.AreEqual("[SeatTrial] slow_brake percent=50 speed_before=10.20 target=7.10 ceiling=14.00 speed=14.00 alive=15 lost=1 brake_ms=none",
            SlowTrialRules.BrakeLine(50, 10.2d, 7.1d, Reading(ceiling: 14d, speed: 14d, lost: 1), null));

        var micros = Enumerable.Range(1, 20).Select(i => (double)i).ToList();
        Assert.AreEqual("[SeatTrial] slow_refresh count=20 mean_us=10.5 p95_us=19.0", SlowTrialRules.RefreshLine(micros));
        Assert.AreEqual("[SeatTrial] slow_refresh count=0 mean_us=nan p95_us=nan", SlowTrialRules.RefreshLine(Array.Empty<double>()));
    }

    [TestMethod]
    public void TheFacts_OfAValidMeasurement_CountTheRowsAndGiveTheDistancesAndTheRefresh()
    {
        var facts = SlowTrialRules.Facts(EightValidRows(), 60, 14.1234d, GoodBrake with { EnemyMin = 90.55d });

        Assert.AreEqual("rows=8 valid=8 enemy_min=80.0 brake_ms=250 refresh_count=60 refresh_p95_us=14.1", facts);
    }

    [TestMethod]
    public void TheFacts_GiveTheNearestEnemyOfTheBrakeToo()
    {
        var facts = SlowTrialRules.Facts(EightValidRows(), 60, 14d, GoodBrake with { EnemyMin = 25d });

        StringAssert.StartsWith(facts, "why=brake_enemy_near");
        StringAssert.Contains(facts, "enemy_min=25.0");
        StringAssert.Contains(SlowTrialRules.Facts(EightValidRows(), 60, 14d, GoodBrake with { EnemyMin = double.NaN }), "enemy_min=nan");
    }

    [TestMethod]
    public void TheFacts_OfAnInvalidMeasurement_StartWithTheProblem()
    {
        var rows = EightValidRows();
        rows[0] = Row(SlowTrialRules.LimiterOff, 0, alive: 3);

        var facts = SlowTrialRules.Facts(rows, 60, 14d, GoodBrake with { Ms = null });

        StringAssert.StartsWith(facts, "why=row_invalid");
        StringAssert.Contains(facts, "valid=7");
        StringAssert.Contains(facts, "brake_ms=none");
    }

    [TestMethod]
    public void ThePasses_IsTheAbsenceOfAProblem_AndNothingAboutTheSpeeds()
    {
        var slowerThanFree = EightValidRows().Select(r => r with { SpeedMean = 99d, CeilingRatio = 3d }).ToList();

        Assert.IsTrue(SlowTrialRules.Passes(slowerThanFree, 60, GoodBrake));
        Assert.IsFalse(SlowTrialRules.Passes(slowerThanFree, 0, GoodBrake));
    }

    [TestMethod]
    public void TheTimes_FitTheBudget()
    {
        var watch = SlowTrialRules.HoldSeconds + SlowTrialRules.RestSeconds + SlowTrialRules.StopSeconds + SlowTrialRules.ChargeSeconds * 2 + SlowTrialRules.BrakeLimitSeconds;
        Assert.IsTrue(SlowTrialRules.BudgetSeconds > SlowTrialRules.BattleWaitSeconds + SlowTrialRules.DeploySeconds + watch + 10f);
        Assert.AreEqual(8f, SlowTrialRules.ChargeSeconds);
    }

    // ---- the watch of one group ----

    private static SlowReading Reading(int alive = 15, double ceiling = 14d, double speed = 10d, double top = 11d, double moved = 0d, double enemy = 90d, int lost = 0) =>
        new(alive, ceiling, speed, top, moved, enemy, lost);

    [TestMethod]
    public void TheWatch_TakesTheMetresAtTheFirstReadingPastEachMark_AndKeepsThem()
    {
        var watch = new SlowWatch();
        watch.Add(Reading(moved: 5d), 1.9f);
        watch.Add(Reading(moved: 12d), 2.03f);
        watch.Add(Reading(moved: 13d), 2.07f);
        watch.Add(Reading(moved: 26d), 4.01f);
        watch.Add(Reading(moved: 39d), 8.02f);

        var row = watch.Row(SlowTrialRules.LimiterOff, 0, 14d);

        Assert.AreEqual(12d, row.Moved2);
        Assert.AreEqual(26d, row.Moved4);
        Assert.AreEqual(39d, row.Moved8);
    }

    [TestMethod]
    public void TheWatch_MeansTheLastSecondOnly_AndTakesItsTopSpeed()
    {
        var watch = new SlowWatch();
        watch.Add(Reading(speed: 1d, top: 50d), 3f);
        watch.Add(Reading(speed: 8d, top: 9d), 7.1f);
        watch.Add(Reading(speed: 10d, top: 12d), 7.6f);
        watch.Add(Reading(speed: 12d, top: 10d), 8f);

        var row = watch.Row(SlowTrialRules.LimiterOn, 2, 20d);

        Assert.AreEqual(1d, row.SpeedStart, "the first reading's speed");

        Assert.AreEqual(10d, row.SpeedMean, 1e-9);
        Assert.AreEqual(12d, row.SpeedTop, 1e-9);
        Assert.AreEqual(0.7d, row.CeilingRatio, 1e-9);
        Assert.AreEqual(14d, row.Ceiling, 1e-9);
        Assert.AreEqual(2, row.Group);
    }

    [TestMethod]
    public void TheWatch_CountsTheRidersOfTheLatestReading_AndTheNearestEnemyAndTheLostMountsOfTheWholeCharge()
    {
        var watch = new SlowWatch();
        watch.Add(Reading(alive: 15, enemy: 70d), 1f);
        watch.Add(Reading(alive: 13, enemy: 35d, lost: 2), 3f);
        watch.Add(Reading(alive: 11, enemy: 90d), 6f);

        var row = watch.Row(SlowTrialRules.LimiterOff, 0, 14d);

        Assert.AreEqual(11, row.Alive);
        Assert.AreEqual(2, row.Lost);
        Assert.AreEqual(35d, row.EnemyMin);
        Assert.IsFalse(SlowTrialRules.RowValid(row), "the enemy came within 40 m once");
    }

    [TestMethod]
    public void TheWatch_WithNoRiderInItsLastSecond_HasNoSpeed()
    {
        var watch = new SlowWatch();
        watch.Add(new SlowReading(0, double.NaN, double.NaN, double.NaN, double.NaN, 90d, 0), 8f);

        var row = watch.Row(SlowTrialRules.LimiterOff, 3, 14d);

        Assert.IsTrue(double.IsNaN(row.SpeedMean) && double.IsNaN(row.SpeedTop) && double.IsNaN(row.CeilingRatio));
        Assert.IsFalse(SlowTrialRules.RowValid(row));
    }

    [TestMethod]
    public void TheWatch_KeepsADistanceThatIsNoNumber_AndFailsTheRow()
    {
        var watch = new SlowWatch();
        watch.Add(Reading(enemy: double.NaN), 7.5f);
        watch.Add(Reading(enemy: 90d), 8f);

        var row = watch.Row(SlowTrialRules.LimiterOff, 3, 14d);

        Assert.IsTrue(double.IsNaN(row.EnemyMin));
        Assert.IsFalse(SlowTrialRules.RowValid(row));
    }

    [TestMethod]
    public void TheRidersNeeded_LeaveEachGroupTenRiders()
    {
        Assert.AreEqual(40, SlowTrialRules.RidersNeeded);
    }
}
