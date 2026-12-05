using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.Autorun.Scenario;

namespace TAOM.Tests.Features.Autorun.Scenario;

[TestClass]
public class ScenarioLoadDriverTests
{
    private const string Head = "kind=campaign-load\nout=E:\\x\\out\nsave=TAOMAutorun_load_20261203-160000\n";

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

    private ScenarioAutorunDriver Driver(string extra = "")
    {
        var plan = ScenarioPlan.Resolve(n => n == ScenarioPlan.EnvVar ? @"E:\arm.txt" : null, _ => true, _ => Head + extra);
        Assert.IsTrue(plan.Armed, plan.Problem);
        return new ScenarioAutorunDriver(plan, _host, _logger, _outcomes);
    }

    private static void Run(ScenarioAutorunDriver driver, int ticks, float dt = 1f)
    {
        for (var i = 0; i < ticks; i++)
            driver.Tick(dt);
    }

    private ScenarioAutorunDriver ToRunning(string extra = "", AutorunScreen mapScreen = AutorunScreen.Map, double startDays = 150.4)
    {
        var driver = Driver(extra);
        _host.OnLoad = () => _host.ScreenValue = AutorunScreen.Other;
        Run(driver, 4);
        Assert.AreEqual("Loading", driver.PhaseName);
        driver.Tick(1f);
        _host.ScreenValue = mapScreen;
        _host.Days = startDays;
        driver.Tick(1f);
        Assert.AreEqual("WaitMap", driver.PhaseName);
        Run(driver, 5);
        Assert.AreEqual("Running", driver.PhaseName);
        return driver;
    }

    private string Done() => _host.Files[ScenarioAutorunDone.DoneFile];

    private static string Value(string text, string key) =>
        text.Split('\n').First(l => l.StartsWith(key + "=", StringComparison.Ordinal)).Substring(key.Length + 1);

    private int InfoLogs(string contains) =>
        _logger.ReceivedCalls().Count(c => c.GetMethodInfo().Name == "LogInfo" && c.GetArguments()[0] is string s && s.Contains(contains));

    [TestMethod]
    public void Tick_MenuSettled_LoadsSaveOnceWithoutStartingNewOrCreation()
    {
        var driver = Driver();
        _host.OnLoad = () => _host.ScreenValue = AutorunScreen.Other;

        Run(driver, 4);

        Assert.AreEqual(1, _host.Loads);
        Assert.AreEqual("TAOMAutorun_load_20261203-160000", _host.LastSaveName);
        Assert.AreEqual(0, _host.Starts);
        Assert.AreEqual(0, _host.VideoFinishes);
        Assert.AreEqual(0, _host.CreationCalls);
        Assert.AreEqual(0, _host.OptionsSet.Count);
        Assert.AreEqual("Loading", driver.PhaseName);
        Assert.AreEqual(1, InfoLogs("loading save='TAOMAutorun_load_20261203-160000'"));
        Assert.AreEqual(1, InfoLogs("loaded save='TAOMAutorun_load_1'"));
    }

    [TestMethod]
    public void Tick_BlockingLoadFrameDt_DoesNotConsumeLoadOrMapSettleTime()
    {
        var driver = Driver();
        _host.OnLoad = () => _host.ScreenValue = AutorunScreen.Other;
        Run(driver, 4);

        driver.Tick(900f);

        Assert.AreEqual("Loading", driver.PhaseName);
        Assert.IsFalse(_host.Files.ContainsKey(ScenarioAutorunDone.DoneFile));
    }

    [TestMethod]
    public void Tick_LoadRefused_FinishesLoadFailedClosesInquiryAndNeverRetries()
    {
        _host.LoadResult = false;
        _host.LoadMessage = "MBSaveLoad.LoadSaveGameData returned null";
        _host.OnLoad = () => _host.InquiryTitle = "A problem occured";
        var driver = Driver();

        Run(driver, 20);

        Assert.AreEqual(1, _host.Loads);
        Assert.AreEqual(0, _host.Accepts);
        Assert.AreEqual(1, _host.InquiriesHidden);
        Assert.IsNull(_host.InquiryTitle);
        StringAssert.StartsWith(Value(Done(), "reason"), "load_failed:");
        StringAssert.Contains(Value(Done(), "reason"), "returned null");
        StringAssert.Contains(Value(Done(), "reason"), "A problem occured");
        Assert.AreEqual(1, _host.Restores);
        _outcomes.Received(1).Fail(ScenarioOutcomes.LoadDoneId, "", Arg.Is<string>(d => d.StartsWith("reason=load_failed:")));
    }

    [TestMethod]
    public void Tick_InquiryOpenedWhileLoading_ClosesWithoutButtonWritesTitleAndEndsAtOnce()
    {
        var driver = Driver();
        _host.OnLoad = () => _host.ScreenValue = AutorunScreen.Other;
        Run(driver, 4);
        _host.InquiryTitle = "Module Mismatch";

        driver.Tick(1f);

        Assert.AreEqual(0, _host.Accepts);
        Assert.AreEqual(1, _host.InquiriesHidden);
        Assert.AreEqual("load_inquiry: Module Mismatch", Value(Done(), "reason"));
        Assert.AreEqual(1, _host.Ends);
        Assert.AreEqual(1, _host.Restores);
        _outcomes.Received(1).Fail(ScenarioOutcomes.LoadDoneId, "", Arg.Is<string>(d => d.Contains("Module Mismatch")));
    }

    [TestMethod]
    public void Tick_InquiryOpenOnFirstMapFrame_HidesItInWaitMapAndRuns()
    {
        // TAOM's tour offer (FirstUseHintsService.Tick) opens on the first free map frame of a loaded save,
        // before the driver has left Loading; a new campaign's WaitMap hides the same question.
        var driver = Driver();
        _host.OnLoad = () => _host.ScreenValue = AutorunScreen.Other;
        Run(driver, 4);
        driver.Tick(1f);
        _host.ScreenValue = AutorunScreen.Map;
        _host.Days = 150.4;
        _host.InquiryTitle = "A Tour of the Interface";

        driver.Tick(1f);

        Assert.AreEqual("WaitMap", driver.PhaseName);
        Assert.AreEqual("A Tour of the Interface", _host.InquiryTitle);
        Assert.IsFalse(_host.Files.ContainsKey(ScenarioAutorunDone.DoneFile));
        Run(driver, 5);
        Assert.AreEqual("Running", driver.PhaseName);
        Assert.AreEqual(1, _host.InquiriesHidden);
        Assert.AreEqual(1, InfoLogs("inquiry hidden n=1 phase=WaitMap title=A Tour of the Interface"));
    }

    [TestMethod]
    public void Tick_UntitledInquiryWhileLoading_FinishesLoadInquiry()
    {
        var driver = Driver();
        _host.OnLoad = () => _host.ScreenValue = AutorunScreen.Other;
        Run(driver, 4);
        _host.InquiryTitle = "";

        driver.Tick(1f);

        Assert.AreEqual("load_inquiry", Value(Done(), "reason"));
    }

    [TestMethod]
    public void Tick_LoadReturnsToMainMenuAfterLeavingIt_FinishesLoadFailed()
    {
        var driver = Driver();
        _host.OnLoad = () => _host.ScreenValue = AutorunScreen.Other;
        Run(driver, 4);
        driver.Tick(1f);
        _host.ScreenValue = AutorunScreen.MainMenu;

        driver.Tick(1f);

        StringAssert.StartsWith(Value(Done(), "reason"), "load_failed:");
        StringAssert.Contains(Value(Done(), "reason"), "main menu");
    }

    [TestMethod]
    public void Tick_LoadNeverReachesMap_FinishesLoadTimeoutAfterSixHundredSeconds()
    {
        var driver = Driver();
        _host.OnLoad = () => _host.ScreenValue = AutorunScreen.Other;
        Run(driver, 4);
        driver.Tick(1f);

        Run(driver, 598);
        Assert.IsFalse(_host.Files.ContainsKey(ScenarioAutorunDone.DoneFile));

        Run(driver, 3);
        Assert.AreEqual("load_timeout", Value(Done(), "reason"));
    }

    [TestMethod]
    public void Tick_LateSave_CountsDaysFromMapReadyRunsCommandsAndQuitsCleanly()
    {
        var driver = ToRunning("days=3\nspeed=12\nquit=1\ncommand=taom.war_effects\n", startDays: 150.4);

        CollectionAssert.AreEqual(new[] { "taom.war_effects" }, _host.CommandsRun);
        Assert.AreEqual(1, _host.PrepareCalls);

        _host.Days = 153.0;
        driver.Tick(1f);
        Assert.IsFalse(_host.Files.ContainsKey(ScenarioAutorunDone.DoneFile));

        _host.Days = 153.39;
        driver.Tick(1f);
        Assert.IsFalse(_host.Files.ContainsKey(ScenarioAutorunDone.DoneFile));

        _host.Days = 153.4;
        driver.Tick(1f);
        _host.ScreenValue = AutorunScreen.MainMenu;
        Run(driver, 2);

        var done = Done();
        Assert.AreEqual("ok", Value(done, "reason"));
        Assert.AreEqual("campaign-load", Value(done, "kind"));
        Assert.AreEqual("none", Value(done, "creation"));
        Assert.AreEqual("150", Value(done, "day_start"));
        Assert.AreEqual("153", Value(done, "day_end"));
        Assert.AreEqual("3", Value(done, "days_run"));
        Assert.AreEqual("3", Value(done, "days_wanted"));
        Assert.AreEqual("TAOMAutorun_load_20261203-160000", Value(done, "save"));
        Assert.AreEqual(12f, _host.LastSpeed);
        Assert.AreEqual(1, _host.Restores);
        Assert.AreEqual(1, _host.Ends);
        Assert.AreEqual(1, _host.Quits);
        _outcomes.Received(1).Pass(ScenarioOutcomes.LoadDoneId, "",
            "reason=ok days_run=3 days_wanted=3 save=TAOMAutorun_load_20261203-160000");
    }

    // #1755: the town gold ledger starts empty at each load, so a ledger command runs after the real days, not at the map.
    [TestMethod]
    public void Tick_LoadDaysDone_RunsTheAfterCommandsOnce()
    {
        var driver = ToRunning("days=3\nafter=taom.print_town_ledger town_EW1\nafter=taom.print_town_ledger town_G1\n", startDays: 150.4);
        Assert.AreEqual(0, _host.CommandsRun.Count);

        _host.Days = 153.39;
        driver.Tick(1f);
        Assert.AreEqual(0, _host.CommandsRun.Count);

        _host.Days = 153.4;
        driver.Tick(1f);

        CollectionAssert.AreEqual(new[] { "taom.print_town_ledger town_EW1", "taom.print_town_ledger town_G1" }, _host.CommandsRun);
        Assert.AreEqual("ok", Value(Done(), "reason"));
        StringAssert.Contains(_host.Files[ScenarioAutorunDriver.CommandsFile], "> taom.print_town_ledger town_G1\nout of taom.print_town_ledger town_G1");
        Assert.IsTrue(_host.Order.LastIndexOf("write:" + ScenarioAutorunDriver.CommandsFile) < _host.Order.IndexOf("write:" + ScenarioAutorunDone.DoneFile),
            "the after commands' output is written before the done file");

        _host.ScreenValue = AutorunScreen.MainMenu;
        Run(driver, 5);
        Assert.AreEqual(2, _host.CommandsRun.Count);
    }

    [TestMethod]
    public void Tick_StartJustBeforeMidnight_EndsAfterOneRealDayNotAtMidnight()
    {
        var driver = ToRunning("days=1\nstall_seconds=20\n", startDays: 150.99);

        _host.Days = 151.0;
        Run(driver, 10);
        Assert.IsFalse(_host.Files.ContainsKey(ScenarioAutorunDone.DoneFile));

        _host.Days = 151.98;
        Run(driver, 9);
        Assert.IsFalse(_host.Files.ContainsKey(ScenarioAutorunDone.DoneFile));

        _host.Days = 151.99;
        driver.Tick(1f);

        var done = Done();
        Assert.AreEqual("ok", Value(done, "reason"));
        Assert.AreEqual("150", Value(done, "day_start"));
        Assert.AreEqual("151", Value(done, "day_end"));
        Assert.AreEqual("1", Value(done, "days_run"));
        Assert.AreEqual("1", Value(done, "days_wanted"));
    }

    [TestMethod]
    public void Tick_StartJustBeforeMidnight_StallsAfterStallSecondsEvenAfterMidnightAndReportsZeroDaysRun()
    {
        var driver = ToRunning("days=1\nstall_seconds=20\n", startDays: 150.99);

        Run(driver, 10);
        _host.Days = 151.5;
        Run(driver, 9);
        Assert.IsFalse(_host.Files.ContainsKey(ScenarioAutorunDone.DoneFile));

        driver.Tick(1f);

        var done = Done();
        Assert.AreEqual("stalled", Value(done, "reason"));
        Assert.AreEqual("150", Value(done, "day_start"));
        Assert.AreEqual("151", Value(done, "day_end"));
        Assert.AreEqual("0", Value(done, "days_run"));
        Assert.AreEqual("1", Value(done, "days_wanted"));
        _outcomes.Received(1).Fail(ScenarioOutcomes.LoadDoneId, "",
            "reason=stalled days_run=0 days_wanted=1 save=TAOMAutorun_load_20261203-160000");
    }

    [TestMethod]
    public void Tick_StartAtNoon_ResetsStallAtEachRealDayAndReportsRealDaysInDoneFile()
    {
        var driver = ToRunning("days=2\nstall_seconds=20\n", startDays: 150.5);

        _host.Days = 151.0;
        Run(driver, 15);
        _host.Days = 151.49;
        Run(driver, 4);
        Assert.IsFalse(_host.Files.ContainsKey(ScenarioAutorunDone.DoneFile));

        _host.Days = 151.5;
        driver.Tick(1f);
        _host.Days = 152.0;
        Run(driver, 15);
        _host.Days = 152.49;
        Run(driver, 4);
        Assert.IsFalse(_host.Files.ContainsKey(ScenarioAutorunDone.DoneFile));

        _host.Days = 152.5;
        driver.Tick(1f);

        var done = Done();
        Assert.AreEqual("ok", Value(done, "reason"));
        Assert.AreEqual("150", Value(done, "day_start"));
        Assert.AreEqual("152", Value(done, "day_end"));
        Assert.AreEqual("2", Value(done, "days_run"));
        Assert.AreEqual("2", Value(done, "days_wanted"));
        _outcomes.Received(1).Pass(ScenarioOutcomes.LoadDoneId, "",
            "reason=ok days_run=2 days_wanted=2 save=TAOMAutorun_load_20261203-160000");
    }

    [TestMethod]
    public void Tick_StartJustBeforeMidnight_OvershootingNextMidnightStillReportsOneRealDay()
    {
        var driver = ToRunning("days=1\n", startDays: 150.99);

        _host.Days = 152.01;
        driver.Tick(1f);

        var done = Done();
        Assert.AreEqual("ok", Value(done, "reason"));
        Assert.AreEqual("150", Value(done, "day_start"));
        Assert.AreEqual("152", Value(done, "day_end"));
        Assert.AreEqual("1", Value(done, "days_run"));
        Assert.AreEqual("1", Value(done, "days_wanted"));
    }

    [TestMethod]
    public void Tick_LateSaveStalledOnFreeMap_StallsUsingMapStartDay()
    {
        var driver = ToRunning("days=3\nstall_seconds=20\n", startDays: 200.2);

        Run(driver, 18);
        Assert.IsFalse(_host.Files.ContainsKey(ScenarioAutorunDone.DoneFile));

        Run(driver, 3);
        Assert.AreEqual("stalled", Value(Done(), "reason"));
        Assert.AreEqual("200", Value(Done(), "day_start"));
        Assert.AreEqual("200", Value(Done(), "day_end"));
        Assert.AreEqual("0", Value(Done(), "days_run"));
    }

    [TestMethod]
    public void Tick_LoadedInNonWaitMenu_FinishesMenuStuckWithMenuIdBeforeStallLimit()
    {
        _host.OpenMenuIdValue = "town";
        var driver = ToRunning("days=3\nstall_seconds=600\n", mapScreen: AutorunScreen.MapMenu, startDays: 150.4);

        Run(driver, 14);
        Assert.IsFalse(_host.Files.ContainsKey(ScenarioAutorunDone.DoneFile));

        driver.Tick(1f);
        Assert.AreEqual("menu_stuck: town", Value(Done(), "reason"));
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("menu_stuck") && s.Contains("open_menu=town")));
    }

    [TestMethod]
    public void Tick_LoadedInNonWaitMenuWithSmallStallSeconds_RespectsStallSeconds()
    {
        _host.OpenMenuIdValue = null;
        var driver = ToRunning("days=3\nstall_seconds=5\n", mapScreen: AutorunScreen.MapMenu, startDays: 150.4);

        Run(driver, 5);

        Assert.AreEqual("menu_stuck", Value(Done(), "reason"));
    }

    [TestMethod]
    public void Tick_LoadedInWaitMenuWhereClockAdvances_FinishesOk()
    {
        _host.OpenMenuIdValue = "town_wait_menus";
        var driver = ToRunning("days=2\nstall_seconds=600\n", mapScreen: AutorunScreen.MapMenu, startDays: 150.4);

        for (var i = 1; i <= 20; i++)
        {
            _host.Days = 150.4 + i * 0.1;
            driver.Tick(1f);
        }

        Assert.AreEqual("ok", Value(Done(), "reason"));
        Assert.AreEqual("150", Value(Done(), "day_start"));
        Assert.AreEqual("152", Value(Done(), "day_end"));
        Assert.AreEqual("2", Value(Done(), "days_run"));
    }

    [TestMethod]
    public void Tick_LoadedInTownMenu_EndsMenuStuckAlthoughDriverAsksForFastForwardEveryTick()
    {
        _host.OpenMenuIdValue = "town";
        _host.DaysPerFastForwardTick = 0.5;
        _host.WaitMenuActive = false;
        var driver = ToRunning("days=3\nstall_seconds=600\n", mapScreen: AutorunScreen.MapMenu, startDays: 150.4);

        Run(driver, 14);
        Assert.IsFalse(_host.Files.ContainsKey(ScenarioAutorunDone.DoneFile));
        Assert.AreEqual(14, _host.FastForwardCalls);
        Assert.AreEqual(150.4, _host.Days, 1e-9);

        driver.Tick(1f);
        Assert.AreEqual(15, _host.FastForwardCalls);
        Assert.AreEqual(150.4, _host.Days, 1e-9);
        Assert.AreEqual("menu_stuck: town", Value(Done(), "reason"));
    }

    [TestMethod]
    public void Tick_LoadedInWaitMenu_FastForwardAdvancesClockAndFinishesOk()
    {
        _host.OpenMenuIdValue = "town_wait_menus";
        _host.DaysPerFastForwardTick = 0.25;
        _host.WaitMenuActive = true;
        var driver = ToRunning("days=2\nstall_seconds=600\n", mapScreen: AutorunScreen.MapMenu, startDays: 150.5);

        Run(driver, 8);

        Assert.AreEqual("ok", Value(Done(), "reason"));
        Assert.AreEqual(8, _host.FastForwardCalls);
        Assert.AreEqual("2", Value(Done(), "days_run"));
    }

    [TestMethod]
    public void Tick_LoadedSaveStalledInKingdomState_NamesStateInReasonAndWarning()
    {
        var driver = ToRunning("days=3\nstall_seconds=20\n", startDays: 200.2);
        _host.ScreenValue = AutorunScreen.Other;
        _host.ActiveStateNameValue = "KingdomState";

        Run(driver, 20);

        Assert.AreEqual("stalled: KingdomState", Value(Done(), "reason"));
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("stalled on day 200") && s.Contains("screen=Other") && s.Contains("state=KingdomState")));
    }

    [TestMethod]
    public void GameEnded_LoadedCampaign_RestoresSettings()
    {
        var driver = ToRunning();

        driver.GameEnded();

        Assert.AreEqual(1, _host.Restores);
    }
}
