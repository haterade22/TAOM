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
/// The roles_spears step of the command trial (#1652 slice 10) against the stand-in: a measurement of the reach trait. It passes when the roles were live, blows reached the damage
/// hook and a polearm thrust of a reach troop landed on a man on foot, and it fails with the name of the first fact that is missing. The knock-back count is reported and not required.
/// The game is the only proof of the facts themselves.
/// </summary>
[TestClass]
public class CommandTrialSpearsStepsTests
{
    private const float Frame = 1f / 30f;
    private const string Step = "roles_spears";

    private CommandTrialWorld _world = null!;
    private ListLogger _log = null!;
    private List<string> _finished = null!;
    private float _frame = Frame;

    [TestInitialize]
    public void Setup()
    {
        _world = new CommandTrialWorld { RolesArmy = 60, EnemyArmy = 60, AlliesLostPerSecond = 0.002f, EnemiesLostPerSecond = 0.008f };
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

    // ---- a measurement that ran ----

    [TestMethod]
    public void TheBattle_OnAWorkingBuild_Passes()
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
    public void ThePassLine_CarriesEveryFactOfTheBrief_InItsOrder()
    {
        Run(Step);

        var line = Line();
        StringAssert.Matches(line, new Regex(@"^\[SeatTrial\] step=roles_spears result=PASS live=true calls=\d+ reach_thrusts=\d+ reach_asks=\d+ reach_knockbacks=\d+ nontip_blows=\d+ set_blows=\d+ seconds=\d+\.\d watched=\d+\.\d ended=(loss|budget) allies_start=60 allies_left=\d+ enemies_start=60 enemies_left=\d+ pictures=1$"));
        Assert.IsTrue(Number(line, "calls") > 0);
        Assert.IsTrue(Number(line, "reach_thrusts") > 0);
        Assert.IsFalse(line.Contains("why="));
    }

    [TestMethod]
    public void TheStep_ReadsOnlyInTheMissionTick_AndWritesOnlyThere()
    {
        Run(Step);

        Assert.AreEqual(0, _world.RolesReadsOutsideTheMissionTick);
        Assert.AreEqual(0, _world.WritesOutsideTheMissionTick.Count, string.Join(", ", _world.WritesOutsideTheMissionTick));
    }

    [TestMethod]
    public void TheStep_ReadsTheCountsOnceASecond_NotOnEveryFrame()
    {
        Run(Step);

        var times = _world.RolesReadTimes;
        Assert.IsTrue(times.Count > 20, "it read through the fight: " + times.Count);
        Assert.IsTrue(times.Count < 200, "a read on every frame would be about 4000: " + times.Count);
        for (var i = 1; i < times.Count; i++)
            Assert.IsTrue(times[i] - times[i - 1] >= SpearsTrialRules.ReadEverySeconds - 0.05f, "read " + i);
    }

    [TestMethod]
    public void TheStep_GivesTheChargeOrderOnce_AndOnePicture()
    {
        Run(Step);

        Assert.AreEqual(1, _world.ChargeOrders);
        CollectionAssert.AreEqual(new[] { "hud_roles_spears.bmp" }, _world.Screenshots.ToArray());
    }

    // ---- the picture ----

    [TestMethod]
    public void ThePicture_IsTakenOnceInTheMelee_AfterTheCharge_AndBeforeTheWatchEnds()
    {
        Run(Step);

        var deployedAt = _world.DeploymentFinishedAt!.Value;
        var at = _world.ScreenshotTimes.Single();
        Assert.IsTrue(at > deployedAt + SpearsTrialRules.DeploySeconds, "after the charge: " + at);
        var callsAtPicture = (at - deployedAt - SpearsTrialRules.DeploySeconds) * _world.BlowsPerSecond;
        Assert.IsTrue(callsAtPicture >= SpearsTrialRules.PictureCalls - _world.BlowsPerSecond, "the melee was on at the picture: ~" + callsAtPicture + " blows");
        Assert.IsTrue(at < deployedAt + SpearsTrialRules.DeploySeconds + SpearsTrialRules.PictureLatestSeconds, "a working fight shows its melee before the latest time");
        Assert.AreEqual("1", Fact(Line(), "pictures"));
    }

    [TestMethod]
    public void ThePicture_IsTakenAtTheLatestTime_WhenNoBlowLands()
    {
        _world.NoBlows = true;

        Run(Step);

        Assert.AreEqual(1, _world.Screenshots.Count);
        var afterCharge = _world.ScreenshotTimes[0] - _world.DeploymentFinishedAt!.Value - SpearsTrialRules.DeploySeconds;
        Assert.IsTrue(afterCharge >= SpearsTrialRules.PictureLatestSeconds - 0.5f, "after " + afterCharge + " s");
        Assert.IsTrue(afterCharge < SpearsTrialRules.PictureLatestSeconds + 3f, "after " + afterCharge + " s");
    }

    // ---- when the watch ends ----

    [TestMethod]
    public void TheWatch_EndsWhenTheEnemyHasLostSeventyPercent()
    {
        _world.EnemiesLostPerSecond = 0.01f;
        _world.AlliesLostPerSecond = 0f;

        Run(Step);

        AssertPasses();
        var line = Line();
        Assert.AreEqual("loss", Fact(line, "ended"));
        Assert.IsTrue(Number(line, "watched") >= 69f && Number(line, "watched") < 73f, line);
        Assert.IsTrue(Number(line, "enemies_left") <= 0.3f * Number(line, "enemies_start"), line);
    }

    [TestMethod]
    public void TheWatch_EndsWhenTheOwnSideHasLostSeventyPercent_Too()
    {
        _world.EnemiesLostPerSecond = 0f;
        _world.AlliesLostPerSecond = 0.01f;

        Run(Step);

        var line = Line();
        Assert.AreEqual("loss", Fact(line, "ended"));
        Assert.IsTrue(Number(line, "watched") >= 69f && Number(line, "watched") < 73f, line);
        Assert.IsTrue(Number(line, "allies_left") <= 0.3f * Number(line, "allies_start"), line);
    }

    [TestMethod]
    public void TheWatch_EndsAtAboutNinetySeconds_WhenNeitherSideBreaks()
    {
        _world.EnemiesLostPerSecond = 0f;
        _world.AlliesLostPerSecond = 0f;

        Run(Step);

        AssertPasses();
        var line = Line();
        Assert.AreEqual("budget", Fact(line, "ended"));
        Assert.IsTrue(Number(line, "watched") >= SpearsTrialRules.WatchLimitSeconds, line);
        Assert.IsTrue(Number(line, "watched") < SpearsTrialRules.WatchLimitSeconds + 2f, line);
        Assert.AreEqual(Fact(line, "allies_start"), Fact(line, "allies_left"));
    }

    // ---- a measurement, not a proof of the knock-back ----

    [TestMethod]
    public void NoKnockbackAtAll_StillPasses_AndIsReportedAsZero()
    {
        _world.ReachKnockbacksOverride = 0;

        Run(Step);

        AssertPasses();
        Assert.AreEqual("0", Fact(Line(), "reach_knockbacks"));
    }

    [TestMethod]
    public void TheAsks_AreReported_AndNotRequired()
    {
        _world.ReachAsksOverride = 0;

        Run(Step);

        AssertPasses();
        Assert.AreEqual("0", Fact(Line(), "reach_asks"));
    }

    // ---- each fact broken alone ----

    [DataTestMethod]
    [DataRow("live", "not-live")]
    [DataRow("calls", "no-blows")]
    [DataRow("calls", "negative-calls")]
    [DataRow("reach_thrusts", "no-thrusts")]
    [DataRow("reach_thrusts", "negative-thrusts")]
    public void AFactBrokenAlone_FailsTheStep_AndNamesItInTheFacts(string why, string broken)
    {
        switch (broken)
        {
            case "not-live": _world.RolesLive = false; break;
            case "no-blows": _world.NoBlows = true; break;
            case "negative-calls": _world.CallsOverride = -5; break;
            case "no-thrusts": _world.ReachThrustsOverride = 0; break;
            default: _world.ReachThrustsOverride = -2; break;
        }

        Run(Step);

        AssertFails("why=" + why + " ");
        CollectionAssert.AreEqual(new[] { "final" }, _finished, "the run still ends: the verdict is the step's line");
    }

    [TestMethod]
    public void ABrokenBattle_StillWritesEveryNumberItCounted()
    {
        _world.ReachThrustsOverride = 0;

        Run(Step);

        var line = Line();
        Assert.IsTrue(Number(line, "calls") > 0, line);
        Assert.AreEqual(0f, Number(line, "reach_thrusts"), line);
        Assert.IsTrue(Number(line, "reach_asks") > 0, line);
        Assert.AreEqual(60f, Number(line, "allies_start"), line);
    }

    [TestMethod]
    public void WhenNoSideHasSoldiers_TheStepFailsWithTheReason()
    {
        _world.RolesArmy = 0;
        _world.EnemyArmy = 0;

        Run(Step);

        AssertFails("reason=no-armies");
        Assert.AreEqual(0, _world.ChargeOrders, "no order is given to a field with nobody on it");
    }

    // ---- the table ----

    [TestMethod]
    public void TheRow_HasAHandler()
    {
        CollectionAssert.Contains(CommandTrialScript.HandlerNames.ToList(), RolesTrialRows.Spears);
    }
}
