using System.Collections;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// A function row may carry a "variants" table: small trait rows that some troops of the function get in addition (#1691). The loader keeps
// them apart from the function row, and a bad variant costs that variant only. The ids are invented.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class FunctionVariantConfigTests
{
    private string _tempDir = null!;
    private string _configDir = null!;
    private IModLogger _logger = null!;
    private TroopRolesConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_FunctionVariants_" + Path.GetRandomFileName());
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

    private void WriteFunction(string body) =>
        Write("troop_roles.json", "{ \"functions\": { \"shieldbearer\": { \"missileWard\": { \"chance\": 0.4 }, " + body + " } } }");

    [TestMethod]
    public void GetConfig_AFunctionWithVariants_ReadsEachTraitRow()
    {
        WriteFunction("\"variants\": { \"_note\": \"text\", \"elite\": { \"missileWard\": { \"chance\": 0.1 } }, "
            + "\"spear\": { \"resist\": { \"knockdownPercent\": 5 } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(0.4f, config.Functions[TroopRoleFunction.Shieldbearer].MissileWard!.Chance, "the function row has no variant in it");
        var variants = config.FunctionVariants[TroopRoleFunction.Shieldbearer];
        Assert.AreEqual(2, variants.Count, "a note is no variant");
        Assert.AreEqual(0.1f, variants["elite"].MissileWard!.Chance);
        Assert.AreEqual(5f, variants["spear"].Resist!.KnockdownPercent);
    }

    [TestMethod]
    public void GetConfig_AFunctionWithNoVariants_HasNoVariantTable()
    {
        WriteFunction("\"resist\": { \"knockdownPercent\": 30 }");

        var config = _sut.GetConfig();

        Assert.IsFalse(config.FunctionVariants.ContainsKey(TroopRoleFunction.Shieldbearer));
        Assert.AreEqual(0, config.SkippedRows);
    }

    [DataTestMethod]
    [DataRow("\"elite\": { \"noSuchTrait\": 1 }", "an unknown member")]
    [DataRow("\"elite\": { \"conditional\": [] }", "a conditional entry")]
    [DataRow("\"elite\": { \"missileWard\": { \"chance\": -1 } }", "a bad number")]
    [DataRow("\"elite\": 5", "a row that is no object")]
    public void GetConfig_ABadVariant_IsSkippedAndCounted_AndTheFunctionStays(string bad, string why)
    {
        WriteFunction("\"variants\": { " + bad + ", \"spear\": { \"resist\": { \"knockdownPercent\": 5 } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(1, config.SkippedRows, why);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("shieldbearer.elite")));
        Assert.AreEqual(0.4f, config.Functions[TroopRoleFunction.Shieldbearer].MissileWard!.Chance, "the function row stays");
        var variants = config.FunctionVariants[TroopRoleFunction.Shieldbearer];
        Assert.IsFalse(variants.ContainsKey("elite"));
        Assert.IsTrue(variants.ContainsKey("spear"), "the good variant stays");
    }

    [TestMethod]
    public void GetConfig_VariantsThatAreNoObject_IsSkippedOnceAndTheFunctionStays()
    {
        WriteFunction("\"variants\": [ 1 ]");

        var config = _sut.GetConfig();

        Assert.AreEqual(1, config.SkippedRows);
        Assert.IsTrue(config.Functions.ContainsKey(TroopRoleFunction.Shieldbearer));
        Assert.IsFalse(config.FunctionVariants.ContainsKey(TroopRoleFunction.Shieldbearer));
    }

    [TestMethod]
    public void GetConfig_AGeneratedRowNamingVariants_KeepsThemInOrder()
    {
        WriteFunction("\"variants\": { \"elite\": { \"missileWard\": { \"chance\": 0.1 } }, \"spear\": { \"resist\": { \"knockdownPercent\": 5 } } }");
        Write("troop_roles_generated.json", "{ \"troops\": { \"t\": { \"weight\": \"heavy\", \"function\": \"shieldbearer\", \"variants\": [\"elite\", \"spear\"] }, "
            + "\"u\": { \"weight\": \"heavy\", \"function\": \"shieldbearer\" } } }");

        var config = _sut.GetConfig();

        CollectionAssert.AreEqual(new[] { "elite", "spear" }, (ICollection)config.Troops["t"].Variants);
        Assert.AreEqual(0, config.Troops["u"].Variants.Count);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void GetConfig_AGeneratedRowNamingAnUnknownVariant_IsCountedAndKeepsTheRole()
    {
        WriteFunction("\"variants\": { \"elite\": { \"missileWard\": { \"chance\": 0.1 } } }");
        Write("troop_roles_generated.json", "{ \"troops\": { \"t\": { \"weight\": \"heavy\", \"function\": \"shieldbearer\", \"variants\": [\"elite\", \"gone\", 7] } } }");

        var config = _sut.GetConfig();

        Assert.IsTrue(config.Troops.ContainsKey("t"), "a stale file strips no role");
        CollectionAssert.AreEqual(new[] { "elite" }, (ICollection)config.Troops["t"].Variants);
        Assert.AreEqual(2, config.SkippedRows, "one skip for the unknown name and one for the value that is no string");
    }

    [DataTestMethod]
    [DataRow("\"elite\"", 0, DisplayName = "a string in place of the list")]
    [DataRow("{ \"elite\": true }", 0, DisplayName = "an object in place of the list")]
    [DataRow("[\"elite\", \"elite\"]", 1, DisplayName = "a name twice would add its traits twice")]
    public void GetConfig_AGeneratedRowWithABadVariantList_IsCountedOnceAndKeepsTheRole(string variants, int kept)
    {
        WriteFunction("\"variants\": { \"elite\": { \"missileWard\": { \"chance\": 0.1 } } }");
        Write("troop_roles_generated.json", "{ \"troops\": { \"t\": { \"weight\": \"heavy\", \"function\": \"shieldbearer\", \"variants\": " + variants + " } } }");

        var config = _sut.GetConfig();

        Assert.IsTrue(config.Troops.ContainsKey("t"));
        Assert.AreEqual(kept, config.Troops["t"].Variants.Count);
        Assert.AreEqual(1, config.SkippedRows);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("'t'")));
    }
}
