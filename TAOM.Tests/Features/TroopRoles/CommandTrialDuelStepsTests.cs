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
/// The roles_duel step of the command trial (#1670) against the stand-in: troop A against troop B, both sides charged, the hero moved aside, watched until a side has no fighting man
/// or the limit, and one line with the numbers. It passes whenever it measured; it fails only when it could not (no battle, no armies, no duel armed, the roles off). The game is the only proof of the numbers.
/// </summary>
[TestClass]
public class CommandTrialDuelStepsTests
{
    private const float Frame = 1f / 30f;
    private const string Step = "roles_duel";

    private CommandTrialWorld _world = null!;
    private ListLogger _log = null!;
    private List<string> _finished = null!;
    private float _frame = Frame;

    [TestInitialize]
    public void Setup()
    {
        _world = new CommandTrialWorld();
        _log = new ListLogger();
        _finished = new List<string>();
    }

    private void Run(params string[] steps)
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose(string.Join(",", steps), out var chosen, out var error), error);
        var script = new CommandTrialScript(_world, chosen, _log, _finished.Add);
        _world.Run(script, 600f, _frame);
        Assert.IsTrue(script.IsDone, "the run ended");
    }

    private string Line(string step = Step) =>
        _log.Lines.Single(l => l.StartsWith("[SeatTrial] step=" + step + " ", StringComparison.Ordinal));

    private static string Fact(string line, string key)
    {
        var match = Regex.Match(line, @"(?:^| )" + key + @"=(\S+)");
        Assert.IsTrue(match.Success, key + " is not in: " + line);
        return match.Groups[1].Value;
    }

    private static float Number(string line, string key) => float.Parse(Fact(line, key), CultureInfo.InvariantCulture);

    // ---- a duel that ran ----

    [TestMethod]
    public void TheDuel_OnAWorkingBuild_Passes_AndEndsAtTheWipe()
    {
        Run(Step);

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        Assert.AreEqual("a", Fact(line, "winner"));
        Assert.AreEqual("wipe", Fact(line, "ended"));
        Assert.AreEqual("0", Fact(line, "b_left"));
        Assert.IsTrue(Number(line, "real_s") >= 25f && Number(line, "real_s") < 27.5f, "B loses four percent a second: " + line);
        CollectionAssert.AreEqual(new[] { "final" }, _finished);
        Assert.AreEqual(1, _log.Lines.Count(l => l.Contains("step=" + Step)), "one line for the step");
    }

    [TestMethod]
    public void TheStep_AlsoRunsBesideEnter()
    {
        _frame = 1f / 60f;

        Run("enter", Step);

        StringAssert.Contains(Line(), "result=PASS");
        StringAssert.Contains(Line("enter"), "result=PASS");
        CollectionAssert.AreEqual(new[] { "final" }, _finished);
    }

    [TestMethod]
    public void ThePassLine_NamesTheIdsCountsAndSide_AndTheWholeMeasurement()
    {
        Run(Step);

        var line = Line();
        StringAssert.StartsWith(line, "[SeatTrial] step=roles_duel result=PASS a=troop_a b=troop_b a_side=player a_order=charge a_culture=troop_a_culture b_culture=troop_b_culture winner=");
        Assert.AreEqual("30", Fact(line, "a_count"));
        Assert.AreEqual("30", Fact(line, "a_start"));
        Assert.AreEqual("30", Fact(line, "b_start"));
        Assert.AreEqual(2700f, Number(line, "a_hp_start") * 0.9f, 0.5f, "the full health of the side at the start");
        Assert.IsTrue(Number(line, "a_hits") > 0, line);
        Assert.IsTrue(Number(line, "b_blocked") > 0, line);
        Assert.AreEqual(Fact(line, "a_dmg"), Fact(line, "b_taken"));
        Assert.AreEqual("80.0", Fact(line, "hero_moved"));
        Assert.AreEqual("true", Fact(line, "live"));
        Assert.IsTrue(Number(line, "mission_s") > 0f, line);
    }

    [TestMethod]
    public void ASwappedDuel_ReadsEachTroopOnItsOwnSide_AndSaysAStoodWithTheEnemy()
    {
        _world.DuelArmiesValue = new DuelArmies("troop_a", 30, "troop_b", 20, false);

        Run(Step);

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        Assert.AreEqual("enemy", Fact(line, "a_side"));
        Assert.AreEqual("30", Fact(line, "a_start"));
        Assert.AreEqual("20", Fact(line, "b_start"));
        Assert.AreEqual("a", Fact(line, "winner"), "B, now on the player's side, still loses four percent a second");
    }

    [TestMethod]
    public void TheWatch_EndsAtTheLimit_WhenNeitherSideFalls_WithNoWinner()
    {
        _world.DuelALostPerSecond = 0f;
        _world.DuelBLostPerSecond = 0f;

        Run(Step);

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        Assert.AreEqual("none", Fact(line, "winner"));
        Assert.AreEqual("limit", Fact(line, "ended"));
        Assert.IsTrue(Number(line, "real_s") >= DuelTrialRules.WatchLimitSeconds && Number(line, "real_s") < DuelTrialRules.WatchLimitSeconds + 2f, line);
    }

    [TestMethod]
    public void TheWatch_EndsWhenEveryManOfASideRuns_AsARout()
    {
        _world.DuelALostPerSecond = 0f;
        _world.DuelBLostPerSecond = 0f;
        _world.DuelBFleeingPerSecond = 0.05f;

        Run(Step);

        var line = Line();
        Assert.AreEqual("rout", Fact(line, "ended"));
        Assert.AreEqual("a", Fact(line, "winner"));
        Assert.AreEqual("30", Fact(line, "b_left"), "a running man is still on the field");
        Assert.AreEqual("30", Fact(line, "b_fleeing"));
        Assert.IsTrue(Number(line, "real_s") < 22f, line);
    }

    [TestMethod]
    public void TheStep_ArmsAndHolds_ThenRestartsTheTally_MovesTheHero_AndCharges_EachOnceBeforeTheWatch()
    {
        Run(Step);

        var beforeTheWatch = _world.DuelOrder.TakeWhile(o => o != "restart").ToList();
        CollectionAssert.AreEqual(new[] { "pace", "arm", "hold" }, beforeTheWatch.Take(3).ToList());
        Assert.IsTrue(beforeTheWatch.Skip(2).All(o => o == "hold"), string.Join(",", _world.DuelOrder));
        var afterTheHolds = _world.DuelOrder.Skip(beforeTheWatch.Count).ToList();
        CollectionAssert.AreEqual(new[] { "restart", "aside", "charge" }, afterTheHolds.Take(3).ToList());
        Assert.IsTrue(afterTheHolds.Skip(3).All(o => o == "charge"), string.Join(",", _world.DuelOrder));
        Assert.AreEqual(1, _world.DuelRestarts);
        Assert.AreEqual(0, _world.ChargeOrders, "the duel charges both sides through its own order, not the player's side alone");
    }

    [TestMethod]
    public void TheHold_ComesAtTheBattlesFirstTick_SoNeitherSideMovesBeforeTheCharge()
    {
        Run(Step);

        var line = Line();
        Assert.AreEqual(_world.DeploymentFinishedAt, _world.DuelHeldAt, "no formation is under AI between the battle's start and the charge");
        Assert.AreEqual("0.0", Fact(line, "a_moved"));
        Assert.AreEqual("0.0", Fact(line, "b_moved"));
        Assert.AreEqual("100.0", Fact(line, "gap"));
    }

    [TestMethod]
    public void TheHold_IsGivenAgainOnceASecondThroughTheDeployWait_AndNeverAfterTheCharge()
    {
        Run(Step);

        var holdTimes = _world.DuelHoldTimes;
        var expected = (int)(DuelTrialRules.DeploySeconds / DuelTrialRules.ReadEverySeconds);
        Assert.IsTrue(holdTimes.Count >= expected, "the first hold, then one a second while the 4 s wait runs: " + string.Join(",", holdTimes));
        for (var i = 1; i < holdTimes.Count; i++)
            Assert.IsTrue(holdTimes[i] - holdTimes[i - 1] >= DuelTrialRules.ReadEverySeconds - 0.05f, "hold " + i);
        Assert.IsTrue(holdTimes.Last() < _world.DuelChargedAt, "no hold once the charge is given");
    }

    [TestMethod]
    public void TheCharge_IsGivenAgainAtEachReadOfTheWatch()
    {
        _world.DuelALostPerSecond = 0f;
        _world.DuelBLostPerSecond = 0f;

        Run(Step);

        var reads = _world.DuelReadTimes.Count;
        Assert.AreEqual((reads - 4) / 2, _world.DuelCharges, "two reads at the battle's start, two at the charge, then two a second; the last read ends the watch and charges nothing");
    }

    [TestMethod]
    public void TheStep_ReadsAndWritesOnlyInTheMissionTick()
    {
        Run(Step);

        Assert.AreEqual(0, _world.DuelReadsOutsideTheMissionTick);
        Assert.AreEqual(0, _world.RolesReadsOutsideTheMissionTick);
        Assert.AreEqual(0, _world.WritesOutsideTheMissionTick.Count, string.Join(", ", _world.WritesOutsideTheMissionTick));
    }

    [TestMethod]
    public void TheStep_ReadsTheSidesOnceASecond_NotOnEveryFrame()
    {
        _world.DuelALostPerSecond = 0f;
        _world.DuelBLostPerSecond = 0f;

        Run(Step);

        var times = _world.DuelReadTimes;
        Assert.IsTrue(times.Count > 200 && times.Count < 400, "two sides, once a second, for the 150 s watch: " + times.Count);
        for (var i = 2; i < times.Count; i += 2)
            Assert.IsTrue(times[i] - times[i - 2] >= DuelTrialRules.ReadEverySeconds - 0.05f, "read " + i);
    }

    [TestMethod]
    public void AHeroThatCouldNotBeFound_IsWrittenNan_AndTheDuelStillPasses()
    {
        _world.HeroAsideMeters = float.NaN;

        Run(Step);

        StringAssert.Contains(Line(), "result=PASS");
        Assert.AreEqual("nan", Fact(Line(), "hero_moved"));
    }

    // ---- a mission that runs faster than the wall clock (#1678) ----

    [TestMethod]
    public void ThePace_IsSetOnce_InTheMissionTick_BeforeTheHold()
    {
        Run(Step);

        Assert.AreEqual(1, _world.DuelPaceSets);
        Assert.AreEqual(0, _world.WritesOutsideTheMissionTick.Count, string.Join(", ", _world.WritesOutsideTheMissionTick));
        StringAssert.Contains(Line(), " step_ms=0.0 drawn=true ");
        var order = _world.DuelOrder;
        Assert.IsTrue(order.IndexOf("pace") >= 0 && order.IndexOf("pace") < order.IndexOf("hold"), "the pace comes before the first hold: " + string.Join(",", order));
        Assert.AreEqual(1, order.Count(o => o == "pace"));
    }

    [TestMethod]
    public void AMissionClockThatReadsNan_EndsTheWatchAtItsFirstRead_AndTheLineStillPasses()
    {
        _world.DuelClockLostAtTheCharge = true;

        Run(Step);

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        Assert.AreEqual("nan", Fact(line, "mission_s"));
        Assert.IsTrue(Number(line, "real_s") < 2f, "a clock that is no number ends the watch, it does not wait for the 300 s budget: " + line);
    }

    [TestMethod]
    public void AFastMission_IsTimedByTheMissionsClock_AndTheLineSaysBothClocksAndThePace()
    {
        _world.DuelPaceValue = new DuelPace(1f / 60f, false);
        _world.DuelMissionRate = 4f;
        _world.DuelALostPerSecond = 0f;
        _world.DuelBLostPerSecond = 0f;

        Run(Step);

        var line = Line();
        Assert.AreEqual("limit", Fact(line, "ended"));
        Assert.IsTrue(Number(line, "mission_s") >= DuelTrialRules.WatchLimitSeconds && Number(line, "mission_s") < DuelTrialRules.WatchLimitSeconds + 2f, line);
        Assert.AreEqual(Number(line, "mission_s") / 4f, Number(line, "real_s"), 0.2f, line);
        Assert.AreEqual("16.7", Fact(line, "step_ms"));
        Assert.AreEqual("false", Fact(line, "drawn"));
        var times = _world.DuelReadTimes;
        for (var i = 6; i < times.Count; i += 2)
            Assert.AreEqual(DuelTrialRules.ReadEverySeconds, times[i] - times[i - 2], 0.25f, "a read for each mission second, read " + i);
        Assert.IsTrue(_world.DuelChargedAt - _world.DuelHeldAt!.Value >= DuelTrialRules.DeploySeconds, "the deploy wait is mission time too");
    }

    // ---- what it cannot measure ----

    [TestMethod]
    public void NoDuelArmed_FailsTheStep_AndOrdersNothing()
    {
        _world.DuelArmiesValue = null;

        Run(Step);

        StringAssert.Contains(Line(), "result=FAIL why=no_duel");
        Assert.AreEqual(0, _world.DuelCharges);
        Assert.AreEqual(0, _world.HeroAsideMoves);
        CollectionAssert.AreEqual(new[] { "final" }, _finished);
    }

    [TestMethod]
    public void ASideWithNobody_FailsTheStep_AndOrdersNothing()
    {
        _world.DuelArmiesValue = new DuelArmies("troop_a", 30, "troop_b", 0, true);

        Run(Step);

        StringAssert.Contains(Line(), "result=FAIL reason=no-armies a_start=30 b_start=0");
        Assert.AreEqual(0, _world.DuelCharges);
    }

    [TestMethod]
    public void TheRolesOff_FailsTheStep_AndStillWritesEveryNumber()
    {
        _world.RolesLive = false;

        Run(Step);

        var line = Line();
        StringAssert.Contains(line, "result=FAIL why=live a=troop_a");
        Assert.AreEqual("a", Fact(line, "winner"));
        Assert.IsTrue(Number(line, "a_hits") > 0, line);
    }

    [TestMethod]
    public void TheRow_HasAHandler()
    {
        CollectionAssert.Contains(CommandTrialScript.HandlerNames.ToList(), RolesTrialRows.Duel);
    }
}
