using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The "banes" block of troop_roles.json (#1652 slice 8): a weapon gives more damage against some races. The loader checks the shape of each rule
// (selectors, weapon classes, percents); a bad rule is skipped with one warning and counted, and the rest load. A race name is resolved on first use,
// because the race registry is empty when the file loads (BaneBookTests).

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class BaneConfigTests
{
    private string _tempDir = null!;
    private string _configDir = null!;
    private IModLogger _logger = null!;
    private TroopRolesConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_TroopRolesBane_" + Path.GetRandomFileName());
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

    private TroopRolesConfig Load(string banes)
    {
        File.WriteAllText(Path.Combine(_configDir, "troop_roles.json"), "{ \"banes\": " + banes + " }");
        return _sut.GetConfig();
    }

    private void AssertSkippedOnce(TroopRolesConfig config, string namesInTheWarning)
    {
        Assert.AreEqual(1, config.SkippedRows);
        Assert.AreEqual(0, config.Banes.Count);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains(namesInTheWarning)));
    }

    [TestMethod]
    public void Banes_ARuleByCultureAndClass_Loads()
    {
        var config = Load("[ { \"itemCultures\": [\"c1\", \"c2\"], \"weaponClasses\": [\"OneHandedSword\", \"TwoHandedSword\"], \"races\": { \"orc\": 25, \"uruk\": 40.5 } } ]");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(1, config.Banes.Count);
        CollectionAssert.AreEqual(new[] { "c1", "c2" }, config.Banes[0].ItemCultures);
        CollectionAssert.AreEqual(new[] { "OneHandedSword", "TwoHandedSword" }, config.Banes[0].WeaponClasses);
        Assert.AreEqual(25f, config.Banes[0].Races!["orc"]);
        Assert.AreEqual(40.5f, config.Banes[0].Races!["uruk"]);
        Assert.IsTrue(config.HasAnyRows, "a file that holds only a bane still opens the feature");
    }

    [TestMethod]
    public void Banes_ARuleByItemId_Loads()
    {
        var config = Load("[ { \"items\": [\"some_blade\"], \"races\": { \"orc\": 50 } } ]");

        Assert.AreEqual(0, config.SkippedRows);
        CollectionAssert.AreEqual(new[] { "some_blade" }, config.Banes[0].Items);
    }

    [TestMethod]
    public void Banes_EmptyWeaponClasses_LoadsAndMeansEveryClass()
    {
        var config = Load("[ { \"itemCultures\": [\"c1\"], \"weaponClasses\": [], \"races\": { \"orc\": 10 } } ]");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(1, config.Banes.Count);
    }

    [TestMethod]
    public void Banes_NoBlock_NoRulesNoSkips()
    {
        File.WriteAllText(Path.Combine(_configDir, "troop_roles.json"), "{ \"weights\": { \"light\": { \"stamina\": { \"pool\": 1.1 } } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(0, config.Banes.Count);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void Banes_UnknownWeaponClass_SkipsTheRule()
    {
        var config = Load("[ { \"itemCultures\": [\"c1\"], \"weaponClasses\": [\"Wibble\"], \"races\": { \"orc\": 25 } } ]");

        AssertSkippedOnce(config, "Wibble");
    }

    [TestMethod]
    public void Banes_NoItemsAndNoCultures_SkipsTheRule()
    {
        var config = Load("[ { \"weaponClasses\": [\"OneHandedSword\"], \"races\": { \"orc\": 25 } } ]");

        AssertSkippedOnce(config, "items");
    }

    [TestMethod]
    public void Banes_EmptySelectorLists_SkipTheRule()
    {
        var config = Load("[ { \"items\": [], \"itemCultures\": [], \"races\": { \"orc\": 25 } } ]");

        AssertSkippedOnce(config, "items");
    }

    [DataTestMethod]
    [DataRow("0")]
    [DataRow("-5")]
    [DataRow("300.5")]
    [DataRow("1000")]
    [DataRow("NaN")]
    [DataRow("Infinity")]
    public void Banes_PercentOutOfRangeOrNotANumber_SkipsTheRule(string percent)
    {
        var config = Load("[ { \"items\": [\"a\"], \"races\": { \"orc\": " + percent + " } } ]");

        AssertSkippedOnce(config, "orc");
    }

    [TestMethod]
    public void Banes_PercentAtTheEdgesOfTheRange_Loads()
    {
        var config = Load("[ { \"items\": [\"a\"], \"races\": { \"orc\": 1, \"uruk\": 300 } } ]");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(1, config.Banes.Count);
    }

    [TestMethod]
    public void Banes_NoRaces_SkipsTheRule()
    {
        AssertSkippedOnce(Load("[ { \"items\": [\"a\"], \"races\": { } } ]"), "races");
    }

    [TestMethod]
    public void Banes_ABlankRaceName_SkipsTheRule()
    {
        AssertSkippedOnce(Load("[ { \"items\": [\"a\"], \"races\": { \" \": 20 } } ]"), "race");
    }

    [TestMethod]
    public void Banes_ABlankItemId_SkipsTheRule()
    {
        AssertSkippedOnce(Load("[ { \"items\": [\"\"], \"races\": { \"orc\": 20 } } ]"), "items");
    }

    [TestMethod]
    public void Banes_AMemberTheRuleDoesNotKnow_SkipsTheRule()
    {
        AssertSkippedOnce(Load("[ { \"items\": [\"a\"], \"races\": { \"orc\": 20 }, \"percent\": 5 } ]"), "percent");
    }

    [TestMethod]
    public void Banes_ARuleThatIsNotAnObject_SkipsTheRule()
    {
        AssertSkippedOnce(Load("[ 5 ]"), "banes");
    }

    [TestMethod]
    public void Banes_ABlockThatIsNotAnArray_SkipsTheWholeBlockOnce()
    {
        var config = Load("{ \"items\": [\"a\"] }");

        AssertSkippedOnce(config, "banes");
    }

    [TestMethod]
    public void Banes_OneBadRuleOfTwo_KeepsTheGoodOneAndCountsTheBadOne()
    {
        var config = Load("[ { \"items\": [\"a\"], \"races\": { \"orc\": 0 } }, { \"items\": [\"b\"], \"races\": { \"orc\": 30 } } ]");

        Assert.AreEqual(1, config.SkippedRows);
        Assert.AreEqual(1, config.Banes.Count);
        CollectionAssert.AreEqual(new[] { "b" }, config.Banes[0].Items);
    }

    [TestMethod]
    public void Banes_WielderCultures_AreRead()
    {
        var config = Load("[ { \"itemCultures\": [\"c1\"], \"wielderCultures\": [\"c1\", \"c2\"], \"races\": { \"orc\": 25 } } ]");

        Assert.AreEqual(0, config.SkippedRows);
        CollectionAssert.AreEqual(new[] { "c1", "c2" }, config.Banes[0].WielderCultures);
    }

    [TestMethod]
    public void Banes_ABlankWielderCulture_SkipsTheRule()
    {
        var config = Load("[ { \"itemCultures\": [\"c1\"], \"wielderCultures\": [\"c1\", \" \"], \"races\": { \"orc\": 25 } } ]");

        AssertSkippedOnce(config, "wielderCultures");
    }
}
