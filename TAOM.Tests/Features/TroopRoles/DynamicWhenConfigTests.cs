using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The loader's side of the dynamic keys of #1652 slice 3. The JSON is built here in a temp folder, so nothing depends on the shipped
// file. An entry that is wrong is skipped whole with one warning and counted; the row it sits on still loads. A dynamic entry may
// carry might, resist and holdNerve only: any other trait needs a mechanism this slice does not build.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class DynamicWhenConfigTests
{
    private string _tempDir = null!;
    private string _configDir = null!;
    private IModLogger _logger = null!;
    private TroopRolesConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_TroopRolesDyn_" + Path.GetRandomFileName());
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

    private const string Might = "{ \"might\": { \"meleePercent\": 10 } }";

    private void Write(string json) => File.WriteAllText(Path.Combine(_configDir, "troop_roles.json"), json);

    private static string OnLine(params string[] entries) =>
        "{ \"functions\": { \"line\": { \"conditional\": [ " + string.Join(", ", entries) + " ] } } }";

    private static string Entry(string when, string traits = Might) => "{ \"when\": " + when + ", \"traits\": " + traits + " }";

    private ConditionalRow? LoadedLine(string json)
    {
        Write(json);
        var config = _sut.GetConfig();
        return config.FunctionConditionals.TryGetValue(TroopRoleFunction.Line, out var rows) ? rows[0] : null;
    }

    [TestMethod]
    public void When_Outnumbered_LoadsAsADynamicCondition()
    {
        var row = LoadedLine(OnLine(Entry("{ \"outnumbered\": 2.0 }")))!;

        Assert.IsNotNull(row.When.Dynamic);
        Assert.AreEqual(2f, row.When.Dynamic!.OutnumberedFrom);
        Assert.IsTrue(row.When.Dynamic.Holds(new DynamicInputs(new TeamReading(true, 2.5f, 0f, 0f, false, false), default, 0f, 1f)));
        Assert.AreEqual(0, _sut.GetConfig().SkippedRows);
    }

    [DataTestMethod]
    [DataRow("true")]
    [DataRow("false")]
    public void When_Winning_LoadsTrueAndFalse(string value)
    {
        var row = LoadedLine(OnLine(Entry("{ \"winning\": " + value + " }")))!;

        Assert.AreEqual(value == "true", row.When.Dynamic!.Winning);
    }

    [DataTestMethod]
    [DataRow("true")]
    [DataRow("false")]
    public void When_LeaderDead_LoadsTrueAndFalse(string value)
    {
        var row = LoadedLine(OnLine(Entry("{ \"leaderDead\": " + value + " }")))!;

        Assert.AreEqual(value == "true", row.When.Dynamic!.LeaderDead);
    }

    [TestMethod]
    public void When_StillShieldWallInBodyHealthBelow_Load()
    {
        var row = LoadedLine(OnLine(Entry("{ \"still\": true, \"shieldWall\": true, \"inBody\": 12, \"healthBelow\": 0.4 }")))!;
        var dynamic = row.When.Dynamic!;

        Assert.IsTrue(dynamic.Still);
        Assert.IsTrue(dynamic.ShieldWall);
        Assert.AreEqual(12, dynamic.InBody);
        Assert.AreEqual(0.4f, dynamic.HealthBelow, 0.0001f);
    }

    [TestMethod]
    public void When_AStaticKeyBesideADynamicOne_LoadsBoth()
    {
        var row = LoadedLine(OnLine(Entry("{ \"light\": \"night\", \"outnumbered\": 2 }")))!;

        Assert.AreEqual(LightCondition.Night, row.When.Light);
        Assert.IsNotNull(row.When.Dynamic);
        Assert.IsTrue(row.When.HasDynamic);
    }

    [TestMethod]
    public void When_OnlyStaticKeys_HasNoDynamicPart()
    {
        var row = LoadedLine(OnLine(Entry("{ \"light\": \"night\" }")))!;

        Assert.IsNull(row.When.Dynamic);
        Assert.IsFalse(row.When.HasDynamic, "an entry of static keys is baked into the profile as before");
    }

    [DataTestMethod]
    [DataRow("outnumbered", "0")]
    [DataRow("outnumbered", "-1")]
    [DataRow("outnumbered", "\"two\"")]
    [DataRow("outnumbered", "true")]
    [DataRow("outnumbered", "NaN")]
    [DataRow("outnumbered", "Infinity")]
    [DataRow("winning", "\"yes\"")]
    [DataRow("winning", "1")]
    [DataRow("leaderDead", "null")]
    [DataRow("still", "false")]
    [DataRow("still", "\"yes\"")]
    [DataRow("shieldWall", "false")]
    [DataRow("shieldWall", "1")]
    [DataRow("inBody", "0")]
    [DataRow("inBody", "-3")]
    [DataRow("inBody", "2.5")]
    [DataRow("inBody", "\"many\"")]
    [DataRow("healthBelow", "0")]
    [DataRow("healthBelow", "1.5")]
    [DataRow("healthBelow", "-0.2")]
    [DataRow("healthBelow", "NaN")]
    [DataRow("healthBelow", "\"half\"")]
    public void When_ADynamicKeyWithABadValue_SkipsTheEntryAndCounts(string key, string value)
    {
        Write(OnLine(Entry("{ \"" + key + "\": " + value + " }"), Entry("{ \"light\": \"night\" }")));

        var config = _sut.GetConfig();

        Assert.AreEqual(1, config.FunctionConditionals[TroopRoleFunction.Line].Count, "the good entry beside it still loads");
        Assert.AreEqual(1, config.SkippedRows);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("when." + key)));
    }

    [TestMethod]
    public void When_Braced_Reads()
    {
        Write(OnLine(Entry("{ \"braced\": true }")));

        var config = _sut.GetConfig();

        Assert.AreEqual(0, config.SkippedRows);
        Assert.IsTrue(config.FunctionConditionals[TroopRoleFunction.Line][0].When.Dynamic!.Braced);
    }

    [TestMethod]
    public void When_BracedBesideADynamicKey_KeepsBoth()
    {
        Write(OnLine(Entry("{ \"outnumbered\": 2, \"braced\": true }")));

        var dynamic = _sut.GetConfig().FunctionConditionals[TroopRoleFunction.Line][0].When.Dynamic!;

        Assert.IsTrue(dynamic.Braced);
        Assert.AreEqual(2f, dynamic.OutnumberedFrom);
        Assert.AreEqual(0, _sut.GetConfig().SkippedRows);
    }

    [TestMethod]
    public void Traits_ADynamicEntryMayCarryMightResistAndHoldNerve()
    {
        var traits = "{ \"might\": { \"meleePercent\": 10 }, \"resist\": { \"cutPercent\": 20 }, \"holdNerve\": true }";

        var row = LoadedLine(OnLine(Entry("{ \"outnumbered\": 2 }", traits)))!;

        Assert.AreEqual(10f, row.Traits.Might!.MeleePercent);
        Assert.AreEqual(20f, row.Traits.Resist!.CutPercent);
        Assert.AreEqual(true, row.Traits.HoldNerve);
        Assert.AreEqual(0, _sut.GetConfig().SkippedRows);
    }

    [TestMethod]
    public void Traits_HoldNerveAlone_IsEnoughForADynamicEntry()
    {
        var row = LoadedLine(OnLine(Entry("{ \"outnumbered\": 2 }", "{ \"holdNerve\": true }")));

        Assert.IsNotNull(row);
        Assert.AreEqual(0, _sut.GetConfig().SkippedRows);
    }

    [DataTestMethod]
    [DataRow("{ \"chargeImpact\": { \"minSpeed\": 2, \"fullSpeed\": 4, \"damagePercent\": 10, \"knockdownChance\": 0 } }", "ChargeImpact")]
    [DataRow("{ \"bonusVs\": { \"mountedPercent\": 10 } }", "BonusVs")]
    [DataRow("{ \"weakTo\": [ { \"weaponClasses\": [\"OneHandedSword\"], \"percent\": 10 } ] }", "WeakTo")]
    [DataRow("{ \"missileWard\": { \"chance\": 0.1 } }", "MissileWard")]
    [DataRow("{ \"armorPiercing\": { \"share\": 0.1 } }", "ArmorPiercing")]
    [DataRow("{ \"rallyAura\": { \"radius\": 8, \"moralePerSecond\": 1, \"ceiling\": 70 } }", "RallyAura")]
    [DataRow("{ \"stamina\": { \"pool\": 1.1, \"regen\": 1 } }", "Stamina")]
    [DataRow("{ \"might\": { \"meleePercent\": 10 }, \"stamina\": { \"pool\": 1.1, \"regen\": 1 } }", "Stamina")]
    public void Traits_AnyOtherTraitInADynamicEntry_SkipsTheEntryAndCounts(string traits, string traitName)
    {
        Write(OnLine(Entry("{ \"outnumbered\": 2 }", traits), Entry("{ \"light\": \"night\" }", traits)));

        var config = _sut.GetConfig();

        Assert.AreEqual(1, config.FunctionConditionals[TroopRoleFunction.Line].Count, "the static entry with the same traits still loads");
        Assert.AreEqual(1, config.SkippedRows);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains(traitName) && s.Contains("dynamic")));
    }

    [TestMethod]
    public void Traits_ADynamicEntryThatDoesNothing_IsSkipped()
    {
        Write(OnLine(Entry("{ \"outnumbered\": 2 }", "{ \"holdNerve\": false }")));

        Assert.IsFalse(_sut.GetConfig().FunctionConditionals.ContainsKey(TroopRoleFunction.Line));
        Assert.AreEqual(1, _sut.GetConfig().SkippedRows);
    }

    [TestMethod]
    public void Traits_AStaticEntry_MayStillCarryAnyTrait()
    {
        var row = LoadedLine(OnLine(Entry("{ \"light\": \"night\" }", "{ \"stamina\": { \"pool\": 1.1, \"regen\": 1 }, \"holdNerve\": true }")))!;

        Assert.IsNotNull(row.Traits.Stamina);
        Assert.AreEqual(true, row.Traits.HoldNerve);
        Assert.AreEqual(0, _sut.GetConfig().SkippedRows);
    }

    [TestMethod]
    public void LastStand_TheWorkedEntryOnACultureRow_LoadsAndHoldsForAShieldbearerOnlyWhileOutnumbered()
    {
        Write("{ \"cultures\": { \"c\": { \"conditional\": [ { \"when\": { \"outnumbered\": 2.0 }, \"functions\": [\"shieldbearer\"], "
            + "\"traits\": { \"resist\": { \"cutPercent\": 15, \"piercePercent\": 15, \"bluntPercent\": 15 }, \"holdNerve\": true } } ] } } }");
        var config = _sut.GetConfig();
        config.Troops["g"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Shieldbearer);
        config.Troops["s"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Shock);
        var resolver = TroopRolesTestData.Resolver(config);
        var inBattle = new MissionConditions(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Plain, false);
        var outnumbered = new DynamicInputs(new TeamReading(true, 2.5f, 0f, 0f, false, false), default, 0f, 1f);
        var even = new DynamicInputs(new TeamReading(true, 1.0f, 0f, 0f, false, false), default, 0f, 1f);
        var service = new TroopRoleService();

        var shield = resolver.Resolve("g", "c", null, inBattle).Traits;
        var shock = resolver.Resolve("s", "c", null, inBattle).Traits;

        Assert.AreEqual(0, config.SkippedRows);
        Assert.IsTrue(shield.HasDynamic);
        Assert.IsFalse(shield.HoldsNerve, "the nerve is not unconditional");
        Assert.IsTrue(service.HoldsNerve(shield, in outnumbered));
        Assert.IsFalse(service.HoldsNerve(shield, in even));
        Assert.IsFalse(shock.HasDynamic, "the entry is limited to shieldbearers");
        Assert.IsFalse(service.HoldsNerve(shock, in outnumbered));
    }

    [TestMethod]
    public void HoldNerve_OnAnUnconditionalRow_Loads()
    {
        Write("{ \"functions\": { \"shieldbearer\": { \"holdNerve\": true } }, \"races\": { \"orc\": { \"holdNerve\": false } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(true, config.Functions[TroopRoleFunction.Shieldbearer].HoldNerve);
        Assert.AreEqual(false, config.Races["orc"].HoldNerve);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void HoldNerve_NotABool_SkipsTheRow()
    {
        Write("{ \"functions\": { \"shieldbearer\": { \"holdNerve\": \"yes\" } } }");

        var config = _sut.GetConfig();

        Assert.IsFalse(config.Functions.ContainsKey(TroopRoleFunction.Shieldbearer));
        Assert.AreEqual(1, config.SkippedRows);
    }

    [TestMethod]
    public void Board_NoBlock_IsTheDefaultMargin()
    {
        Write("{}");

        Assert.AreEqual(0.1f, _sut.GetConfig().Board.WinningMargin);
        Assert.AreEqual(0, _sut.GetConfig().SkippedRows);
    }

    [TestMethod]
    public void Board_WinningMargin_Loads()
    {
        Write("{ \"board\": { \"winningMargin\": 0.25 } }");

        Assert.AreEqual(0.25f, _sut.GetConfig().Board.WinningMargin);
    }

    [DataTestMethod]
    [DataRow("0")]
    [DataRow("-0.1")]
    [DataRow("1.5")]
    [DataRow("NaN")]
    [DataRow("\"big\"")]
    public void Board_AMarginThatIsNotAFractionAboveZero_RevertsToTheDefaultAndCounts(string value)
    {
        Write("{ \"board\": { \"winningMargin\": " + value + " } }");

        Assert.AreEqual(0.1f, _sut.GetConfig().Board.WinningMargin);
        Assert.AreEqual(1, _sut.GetConfig().SkippedRows);
    }

    [TestMethod]
    public void Board_AnUnknownMember_SkipsTheWholeBlock()
    {
        Write("{ \"board\": { \"winningMargin\": 0.3, \"tickSeconds\": 1 } }");

        Assert.AreEqual(0.1f, _sut.GetConfig().Board.WinningMargin, "a typo is not half applied");
        Assert.AreEqual(1, _sut.GetConfig().SkippedRows);
    }
}
