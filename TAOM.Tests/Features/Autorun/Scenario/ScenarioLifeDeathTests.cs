using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.Autorun.Scenario;
using TAOM.Features.LifeDeathOption;

namespace TAOM.Tests.Features.Autorun.Scenario;

[TestClass]
public class ScenarioLifeDeathTests
{
    private const string Head = "kind=campaign-new\nout=E:\\x\\out\n";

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

    private static ScenarioPlan Plan(string extra) =>
        ScenarioPlan.Resolve(n => n == ScenarioPlan.EnvVar ? @"E:\arm.txt" : null, _ => true, _ => Head + extra);

    private ScenarioAutorunDriver Driver(string extra)
    {
        var plan = Plan(extra);
        Assert.IsTrue(plan.Armed, plan.Problem);
        return new ScenarioAutorunDriver(plan, _host, _logger, _outcomes);
    }

    private static void Run(ScenarioAutorunDriver driver, int ticks)
    {
        for (var i = 0; i < ticks; i++)
            driver.Tick(1f);
    }

    /// <summary>Menu, start, creation and the settled map, then the wanted day: the run finishes.</summary>
    private ScenarioAutorunDriver RunToDone(string extra, LifeDeathFacts start, LifeDeathFacts end)
    {
        var driver = Driver("days=1\n" + extra);
        _host.OnStart = () => _host.ScreenValue = AutorunScreen.CharacterCreation;
        _host.LifeDeathFactsValue = start;
        Run(driver, 5);
        _host.ScreenValue = AutorunScreen.Map;
        _host.Days = 10.4;
        Run(driver, 6);
        Assert.AreEqual("Running", driver.PhaseName);
        _host.LifeDeathFactsValue = end;
        _host.Days = 11.0;
        driver.Tick(1f);
        return driver;
    }

    private static LifeDeathFacts Off(int births = 0, int deaths = 0, int pregnant = 0) => new(true, births, deaths, pregnant);

    private static LifeDeathFacts On() => new(false, 0, 0, 0);

    [TestMethod]
    public void Resolve_LifeDeath_DefaultsToLeaveAlone()
    {
        Assert.AreEqual(ScenarioPlan.LifeDeathUnset, Plan("").LifeDeath);
    }

    [TestMethod]
    public void Resolve_LifeDeath_ReadsZeroAndOne()
    {
        Assert.AreEqual(0, Plan("life_death=0\n").LifeDeath);
        Assert.AreEqual(1, Plan("life_death=1\n").LifeDeath);
        StringAssert.Contains(Plan("life_death=0\n").Describe(), "life_death=0");
    }

    [TestMethod]
    public void Resolve_LifeDeath_BadValue_WarnsAndLeavesAlone()
    {
        var plan = Plan("life_death=off\n");

        Assert.AreEqual(ScenarioPlan.LifeDeathUnset, plan.LifeDeath);
        Assert.IsTrue(plan.Warnings.Any(w => w.Contains("life_death")), string.Join("; ", plan.Warnings));
    }

    [TestMethod]
    public void Creation_LifeDeathArmed_SetsTheOfferedOptionBeforeCreationFinishes()
    {
        var driver = Driver("life_death=0\n");
        _host.OnStart = () => _host.ScreenValue = AutorunScreen.CharacterCreation;

        Run(driver, 5);

        CollectionAssert.AreEqual(new[] { LifeDeathOptionService.OptionId + "=0" }, _host.OptionsSet);
        Assert.AreEqual(0, _host.CreationCallsWhenOptionSet);
        Assert.AreEqual(1, _host.CreationCalls);
    }

    [TestMethod]
    public void Creation_StageNotReady_SetsTheOptionOnce()
    {
        var driver = Driver("life_death=0\n");
        _host.CreationReady = false;
        _host.OnStart = () => _host.ScreenValue = AutorunScreen.CharacterCreation;

        Run(driver, 8);

        Assert.AreEqual(1, _host.OptionsSet.Count);
    }

    [TestMethod]
    public void Creation_LifeDeathUnset_SetsNoOptionAndReportsNoCheck()
    {
        RunToDone("", On(), On());

        Assert.AreEqual(0, _host.OptionsSet.Count);
        _outcomes.DidNotReceive().Pass(ScenarioOutcomes.LifeDeathId, Arg.Any<string>(), Arg.Any<string>());
        _outcomes.DidNotReceive().Fail(ScenarioOutcomes.LifeDeathId, Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public void Finish_SwitchedOff_NothingAgedOrBorn_Passes()
    {
        RunToDone("life_death=0\n", Off(), Off());

        _outcomes.Received(1).Pass(ScenarioOutcomes.LifeDeathId, "",
            Arg.Is<string>(d => d.Contains("wanted=0") && d.Contains("offered=1") && d.Contains("disabled=1") && d.Contains("births=0")));
    }

    [TestMethod]
    public void Finish_SwitchedOff_ButAHeroWasBorn_Fails()
    {
        RunToDone("life_death=0\n", Off(), Off(births: 1));

        _outcomes.Received(1).Fail(ScenarioOutcomes.LifeDeathId, "", Arg.Is<string>(d => d.Contains("births=1")));
    }

    [TestMethod]
    public void Finish_SwitchedOff_ButTheSwitchReadsOn_Fails()
    {
        RunToDone("life_death=0\n", On(), On());

        _outcomes.Received(1).Fail(ScenarioOutcomes.LifeDeathId, "", Arg.Is<string>(d => d.Contains("disabled=0")));
    }

    [TestMethod]
    public void Finish_TwoBoxesOffered_Fails()
    {
        _host.OptionOffers = 2;

        RunToDone("life_death=0\n", Off(), Off());

        _outcomes.Received(1).Fail(ScenarioOutcomes.LifeDeathId, "", Arg.Is<string>(d => d.Contains("offered=2")));
    }

    [TestMethod]
    public void Finish_LeftOn_SwitchReadsOn_Passes()
    {
        RunToDone("life_death=1\n", On(), On());

        _outcomes.Received(1).Pass(ScenarioOutcomes.LifeDeathId, "", Arg.Is<string>(d => d.Contains("wanted=1") && d.Contains("disabled=0")));
    }

    [TestMethod]
    public void Judge_RunEndedEarly_CleanFacts_Fails()
    {
        var (pass, detail) = LifeDeathCheck.Judge(0, 1, "stalled", Off());

        Assert.IsFalse(pass);
        StringAssert.Contains(detail, "reason=stalled");
    }

    [TestMethod]
    public void Judge_LeftOn_RunEndedEarly_Fails()
    {
        Assert.IsFalse(LifeDeathCheck.Judge(1, 1, "map_timeout", On()).Pass);
    }

    [TestMethod]
    public void Finish_SwitchedOff_RunStalled_Fails()
    {
        var driver = Driver("days=5\nstall_seconds=3\nlife_death=0\n");
        _host.OnStart = () => _host.ScreenValue = AutorunScreen.CharacterCreation;
        _host.LifeDeathFactsValue = Off();
        Run(driver, 5);
        _host.ScreenValue = AutorunScreen.Map;
        _host.Days = 10.4;
        Run(driver, 12);

        _outcomes.Received(1).Fail(ScenarioOutcomes.LifeDeathId, "", Arg.Is<string>(d => d.Contains("reason=stalled")));
    }

    [TestMethod]
    public void Resolve_LifeDeath_StoryKind_IsIgnored()
    {
        var plan = ScenarioPlan.Resolve(n => n == ScenarioPlan.EnvVar ? @"E:\arm.txt" : null, _ => true,
            _ => "kind=story-mission\nout=E:\\x\\out\nmission=helms_deep_defend\nlife_death=0\n");

        Assert.AreEqual(ScenarioPlan.LifeDeathUnset, plan.LifeDeath);
    }

    [TestMethod]
    public void Judge_SwitchedOff_OldAgeDeathOrPregnancy_Fails()
    {
        Assert.IsFalse(LifeDeathCheck.Judge(0, 1, ScenarioAutorunDone.ReasonOk, Off(deaths: 1)).Pass);
        Assert.IsFalse(LifeDeathCheck.Judge(0, 1, ScenarioAutorunDone.ReasonOk, Off(pregnant: 1)).Pass);
    }

    [TestMethod]
    public void Judge_NoBoxOffered_Fails()
    {
        Assert.IsFalse(LifeDeathCheck.Judge(0, 0, ScenarioAutorunDone.ReasonOk, Off()).Pass);
    }
}
