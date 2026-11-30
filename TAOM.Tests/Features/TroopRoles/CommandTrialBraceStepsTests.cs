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
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// The brace probe step of the command trial (#1652 slice 10) against the stand-in. It reports an experiment: it passes when the probe ran, whatever the brace counts are,
/// and fails with the reason when it could not run. The game is the only proof of the counts themselves.
/// </summary>
[TestClass]
public class CommandTrialBraceStepsTests
{
    private const float Frame = 1f / 30f;
    private const string Step = "brace_probe";
    private const string SpearStep = "brace_probe_spear";

    private CommandTrialWorld _world = null!;
    private ListLogger _log = null!;
    private List<string> _finished = null!;
    private float _frame = Frame;

    [TestInitialize]
    public void Setup()
    {
        _world = new CommandTrialWorld { RolesArmy = 40, EnemyArmy = 40 };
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
        var match = Regex.Match(line, @"\b" + key + @"=(\S+)");
        Assert.IsTrue(match.Success, key + " is not in: " + line);
        return match.Groups[1].Value;
    }

    private static float Number(string line, string key) => float.Parse(Fact(line, key), CultureInfo.InvariantCulture);

    private void AssertPasses()
    {
        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
    }

    private void AssertFails(params string[] mentions)
    {
        var line = Line();
        StringAssert.Contains(line, "result=FAIL", line);
        foreach (var mention in mentions)
            StringAssert.Contains(line, mention, line);
    }

    private List<string> ProbeLines() => _log.Lines.Where(l => l.Contains("[BraceProbe]")).ToList();

    // ---- a probe that ran ----

    [TestMethod]
    public void TheProbe_OnAWorkingBattle_Passes()
    {
        Run(Step);

        AssertPasses();
        CollectionAssert.AreEqual(new[] { "final" }, _finished);
        Assert.AreEqual(1, _log.Lines.Count(l => l.Contains("step=" + Step)), "one line for the step");
    }

    [TestMethod]
    public void TheStep_AlsoRunsBesideEnter()
    {
        _frame = 1f / 60f;

        Run("enter", Step);

        AssertPasses();
        StringAssert.Contains(Line("enter"), "result=PASS");
        CollectionAssert.AreEqual(new[] { "final" }, _finished);
    }

    [TestMethod]
    public void ThePassLine_CarriesEveryKeyOfTheBrief_InItsOrder()
    {
        Run(Step);

        var line = Line();
        StringAssert.Matches(line, new Regex(@"^\[SeatTrial\] step=brace_probe result=PASS probes=12 can_brace=\d+ toggled=\d+ pre_usage_is_brace=\d+ pre_passive_met=\d+ pre_action_passive=\d+ usage_is_brace=\d+ end_usage_is_brace=\d+ passive_met=\d+ action_passive=\d+ mount_hits=\d+ armed_seconds=\d+\.\d nearest=\d+\.\d pictures=1$"));
        Assert.IsFalse(line.Contains("why="));
    }

    [TestMethod]
    public void TheCounts_AreTheHighestEachReachedDuringTheHold_NotTheLastLook()
    {
        _world.BraceUsageDropsAtThreeSeconds = true;

        Run(Step);

        AssertPasses();
        Assert.AreEqual("6", Fact(Line(), "usage_is_brace"), "half the probes braced at one second, and none by the end: the maximum stays");
        Assert.AreEqual("12", Fact(Line(), "can_brace"));
        Assert.AreEqual("12", Fact(Line(), "toggled"));
        Assert.AreEqual("3", Fact(Line(), "passive_met"));
        Assert.AreEqual("2", Fact(Line(), "action_passive"));
        Assert.IsTrue(Number(Line(), "mount_hits") >= 8f, Line());
    }

    [TestMethod]
    public void ThePreCounts_AreReadOnceAtTheArmingMoment_BeforeTheClaim_AndStandForWhatTheAiDidAlone()
    {
        _world.BracePreUsage = 12;
        _world.BracePrePassive = 12;
        _world.BracePreAction = 11;

        Run(Step);

        var line = Line();
        Assert.AreEqual("12", Fact(line, "pre_usage_is_brace"));
        Assert.AreEqual("12", Fact(line, "pre_passive_met"));
        Assert.AreEqual("11", Fact(line, "pre_action_passive"));
        Assert.AreEqual(1, _world.BracePreReads);
        Assert.AreEqual(0, _world.BracePreReadsAfterArming, "the read comes before the arming");
        Assert.AreEqual(_world.BraceArmedAt!.Value, _world.BracePreReadAt!.Value, 0.001f, "in the same tick as the arming");
        Assert.AreEqual(0, _world.BraceReadsOutsideTheMissionTick);
    }

    [TestMethod]
    public void ThePreCounts_AreSeparateFromTheMaximum_SoAProbeThatStartedBracedShowsThePreCountAndNoToggle()
    {
        _world.BracePreUsage = 12;
        _world.BraceNoToggle = true;

        Run(Step);

        AssertPasses();
        Assert.AreEqual("12", Fact(Line(), "pre_usage_is_brace"));
        Assert.AreEqual("0", Fact(Line(), "toggled"));
    }

    [TestMethod]
    public void TheEndCount_IsTheLastLookOfTheHold_WhileTheUsageStaysTheMaximum()
    {
        _world.BraceUsageDropsAtThreeSeconds = true;

        Run(Step);

        Assert.AreEqual("6", Fact(Line(), "usage_is_brace"));
        Assert.AreEqual("0", Fact(Line(), "end_usage_is_brace"), "none held the bracing usage at the last look");
    }

    [TestMethod]
    public void TheEndCount_WhenTheUsageHoldsToTheEnd_EqualsTheMaximum()
    {
        Run(Step);

        Assert.AreEqual(Fact(Line(), "usage_is_brace"), Fact(Line(), "end_usage_is_brace"));
        Assert.AreEqual("6", Fact(Line(), "end_usage_is_brace"));
    }

    [TestMethod]
    public void TheLog_CarriesTheUsageNamesOfEachLook_SoTheUsageBeforeAndAfterTheToggleShows()
    {
        Run(Step);

        var lines = ProbeLines();
        StringAssert.Contains(lines.First(), "usage_names=polearm_block_long_shield_swing_thrust");
        StringAssert.Contains(lines.Last(), "usage_names=polearm_bracing,polearm_block_long_shield_swing_thrust");
    }

    [TestMethod]
    public void TheSpearStep_RunsTheSameExperiment_WithTheSameFactsAndTheSameLog()
    {
        _world.BracePreUsage = 3;

        Run(SpearStep);

        var line = Line(SpearStep);
        StringAssert.Contains(line, "result=PASS", line);
        StringAssert.Matches(line, new Regex(@"^\[SeatTrial\] step=brace_probe_spear result=PASS probes=12 can_brace=\d+ toggled=\d+ pre_usage_is_brace=3 pre_passive_met=0 pre_action_passive=0 usage_is_brace=\d+ end_usage_is_brace=\d+ passive_met=\d+ action_passive=\d+ mount_hits=\d+ armed_seconds=\d+\.\d nearest=\d+\.\d pictures=1$"));
        Assert.IsTrue(ProbeLines().Count >= 5);
        Assert.AreEqual(1, _world.BraceArms);
        Assert.AreEqual(1, _world.BraceDisarms);
        CollectionAssert.AreEqual(new[] { "final" }, _finished);
    }

    [TestMethod]
    public void TheSpearStep_AlsoRunsBesideEnter_AndFailsLikeItsSibling()
    {
        _frame = 1f / 60f;
        _world.BraceProbesAvailable = 0;

        Run("enter", SpearStep);

        StringAssert.Contains(Line(SpearStep), "why=no_probes ");
        StringAssert.Contains(Line("enter"), "result=PASS");
    }

    [TestMethod]
    public void TheNearestRider_IsTheClosestDistanceSeenOverTheWatch()
    {
        Run(Step);

        Assert.AreEqual(8f, Number(Line(), "nearest"), 0.11f, "the riders stood at eight metres from the second after the arming");
    }

    // ---- the order and the choice of probes ----

    [TestMethod]
    public void TheHoldLine_IsOrderedOnce_BeforeTheProbesAreChosen_AndNoChargeIsGiven()
    {
        Run(Step);

        Assert.AreEqual(1, _world.BraceHoldOrders);
        Assert.AreEqual(0, _world.ChargeOrders, "a held line is the point: no charge");
        Assert.IsTrue(_world.BraceChosenAt!.Value >= _world.BraceHoldAt!.Value + BraceProbeTrialRules.SettleSeconds - 0.1f, "the line had time to form");
        Assert.IsTrue(_world.BraceHoldAt!.Value >= _world.DeploymentFinishedAt!.Value + BraceProbeTrialRules.DeploySeconds - 0.1f, "after the deployment");
    }

    [TestMethod]
    public void TheProbes_AreChosenOnceAtMostTwelve_AndTheLineSaysHowManyArmed()
    {
        Run(Step);

        Assert.AreEqual(1, _world.BraceChooses);
        Assert.AreEqual(12, _world.BraceLimitAsked);
        Assert.AreEqual("12", Fact(Line(), "probes"));
    }

    [TestMethod]
    public void WithFewerSoldiersThanTheLimit_TheProbesAreAllOfThem()
    {
        _world.BraceProbesAvailable = 7;

        Run(Step);

        AssertPasses();
        Assert.AreEqual("7", Fact(Line(), "probes"));
        Assert.IsTrue(Number(Line(), "can_brace") <= 7f);
    }

    // ---- the arming and the hold ----

    [TestMethod]
    public void TheProbes_AreArmedWhenTheNearestRiderIsWithinFortyMetres_AndNotBefore()
    {
        Run(Step);

        Assert.AreEqual(1, _world.BraceArms);
        Assert.IsTrue(_world.BraceArmedAtDistance <= BraceProbeTrialRules.ArmDistance, "armed at " + _world.BraceArmedAtDistance);
        Assert.IsTrue(_world.BraceArmedAtDistance > BraceProbeTrialRules.ArmDistance - 11f, "the distance is read once a second, and the riders close at ten metres a second: " + _world.BraceArmedAtDistance);
    }

    [TestMethod]
    public void TheHold_LastsSixSeconds_AndTheLineSaysSo()
    {
        Run(Step);

        var held = _world.BraceDisarmedAt!.Value - _world.BraceArmedAt!.Value;
        Assert.IsTrue(held >= BraceProbeTrialRules.HoldSeconds && held < BraceProbeTrialRules.HoldSeconds + 0.2f, "held " + held);
        Assert.AreEqual(held, Number(Line(), "armed_seconds"), 0.11f);
    }

    [TestMethod]
    public void TheClaims_AreAllReleasedAtTheEnd_ByOneDisarm()
    {
        Run(Step);

        Assert.AreEqual(1, _world.BraceDisarms);
        Assert.AreEqual(0, _world.BraceClaimsHeld);
    }

    [TestMethod]
    public void TheCounts_AreReadOnceASecondWhileArmed_AndTheRidersDistanceOnceASecondBeforeIt()
    {
        Run(Step);

        var within = _world.BraceReadTimes.Where(t => t >= _world.BraceArmedAt!.Value).ToList();
        Assert.IsTrue(within.Count >= 5 && within.Count <= 8, "reads while armed: " + within.Count);
        for (var i = 1; i < _world.BraceReadTimes.Count; i++)
            Assert.IsTrue(_world.BraceReadTimes[i] - _world.BraceReadTimes[i - 1] >= BraceProbeTrialRules.ReadEverySeconds - 0.05f, "read " + i);
        for (var i = 1; i < _world.BraceNearestTimes.Count; i++)
            Assert.IsTrue(_world.BraceNearestTimes[i] - _world.BraceNearestTimes[i - 1] >= BraceProbeTrialRules.ReadEverySeconds - 0.05f, "distance read " + i);
        Assert.IsTrue(_world.BraceNearestTimes.Count < 60, "a read on every frame would be thousands: " + _world.BraceNearestTimes.Count);
    }

    [TestMethod]
    public void TheStep_ReadsAndWritesOnlyInTheMissionTick()
    {
        Run(Step);

        Assert.AreEqual(0, _world.BraceReadsOutsideTheMissionTick);
        Assert.AreEqual(0, _world.WritesOutsideTheMissionTick.Count, string.Join(", ", _world.WritesOutsideTheMissionTick));
        Assert.IsTrue(_world.Writes.Contains("brace-hold-line") && _world.Writes.Contains("brace-arm") && _world.Writes.Contains("brace-disarm"));
    }

    // ---- the log and the picture ----

    [TestMethod]
    public void TheLog_HoldsOneInfoLinePerSecondWhileArmed_TaggedAndWithTheFourCounts()
    {
        Run(Step);

        var lines = ProbeLines();
        Assert.IsTrue(lines.Count >= 5 && lines.Count <= 8, "lines: " + lines.Count);
        foreach (var line in lines)
            StringAssert.Matches(line, new Regex(@"^\[BraceProbe\] t=\d+\.\d probes=12 can_brace=\d+ usage_is_brace=\d+ passive_met=\d+ action_passive=\d+ action_passive_ch0=\d+ toggled=\d+ called=\d+ mount_hits=\d+ mount_blows=\d+ usage_names=[a-z_,]+$"));
    }

    [TestMethod]
    public void TheLog_WritesNoProbeLineBeforeTheArming()
    {
        _world.BraceNearestBySecond = _ => 150f;

        Run(Step);

        Assert.AreEqual(0, ProbeLines().Count);
    }

    [TestMethod]
    public void ThePicture_IsTakenOnce_TwoSecondsAfterTheArming()
    {
        Run(Step);

        CollectionAssert.AreEqual(new[] { "hud_brace_probe.bmp" }, _world.Screenshots.ToArray());
        var after = _world.ScreenshotTimes.Single() - _world.BraceArmedAt!.Value;
        Assert.IsTrue(after >= BraceProbeTrialRules.PictureAfterArmSeconds && after < BraceProbeTrialRules.PictureAfterArmSeconds + 0.2f, "after " + after);
        Assert.AreEqual("1", Fact(Line(), "pictures"));
    }

    // ---- whatever the counts are, the probe ran ----

    [DataTestMethod]
    [DataRow("can_brace", "no-can-brace")]
    [DataRow("toggled", "no-toggle")]
    [DataRow("usage_is_brace", "no-usage")]
    [DataRow("passive_met", "no-passive")]
    [DataRow("action_passive", "no-action")]
    [DataRow("mount_hits", "no-mount-hits")]
    public void ACountOfZero_IsAResult_AndThePassStays(string key, string broken)
    {
        switch (broken)
        {
            case "no-can-brace": _world.BraceNoCanBrace = true; break;
            case "no-toggle": _world.BraceNoToggle = true; break;
            case "no-usage": _world.BraceNoUsage = true; break;
            case "no-passive": _world.BraceNoPassive = true; break;
            case "no-action": _world.BraceNoAction = true; break;
            default: _world.BraceNoMountHits = true; break;
        }

        Run(Step);

        AssertPasses();
        Assert.AreEqual("0", Fact(Line(), key));
        Assert.IsFalse(Line().Contains("why="));
    }

    [TestMethod]
    public void EveryCountAtZero_StillPasses_BecauseTheProbeRan()
    {
        _world.BraceNoCanBrace = _world.BraceNoToggle = _world.BraceNoUsage = _world.BraceNoPassive = _world.BraceNoAction = _world.BraceNoMountHits = true;

        Run(Step);

        AssertPasses();
        Assert.AreEqual("12", Fact(Line(), "probes"));
    }

    // ---- each reason the probe could not run ----

    [TestMethod]
    public void NoProbes_FailsWithTheReason_AndArmsNothing()
    {
        _world.BraceProbesAvailable = 0;

        Run(Step);

        AssertFails("why=no_probes ", "probes=0 ");
        Assert.AreEqual(0, _world.BraceArms);
        CollectionAssert.AreEqual(new[] { "final" }, _finished, "the run still ends: the verdict is the step's line");
    }

    [TestMethod]
    public void RidersThatNeverComeWithinFortyMetres_FailsWithNeverArmed_AfterTheWait()
    {
        _world.BraceNearestBySecond = _ => 150f;

        Run(Step);

        AssertFails("why=never_armed ", "probes=12 ", "armed_seconds=0.0 ", "nearest=150.0 ");
        Assert.AreEqual(0, _world.BraceArms);
        var waited = _world.Time - _world.BraceChosenAt!.Value;
        Assert.IsTrue(waited >= BraceProbeTrialRules.ArmWaitSeconds && waited < BraceProbeTrialRules.ArmWaitSeconds + 2f, "waited " + waited);
    }

    [TestMethod]
    public void ADistanceThatIsNeverANumber_FailsWithNeverArmed_AndReadsNan()
    {
        _world.BraceNearestBySecond = _ => float.NaN;

        Run(Step);

        AssertFails("why=never_armed ", "nearest=nan ");
        Assert.AreEqual(0, _world.BraceArms);
    }

    [TestMethod]
    public void AClaimThatIsRefused_FailsWithTheReason_AndTakesNoReading()
    {
        _world.BraceClaimRefused = true;

        Run(Step);

        AssertFails("why=claim_refused ");
        Assert.AreEqual(1, _world.BraceArms);
        Assert.AreEqual(0, _world.BraceReadTimes.Count, "nothing is read from probes that were never armed");
        Assert.AreEqual(0, _world.BraceClaimsHeld);
    }

    [TestMethod]
    public void WhenNoSideHasSoldiers_TheStepFailsWithTheReason_AndGivesNoOrder()
    {
        _world.RolesArmy = 0;
        _world.EnemyArmy = 0;

        Run(Step);

        AssertFails("reason=no-armies");
        Assert.AreEqual(0, _world.BraceHoldOrders);
    }

    // ---- the claims go back on every failure ----

    [TestMethod]
    public void AFailedProbe_AsksTheHostToReleaseWhatItHolds()
    {
        _world.BraceNearestBySecond = _ => 150f;

        Run(Step);

        Assert.IsTrue(_world.BraceReleaseRequests >= 1, "the failure path of the script releases the probes");
    }

    [TestMethod]
    public void AScriptThatAborts_AsksTheHostToReleaseWhatItHolds()
    {
        _world.BraceReadThrows = true;

        Assert.IsTrue(SeatTrialSteps.TryChoose(Step, out var chosen, out var error), error);
        var script = new CommandTrialScript(_world, chosen, _log, _finished.Add);
        _world.Run(script, 600f, _frame);

        Assert.IsTrue(script.IsDone);
        CollectionAssert.AreEqual(new[] { "script_failed" }, _finished);
        Assert.IsTrue(_world.BraceReleaseRequests >= 1, "an abort after the arming must give the claims back");
    }

    [TestMethod]
    public void APassedProbe_DoesNotAskForARelease_BecauseItAlreadyDisarmed()
    {
        Run(Step);

        Assert.AreEqual(0, _world.BraceReleaseRequests);
    }

    // ---- the table ----

    [TestMethod]
    public void TheRow_HasAHandler_IsKnownByNameAndIsNotInTheDefaultList()
    {
        CollectionAssert.Contains(CommandTrialScript.HandlerNames.ToList(), RolesTrialRows.BraceProbe);
        CollectionAssert.Contains(CommandTrialScript.HandlerNames.ToList(), RolesTrialRows.BraceProbeSpear);
        Assert.IsTrue(SeatTrialSteps.Known.Any(s => s.Name == Step));
        Assert.IsFalse(SeatTrialSteps.All.Any(s => s.Name == Step), "a step with armies of its own runs only when it is named");
        Assert.AreEqual(0, SeatTrialSteps.Known.Single(s => s.Name == Step).Requires.Count);
        Assert.AreEqual(BraceProbeTrialRules.BudgetSeconds, SeatTrialSteps.Known.Single(s => s.Name == Step).BudgetSeconds);
    }
}
