using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Client.Features.MapTour;
using TAOM.Core.Logging;
using TAOM.Features.Autorun.Scenario;

namespace TAOM.Tests.Features.Autorun.Scenario;

/// <summary>The map tour of a campaign-new run (#1709): the arm key, the phase after the days, and the done file.</summary>
[TestClass]
public class ScenarioMapTourTests
{
    private const string Head = "kind=campaign-new\nout=E:\\x\\out\n";
    private const string Tour = "{\"stops\":[{\"name\":\"a=b\"}]}";

    private FakeCampaignAutorunHost _host = null!;
    private IModLogger _logger = null!;
    private IOutcomeLog _outcomes = null!;

    [TestInitialize]
    public void Init()
    {
        _host = new FakeCampaignAutorunHost();
        _logger = Substitute.For<IModLogger>();
        _outcomes = Substitute.For<IOutcomeLog>();
    }

    private static ScenarioPlan Plan(string extra, string head = Head) =>
        ScenarioPlan.Resolve(n => n == ScenarioPlan.EnvVar ? @"E:\arm.txt" : null, _ => true, _ => head + extra);

    private static void Run(ScenarioAutorunDriver driver, int ticks)
    {
        for (var i = 0; i < ticks; i++)
            driver.Tick(1f);
    }

    /// <summary>Menu, creation, the settled map and the wanted days: the next tick is the first one after them.</summary>
    private ScenarioAutorunDriver ToTheEndOfTheDays(string extra = "days=1\nmap_tour=" + Tour + "\n")
    {
        var plan = Plan(extra);
        Assert.IsTrue(plan.Armed, plan.Problem);
        var driver = new ScenarioAutorunDriver(plan, _host, _logger, _outcomes);
        _host.OnStart = () => _host.ScreenValue = AutorunScreen.CharacterCreation;
        Run(driver, 5);
        _host.ScreenValue = AutorunScreen.Map;
        _host.Days = 10.4;
        Run(driver, 6);
        Assert.AreEqual("Running", driver.PhaseName);
        _host.Days = 11.0;
        driver.Tick(1f);
        return driver;
    }

    private string Done(string key) =>
        _host.Files[ScenarioAutorunDone.DoneFile].Split('\n').First(l => l.StartsWith(key + "=", StringComparison.Ordinal)).Substring(key.Length + 1);

    [TestMethod]
    public void Resolve_MapTour_KeepsTheWholeLine()
    {
        var plan = Plan("map_tour=" + Tour + "\n");

        Assert.AreEqual(Tour, plan.MapTour);
        StringAssert.Contains(plan.Describe(), "map_tour=1");
        Assert.AreEqual(0, plan.Warnings.Count);
    }

    [TestMethod]
    public void Resolve_NoMapTour_IsNull()
    {
        Assert.IsNull(Plan("").MapTour);
        Assert.IsNull(Plan("map_tour=\n").MapTour);
        StringAssert.Contains(Plan("").Describe(), "map_tour=0");
    }

    [TestMethod]
    public void Resolve_MapTourOfAStoryRun_IsIgnored()
    {
        var plan = Plan("map_tour=" + Tour + "\n", "kind=story-mission\nout=E:\\x\\out\nmission=helms_deep_defend\n");

        Assert.IsTrue(plan.Armed);
        Assert.IsNull(plan.MapTour);
    }

    [DataTestMethod]
    [DataRow("days=0\nmap_tour=" + Tour + "\n")]
    [DataRow("map_tour=" + Tour + "\ndays=0\n")]
    public void Resolve_NoDays_IsTakenWithAMapTourOnly(string extra)
    {
        Assert.AreEqual(0, Plan(extra).Days);
        Assert.AreEqual(0, Plan(extra).Warnings.Count);
    }

    [TestMethod]
    public void Running_DaysDoneWithAMapTour_StartsItWithThePlan()
    {
        var driver = ToTheEndOfTheDays();

        Assert.AreEqual("MapTour", driver.PhaseName);
        Run(driver, 1);

        CollectionAssert.AreEqual(new[] { Tour }, _host.MapToursStarted);
        Assert.AreEqual(0, _host.Ends);
    }

    // #1755: the after commands run when the days are done, before the tour stops the campaign's time.
    [TestMethod]
    public void Running_DaysDoneWithATourAndAfterCommands_RunsTheCommandsBeforeTheTour()
    {
        var driver = ToTheEndOfTheDays("days=1\nafter=taom.x\nmap_tour=" + Tour + "\n");

        CollectionAssert.AreEqual(new[] { "taom.x" }, _host.CommandsRun);
        Assert.AreEqual("MapTour", driver.PhaseName);
        Assert.AreEqual(0, _host.MapToursStarted.Count);

        Run(driver, 3);

        CollectionAssert.AreEqual(new[] { Tour }, _host.MapToursStarted);
        Assert.AreEqual(1, _host.CommandsRun.Count);
    }

    [TestMethod]
    public void Running_DaysDoneWithoutAMapTour_Finishes()
    {
        ToTheEndOfTheDays("days=1\n");

        Assert.AreEqual("ok", Done("reason"));
        Assert.AreEqual(0, _host.MapToursStarted.Count);
        Assert.IsFalse(_host.Files[ScenarioAutorunDone.DoneFile].Contains("map_tour="));
    }

    [TestMethod]
    public void MapTour_WhileItRuns_WaitsAndNeverFastForwards()
    {
        var driver = ToTheEndOfTheDays();
        _host.LastSpeed = 0f;

        Run(driver, 900);

        Assert.AreEqual("MapTour", driver.PhaseName);
        Assert.AreEqual(1, _host.MapToursStarted.Count);
        Assert.AreEqual(0f, _host.LastSpeed);
    }

    [TestMethod]
    public void MapTour_Done_FinishesOk()
    {
        var driver = ToTheEndOfTheDays();
        Run(driver, 5);
        _host.MapTourEndValue = "done";
        Run(driver, 1);

        Assert.AreEqual("ok", Done("reason"));
        Assert.AreEqual("done", Done("map_tour"));
        Assert.AreEqual(1, _host.Ends);
    }

    [TestMethod]
    public void MapTour_EndsInAnotherWay_FailsWithItsReason()
    {
        var driver = ToTheEndOfTheDays();
        Run(driver, 5);
        _host.MapTourEndValue = "camera_moved";
        Run(driver, 1);

        Assert.AreEqual("map_tour_camera_moved", Done("reason"));
        Assert.AreEqual("camera_moved", Done("map_tour"));
        _outcomes.Received(1).Fail(ScenarioOutcomes.DoneId, Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public void MapTour_Refused_FailsAndLogsWhy()
    {
        _host.MapTourStarts = false;
        _host.MapTourMessage = "heights must be a list";
        var driver = ToTheEndOfTheDays();
        Run(driver, 1);

        Assert.AreEqual("map_tour_refused", Done("reason"));
        Assert.AreEqual("-", Done("map_tour"));
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("map_tour_refused: heights must be a list")));
    }

    [DataTestMethod]
    [DataRow("menu")]
    [DataRow("inquiry")]
    [DataRow("event")]
    [DataRow("notice")]
    [DataRow("time")]
    public void MapTour_TheMapIsNotFree_WaitsAndThenGivesUp(string what)
    {
        var driver = ToTheEndOfTheDays();
        _host.ScreenValue = what == "menu" ? AutorunScreen.MapMenu : AutorunScreen.Map;
        _host.InquiryActiveValue = what == "inquiry";
        _host.EventWindowWaiting = what == "event";
        _host.NoticeStays = _host.NoticeOpen = what == "notice";
        _host.TimeLockedValue = what == "time";

        Run(driver, 58);
        Assert.AreEqual("MapTour", driver.PhaseName);
        Assert.AreEqual(0, _host.MapToursStarted.Count);

        Run(driver, 3);
        Assert.AreEqual("map_tour_refused", Done("reason"));
    }

    [TestMethod]
    public void MapTour_OverTheWallLimit_Ends()
    {
        var driver = ToTheEndOfTheDays("days=1\nwall_limit_seconds=100\nmap_tour=" + Tour + "\n");

        Run(driver, 120);

        Assert.AreEqual("wall_limit", Done("reason"));
        Assert.AreEqual(1, _host.Ends);
    }

    [TestMethod]
    public void MapTourDone_IsTheReasonTheTourWrites()
    {
        Assert.AreEqual(MapTourMachine.Done, ScenarioRules.MapTourDone);
    }
}
