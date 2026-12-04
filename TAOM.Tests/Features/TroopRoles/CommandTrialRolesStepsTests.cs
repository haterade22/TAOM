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
/// The roles step of the command trial (#1649) against the stand-in: it passes on a battle where the roles were live, blows were scaled and
/// troops were placed, and it fails with the name of the fact when one of them is broken alone. The game is the only proof of the facts themselves.
/// </summary>
[TestClass]
public class CommandTrialRolesStepsTests
{
    private const float Frame = 1f / 30f;
    private const string Step = "roles_battle";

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

    // ---- a Troop Roles layer that works ----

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
    public void ThePassLine_CarriesEveryFactOfTheBrief_WithTheNumbersOfTheWorld()
    {
        Run(Step);

        var line = Line();
        StringAssert.Matches(line, new Regex(@"result=PASS live=true calls=\d+ scaled=\d+ charge=\d+ bonus=\d+ weak=0 might=\d+ resist=\d+ dynamic=\d+ bane=\d+ knock=\d+ stagger=\d+ fear=\d+ sway_deaths=\d+ drift_visits=\d+ shaken=\d+ rage_blows=\d+ aura_sources=\d+ aura_melee=\d+ aura_charge=\d+ poison_hits=\d+ poison_blades=\d+ poison_health=\d+\.\d set_blows=\d+ rears=\d+ reach_knockbacks=\d+ ward_rolls=\d+ warded=\d+ kd_rolls=\d+ knockdowns=\d+ pierced=\d+ rally_allies=\d+ placed=150 commanders=1 seconds=\d+\.\d "));
        Assert.IsTrue(Number(line, "calls") > 0);
        Assert.IsTrue(Number(line, "scaled") > 0);
        Assert.IsTrue(Number(line, "warded") <= Number(line, "ward_rolls"));
        Assert.IsTrue(Number(line, "knockdowns") <= Number(line, "kd_rolls"));
        Assert.IsFalse(line.Contains("why="));
    }

    [TestMethod]
    public void ThePassLine_EndsWithTheRallyFramesLengthAndTheTimeItRan()
    {
        Run(Step);

        StringAssert.Matches(Line(), new Regex(@" rally_slowest_ms=\d+\.\d{3} rally_slowest_at=\d+\.\d$"));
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

        Assert.IsTrue(_world.RolesReadTimes.Count > 20, "it read through the fight: " + _world.RolesReadTimes.Count);
        Assert.IsTrue(_world.RolesReadTimes.Count < 200, "two reads of every frame would be about 9000: " + _world.RolesReadTimes.Count);
        for (var i = 1; i < _world.RolesReadTimes.Count; i++)
            Assert.IsTrue(_world.RolesReadTimes[i] - _world.RolesReadTimes[i - 1] >= RolesTrialRules.ReadEverySeconds - 0.05f, "read " + i);
    }

    [TestMethod]
    public void TheStep_GivesTheChargeOrderOnce_AfterTheStartPicture()
    {
        Run(Step);

        Assert.AreEqual(1, _world.ChargeOrders);
        Assert.AreEqual("hud_roles_start.bmp", _world.Screenshots[0]);
    }

    // ---- the pictures ----

    [TestMethod]
    public void TheTwoPictures_AreTheStartAfterTheArmiesDeployAndTheFightAfterTheCharge()
    {
        Run(Step);

        CollectionAssert.AreEqual(new[] { "hud_roles_start.bmp", "hud_roles_fight.bmp" }, _world.Screenshots.ToArray());
        var deployedAt = _world.DeploymentFinishedAt!.Value;
        Assert.IsTrue(_world.ScreenshotTimes[0] >= deployedAt + RolesTrialRules.StartPictureSeconds - 0.1f, "the first picture is 4 s into the battle: " + _world.ScreenshotTimes[0]);
        Assert.IsTrue(_world.ScreenshotTimes[0] < deployedAt + RolesTrialRules.StartPictureSeconds + 1f, "and not much later: " + _world.ScreenshotTimes[0]);
        Assert.IsTrue(_world.ScreenshotTimes[1] > _world.ScreenshotTimes[0], "the second comes after the charge");
        Assert.AreEqual("2", Fact(Line(), "pictures"));
    }

    [TestMethod]
    public void TheFightPicture_IsTakenOnceMoreThanFortyBlowsWereScaled()
    {
        Run(Step);

        var scaledAtPicture = (_world.ScreenshotTimes[1] - _world.ScreenshotTimes[0]) * _world.ScaledBlowsPerSecond;
        Assert.IsTrue(scaledAtPicture >= RolesTrialRules.FightPictureScaled - 1f, "the melee was on at the picture: ~" + scaledAtPicture);
        Assert.IsTrue(_world.ScreenshotTimes[1] < _world.DeploymentFinishedAt!.Value + 40f, "a working fight shows its melee well before the latest time");
    }

    [TestMethod]
    public void TheFightPicture_IsTakenAtTheLatestTime_WhenNoBlowWasScaled()
    {
        _world.NoScaledBlows = true;

        Run(Step);

        Assert.AreEqual(2, _world.Screenshots.Count);
        var afterCharge = _world.ScreenshotTimes[1] - _world.DeploymentFinishedAt!.Value - RolesTrialRules.StartPictureSeconds;
        Assert.IsTrue(afterCharge >= RolesTrialRules.FightPictureLatestSeconds - 0.5f, "after " + afterCharge + " s");
        Assert.IsTrue(afterCharge < RolesTrialRules.FightPictureLatestSeconds + 3f, "after " + afterCharge + " s");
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
    public void TheWatch_EndsWhenTheOwnArmyHasLostSeventyPercent()
    {
        _world.EnemiesLostPerSecond = 0f;
        _world.AlliesLostPerSecond = 0.014f;

        Run(Step);

        var line = Line();
        Assert.AreEqual("loss", Fact(line, "ended"));
        Assert.IsTrue(Number(line, "watched") >= 49f && Number(line, "watched") < 53f, line);
        Assert.IsTrue(Number(line, "allies_left") <= 0.3f * Number(line, "allies_start"), line);
    }

    [TestMethod]
    public void TheWatch_EndsAtTheBudget_WhenNeitherSideBreaks()
    {
        _world.EnemiesLostPerSecond = 0f;
        _world.AlliesLostPerSecond = 0f;

        Run(Step);

        AssertPasses();
        var line = Line();
        Assert.AreEqual("budget", Fact(line, "ended"));
        Assert.IsTrue(Number(line, "watched") >= RolesTrialRules.WatchLimitSeconds, line);
        Assert.IsTrue(Number(line, "watched") < RolesTrialRules.WatchLimitSeconds + 2f, line);
        Assert.AreEqual(Fact(line, "allies_start"), Fact(line, "allies_left"));
    }

    [TestMethod]
    public void TheDefaultStandIn_LetsTheFightLastMoreThanAMinute()
    {
        Run(Step);

        Assert.IsTrue(Number(Line(), "watched") > 60f, Line());
    }

    // ---- each fact broken alone ----

    [DataTestMethod]
    [DataRow("live", "not-live")]
    [DataRow("calls", "no-blows")]
    [DataRow("scaled", "no-scaled")]
    [DataRow("placed", "no-placed")]
    [DataRow("placed", "negative-placed")]
    [DataRow("warded", "warded-above-rolls")]
    [DataRow("knockdowns", "knockdowns-above-rolls")]
    [DataRow("seconds", "seconds-not-a-number")]
    public void AFactBrokenAlone_FailsTheStep_AndNamesItInTheFacts(string why, string broken)
    {
        switch (broken)
        {
            case "not-live": _world.RolesLive = false; break;
            case "no-blows": _world.NoBlows = true; break;
            case "no-scaled": _world.NoScaledBlows = true; break;
            case "no-placed": _world.NoPlaced = true; break;
            case "negative-placed": _world.NegativePlaced = true; break;
            case "warded-above-rolls": _world.WardedAboveRolls = true; break;
            case "knockdowns-above-rolls": _world.KnockdownsAboveRolls = true; break;
            default: _world.SecondsNotANumber = true; break;
        }

        Run(Step);

        AssertFails("why=" + why + " ");
        CollectionAssert.AreEqual(new[] { "final" }, _finished, "the run still ends: the verdict is the step's line");
    }

    [TestMethod]
    public void ANotANumberInTheSeconds_IsReadAsNanInTheLine()
    {
        _world.SecondsNotANumber = true;

        Run(Step);

        Assert.AreEqual("nan", Fact(Line(), "seconds"));
    }

    [TestMethod]
    public void ABrokenBattle_StillWritesEveryNumberItCounted()
    {
        _world.NoScaledBlows = true;

        Run(Step);

        var line = Line();
        Assert.IsTrue(Number(line, "calls") > 0, line);
        Assert.AreEqual(0f, Number(line, "scaled"), line);
        Assert.AreEqual(150f, Number(line, "placed"), line);
    }

    [TestMethod]
    public void WhenNoSideHasSoldiers_TheStepFailsWithTheReason()
    {
        _world.RolesArmy = 0;

        Run(Step);

        AssertFails("reason=no-armies");
        Assert.AreEqual(0, _world.ChargeOrders, "no order is given to a field with nobody on it");
    }

    // ---- the table ----

    [TestMethod]
    public void TheRolesRow_HasAHandler()
    {
        CollectionAssert.Contains(CommandTrialScript.HandlerNames.ToList(), RolesTrialRows.Battle);
    }
}
