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
/// The two thousand-soldier steps of the command trial (#1649) against the stand-in: roles_thousand with the roles live and roles_thousand_off as its control. Each records the
/// length of every frame from the charge to the end of the watch, and passes when it measured the state its name says. The game is the only proof of the numbers.
/// </summary>
[TestClass]
public class CommandTrialThousandStepsTests
{
    private const string On = "roles_thousand";
    private const string Off = "roles_thousand_off";

    private CommandTrialWorld _world = null!;
    private ListLogger _log = null!;
    private List<string> _finished = null!;

    [TestInitialize]
    public void Setup()
    {
        _world = new CommandTrialWorld { RolesArmy = 500, EnemyArmy = 500, AlliesLostPerSecond = 0.002f, EnemiesLostPerSecond = 0.003f };
        _log = new ListLogger();
        _finished = new List<string>();
    }

    private void Run(string step, params float[] frameCycle)
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose(step, out var chosen, out var error), error);
        var script = new CommandTrialScript(_world, chosen, _log, _finished.Add);
        _world.Run(script, 900f, frameCycle.Length == 0 ? new[] { 1f / 40f } : frameCycle);
        Assert.IsTrue(script.IsDone, "the run ended");
    }

    private string Line(string step) => _log.Lines.Single(l => l.StartsWith("[SeatTrial] step=" + step + " ", StringComparison.Ordinal));

    private static float Number(string line, string key)
    {
        var match = Regex.Match(line, @"\b" + key + @"=(\S+)");
        Assert.IsTrue(match.Success, key + " is not in: " + line);
        return float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    [TestMethod]
    public void TheRolesStep_OnAWorkingBuild_Passes_AndSaysTheRolesWereOn()
    {
        Run(On);

        var line = Line(On);
        StringAssert.Contains(line, "result=PASS roles=on live=true ", line);
        CollectionAssert.AreEqual(new[] { "final" }, _finished);
    }

    [TestMethod]
    public void TheControl_WithTheRolesNotLive_Passes_AndSaysTheRolesWereOff()
    {
        _world.RolesLive = false;

        Run(Off);

        StringAssert.Contains(Line(Off), "result=PASS roles=off live=false ");
    }

    [TestMethod]
    public void TheControl_WithTheRolesLive_Fails_BecauseItIsNoControl()
    {
        Run(Off);

        StringAssert.Contains(Line(Off), "result=FAIL why=roles_on ");
    }

    [TestMethod]
    public void TheRolesStep_WithTheRolesNotLive_Fails()
    {
        _world.RolesLive = false;

        Run(On);

        StringAssert.Contains(Line(On), "result=FAIL why=live ");
    }

    [TestMethod]
    public void TheFrameFacts_AreThoseOfTheFramesBetweenTheChargeAndTheEndOfTheWatch()
    {
        Run(On);

        var line = Line(On);
        var watched = Number(line, "watched");
        Assert.AreEqual(25f, Number(line, "frame_mean_ms"), 0.11f, line);
        Assert.AreEqual(40f, Number(line, "fps"), 0.2f, line);
        Assert.AreEqual(watched * 40f, Number(line, "frames"), 3f, "only the frames of the watch are counted: " + line);
        Assert.AreEqual(0f, Number(line, "frames_over_33ms"), line);
    }

    [TestMethod]
    public void AStutter_ShowsInTheSlowestFrameAndTheSlowFrameCount_AndFailsNothing()
    {
        Run(On, 0.020f, 0.020f, 0.020f, 0.100f);

        var line = Line(On);
        StringAssert.Contains(line, "result=PASS", line);
        Assert.AreEqual(100f, Number(line, "frame_slowest_ms"), 0.11f, line);
        Assert.AreEqual(40f, Number(line, "frame_mean_ms"), 0.11f, line);
        Assert.IsTrue(Number(line, "frames_over_33ms") > 100f, line);
        Assert.IsTrue(Number(line, "frame_p50_ms") < 22f, line);
        Assert.IsTrue(Number(line, "frame_p99_ms") > 99f, line);
    }

    [TestMethod]
    public void TheLine_SaysHowManySecondsAfterTheChargeTheSlowestFrameBegan()
    {
        var cycle = new float[40000];
        for (var i = 0; i < cycle.Length; i++)
            cycle[i] = 0.025f;
        cycle[1200] = 0.300f;
        _world.AlliesLostPerSecond = 0f;
        _world.EnemiesLostPerSecond = 0f;

        Run(On, cycle);

        var line = Line(On);
        Assert.AreEqual(300f, Number(line, "frame_slowest_ms"), 0.11f, line);
        var chargeAt = _world.DeploymentFinishedAt!.Value + ThousandTrialRules.DeploySeconds + ThousandTrialRules.PictureLeadSeconds;
        Assert.AreEqual(1200 * 0.025f - chargeAt, Number(line, "frame_slowest_at"), 0.1f, line);
    }

    [TestMethod]
    public void TheField_IsReportedAsItsPeakAndItsMean_AndAFieldThatWasNeverFullFailsTheStep()
    {
        Run(On);

        var line = Line(On);
        Assert.AreEqual(1000f, Number(line, "soldiers_peak"), line);
        Assert.IsTrue(Number(line, "soldiers_mean") < 1000f && Number(line, "soldiers_mean") > 500f, line);

        Setup();
        _world.RolesArmy = 200;
        _world.EnemyArmy = 200;
        Run(On);

        StringAssert.Contains(Line(On), "result=FAIL why=field ");
    }

    [TestMethod]
    public void TheWatch_EndsAtItsLimit_WhenNoSideBreaks()
    {
        _world.AlliesLostPerSecond = 0f;
        _world.EnemiesLostPerSecond = 0f;

        Run(On);

        var line = Line(On);
        StringAssert.Contains(line, "ended=budget", line);
        Assert.IsTrue(Number(line, "watched") >= ThousandTrialRules.WatchLimitSeconds && Number(line, "watched") < ThousandTrialRules.WatchLimitSeconds + 2f, line);
    }

    [TestMethod]
    public void TheWatch_EndsEarlier_WhenASideHasLostItsShare()
    {
        _world.EnemiesLostPerSecond = 0.02f;

        Run(On);

        var line = Line(On);
        StringAssert.Contains(line, "ended=loss", line);
        Assert.IsTrue(Number(line, "watched") < 40f, line);
    }

    [TestMethod]
    public void TheStep_TakesItsOnePictureTwoSecondsBeforeTheChargeOrder()
    {
        Run(On);

        CollectionAssert.AreEqual(new[] { "hud_roles_thousand.bmp" }, _world.Screenshots.ToArray());
        Assert.AreEqual(1, _world.ChargeOrders);
        var pictureAt = _world.ScreenshotTimes.Single();
        Assert.AreEqual(_world.DeploymentFinishedAt!.Value + ThousandTrialRules.DeploySeconds, pictureAt, 0.1f);
        var firstRead = _world.RolesReadTimes[0];
        Assert.AreEqual(pictureAt + ThousandTrialRules.PictureLeadSeconds, firstRead, 0.1f, "the first read of the counts is at the charge order");
    }

    [TestMethod]
    public void APictureThatStallsTheGame_IsNotAMeasuredFrame()
    {
        _world.ScreenshotCostSeconds = 0.5f;

        Run(On);

        var line = Line(On);
        Assert.AreEqual(25f, Number(line, "frame_slowest_ms"), 0.11f, line);
        Assert.AreEqual(0f, Number(line, "frames_over_33ms"), line);
    }

    [TestMethod]
    public void TheFrameLengths_ComeFromTheHostsOwnClock_NotFromTheFrameTimeTheScreenTickIsGiven()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose(On, out var chosen, out var error), error);
        var script = new CommandTrialScript(_world, chosen, _log, _finished.Add);
        for (var frame = 0; frame < 40 * 400 && !script.IsDone; frame++)
        {
            _world.Time += 0.050f;
            _world.ScreenTick(script, 1f / 15f);
            _world.MissionTick(script, 1f / 15f);
        }

        Assert.IsTrue(script.IsDone, "the run ended");
        Assert.AreEqual(50f, Number(Line(On), "frame_mean_ms"), 0.11f, Line(On));
    }

    [TestMethod]
    public void TheStep_ReadsOnlyInTheMissionTick_OnceASecond()
    {
        Run(On);

        Assert.AreEqual(0, _world.RolesReadsOutsideTheMissionTick);
        Assert.AreEqual(0, _world.WritesOutsideTheMissionTick.Count, string.Join(", ", _world.WritesOutsideTheMissionTick));
        Assert.IsTrue(_world.RolesReadTimes.Count < 200, "a read on every frame would be thousands: " + _world.RolesReadTimes.Count);
    }

    [TestMethod]
    public void WhenNoSideHasSoldiers_TheStepFailsWithTheReason()
    {
        _world.RolesArmy = 0;
        _world.EnemyArmy = 0;

        Run(On);

        StringAssert.Contains(Line(On), "result=FAIL reason=no-armies");
        Assert.AreEqual(0, _world.ChargeOrders);
    }

    [TestMethod]
    public void TheLargeBattle_PassesWithItsWholeField_AndFailsWhenAThousandStood()
    {
        _world.RolesArmy = 950;
        _world.EnemyArmy = 900;
        Run(RolesTrialRows.Full);
        StringAssert.Contains(Line(RolesTrialRows.Full), "result=PASS roles=on live=true ");

        Setup();
        Run(RolesTrialRows.Full);
        StringAssert.Contains(Line(RolesTrialRows.Full), "result=FAIL why=field ");
    }

    [TestMethod]
    public void EveryRow_HasAHandler()
    {
        CollectionAssert.Contains(CommandTrialScript.HandlerNames.ToList(), RolesTrialRows.Full);
        CollectionAssert.Contains(CommandTrialScript.HandlerNames.ToList(), RolesTrialRows.Thousand);
        CollectionAssert.Contains(CommandTrialScript.HandlerNames.ToList(), RolesTrialRows.ThousandOff);
    }
}
