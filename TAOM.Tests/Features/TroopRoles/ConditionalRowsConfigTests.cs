using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;

// The loader's side of the conditional rows and the conditions block (#1652, slice 1). The JSON is built here, in a temp
// folder, so nothing depends on the shipped file gaining these blocks. A malformed entry is skipped with one warning and
// counted in SkippedRows; the row it sits on still loads.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class ConditionalRowsConfigTests
{
    private const string Hand = "troop_roles.json";

    private string _tempDir = null!;
    private string _configDir = null!;
    private IModLogger _logger = null!;
    private TroopRolesConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_TroopRolesCond_" + Path.GetRandomFileName());
        _configDir = Path.Combine(_tempDir, "troop_roles");
        Directory.CreateDirectory(_configDir);
        File.WriteAllText(Path.Combine(_configDir, "troop_roles_generated.json"), "{}");
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(_tempDir);
        _logger = Substitute.For<IModLogger>();
        _sut = new TroopRolesConfigProvider(pathService, _logger);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    private void Write(string json) => File.WriteAllText(Path.Combine(_configDir, Hand), json);

    private static string Might(int percent) => "{ \"might\": { \"meleePercent\": " + percent + " } }";

    private static string Entry(string when, string traits = "{ \"might\": { \"meleePercent\": -20 } }", string extra = "") =>
        "{ \"when\": " + when + ", \"traits\": " + traits + extra + " }";

    private static string OnFunction(params string[] entries) =>
        "{ \"functions\": { \"line\": { \"conditional\": [ " + string.Join(", ", entries) + " ] } } }";

    private void AssertSkippedOnce(TroopRolesConfig config, string namesInTheWarning)
    {
        Assert.AreEqual(1, config.SkippedRows);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains(namesInTheWarning)));
    }

    [TestMethod]
    public void Conditional_RowWithoutIt_LoadsAsToday()
    {
        Write("{ \"weights\": { \"heavy\": { \"missileWard\": { \"chance\": 0.1 } } }, \"functions\": { \"line\": { \"missileWard\": { \"chance\": 0.15 } } }, "
            + "\"cultures\": { \"c\": { \"functions\": { \"shock\": 1.3 } } }, \"races\": { \"troll\": { \"weakTo\": [ { \"weaponClasses\": [\"OneHandedPolearm\"], \"percent\": 50 } ] } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(0.1f, config.Weights[TroopRoleWeight.Heavy].MissileWard!.Chance);
        Assert.AreEqual(0.15f, config.Functions[TroopRoleFunction.Line].MissileWard!.Chance);
        Assert.AreEqual(1.3f, config.Cultures["c"].Functions[TroopRoleFunction.Shock]);
        Assert.AreEqual(50f, config.Races["troll"].WeakTo![0].Percent);
        Assert.AreEqual(0, config.WeightConditionals.Count + config.FunctionConditionals.Count + config.CultureConditionals.Count + config.RaceConditionals.Count);
        Assert.AreEqual(6f, config.Conditions.DayFrom, "no conditions block is the defaults");
        Assert.AreEqual(20f, config.Conditions.NightFrom);
        Assert.AreEqual(0, config.Conditions.SceneGrounds.Count);
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [TestMethod]
    public void Conditional_OnAWeightFunctionCultureAndRaceRow_LoadsUnderEach()
    {
        var one = "[ " + Entry("{ \"light\": \"night\" }") + " ]";
        Write("{ \"weights\": { \"heavy\": { \"conditional\": " + one + " } }, \"functions\": { \"line\": { \"conditional\": " + one + " } }, "
            + "\"cultures\": { \"c\": { \"scale\": 2, \"conditional\": " + one + " } }, \"races\": { \"orc\": { \"conditional\": " + one + " } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(1, config.WeightConditionals[TroopRoleWeight.Heavy].Count);
        Assert.AreEqual(1, config.FunctionConditionals[TroopRoleFunction.Line].Count);
        Assert.AreEqual(1, config.CultureConditionals["c"].Count);
        Assert.AreEqual(1, config.RaceConditionals["orc"].Count);
        Assert.AreEqual(-20f, config.RaceConditionals["orc"][0].Traits.Might!.MeleePercent);
        Assert.IsTrue(config.Weights.ContainsKey(TroopRoleWeight.Heavy), "a row that holds only conditional entries is still a row");
        Assert.IsTrue(config.Races.ContainsKey("orc"));
        Assert.AreEqual(2f, config.Cultures["c"].Scale, "the culture's own fields load beside its conditional entries");
        Assert.IsTrue(config.HasAnyRows, "a race row of conditional entries only is a row");
    }

    [TestMethod]
    public void Conditional_EveryWhenKeyAndValue_Loads()
    {
        Write(OnFunction(Entry("{ \"light\": \"day\", \"weather\": \"rain\", \"ground\": \"forest\", \"siege\": true }")));

        var when = _sut.GetConfig().FunctionConditionals[TroopRoleFunction.Line][0].When;

        Assert.AreEqual(LightCondition.Day, when.Light);
        Assert.AreEqual(WeatherCondition.Rain, when.Weather);
        CollectionAssert.AreEqual(new[] { GroundCondition.Forest }, when.Grounds!.ToArray());
        Assert.AreEqual(true, when.Siege);
    }

    [DataTestMethod]
    [DataRow("night", LightCondition.Night)]
    [DataRow("day", LightCondition.Day)]
    public void Conditional_LightValues_Load(string name, LightCondition expected)
    {
        Write(OnFunction(Entry("{ \"light\": \"" + name + "\" }")));

        Assert.AreEqual(expected, _sut.GetConfig().FunctionConditionals[TroopRoleFunction.Line][0].When.Light);
    }

    [DataTestMethod]
    [DataRow("clear", WeatherCondition.Clear)]
    [DataRow("rain", WeatherCondition.Rain)]
    [DataRow("snow", WeatherCondition.Snow)]
    [DataRow("fog", WeatherCondition.Fog)]
    public void Conditional_WeatherValues_Load(string name, WeatherCondition expected)
    {
        Write(OnFunction(Entry("{ \"weather\": \"" + name + "\" }")));

        Assert.AreEqual(expected, _sut.GetConfig().FunctionConditionals[TroopRoleFunction.Line][0].When.Weather);
    }

    [TestMethod]
    public void Conditional_GroundList_AnyMatches()
    {
        Write(OnFunction(Entry("{ \"ground\": [\"forest\", \"mountain\"] }")));
        var when = _sut.GetConfig().FunctionConditionals[TroopRoleFunction.Line][0].When;

        Assert.IsTrue(when.Matches(new MissionConditions(LightCondition.None, WeatherCondition.None, GroundCondition.Forest, false)));
        Assert.IsTrue(when.Matches(new MissionConditions(LightCondition.None, WeatherCondition.None, GroundCondition.Mountain, false)));
        Assert.IsFalse(when.Matches(new MissionConditions(LightCondition.None, WeatherCondition.None, GroundCondition.Plain, false)));
        Assert.IsFalse(when.Matches(new MissionConditions(LightCondition.None, WeatherCondition.None, GroundCondition.None, false)),
            "an unknown ground is not any ground");
    }

    [TestMethod]
    public void Conditional_SeveralKeys_AllMustHold()
    {
        Write(OnFunction(Entry("{ \"light\": \"night\", \"weather\": \"rain\", \"siege\": false }")));
        var when = _sut.GetConfig().FunctionConditionals[TroopRoleFunction.Line][0].When;

        Assert.IsTrue(when.Matches(new MissionConditions(LightCondition.Night, WeatherCondition.Rain, GroundCondition.None, false)));
        Assert.IsFalse(when.Matches(new MissionConditions(LightCondition.Day, WeatherCondition.Rain, GroundCondition.None, false)));
        Assert.IsFalse(when.Matches(new MissionConditions(LightCondition.Night, WeatherCondition.Clear, GroundCondition.None, false)));
        Assert.IsFalse(when.Matches(new MissionConditions(LightCondition.Night, WeatherCondition.Rain, GroundCondition.None, true)));
        Assert.IsFalse(when.Matches(new MissionConditions(LightCondition.None, WeatherCondition.Rain, GroundCondition.None, false)),
            "a light that was not read is not night");
    }

    [TestMethod]
    public void Conditional_NeutralConditions_MatchNothing_EvenSiegeFalse()
    {
        Write(OnFunction(Entry("{ \"siege\": false }")));
        var when = _sut.GetConfig().FunctionConditionals[TroopRoleFunction.Line][0].When;

        Assert.IsFalse(when.Matches(MissionConditions.Neutral));
        Assert.IsTrue(when.Matches(new MissionConditions(LightCondition.None, WeatherCondition.None, GroundCondition.None, false)));
    }

    [TestMethod]
    public void Conditional_UnknownWhenKey_SkipsEntryAndCounts()
    {
        Write(OnFunction(Entry("{ \"phase\": \"full\" }"), Entry("{ \"light\": \"night\" }")));

        var config = _sut.GetConfig();

        Assert.AreEqual(1, config.FunctionConditionals[TroopRoleFunction.Line].Count, "the good entry beside it still loads");
        AssertSkippedOnce(config, "phase");
        Assert.IsTrue(config.Functions.ContainsKey(TroopRoleFunction.Line), "the row itself loads");
    }

    [TestMethod]
    public void Conditional_BracedIsStillAKeyOfALaterSlice_AndIsRejectedToday()
    {
        Write(OnFunction(Entry("{ \"braced\": true }")));

        var config = _sut.GetConfig();

        Assert.IsFalse(config.FunctionConditionals.ContainsKey(TroopRoleFunction.Line));
        AssertSkippedOnce(config, "braced");
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("braced") && s.Contains("later slice")));
    }

    [TestMethod]
    public void Conditional_BracedBesideAStaticKey_SkipsTheWholeEntry()
    {
        Write(OnFunction(Entry("{ \"light\": \"night\", \"braced\": true }")));

        var config = _sut.GetConfig();

        Assert.IsFalse(config.FunctionConditionals.ContainsKey(TroopRoleFunction.Line), "half a condition would fire on the wrong blows");
        Assert.AreEqual(1, config.SkippedRows);
    }

    [TestMethod]
    public void Conditional_EmptyWhen_Skipped()
    {
        Write(OnFunction(Entry("{}")));

        var config = _sut.GetConfig();

        Assert.IsFalse(config.FunctionConditionals.ContainsKey(TroopRoleFunction.Line));
        AssertSkippedOnce(config, "when");
    }

    [DataTestMethod]
    [DataRow("{ \"light\": \"dusk\" }")]
    [DataRow("{ \"light\": \"none\" }")]
    [DataRow("{ \"light\": 6 }")]
    [DataRow("{ \"weather\": \"hail\" }")]
    [DataRow("{ \"weather\": \"none\" }")]
    [DataRow("{ \"ground\": \"moon\" }")]
    [DataRow("{ \"ground\": \"none\" }")]
    [DataRow("{ \"ground\": [] }")]
    [DataRow("{ \"ground\": [\"forest\", \"moon\"] }")]
    [DataRow("{ \"ground\": [\"forest\", 3] }")]
    [DataRow("{ \"siege\": \"yes\" }")]
    [DataRow("{ \"siege\": null }")]
    [DataRow("\"night\"")]
    [DataRow("null")]
    public void Conditional_UnknownOrMalformedWhenValue_SkipsTheEntry(string when)
    {
        Write(OnFunction(Entry(when)));

        var config = _sut.GetConfig();

        Assert.IsFalse(config.FunctionConditionals.ContainsKey(TroopRoleFunction.Line));
        Assert.AreEqual(1, config.SkippedRows);
    }

    [TestMethod]
    public void Conditional_EntryWithNoTraits_Skipped()
    {
        Write(OnFunction("{ \"when\": { \"light\": \"night\" } }", Entry("{ \"light\": \"night\" }", "{}")));

        var config = _sut.GetConfig();

        Assert.IsFalse(config.FunctionConditionals.ContainsKey(TroopRoleFunction.Line));
        Assert.AreEqual(2, config.SkippedRows);
    }

    [TestMethod]
    public void Conditional_EntryWithABadTrait_Skipped()
    {
        Write(OnFunction(Entry("{ \"light\": \"night\" }", "{ \"missileWard\": { \"chance\": -0.5 } }")));

        var config = _sut.GetConfig();

        Assert.IsFalse(config.FunctionConditionals.ContainsKey(TroopRoleFunction.Line));
        AssertSkippedOnce(config, "chance");
    }

    [TestMethod]
    public void Conditional_EntryWithAnUnknownMemberOrNestedConditional_Skipped()
    {
        Write(OnFunction(Entry("{ \"light\": \"night\" }", Might(-5), ", \"scale\": 2"),
            Entry("{ \"light\": \"night\" }", "{ \"conditional\": [] }")));

        var config = _sut.GetConfig();

        Assert.IsFalse(config.FunctionConditionals.ContainsKey(TroopRoleFunction.Line));
        Assert.AreEqual(2, config.SkippedRows);
    }

    [TestMethod]
    public void Conditional_NotAnArray_IsSkippedAndTheRowStillLoads()
    {
        Write("{ \"functions\": { \"line\": { \"missileWard\": { \"chance\": 0.15 }, \"conditional\": { \"when\": {} } } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(0.15f, config.Functions[TroopRoleFunction.Line].MissileWard!.Chance);
        Assert.AreEqual(1, config.SkippedRows);
    }

    [TestMethod]
    public void Conditional_EntryThatIsNotAnObject_Skipped()
    {
        Write(OnFunction("3", "null", Entry("{ \"light\": \"night\" }")));

        var config = _sut.GetConfig();

        Assert.AreEqual(1, config.FunctionConditionals[TroopRoleFunction.Line].Count);
        Assert.AreEqual(2, config.SkippedRows);
    }

    [TestMethod]
    public void Conditional_OnARowThatIsSkipped_GoesWithTheRow_AndIsNotCountedTwice()
    {
        Write("{ \"weights\": { \"heavy\": { \"missileWard\": { \"chance\": -1 }, \"conditional\": [ " + Entry("{ \"light\": \"night\" }") + " ] } } }");

        var config = _sut.GetConfig();

        Assert.IsFalse(config.Weights.ContainsKey(TroopRoleWeight.Heavy));
        Assert.AreEqual(0, config.WeightConditionals.Count);
        Assert.AreEqual(1, config.SkippedRows);
    }

    [TestMethod]
    public void Conditional_OnAnUnknownWeight_IsSkippedWithItsRow()
    {
        Write("{ \"weights\": { \"gigantic\": { \"conditional\": [ " + Entry("{ \"light\": \"night\" }") + " ] } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(0, config.WeightConditionals.Count);
        AssertSkippedOnce(config, "gigantic");
    }

    [TestMethod]
    public void Conditional_OnAnOverride_IsRejected()
    {
        Write("{ \"overrides\": { \"t\": { \"traits\": { \"conditional\": [ " + Entry("{ \"light\": \"night\" }") + " ] } }, "
            + "\"u\": { \"function\": \"guard\", \"conditional\": [ " + Entry("{ \"light\": \"night\" }") + " ] } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(0, config.TraitOverrides.Count);
        Assert.AreEqual(2, config.SkippedRows, "an override replaces a trait by name and is never conditional");
    }

    [TestMethod]
    public void Conditional_CultureEntryWithFunctions_LoadsTheList()
    {
        Write("{ \"cultures\": { \"c\": { \"conditional\": [ " + Entry("{ \"light\": \"night\" }", Might(10), ", \"functions\": [\"shock\", \"berserker\"]") + " ] } } }");

        var entry = _sut.GetConfig().CultureConditionals["c"][0];

        CollectionAssert.AreEquivalent(new[] { TroopRoleFunction.Shock, TroopRoleFunction.Berserker }, entry.Functions!.ToArray());
    }

    [TestMethod]
    public void Conditional_CultureEntryWithoutFunctions_AppliesToEveryFunction()
    {
        Write("{ \"cultures\": { \"c\": { \"conditional\": [ " + Entry("{ \"light\": \"night\" }", Might(10)) + " ] } } }");

        Assert.IsNull(_sut.GetConfig().CultureConditionals["c"][0].Functions);
    }

    [DataTestMethod]
    [DataRow(", \"functions\": [\"juggler\"]")]
    [DataRow(", \"functions\": []")]
    [DataRow(", \"functions\": \"shock\"")]
    [DataRow(", \"functions\": [3]")]
    public void Conditional_CultureEntryWithABadFunctionsList_Skipped(string functions)
    {
        Write("{ \"cultures\": { \"c\": { \"conditional\": [ " + Entry("{ \"light\": \"night\" }", Might(10), functions) + " ] } } }");

        var config = _sut.GetConfig();

        Assert.IsFalse(config.CultureConditionals.ContainsKey("c"));
        Assert.AreEqual(1, config.SkippedRows);
    }

    [TestMethod]
    public void Conditional_FunctionsOnAnEntryThatIsNotACultures_Skipped()
    {
        Write(OnFunction(Entry("{ \"light\": \"night\" }", Might(10), ", \"functions\": [\"shock\"]")));

        var config = _sut.GetConfig();

        Assert.IsFalse(config.FunctionConditionals.ContainsKey(TroopRoleFunction.Line));
        AssertSkippedOnce(config, "functions");
    }

    [TestMethod]
    public void Conditional_EntryOrderIsKept()
    {
        Write(OnFunction(Entry("{ \"light\": \"night\" }", Might(1)), Entry("{ \"light\": \"day\" }", Might(2)), Entry("{ \"weather\": \"rain\" }", Might(3))));

        var rows = _sut.GetConfig().FunctionConditionals[TroopRoleFunction.Line];

        CollectionAssert.AreEqual(new[] { 1f, 2f, 3f }, rows.Select(r => r.Traits.Might!.MeleePercent).ToArray());
    }

    [TestMethod]
    public void ConditionsBlock_Loads()
    {
        Write("{ \"conditions\": { \"dayFrom\": 7, \"nightFrom\": 19.5, \"rainFrom\": 0.2, \"snowFrom\": 0.3, \"fogFrom\": 0.4 } }");

        var c = _sut.GetConfig().Conditions;

        Assert.AreEqual(7f, c.DayFrom);
        Assert.AreEqual(19.5f, c.NightFrom);
        Assert.AreEqual(0.2f, c.RainFrom);
        Assert.AreEqual(0.3f, c.SnowFrom);
        Assert.AreEqual(0.4f, c.FogFrom);
        Assert.AreEqual(0, _sut.GetConfig().SkippedRows);
    }

    [TestMethod]
    public void ConditionsBlock_APartialBlock_KeepsTheDefaultsForTheRest()
    {
        Write("{ \"conditions\": { \"nightFrom\": 21 } }");

        var c = _sut.GetConfig().Conditions;

        Assert.AreEqual(6f, c.DayFrom);
        Assert.AreEqual(21f, c.NightFrom);
        Assert.AreEqual(new ConditionsConfig().RainFrom, c.RainFrom);
    }

    [DataTestMethod]
    [DataRow("\"dayFrom\": NaN")]
    [DataRow("\"nightFrom\": Infinity")]
    [DataRow("\"dayFrom\": -1")]
    [DataRow("\"nightFrom\": 25")]
    [DataRow("\"dayFrom\": 21")]
    [DataRow("\"dayFrom\": 20")]
    [DataRow("\"rainFrom\": 0")]
    [DataRow("\"snowFrom\": -0.5")]
    [DataRow("\"fogFrom\": NaN")]
    public void ConditionsBlock_AnInvalidValue_RevertsToTheDefaultAndCounts(string member)
    {
        Write("{ \"conditions\": { " + member + " } }");

        var config = _sut.GetConfig();
        var defaults = new ConditionsConfig();

        Assert.AreEqual(defaults.DayFrom, config.Conditions.DayFrom);
        Assert.AreEqual(defaults.NightFrom, config.Conditions.NightFrom);
        Assert.AreEqual(defaults.RainFrom, config.Conditions.RainFrom);
        Assert.AreEqual(defaults.SnowFrom, config.Conditions.SnowFrom);
        Assert.AreEqual(defaults.FogFrom, config.Conditions.FogFrom);
        Assert.AreEqual(1, config.SkippedRows);
    }

    [TestMethod]
    public void ConditionsBlock_OneBadValue_DoesNotSpoilTheGoodOnes()
    {
        Write("{ \"conditions\": { \"rainFrom\": 0.5, \"fogFrom\": NaN } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(0.5f, config.Conditions.RainFrom);
        Assert.AreEqual(new ConditionsConfig().FogFrom, config.Conditions.FogFrom);
        Assert.AreEqual(1, config.SkippedRows);
    }

    [TestMethod]
    public void ConditionsBlock_AnUnknownMember_SkipsTheWholeBlock()
    {
        Write("{ \"conditions\": { \"dayFrom\": 8, \"duskFrom\": 18 } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(6f, config.Conditions.DayFrom, "a typo is not half applied");
        AssertSkippedOnce(config, "conditions");
    }

    [TestMethod]
    public void ConditionsBlock_NotAnObject_Skipped()
    {
        Write("{ \"conditions\": [ 6, 20 ] }");

        Assert.AreEqual(1, _sut.GetConfig().SkippedRows);
    }

    [TestMethod]
    public void Grounds_SceneTable_Loads()
    {
        Write("{ \"grounds\": { \"scenes\": { \"battle_terrain_f\": \"forest\", \"mp_snow\": \"snow\" } } }");

        var scenes = _sut.GetConfig().Conditions.SceneGrounds;

        Assert.AreEqual(2, scenes.Count);
        Assert.AreEqual(GroundCondition.Forest, scenes["battle_terrain_f"]);
        Assert.AreEqual(GroundCondition.Snow, scenes["mp_snow"]);
        Assert.AreEqual(0, _sut.GetConfig().SkippedRows);
    }

    [TestMethod]
    public void Grounds_EmptyTable_IsFine()
    {
        Write("{ \"grounds\": { \"scenes\": {} } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(0, config.Conditions.SceneGrounds.Count);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void Grounds_UnknownGroundName_SkipsThatRowOnly()
    {
        Write("{ \"grounds\": { \"scenes\": { \"a\": \"moon\", \"b\": \"forest\", \"c\": \"none\", \"d\": 3 } } }");

        var config = _sut.GetConfig();

        CollectionAssert.AreEqual(new[] { "b" }, config.Conditions.SceneGrounds.Keys.ToArray());
        Assert.AreEqual(3, config.SkippedRows);
    }

    [TestMethod]
    public void Grounds_AnEmptyPrefix_Skipped()
    {
        Write("{ \"grounds\": { \"scenes\": { \"\": \"forest\", \"  \": \"snow\" } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(0, config.Conditions.SceneGrounds.Count, "an empty prefix would match every scene");
        Assert.AreEqual(2, config.SkippedRows);
    }

    [TestMethod]
    public void Grounds_TwoPrefixesThatDifferOnlyInCase_SkipsTheSecond()
    {
        Write("{ \"grounds\": { \"scenes\": { \"Forest_A\": \"forest\", \"forest_a\": \"snow\" } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(1, config.Conditions.SceneGrounds.Count);
        Assert.AreEqual(GroundCondition.Forest, config.Conditions.SceneGrounds["forest_a"]);
        Assert.AreEqual(1, config.SkippedRows);
    }

    [TestMethod]
    public void Grounds_UnknownMemberOrNotAnObject_SkipsTheBlock()
    {
        Write("{ \"grounds\": { \"scenez\": {} } }");
        Assert.AreEqual(1, _sut.GetConfig().SkippedRows);
    }

    [TestMethod]
    public void Grounds_ScenesNotAnObject_Skipped()
    {
        Write("{ \"grounds\": { \"scenes\": [ \"a\" ] } }");

        Assert.AreEqual(1, _sut.GetConfig().SkippedRows);
    }

    [TestMethod]
    public void GetConfig_ShippedFiles_StillLoadWithNoSkippedRow()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        var logger = Substitute.For<IModLogger>();

        var config = new TroopRolesConfigProvider(pathService, logger).GetConfig();

        Assert.AreEqual(0, config.SkippedRows, "the shipped file holds no malformed conditional entry or conditions block");
        logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }
}
