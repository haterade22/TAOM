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
/// The roles_screen step of the command trial (#1649) against the stand-in: the AI side of the spear behaviour. It passes when the roles were live and the AI placed a screen or formed a brace,
/// and it fails with the name of the first fact that is missing. The game is the only proof of the facts themselves.
/// </summary>
[TestClass]
public class CommandTrialScreenStepsTests
{
    private const float Frame = 1f / 30f;
    private const string Step = "roles_screen";

    private CommandTrialWorld _world = null!;
    private ListLogger _log = null!;
    private List<string> _finished = null!;
    private float _frame = Frame;

    [TestInitialize]
    public void Setup()
    {
        _world = new CommandTrialWorld { RolesArmy = 60, EnemyArmy = 70, AlliesLostPerSecond = 0.002f, EnemiesLostPerSecond = 0.008f };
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

    // ---- a battle that ran ----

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
        StringAssert.Matches(line, new Regex(@"^\[SeatTrial\] step=roles_screen result=PASS live=true calls=\d+ ai_screens=\d+ ai_braces=\d+ ai_rings=\d+ set_blows=\d+ rears=\d+ bonus=\d+ seconds=\d+\.\d watched=\d+\.\d ended=(loss|budget) allies_start=60 allies_left=\d+ enemies_start=70 enemies_left=\d+ archers_start=30 archers_left=\d+ pictures=1$"));
        Assert.IsTrue(Number(line, "ai_screens") + Number(line, "ai_braces") > 0);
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
            Assert.IsTrue(times[i] - times[i - 1] >= ScreenTrialRules.ReadEverySeconds - 0.05f, "read " + i);
    }

    [TestMethod]
    public void TheStep_GivesTheChargeOrderOnce_AndOnePicture()
    {
        Run(Step);

        Assert.AreEqual(1, _world.ChargeOrders);
        CollectionAssert.AreEqual(new[] { "hud_roles_screen.bmp" }, _world.Screenshots.ToArray());
    }

    // ---- the archers ----

    [TestMethod]
    public void TheStep_CountsTheEnemyArchersById_AtTheStartAndOnEachRead()
    {
        Run(Step);

        Assert.IsTrue(_world.TroopCounted.Count > 20, "counted through the fight: " + _world.TroopCounted.Count);
        Assert.IsTrue(_world.TroopCounted.All(id => id == "gundabad_archer"), string.Join(",", _world.TroopCounted.Distinct()));
    }

    [TestMethod]
    public void TheArcherCounts_ArePrintedAtTheStartAndAtTheEnd()
    {
        _world.EnemyArchers = 28;
        _world.ArchersLostPerSecond = 0.005f;

        Run(Step);

        var line = Line();
        Assert.AreEqual("28", Fact(line, "archers_start"), line);
        var left = Number(line, "archers_left");
        var watched = Number(line, "watched");
        Assert.IsTrue(left < 28f, line);
        Assert.AreEqual(Math.Round(28f * (1f - 0.005f * (watched - 0.5f))), left, 1.5f, line);
    }

    [TestMethod]
    public void WhenNoArcherLives_TheStepStillPasses_AndPrintsZero()
    {
        _world.EnemyArchers = 0;

        Run(Step);

        AssertPasses();
        Assert.AreEqual("0", Fact(Line(), "archers_start"));
        Assert.AreEqual("0", Fact(Line(), "archers_left"));
    }

    // ---- the picture ----

    [TestMethod]
    public void ThePicture_IsTakenOnce_TwentyFiveSecondsAfterTheCharge()
    {
        Run(Step);

        var deployedAt = _world.DeploymentFinishedAt!.Value;
        var at = _world.ScreenshotTimes.Single();
        var afterCharge = at - deployedAt - ScreenTrialRules.DeploySeconds;
        Assert.IsTrue(afterCharge >= ScreenTrialRules.PictureAtSeconds - 0.5f, "after " + afterCharge + " s");
        Assert.IsTrue(afterCharge < ScreenTrialRules.PictureAtSeconds + 0.5f, "after " + afterCharge + " s");
        Assert.AreEqual("1", Fact(Line(), "pictures"));
    }

    [TestMethod]
    public void ThePicture_DoesNotWaitForBlows_ItsTimeIsFixed()
    {
        _world.NoBlows = true;

        Run(Step);

        var afterCharge = _world.ScreenshotTimes.Single() - _world.DeploymentFinishedAt!.Value - ScreenTrialRules.DeploySeconds;
        Assert.IsTrue(afterCharge >= ScreenTrialRules.PictureAtSeconds - 0.5f && afterCharge < ScreenTrialRules.PictureAtSeconds + 0.5f, "after " + afterCharge + " s");
    }

    [TestMethod]
    public void NoPicture_IsTaken_WhenTheWatchEndsFirst()
    {
        _world.EnemiesLostPerSecond = 0.2f;

        Run(Step);

        Assert.AreEqual(0, _world.Screenshots.Count);
        Assert.AreEqual("0", Fact(Line(), "pictures"));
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
    public void TheWatch_EndsAtAboutOneHundredSeconds_WhenNeitherSideBreaks()
    {
        _world.EnemiesLostPerSecond = 0f;
        _world.AlliesLostPerSecond = 0f;

        Run(Step);

        AssertPasses();
        var line = Line();
        Assert.AreEqual("budget", Fact(line, "ended"));
        Assert.IsTrue(Number(line, "watched") >= ScreenTrialRules.WatchLimitSeconds, line);
        Assert.IsTrue(Number(line, "watched") < ScreenTrialRules.WatchLimitSeconds + 2f, line);
        Assert.AreEqual(Fact(line, "allies_start"), Fact(line, "allies_left"));
    }

    // ---- what the AI did ----

    [TestMethod]
    public void ABraceWithNoScreen_Passes()
    {
        _world.AiScreensOverride = 0;

        Run(Step);

        AssertPasses();
        Assert.AreEqual("0", Fact(Line(), "ai_screens"));
    }

    [TestMethod]
    public void AScreenWithNoBrace_Passes()
    {
        _world.AiBracesOverride = 0;

        Run(Step);

        AssertPasses();
        Assert.AreEqual("0", Fact(Line(), "ai_braces"));
    }

    // ---- each fact broken alone ----

    [DataTestMethod]
    [DataRow("not_live", "not-live")]
    [DataRow("ai_idle", "idle")]
    [DataRow("ai_idle", "negative")]
    public void AFactBrokenAlone_FailsTheStep_AndNamesItInTheFacts(string why, string broken)
    {
        switch (broken)
        {
            case "not-live": _world.RolesLive = false; break;
            case "idle": _world.AiScreensOverride = 0; _world.AiBracesOverride = 0; break;
            default: _world.AiScreensOverride = -2; _world.AiBracesOverride = -1; break;
        }

        Run(Step);

        AssertFails("why=" + why + " ");
        CollectionAssert.AreEqual(new[] { "final" }, _finished, "the run still ends: the verdict is the step's line");
    }

    [TestMethod]
    public void AnIdleAi_StillWritesEveryNumberItCounted()
    {
        _world.AiScreensOverride = 0;
        _world.AiBracesOverride = 0;

        Run(Step);

        var line = Line();
        Assert.IsTrue(Number(line, "calls") > 0, line);
        Assert.AreEqual(0f, Number(line, "ai_screens"), line);
        Assert.AreEqual(0f, Number(line, "ai_braces"), line);
        Assert.AreEqual(60f, Number(line, "allies_start"), line);
        Assert.AreEqual(30f, Number(line, "archers_start"), line);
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
        CollectionAssert.Contains(CommandTrialScript.HandlerNames.ToList(), RolesTrialRows.Screen);
    }
}
