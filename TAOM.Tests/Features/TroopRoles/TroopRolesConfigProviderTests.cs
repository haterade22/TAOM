using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;

// The loader for troop_roles.json and troop_roles_generated.json: a row with an unknown weight, function or
// weapon class, or a value that is negative or not a number, is skipped with one warning at load, and the rest
// still load (csharp-architecture.md "Config Providers MUST Validate"). One test per validation rule.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class TroopRolesConfigProviderTests
{
    private const string Generated = "troop_roles_generated.json";
    private const string Hand = "troop_roles.json";

    private string _tempDir = null!;
    private string _configDir = null!;
    private IModLogger _logger = null!;
    private TroopRolesConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_TroopRoles_" + Path.GetRandomFileName());
        _configDir = Path.Combine(_tempDir, "troop_roles");
        Directory.CreateDirectory(_configDir);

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

    private void Write(string file, string json) => File.WriteAllText(Path.Combine(_configDir, file), json);

    private void AssertSkippedOnce(TroopRolesConfig config, string namesInTheWarning)
    {
        Assert.AreEqual(1, config.SkippedRows);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains(namesInTheWarning)));
    }

    [TestMethod]
    public void GetConfig_NoFiles_HasNoRows()
    {
        var config = _sut.GetConfig();

        Assert.IsFalse(config.HasAnyRows);
        Assert.AreEqual(0, config.SkippedRows);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("not found")));
    }

    [TestMethod]
    public void GetConfig_UnparseableFile_HasNoRowsAndLogsError()
    {
        Write(Hand, "{ not json");
        Write(Generated, "{ \"troops\": { \"t\": { \"weight\": \"heavy\", \"function\": \"line\" } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(1, config.Troops.Count, "the other file still loads");
        Assert.AreEqual(0, config.Weights.Count);
        _logger.Received().LogError(Arg.Is<string>(s => s.Contains(Hand)));
    }

    [TestMethod]
    public void GetConfig_LoadsOnce()
    {
        Write(Generated, "{ \"troops\": { \"t\": { \"weight\": \"heavy\", \"function\": \"line\" } } }");

        Assert.AreSame(_sut.GetConfig(), _sut.GetConfig());
    }

    [TestMethod]
    public void GetConfig_GeneratedRows_LoadTheirWeightAndFunction()
    {
        Write(Hand, "{}");
        Write(Generated, "{ \"_note\": \"x\", \"troops\": { \"a\": { \"weight\": \"light\", \"function\": \"melee_cavalry\" }, "
            + "\"b\": { \"weight\": \"heavy\", \"function\": \"horse_archer\" } } }");

        var config = _sut.GetConfig();

        Assert.IsTrue(config.HasAnyRows);
        Assert.AreEqual(TroopRoleWeight.Light, config.Troops["a"].Weight);
        Assert.AreEqual(TroopRoleFunction.MeleeCavalry, config.Troops["a"].Function);
        Assert.AreEqual(TroopRoleFunction.HorseArcher, config.Troops["b"].Function);
        Assert.AreEqual(0, config.SkippedRows);
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [TestMethod]
    public void GetConfig_UnknownFunction_SkipsRow()
    {
        Write(Generated, "{ \"troops\": { \"bad\": { \"weight\": \"heavy\", \"function\": \"juggler\" }, "
            + "\"good\": { \"weight\": \"heavy\", \"function\": \"line\" } } }");

        var config = _sut.GetConfig();

        Assert.IsFalse(config.Troops.ContainsKey("bad"));
        Assert.IsTrue(config.Troops.ContainsKey("good"));
        AssertSkippedOnce(config, "bad");
    }

    [TestMethod]
    public void GetConfig_UnknownWeight_SkipsRow()
    {
        Write(Generated, "{ \"troops\": { \"bad\": { \"weight\": \"gigantic\", \"function\": \"line\" } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(0, config.Troops.Count);
        AssertSkippedOnce(config, "bad");
    }

    [TestMethod]
    public void GetConfig_RowMissingItsFunction_SkipsRow()
    {
        Write(Generated, "{ \"troops\": { \"bad\": { \"weight\": \"heavy\" } } }");

        AssertSkippedOnce(_sut.GetConfig(), "bad");
    }

    [TestMethod]
    public void GetConfig_UnknownWeightKey_SkipsRow()
    {
        Write(Hand, "{ \"weights\": { \"gigantic\": {}, \"heavy\": { \"missileWard\": { \"chance\": 0.1 } } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(1, config.Weights.Count);
        Assert.IsTrue(config.Weights.ContainsKey(TroopRoleWeight.Heavy));
        AssertSkippedOnce(config, "gigantic");
    }

    [TestMethod]
    public void GetConfig_UnknownFunctionKey_SkipsRow()
    {
        Write(Hand, "{ \"functions\": { \"juggler\": {}, \"line\": {} } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(1, config.Functions.Count);
        AssertSkippedOnce(config, "juggler");
    }

    [TestMethod]
    public void GetConfig_UnknownWeaponClass_SkipsRow()
    {
        Write(Hand, "{ \"races\": { \"troll\": { \"weakTo\": [ { \"weaponClasses\": [\"OneHandedPolearm\", \"Warhammer\"], \"percent\": 50 } ] }, "
            + "\"ogre\": { \"weakTo\": [ { \"weaponClasses\": [\"Mace\"], \"percent\": 20 } ] } } }");

        var config = _sut.GetConfig();

        Assert.IsFalse(config.Races.ContainsKey("troll"));
        Assert.IsTrue(config.Races.ContainsKey("ogre"));
        AssertSkippedOnce(config, "Warhammer");
    }

    [TestMethod]
    public void GetConfig_WeaponClassThatIsAnEngineMarkerNotAWeapon_SkipsRow()
    {
        Write(Hand, "{ \"races\": { \"troll\": { \"weakTo\": [ { \"weaponClasses\": [\"Undefined\"], \"percent\": 50 } ] } } }");

        Assert.AreEqual(1, _sut.GetConfig().SkippedRows);
    }

    [TestMethod]
    public void GetConfig_WeakToWithNoWeaponClasses_SkipsRow()
    {
        Write(Hand, "{ \"races\": { \"troll\": { \"weakTo\": [ { \"weaponClasses\": [], \"percent\": 50 } ] } } }");

        Assert.AreEqual(1, _sut.GetConfig().SkippedRows);
    }

    [DataTestMethod]
    [DataRow("\"missileWard\": { \"chance\": -0.1 }", "chance")]
    [DataRow("\"armorPiercing\": { \"share\": -0.1 }", "share")]
    [DataRow("\"chargeImpact\": { \"minSpeed\": 3, \"fullSpeed\": 6, \"damagePercent\": -5, \"knockdownChance\": 0 }", "damagePercent")]
    [DataRow("\"chargeImpact\": { \"minSpeed\": -3, \"fullSpeed\": 6, \"damagePercent\": 5, \"knockdownChance\": 0 }", "minSpeed")]
    [DataRow("\"bonusVs\": { \"mountedPercent\": -30 }", "mountedPercent")]
    [DataRow("\"bonusVs\": { \"races\": { \"troll\": -30 } }", "troll")]
    [DataRow("\"rallyAura\": { \"radius\": -8, \"moralePerSecond\": 1, \"ceiling\": 70 }", "radius")]
    [DataRow("\"rallyAura\": { \"radius\": 8, \"moralePerSecond\": -1, \"ceiling\": 70 }", "moralePerSecond")]
    [DataRow("\"stamina\": { \"pool\": -1, \"regen\": 1 }", "pool")]
    [DataRow("\"stamina\": { \"pool\": 1, \"regen\": -1 }", "regen")]
    [DataRow("\"weakTo\": [ { \"weaponClasses\": [\"Mace\"], \"percent\": -50 } ]", "percent")]
    public void GetConfig_NegativeValue_SkipsRow(string trait, string namesInTheWarning)
    {
        Write(Hand, "{ \"functions\": { \"line\": { " + trait + " }, \"shock\": {} } }");

        var config = _sut.GetConfig();

        Assert.IsFalse(config.Functions.ContainsKey(TroopRoleFunction.Line));
        Assert.IsTrue(config.Functions.ContainsKey(TroopRoleFunction.Shock), "the rest still load");
        AssertSkippedOnce(config, namesInTheWarning);
    }

    [TestMethod]
    public void GetConfig_ValueThatIsNotANumber_SkipsRow()
    {
        Write(Hand, "{ \"functions\": { \"line\": { \"missileWard\": { \"chance\": NaN } } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(0, config.Functions.Count);
        Assert.AreEqual(1, config.SkippedRows);
    }

    [TestMethod]
    public void GetConfig_InfiniteValue_SkipsRow()
    {
        Write(Hand, "{ \"functions\": { \"line\": { \"stamina\": { \"pool\": Infinity, \"regen\": 1 } } } }");

        Assert.AreEqual(1, _sut.GetConfig().SkippedRows);
    }

    [TestMethod]
    public void GetConfig_FullSpeedNotAboveMinSpeed_SkipsRow()
    {
        Write(Hand, "{ \"functions\": { \"shock\": { \"chargeImpact\": { \"minSpeed\": 6, \"fullSpeed\": 6, \"damagePercent\": 25, \"knockdownChance\": 0.1 } } } }");

        AssertSkippedOnce(_sut.GetConfig(), "fullSpeed");
    }

    [TestMethod]
    public void GetConfig_UnknownTraitName_SkipsRow()
    {
        Write(Hand, "{ \"functions\": { \"line\": { \"missileWarding\": { \"chance\": 0.1 } } } }");

        AssertSkippedOnce(_sut.GetConfig(), "line");
    }

    [TestMethod]
    public void GetConfig_ChanceAboveOne_Loads_BecauseTheSumIsClampedAtTheEnd()
    {
        Write(Hand, "{ \"functions\": { \"line\": { \"missileWard\": { \"chance\": 1.5 } } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(1.5f, config.Functions[TroopRoleFunction.Line].MissileWard!.Chance);
    }

    [TestMethod]
    public void GetConfig_Culture_LoadsScaleAndMultipliers()
    {
        Write(Hand, "{ \"cultures\": { \"c\": { \"functions\": { \"shock\": 1.3, \"melee_cavalry\": 1.2 }, \"weights\": { \"heavy\": 0.8 } }, "
            + "\"d\": { \"scale\": 1.5 } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(1f, config.Cultures["c"].Scale, "no scale is a scale of one");
        Assert.AreEqual(1.3f, config.Cultures["c"].Functions[TroopRoleFunction.Shock]);
        Assert.AreEqual(1.2f, config.Cultures["c"].Functions[TroopRoleFunction.MeleeCavalry]);
        Assert.AreEqual(0.8f, config.Cultures["c"].Weights[TroopRoleWeight.Heavy]);
        Assert.AreEqual(1.5f, config.Cultures["d"].Scale);
    }

    [TestMethod]
    public void GetConfig_CultureWithAnUnknownFunction_SkipsRow()
    {
        Write(Hand, "{ \"cultures\": { \"c\": { \"functions\": { \"juggler\": 1.3 } }, \"d\": {} } }");

        var config = _sut.GetConfig();

        Assert.IsFalse(config.Cultures.ContainsKey("c"));
        Assert.IsTrue(config.Cultures.ContainsKey("d"));
        AssertSkippedOnce(config, "juggler");
    }

    [TestMethod]
    public void GetConfig_CultureWithAnUnknownWeight_SkipsRow()
    {
        Write(Hand, "{ \"cultures\": { \"c\": { \"weights\": { \"gigantic\": 1.3 } } } }");

        AssertSkippedOnce(_sut.GetConfig(), "gigantic");
    }

    [DataTestMethod]
    [DataRow("\"scale\": -1")]
    [DataRow("\"functions\": { \"shock\": -1 }")]
    [DataRow("\"weights\": { \"heavy\": -1 }")]
    [DataRow("\"scale\": NaN")]
    public void GetConfig_CultureWithANegativeOrNonNumericValue_SkipsRow(string body)
    {
        Write(Hand, "{ \"cultures\": { \"c\": { " + body + " } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(0, config.Cultures.Count);
        Assert.AreEqual(1, config.SkippedRows);
    }

    [TestMethod]
    public void GetConfig_OverrideTraitsReplaceOnlyNamedTrait()
    {
        Write(Hand, "{ \"overrides\": { \"t\": { \"weight\": \"heavy\", \"function\": \"shieldbearer\", "
            + "\"traits\": { \"missileWard\": { \"chance\": 0.9 } } }, \"only_role\": { \"function\": \"berserker\" } } }");

        var config = _sut.GetConfig();

        var traits = config.TraitOverrides["t"];
        Assert.AreEqual(0.9f, traits.MissileWard!.Chance);
        Assert.IsNull(traits.ChargeImpact, "a trait the override does not name stays unnamed");
        Assert.IsNull(traits.RallyAura);
        Assert.IsNull(traits.WeakTo);
        Assert.IsFalse(config.TraitOverrides.ContainsKey("only_role"), "weight and function are the generated file's");
        Assert.AreEqual(0, config.Troops.Count, "an override adds no role");
    }

    [TestMethod]
    public void GetConfig_OverrideWithABadTrait_SkipsRow()
    {
        Write(Hand, "{ \"overrides\": { \"t\": { \"traits\": { \"missileWard\": { \"chance\": -1 } } } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(0, config.TraitOverrides.Count);
        AssertSkippedOnce(config, "t");
    }

    [TestMethod]
    public void GetConfig_KeysThatStartWithAnUnderscoreAreNotes()
    {
        Write(Hand, "{ \"_about\": \"x\", \"weights\": { \"_note\": \"x\", \"light\": {} }, \"functions\": { \"_note\": \"x\" }, "
            + "\"cultures\": { \"_note\": \"x\" }, \"races\": { \"_note\": \"x\" }, \"overrides\": { \"_note\": \"x\" } }");
        Write(Generated, "{ \"_note\": \"x\", \"troops\": { \"_note\": \"x\", \"t\": { \"weight\": \"light\", \"function\": \"line\" } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(1, config.Weights.Count);
        Assert.AreEqual(1, config.Troops.Count);
        Assert.AreEqual(0, config.Races.Count);
    }

    [TestMethod]
    public void GetConfig_ClassifierSection_IsIgnored()
    {
        Write(Hand, "{ \"classifier\": { \"armourByTier\": [18, 20], \"lightBelow\": 0.8, \"heavyFrom\": 1.15 } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(0, config.SkippedRows);
        Assert.IsFalse(config.HasAnyRows);
    }

    [TestMethod]
    public void GetConfig_RaceRow_LoadsWeakTo()
    {
        Write(Hand, "{ \"races\": { \"troll\": { \"weakTo\": [ { \"weaponClasses\": [\"OneHandedPolearm\"], \"thrustOnly\": true, \"percent\": 50 } ] } } }");

        var config = _sut.GetConfig();

        Assert.IsTrue(config.HasAnyRows, "a race row alone is a row");
        var row = config.Races["troll"].WeakTo![0];
        Assert.IsTrue(row.ThrustOnly);
        Assert.AreEqual(50f, row.Percent);
        CollectionAssert.AreEqual(new[] { "OneHandedPolearm" }, row.WeaponClasses);
    }

    [TestMethod]
    public void GetConfig_ShippedFiles_Load()
    {
        var shipped = RepoPaths.RepoPath("Main", "_Module", "ModuleData");
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(shipped);
        var logger = Substitute.For<IModLogger>();

        var config = new TroopRolesConfigProvider(pathService, logger).GetConfig();

        Assert.AreEqual(0, config.SkippedRows, "the shipped files hold no row the loader skips");
        Assert.IsTrue(config.Troops.Count >= 1000, "troops loaded: " + config.Troops.Count);
        Assert.IsTrue(config.HasAnyRows);
        Assert.AreEqual(5, config.Weights.Count, "light, medium, heavy, and extra heavy and colossal for the beasts");
        Assert.AreEqual(24, config.Functions.Count, "twenty-two troop functions (support, #1652 slice 7, beast, #1649, machinery and charioteer, #1670 slice 3, and the eight of #1671: beast rider, outrider, mounted skirmisher, pike, shieldbearer, dual wielder, hybrid archer, longbowman; the guard and the cataphract merged into the shieldbearer and shock cavalry in #1691) and the two hero functions");
        logger.DidNotReceive().LogWarning(Arg.Any<string>());
        logger.DidNotReceive().LogError(Arg.Any<string>());
    }
}
