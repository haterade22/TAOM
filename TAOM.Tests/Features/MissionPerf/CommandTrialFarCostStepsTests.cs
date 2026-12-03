using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.SeatOfSeeing.Trial;
using TAOM.Features.MissionPerf;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Tests.Features.SeatOfSeeing;

namespace TAOM.Tests.Features.MissionPerf;

/// <summary>
/// The far_cost step against the stand-in: 41 windows across 5 rounds of A S A L A H30 A H0 plus a closing A, AI paused,
/// options and agent visibility restored in the mission tick on every live exit path, and 5 first-round pictures outside the timed windows.
/// </summary>
[TestClass]
public class CommandTrialFarCostStepsTests
{
    private const float Frame = 1f / 40f;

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

    private CommandTrialScript Run(float seconds = 420f, string steps = "far_cost", float dt = Frame)
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose(steps, out var chosen, out var error), error);
        var script = new CommandTrialScript(_world, chosen, _log, _finished.Add);
        _world.Run(script, seconds, dt);
        return script;
    }

    private string StepLine() => _log.Lines.Single(l => l.StartsWith("[SeatTrial] step=far_cost ", StringComparison.Ordinal));

    private List<string> WindowLines() => _log.Lines.Where(l => l.StartsWith("[SeatTrial] far_cost_window ", StringComparison.Ordinal)).ToList();

    [TestMethod]
    public void AWorkingRun_MeasuresAllFortyOneWindowsInOrder_TakesFiveRoundOnePictures_RestoresAndPasses()
    {
        var script = Run();

        Assert.IsTrue(script.IsDone);
        CollectionAssert.AreEqual(new[] { "final" }, _finished);
        var line = StepLine();
        StringAssert.Contains(line, "result=PASS", line);
        StringAssert.Contains(line, "windows=41/41 options_ok=1 restored=1 pictures=5/5 pictures_exist=1", line);
        StringAssert.Contains(line, "hidden_left=0", line);
        StringAssert.Contains(line, "min_field=1850", line);

        var windows = WindowLines();
        Assert.AreEqual(41, windows.Count);
        var arms = windows.Select(w => Regex.Match(w, @"\barm=(\w+)").Groups[1].Value).ToArray();
        CollectionAssert.AreEqual(FarCostTrialRules.Schedule.Select(a => a.ToString()).ToArray(), arms);

        Assert.AreEqual(1, _world.FarCostPauseCalls);
        Assert.AreEqual(_world.FarCostBaseline, _world.FarCostCurrentOptions);
        Assert.AreEqual(0, _world.FarCostHiddenCount);
        CollectionAssert.AreEqual(
            new[] { "hud_far_cost_A.bmp", "hud_far_cost_S.bmp", "hud_far_cost_L.bmp", "hud_far_cost_H30.bmp", "hud_far_cost_H0.bmp" },
            _world.Screenshots.Where(s => s.StartsWith("hud_far_cost_", StringComparison.Ordinal)).ToArray());
        Assert.AreEqual(0, _world.WritesOutsideTheMissionTick.Count, string.Join(", ", _world.WritesOutsideTheMissionTick));
    }

    [TestMethod]
    public void FarCostAlone_EntersTheSeatAndPassesAtFifteenFramesPerSecond()
    {
        var script = Run(seconds: 420f, steps: "far_cost", dt: 1f / 15f);

        Assert.IsTrue(script.IsDone);
        StringAssert.Contains(StepLine(), "result=PASS");
        Assert.AreEqual(41, WindowLines().Count);
        Assert.AreEqual(0, _world.WritesOutsideTheMissionTick.Count, string.Join(", ", _world.WritesOutsideTheMissionTick));
    }

    [TestMethod]
    public void H30_HidesOnlyAgentsStrictlyBeyondThirtyMetres_H0_HidesAll_AndEachRestoresAfterItsWindow()
    {
        _world.FarCostAgentDistances = Enumerable.Repeat(29.99f, 100)
            .Concat(Enumerable.Repeat(30f, 100))
            .Concat(Enumerable.Repeat(30.01f, 1550))
            .ToArray();

        Run();

        var windows = WindowLines();
        var h30Hidden = windows.Where(w => w.Contains("arm=H30 ")).Select(w => int.Parse(Regex.Match(w, @"\bhidden=(\d+)").Groups[1].Value)).Distinct().ToArray();
        var h0Hidden = windows.Where(w => w.Contains("arm=H0 ")).Select(w => int.Parse(Regex.Match(w, @"\bhidden=(\d+)").Groups[1].Value)).Distinct().ToArray();
        var aHidden = windows.Where(w => w.Contains("arm=A ")).Select(w => int.Parse(Regex.Match(w, @"\bhidden=(\d+)").Groups[1].Value)).Distinct().ToArray();

        CollectionAssert.AreEqual(new[] { 1550 }, h30Hidden, "soldiers at 29.99 m and 30.00 m stay visible; 30.01 m are hidden");
        CollectionAssert.AreEqual(new[] { 1750 }, h0Hidden);
        CollectionAssert.AreEqual(new[] { 0 }, aHidden);
        Assert.AreEqual(0, _world.FarCostHiddenCount);
    }

    [TestMethod]
    public void APictureStall_DoesNotPolluteTheMeasuredFrameTimes()
    {
        _world.ScreenshotCostSeconds = 0.5f;

        Run();

        foreach (var line in WindowLines())
        {
            var mean = double.Parse(Regex.Match(line, @"\bframe_mean_ms=(\S+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            var p95 = double.Parse(Regex.Match(line, @"\bframe_p95_ms=(\S+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            Assert.AreEqual(25.0, mean, 0.25, "picture stall leaked into window mean: " + line);
            Assert.IsTrue(p95 < 30.0, "picture stall leaked into window: " + line);
        }
    }

    [TestMethod]
    public void WhenNotSeated_FailsAtOnce_AndTouchesNoOptionOrAgent()
    {
        _world.FaultOnEntry = true;

        Run(60f, steps: "far_cost");

        StringAssert.Contains(StepLine(), "result=FAIL reason=not-entered");
        Assert.AreEqual(0, _world.FarCostPauseCalls);
        Assert.AreEqual(0, _world.FarCostOptionWrites);
        Assert.AreEqual(0, WindowLines().Count);

        Setup();
        _world.FaultOnEntry = true;
        Run(60f, steps: "enter,far_cost");

        StringAssert.Contains(StepLine(), "result=FAIL reason=not-seated");
        Assert.AreEqual(0, _world.FarCostPauseCalls);
        Assert.AreEqual(0, _world.FarCostOptionWrites);
    }

    [TestMethod]
    public void WhenThereIsNoCamera_FailsAsNoCamera_AndWritesNothing()
    {
        _world.NoCamera = true;

        Run(60f);

        StringAssert.Contains(StepLine(), "result=FAIL reason=no-camera");
        Assert.AreEqual(0, _world.FarCostPauseCalls);
        Assert.AreEqual(0, _world.FarCostOptionWrites);
        Assert.AreEqual(0, WindowLines().Count);
    }

    [TestMethod]
    public void WhenFieldHoldsFewerThan1700Soldiers_FailsAsField()
    {
        _world.FarCostBandsValue = new FarCostBands(10, 40, 200, 600, 849);

        Run();

        StringAssert.Contains(StepLine(), "result=FAIL why=field");
        StringAssert.Contains(StepLine(), "min_field=1699");
    }

    [TestMethod]
    public void WhenH0OrH30HidesNoSoldiers_FailsAsHidden()
    {
        _world.FarCostAgentsFar = 0;
        Run();
        StringAssert.Contains(StepLine(), "result=FAIL why=hidden");

        Setup();
        _world.FarCostAgentsTotal = 0;
        Run();
        StringAssert.Contains(StepLine(), "result=FAIL why=hidden");
    }

    [TestMethod]
    public void WhenBaselineIsAlreadyAtOrBelowTarget_ArmLineSaysNoChangeOnThisPc_AndDoesNotRaiseOptions()
    {
        _world.FarCostBaseline = new FarCostOptions(ShadowmapType: 0, AnimationSampling: 0, CharacterDetail: 0, ClothSimulation: 0, Ragdolls: 0, ParticleDetail: 0);

        Run();

        StringAssert.Contains(StepLine(), "result=PASS");
        Assert.AreEqual(0, _world.FarCostOptionWrites, "nothing to lower on this PC");
        foreach (var line in WindowLines().Where(w => w.Contains("arm=S ")))
            StringAssert.EndsWith(line, " no change on this PC (shadow_type=0)");
        foreach (var line in WindowLines().Where(w => w.Contains("arm=L ")))
            StringAssert.EndsWith(line, " no change on this PC (anim=0 char_detail=0 cloth=0 ragdolls=0 particle=0)");
    }

    [TestMethod]
    public void WhenBaselineOptionsAreUnreadable_FailsAtOnce_AndWritesNothing()
    {
        _world.FarCostBaseline = new FarCostOptions(-1, 1, 4, 1, 5, 2);

        Run(60f);

        StringAssert.Contains(StepLine(), "result=FAIL reason=unreadable-options");
        Assert.AreEqual(0, _world.FarCostOptionWrites);
        Assert.AreEqual(0, _world.FarCostPauseCalls);
    }

    [TestMethod]
    public void WhenAnOptionDoesNotReadBackAsSet_FailsAsOptionsReadback_AndStillRestores()
    {
        _world.FarCostIgnoreShadowWrite = true;

        Run();

        StringAssert.Contains(StepLine(), "result=FAIL why=options-readback");
        Assert.AreEqual(_world.FarCostBaseline, _world.FarCostCurrentOptions);
        Assert.AreEqual(0, _world.FarCostHiddenCount);
    }

    [TestMethod]
    public void WhenAPictureIsMissingOnDisk_FailsAsPictures_AndStillRestores()
    {
        _world.FarCostMissingPicture = "hud_far_cost_H30.bmp";

        Run();

        StringAssert.Contains(StepLine(), "result=FAIL why=pictures");
        Assert.AreEqual(_world.FarCostBaseline, _world.FarCostCurrentOptions);
        Assert.AreEqual(0, _world.FarCostHiddenCount);
    }

    [TestMethod]
    public void WhenAPictureCallIsRefused_FailsAsPictures()
    {
        _world.FarCostRefusesPicture = true;

        Run();

        StringAssert.Contains(StepLine(), "result=FAIL why=pictures");
    }

    [TestMethod]
    public void WhenRestoreLeavesStateDirty_FailsAsNotRestored()
    {
        _world.FarCostRestoreFails = true;

        Run();

        StringAssert.Contains(StepLine(), "result=FAIL why=not-restored");
        StringAssert.Contains(StepLine(), "hidden_left=" + _world.FarCostAgentsTotal);
    }

    [TestMethod]
    public void WhenTheStepTimesOutInArmS_DeferredRestoreRestoresOptionsInMissionTick()
    {
        var rows = new[] { new SeatTrialStep(FarCostTrialRows.FarCost, Array.Empty<string>(), 21f) };
        var script = new CommandTrialScript(_world, rows, _log, _finished.Add);
        _world.Run(script, 20f, Frame);
        Assert.IsFalse(script.IsDone);
        Assert.AreNotEqual(_world.FarCostBaseline, _world.FarCostCurrentOptions, "options must be dirty inside arm S");

        _world.Run(script, 5f, Frame);

        Assert.IsTrue(script.IsDone);
        StringAssert.Contains(StepLine(), "result=FAIL reason=timeout");
        Assert.AreEqual(_world.FarCostBaseline, _world.FarCostCurrentOptions);
        Assert.AreEqual(0, _world.FarCostHiddenCount);
        Assert.IsTrue(_world.FarCostRestoreLaterCalls > 0);
        Assert.IsTrue(_world.FarCostRestoreCalls > 0);
        Assert.AreEqual(0, _world.WritesOutsideTheMissionTick.Count, string.Join(", ", _world.WritesOutsideTheMissionTick));
    }

    [TestMethod]
    public void WhenTheStepTimesOutInArmH30_DeferredRestoreRestoresHiddenSoldiersInMissionTick()
    {
        var rows = new[] { new SeatTrialStep(FarCostTrialRows.FarCost, Array.Empty<string>(), 54f) };
        var script = new CommandTrialScript(_world, rows, _log, _finished.Add);
        _world.Run(script, 53f, Frame);
        Assert.IsFalse(script.IsDone);
        Assert.IsTrue(_world.FarCostHiddenCount > 0, "soldiers must be hidden inside arm H30");

        _world.Run(script, 5f, Frame);

        Assert.IsTrue(script.IsDone);
        StringAssert.Contains(StepLine(), "result=FAIL reason=timeout");
        Assert.AreEqual(0, _world.FarCostHiddenCount);
        Assert.AreEqual(_world.FarCostBaseline, _world.FarCostCurrentOptions);
        Assert.IsTrue(_world.FarCostRestoreLaterCalls > 0);
        Assert.IsTrue(_world.FarCostRestoreCalls > 0);
        Assert.AreEqual(0, _world.WritesOutsideTheMissionTick.Count, string.Join(", ", _world.WritesOutsideTheMissionTick));
    }

    [TestMethod]
    public void WhenAnExceptionAbortsInArmS_DeferredRestoreRestoresOptionsInMissionTick()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose("far_cost", out var chosen, out var error), error);
        var script = new CommandTrialScript(_world, chosen, _log, _finished.Add);
        _world.Run(script, 20f, Frame);
        Assert.IsFalse(script.IsDone);
        Assert.AreNotEqual(_world.FarCostBaseline, _world.FarCostCurrentOptions, "options must be dirty inside arm S");

        _world.ClockFailsFrom = _world.Time;
        _world.Run(script, 2f, Frame);

        Assert.IsTrue(script.IsDone);
        CollectionAssert.AreEqual(new[] { "script_failed" }, _finished);
        Assert.AreEqual(_world.FarCostBaseline, _world.FarCostCurrentOptions);
        Assert.AreEqual(0, _world.FarCostHiddenCount);
        Assert.IsTrue(_world.FarCostRestoreLaterCalls > 0);
        Assert.AreEqual(0, _world.WritesOutsideTheMissionTick.Count, string.Join(", ", _world.WritesOutsideTheMissionTick));
    }

    [TestMethod]
    public void WhenAnExceptionAbortsInArmH30_DeferredRestoreRestoresHiddenSoldiersInMissionTick()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose("far_cost", out var chosen, out var error), error);
        var script = new CommandTrialScript(_world, chosen, _log, _finished.Add);
        _world.Run(script, 53f, Frame);
        Assert.IsFalse(script.IsDone);
        Assert.IsTrue(_world.FarCostHiddenCount > 0, "soldiers must be hidden inside arm H30");

        _world.ClockFailsFrom = _world.Time;
        _world.Run(script, 2f, Frame);

        Assert.IsTrue(script.IsDone);
        CollectionAssert.AreEqual(new[] { "script_failed" }, _finished);
        Assert.AreEqual(0, _world.FarCostHiddenCount);
        Assert.AreEqual(_world.FarCostBaseline, _world.FarCostCurrentOptions);
        Assert.IsTrue(_world.FarCostRestoreLaterCalls > 0);
        Assert.AreEqual(0, _world.WritesOutsideTheMissionTick.Count, string.Join(", ", _world.WritesOutsideTheMissionTick));
    }

    [TestMethod]
    public void WhenDeferredRestoreThrowsOnAbort_TheScriptStillFinishesAndLogsTheError()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose("far_cost", out var chosen, out var error), error);
        var script = new CommandTrialScript(_world, chosen, _log, _finished.Add);
        _world.Run(script, 20f, Frame);
        _world.FarCostRestoreThrows = true;
        _world.ClockFailsFrom = _world.Time;
        _world.Run(script, 2f, Frame);

        Assert.IsTrue(script.IsDone);
        CollectionAssert.AreEqual(new[] { "script_failed" }, _finished);
        Assert.IsTrue(_log.Lines.Any(l => l.Contains("deferred far_cost restore failed")), string.Join("\n", _log.Lines));
    }

    [TestMethod]
    public void FarCostRestore_OutsideTheMissionTick_IsRecordedAsAnOffTickWrite()
    {
        _world.FarCostRestore();

        CollectionAssert.Contains(_world.WritesOutsideTheMissionTick, "far-cost-restore");
    }

    [TestMethod]
    public void WhenTheMissionClosesMidArm_FarCostRestoreReturnsEverythingAndIsIdempotent()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose("far_cost", out var chosen, out var error), error);
        var script = new CommandTrialScript(_world, chosen, _log, _finished.Add);
        _world.Run(script, 53f, Frame);
        Assert.IsFalse(script.IsDone);
        Assert.IsTrue(_world.FarCostHiddenCount > 0, "running inside arm H30");

        _world.FarCostRestore();
        Assert.AreEqual(_world.FarCostBaseline, _world.FarCostCurrentOptions);
        Assert.AreEqual(0, _world.FarCostHiddenCount);

        var writesAfterFirstRestore = _world.FarCostOptionWrites;
        _world.FarCostRestore();
        Assert.AreEqual(writesAfterFirstRestore, _world.FarCostOptionWrites);
    }

    [TestMethod]
    public void TheStep_IsKnownByName_NotInDefaultList_RunsAloneOrWithEnter_AndHasAHandler()
    {
        Assert.IsTrue(SeatTrialSteps.Known.Any(s => s.Name == FarCostTrialRows.FarCost));
        Assert.IsFalse(SeatTrialSteps.All.Any(s => s.Name == FarCostTrialRows.FarCost));
        CollectionAssert.AreEqual(Array.Empty<string>(), FarCostTrialRows.Rows.Single().Requires.ToArray());
        CollectionAssert.Contains(CommandTrialScript.HandlerNames.ToList(), FarCostTrialRows.FarCost);

        Assert.IsTrue(SeatTrialSteps.TryChoose("far_cost", out var alone, out var error), error);
        CollectionAssert.AreEqual(new[] { "far_cost" }, alone.Select(s => s.Name).ToArray());
        Assert.IsFalse(SeatTrialSteps.TryChoose("enter,fly,far_cost", out _, out error));
        StringAssert.Contains(error, "far_cost step runs alone or with 'enter' only");
        Assert.IsTrue(SeatTrialSteps.TryChoose(" Enter , FAR_COST ", out var chosen, out error), error);
        CollectionAssert.AreEqual(new[] { "enter", "far_cost" }, chosen.Select(s => s.Name).ToArray());
    }
}
