using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.SeatOfSeeing.Trial;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.SkeletonBuffer;
using TAOM.Tests.Features.SeatOfSeeing;

namespace TAOM.Tests.Features.SkeletonBuffer;

[TestClass]
public class CommandTrialHelmetsStepsTests
{
    private const float Frame = 1f / 30f;

    private CommandTrialWorld _world = null!;
    private ListLogger _log = null!;
    private List<string> _finished = null!;

    [TestInitialize]
    public void Setup()
    {
        _world = new CommandTrialWorld
        {
            RolesArmy = 1501,
            EnemyArmy = 1500,
            AlliesLostPerSecond = 0.001f,
            EnemiesLostPerSecond = 0.001f,
        };
        _log = new ListLogger();
        _finished = new List<string>();
    }

    private CommandTrialScript Run(string step = "helmets_full", float seconds = 220f, float dt = Frame)
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose(step, out var chosen, out var error), error);
        var script = new CommandTrialScript(_world, chosen, _log, _finished.Add);
        _world.Run(script, seconds, dt);
        return script;
    }

    private string StepLine(string step) =>
        _log.Lines.Single(l => l.StartsWith("[SeatTrial] step=" + step + " ", StringComparison.Ordinal));

    [TestMethod]
    public void HelmetsFullOff_PlacesTwoCameras_TakesFourPictures_FightsNinetySeconds_AndPasses()
    {
        _world.HelmetsBudgetEnabled = false;

        var script = Run("helmets_full_off");

        Assert.IsTrue(script.IsDone);
        CollectionAssert.AreEqual(new[] { "final" }, _finished);
        var line = StepLine("helmets_full_off");
        StringAssert.Contains(line, "result=PASS", line);
        StringAssert.Contains(line, "helmet_fit=off", line);
        StringAssert.Contains(line, "soldiers_start=3001", line);
        StringAssert.Contains(line, "pictures=4", line);
        StringAssert.Contains(line, "ended=time", line);
        StringAssert.Contains(line, "pause_seconds=0", line);
        StringAssert.Contains(line, "stall_sampler=on", line);
        var watched = float.Parse(Regex.Match(line, @"\bwatched=([0-9.]+)").Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.IsTrue(watched >= HelmetsTrialRules.WatchLimitSeconds && watched < HelmetsTrialRules.WatchLimitSeconds + 1f,
            "expected a 90 s fight watch; line=" + line);

        Assert.AreEqual(2, _world.PlacedCameras.Count);
        Assert.AreEqual(101.5f, _world.PlacedCameras[0].Z, 0.01f, "front view at head height");
        Assert.AreEqual(122f, _world.PlacedCameras[0].Y, 0.01f, "front view 12 m ahead of the front row");
        Assert.AreEqual(140f, _world.PlacedCameras[1].Z, 0.01f, "high view 40 m up");

        CollectionAssert.AreEqual(
            new[]
            {
                "hud_helmets_full_off_front.bmp",
                "hud_helmets_full_off_high.bmp",
                "hud_helmets_full_off_fight_1.bmp",
                "hud_helmets_full_off_fight_2.bmp",
            },
            _world.Screenshots.ToArray());
        Assert.AreEqual(0, _world.HelmetsFieldReadsOutsideTheMissionTick);
        Assert.AreEqual(0, _world.RolesReadsOutsideTheMissionTick);
        Assert.AreEqual(0, _world.WritesOutsideTheMissionTick.Count, string.Join(", ", _world.WritesOutsideTheMissionTick));
        Assert.AreEqual(0, _world.HelmetsPauseCalls, "helmets_full_off must not pause");
        Assert.AreEqual(0, _world.HelmetsUnpauseCalls);
        Assert.IsFalse(_log.Lines.Any(l => l.Contains("helmets_pause")), "helmets_full_off must log no pause line");
    }

    [TestMethod]
    public void HelmetsFull_EntersTheSeatAndPassesAtFifteenFramesPerSecond_WithoutScreenshotStallsInFps()
    {
        _world.ScreenshotCostSeconds = 1.5f;

        var script = Run("helmets_full", seconds: 230f, dt: 1f / 15f);

        Assert.IsTrue(script.IsDone);
        var line = StepLine("helmets_full");
        StringAssert.Contains(line, "result=PASS", line);
        StringAssert.Contains(line, "helmet_fit=on", line);
        StringAssert.Contains(line, "pictures=4", line);
        StringAssert.Contains(line, "pause_seconds=65", line);
        var slowest = float.Parse(Regex.Match(line, @"\bframe_slowest_ms=([0-9.]+)").Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.IsTrue(slowest < 200f, "screenshot stalls must not pollute battle FPS; slowest=" + slowest);
    }

    [TestMethod]
    public void HelmetsFull_ReportsActualBudgetState_NotTheStepsWish()
    {
        _world.HelmetsBudgetEnabled = false;

        var script = Run("helmets_full");

        Assert.IsTrue(script.IsDone);
        var line = StepLine("helmets_full");
        StringAssert.Contains(line, "helmet_fit=off", line);
    }

    [TestMethod]
    public void HelmetsFull_FewerThanTwoThousandNineHundredSoldiersAtStart_FailsWithWhyField()
    {
        _world.HelmetsAllies = 1400;
        _world.HelmetsEnemies = 1400;
        _world.RolesArmy = 1400;
        _world.EnemyArmy = 1400;

        var script = Run("helmets_full");

        Assert.IsTrue(script.IsDone);
        var line = StepLine("helmets_full");
        StringAssert.Contains(line, "result=FAIL", line);
        StringAssert.Contains(line, "why=field", line);
        StringAssert.Contains(line, "soldiers_start=2800", line);
    }

    [TestMethod]
    public void HelmetsFull_NoArmies_FailsImmediately()
    {
        _world.HelmetsAllies = 0;

        var script = Run("helmets_full", seconds: 30f);

        Assert.IsTrue(script.IsDone);
        StringAssert.Contains(StepLine("helmets_full"), "result=FAIL reason=no-armies");
    }

    [TestMethod]
    public void HelmetsFull_CameraPlacementRefused_FailsWithPlaceCamera()
    {
        _world.HelmetsPlaceCameraFails = true;

        var script = Run("helmets_full", seconds: 30f);

        Assert.IsTrue(script.IsDone);
        StringAssert.Contains(StepLine("helmets_full"), "result=FAIL reason=place-camera place=front");
    }

    [TestMethod]
    public void TryChoose_AcceptsHelmetsAloneTogetherOrWithEnter_AndRefusesOtherSteps()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose("helmets_full_off", out var offOnly, out var err1), err1);
        CollectionAssert.AreEqual(new[] { "helmets_full_off" }, offOnly.Select(s => s.Name).ToArray());

        Assert.IsTrue(SeatTrialSteps.TryChoose("helmets_full,helmets_full_off", out var both, out var err2), err2);
        CollectionAssert.AreEqual(new[] { "helmets_full_off", "helmets_full" }, both.Select(s => s.Name).ToArray());

        Assert.IsTrue(SeatTrialSteps.TryChoose("enter,helmets_full_off,helmets_full", out var withEnter, out var err3), err3);
        CollectionAssert.AreEqual(new[] { "enter", "helmets_full_off", "helmets_full" }, withEnter.Select(s => s.Name).ToArray());

        Assert.IsFalse(SeatTrialSteps.TryChoose("helmets_full,fly", out _, out var err4));
        StringAssert.Contains(err4, "fly");

        Assert.IsFalse(SeatTrialSteps.TryChoose("helmets_full,roles_full", out _, out var err5));
        StringAssert.Contains(err5, "helmets_full");
    }

    [TestMethod]
    public void HelmetsFull_PausesSixtyFiveSecondsAfterPreFightPictures_WithoutMissionTicks_ThenUnpausesResumesTickAndCharges()
    {
        var script = Run("helmets_full");

        Assert.IsTrue(script.IsDone);
        CollectionAssert.AreEqual(new[] { "final" }, _finished);
        Assert.AreEqual(1, _world.HelmetsPauseCalls);
        Assert.AreEqual(1, _world.HelmetsUnpauseCalls);
        Assert.IsFalse(_world.HelmetsBattlePaused);
        Assert.AreEqual(2, _world.HelmetsScreenshotsAtPause, "pause starts after the two pre-fight pictures");
        Assert.AreEqual(0, _world.HelmetsChargeOrdersBeforeUnpause, "charge must wait until after unpause");
        Assert.AreEqual(1, _world.ChargeOrders);
        Assert.AreEqual(0, _world.HelmetsMissionTicksWhilePaused);
        Assert.IsTrue(_world.HelmetsPausedAt.HasValue && _world.HelmetsUnpausedAt.HasValue);
        Assert.IsTrue(_world.HelmetsUnpausedAt!.Value - _world.HelmetsPausedAt!.Value >= HelmetsTrialRules.PauseSeconds);
        Assert.IsTrue(_world.HelmetsChargedAt.HasValue && _world.HelmetsChargedAt!.Value >= _world.HelmetsUnpausedAt!.Value);

        var beginIndex = _log.Lines.IndexOf("[SeatTrial] helmets_pause begin");
        var endIndex = _log.Lines.FindIndex(l => l.StartsWith("[SeatTrial] helmets_pause end seconds=", StringComparison.Ordinal));
        var stepIndex = _log.Lines.FindIndex(l => l.StartsWith("[SeatTrial] step=helmets_full ", StringComparison.Ordinal));
        Assert.IsTrue(beginIndex >= 0, "missing helmets_pause begin");
        Assert.IsTrue(endIndex > beginIndex, "helmets_pause end must follow begin");
        Assert.IsTrue(stepIndex > endIndex, "step line must follow helmets_pause end");
        Assert.AreEqual("[SeatTrial] helmets_pause end seconds=65", _log.Lines[endIndex]);

        var line = _log.Lines[stepIndex];
        StringAssert.Contains(line, "result=PASS", line);
        StringAssert.Contains(line, "pause_seconds=65", line);
        StringAssert.Contains(line, "stall_sampler=on", line);
    }

    [TestMethod]
    public void HelmetsFull_ReportsStallSamplerOff_WhenSettingIsOff()
    {
        _world.HelmetsStallSamplerEnabled = false;

        var script = Run("helmets_full");

        Assert.IsTrue(script.IsDone);
        StringAssert.Contains(StepLine("helmets_full"), "stall_sampler=off");
    }

    [TestMethod]
    public void HelmetsFull_WaitsForOneMissionTickAfterUnpause_BeforeCharging()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose("helmets_full", out var chosen, out var error), error);
        var script = new CommandTrialScript(_world, chosen, _log, _finished.Add);
        for (var i = 0; i < 1500 && !_world.HelmetsBattlePaused && !script.IsDone; i++)
            _world.Run(script, Frame, Frame);

        Assert.IsTrue(_world.HelmetsBattlePaused, "script should enter pause after pre-fight pictures");
        Assert.AreEqual(0, _world.ChargeOrders);

        var pauseFrames = (int)Math.Ceiling(66f / Frame);
        for (var i = 0; i < pauseFrames; i++)
        {
            _world.Time += Frame;
            _world.ScreenTick(script, Frame);
        }

        Assert.IsFalse(_world.HelmetsBattlePaused, "script should unpause after 65 real seconds on screen ticks alone");
        Assert.AreEqual(1, _world.HelmetsUnpauseCalls);
        Assert.IsTrue(_log.Lines.Contains("[SeatTrial] helmets_pause end seconds=65"));
        Assert.AreEqual(0, _world.ChargeOrders, "must wait for one resumed mission tick before charging");

        _world.MissionTick(script, Frame);
        Assert.AreEqual(1, _world.ChargeOrders, "resumed mission tick should issue ChargeAll");
    }

    [TestMethod]
    public void HelmetsFull_AbortDuringPause_UnpausesOnce()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose("helmets_full", out var chosen, out var error), error);
        var script = new CommandTrialScript(_world, chosen, _log, _finished.Add);
        for (var i = 0; i < 1500 && !_world.HelmetsBattlePaused && !script.IsDone; i++)
            _world.Run(script, Frame, Frame);

        Assert.IsTrue(_world.HelmetsBattlePaused);
        _world.ThrowInDeploymentWhenPaused = true;
        _world.Time += Frame;
        _world.ScreenTick(script, Frame);

        Assert.IsTrue(script.IsDone);
        CollectionAssert.AreEqual(new[] { "script_failed" }, _finished);
        Assert.IsFalse(_world.HelmetsBattlePaused, "abort must undo the held pause");
        Assert.AreEqual(1, _world.HelmetsPauseCalls);
        Assert.AreEqual(1, _world.HelmetsUnpauseCalls);

        _world.HelmetsUnpauseBattle();
        Assert.AreEqual(1, _world.HelmetsUnpauseCalls, "undo is idempotent");
    }

    [TestMethod]
    public void HelmetsFull_TimeoutDuringPause_UnpausesOnce()
    {
        var rows = new[] { new SeatTrialStep(HelmetsTrialRows.Full, Array.Empty<string>(), 40f) };
        var script = new CommandTrialScript(_world, rows, _log, _finished.Add);

        _world.Run(script, 60f, Frame);

        Assert.IsTrue(script.IsDone);
        CollectionAssert.AreEqual(new[] { "final" }, _finished);
        var line = StepLine("helmets_full");
        StringAssert.Contains(line, "result=FAIL", line);
        StringAssert.Contains(line, "reason=timeout waiting=pause", line);
        Assert.IsFalse(_world.HelmetsBattlePaused, "timeout during pause must undo the held pause");
        Assert.AreEqual(1, _world.HelmetsPauseCalls);
        Assert.AreEqual(1, _world.HelmetsUnpauseCalls);
    }
}
