using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The loader's side of the aura trait and the banner aura of #1652 slice 7. The JSON is built here in a temp folder, so nothing depends on the shipped
// file. A bad aura row skips the whole trait row it sits in (as every bad trait does) and counts one; a bad bannerAura list skips only the list and
// counts one, the culture row staying, as a bad sway block does.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class AuraConfigTests
{
    private const float Delta = 0.0001f;

    private string _tempDir = null!;
    private string _configDir = null!;
    private IModLogger _logger = null!;
    private TroopRolesConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_Aura_" + Path.GetRandomFileName());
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

    private TroopRolesConfig Load(string handJson, string generatedJson = "{}")
    {
        File.WriteAllText(Path.Combine(_configDir, "troop_roles.json"), handJson);
        File.WriteAllText(Path.Combine(_configDir, "troop_roles_generated.json"), generatedJson);
        return _sut.GetConfig();
    }

    private TroopRolesConfig LoadOnShieldbearer(string auras) => Load("{ \"functions\": { \"shieldbearer\": { \"auras\": " + auras + " } } }");

    private TroopRolesConfig LoadBanner(string bannerAura, string cultureExtra = "") =>
        Load("{ \"cultures\": { \"orcs\": { " + cultureExtra + "\"bannerAura\": " + bannerAura + " } } }");

    private const string Melee = "{ \"kind\": \"melee\", \"radius\": 8, \"value\": 5 }";

    [TestMethod]
    public void Auras_ListLoads_OneSourceSeveralKinds()
    {
        var config = LoadOnShieldbearer("[ { \"kind\": \"morale\", \"radius\": 10, \"value\": 1.5, \"ceiling\": 90 }, "
                                 + "{ \"kind\": \"melee\", \"radius\": 8, \"value\": 5, \"growthPerMinute\": 2, \"cap\": 15, \"stepSeconds\": 20 }, "
                                 + "{ \"kind\": \"staminaRegen\", \"radius\": 6, \"value\": 25 } ]");

        var rows = config.Functions[TroopRoleFunction.Shieldbearer].Auras!;
        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(3, rows.Count);
        CollectionAssert.AreEqual(new[] { "morale", "melee", "staminaRegen" }, rows.Select(r => r.Kind).ToArray());
        Assert.AreEqual(90f, rows[0].Ceiling!.Value, Delta);
        Assert.AreEqual(2f, rows[1].GrowthPerMinute!.Value, Delta);
        Assert.AreEqual(15f, rows[1].Cap!.Value, Delta);
        Assert.AreEqual(20f, rows[1].StepSeconds!.Value, Delta);
        Assert.IsNull(rows[2].GrowthPerMinute, "an optional member that is not named stays not given");
    }

    [TestMethod]
    public void Auras_OnAnOverride_LoadInsideItsTraits()
    {
        var config = Load("{ \"overrides\": { \"a_drummer\": { \"function\": \"support\", \"traits\": { \"auras\": [ " + Melee + " ] } } } }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(1, config.TraitOverrides["a_drummer"].Auras!.Count);
    }

    [TestMethod]
    public void Auras_InAStaticConditionalEntry_Load()
    {
        var config = Load("{ \"functions\": { \"line\": { \"conditional\": [ { \"when\": { \"light\": \"night\" }, \"traits\": { \"auras\": [ " + Melee + " ] } } ] } } }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(1, config.FunctionConditionals[TroopRoleFunction.Line][0].Traits.Auras!.Count);
    }

    [TestMethod]
    public void Auras_InADynamicConditionalEntry_AreRefused_TheyAreNotAskedAtEachUse()
    {
        var config = Load("{ \"functions\": { \"line\": { \"conditional\": [ { \"when\": { \"outnumbered\": 2 }, \"traits\": { \"auras\": [ " + Melee + " ] } } ] } } }");

        Assert.AreEqual(1, config.SkippedRows);
        Assert.IsFalse(config.FunctionConditionals.ContainsKey(TroopRoleFunction.Line));
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("Auras") && s.Contains("dynamic")));
    }

    [TestMethod]
    public void Auras_AttackSpeed_RejectedWithItsReason()
    {
        var config = LoadOnShieldbearer("[ { \"kind\": \"attackSpeed\", \"radius\": 8, \"value\": 5 } ]");

        Assert.AreEqual(1, config.SkippedRows);
        Assert.IsFalse(config.Functions.ContainsKey(TroopRoleFunction.Shieldbearer), "the whole row goes with it");
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("attackSpeed") && s.Contains("not built") && s.Contains("measured")));
    }

    [DataTestMethod]
    [DataRow("{ \"kind\": \"melee\", \"radius\": 0, \"value\": 5 }", "radius")]
    [DataRow("{ \"kind\": \"melee\", \"radius\": 16, \"value\": 5 }", "radius")]
    [DataRow("{ \"kind\": \"melee\", \"radius\": 8, \"value\": 0 }", "value")]
    [DataRow("{ \"kind\": \"melee\", \"radius\": 8, \"value\": -5 }", "value")]
    [DataRow("{ \"kind\": \"melee\", \"radius\": 8, \"value\": 101 }", "value")]
    [DataRow("{ \"kind\": \"morale\", \"radius\": 8, \"value\": 21 }", "value")]
    [DataRow("{ \"kind\": \"melee\", \"radius\": 8, \"value\": NaN }", "value")]
    [DataRow("{ \"kind\": \"melee\", \"radius\": 8, \"value\": 5, \"growthPerMinute\": -1 }", "growthPerMinute")]
    [DataRow("{ \"kind\": \"melee\", \"radius\": 8, \"value\": 5, \"cap\": 4 }", "cap")]
    [DataRow("{ \"kind\": \"melee\", \"radius\": 8, \"value\": 5, \"stepSeconds\": 2 }", "stepSeconds")]
    [DataRow("{ \"kind\": \"melee\", \"radius\": 8, \"value\": 5, \"ceiling\": 70 }", "ceiling")]
    [DataRow("{ \"kind\": \"swing\", \"radius\": 8, \"value\": 5 }", "kind")]
    public void Auras_BadRadiusOrValue_SkipsRowAndCounts(string row, string named)
    {
        var config = LoadOnShieldbearer("[ " + row + " ]");

        Assert.AreEqual(1, config.SkippedRows);
        Assert.IsFalse(config.Functions.ContainsKey(TroopRoleFunction.Shieldbearer));
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains(named)));
    }

    [TestMethod]
    public void Auras_OneBadRowInTheList_SkipsTheWholeTrait_NotJustThatRow()
    {
        var config = LoadOnShieldbearer("[ " + Melee + ", { \"kind\": \"melee\", \"radius\": 99, \"value\": 5 } ]");

        Assert.AreEqual(1, config.SkippedRows);
        Assert.IsFalse(config.Functions.ContainsKey(TroopRoleFunction.Shieldbearer), "half a source never loads");
    }

    [TestMethod]
    public void Auras_AnUnknownMember_SkipsTheRow()
    {
        var config = LoadOnShieldbearer("[ { \"kind\": \"melee\", \"radius\": 8, \"value\": 5, \"speed\": 3 } ]");

        Assert.AreEqual(1, config.SkippedRows);
    }

    [TestMethod]
    public void Auras_NotAList_SkipsTheRow()
    {
        var config = Load("{ \"functions\": { \"shieldbearer\": { \"auras\": " + Melee + " } } }");

        Assert.AreEqual(1, config.SkippedRows);
    }

    [TestMethod]
    public void Auras_AnEmptyList_SkipsTheRow()
    {
        Assert.AreEqual(1, LoadOnShieldbearer("[]").SkippedRows);
    }

    [TestMethod]
    public void Auras_AFileWithOnlyAnAuraOverride_OpensTheFeature()
    {
        var config = Load("{ \"overrides\": { \"a_drummer\": { \"traits\": { \"auras\": [ " + Melee + " ] } } } }");

        Assert.IsTrue(config.HasAnyRows);
    }

    // ---- bannerAura on a culture row ----

    [TestMethod]
    public void BannerAura_OnCultureRow_Loads()
    {
        var config = LoadBanner("[ { \"kind\": \"morale\", \"radius\": 12, \"value\": 0.5, \"growthPerMinute\": 0.25, \"cap\": 3, \"stepSeconds\": 30 } ]", "\"scale\": 1.2, ");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(1.2f, config.Cultures["orcs"].Scale, Delta, "the culture row loads as before");
        var trait = config.BannerAuras["orcs"].Single();
        Assert.AreEqual(AuraKind.Morale, trait.Kind);
        Assert.AreEqual(12f, trait.Radius, Delta);
        Assert.AreEqual(0.5f, trait.Value, Delta, "a culture's scale never reaches its banner aura");
        Assert.AreEqual(0.25f, trait.GrowthPerMinute, Delta);
        Assert.AreEqual(3f, trait.Cap, Delta);
        Assert.IsFalse(trait.IsRally);
    }

    [TestMethod]
    public void BannerAura_SeveralRows_AllLoad()
    {
        var config = LoadBanner("[ " + Melee + ", { \"kind\": \"charge\", \"radius\": 8, \"value\": 10 } ]");

        Assert.AreEqual(2, config.BannerAuras["orcs"].Length);
    }

    [TestMethod]
    public void BannerAura_AloneOpensTheFeature()
    {
        Assert.IsTrue(LoadBanner("[ " + Melee + " ]").HasAnyRows, "a file whose only row is a banner aura still has something to do");
    }

    [TestMethod]
    public void BannerAura_ABadList_IsSkippedWhole_TheCultureRowStays()
    {
        var config = LoadBanner("[ " + Melee + ", { \"kind\": \"melee\", \"radius\": 99, \"value\": 5 } ]", "\"scale\": 1.2, ");

        Assert.AreEqual(1, config.SkippedRows);
        Assert.AreEqual(0, config.BannerAuras.Count);
        Assert.AreEqual(1.2f, config.Cultures["orcs"].Scale, Delta, "as a bad sway block does");
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("orcs.bannerAura") && s.Contains("radius")));
    }

    [TestMethod]
    public void BannerAura_AttackSpeed_RejectedWithItsReason()
    {
        var config = LoadBanner("[ { \"kind\": \"attackSpeed\", \"radius\": 8, \"value\": 5 } ]");

        Assert.AreEqual(1, config.SkippedRows);
        Assert.AreEqual(0, config.BannerAuras.Count);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("attackSpeed") && s.Contains("not built")));
    }

    [DataTestMethod]
    [DataRow("{ \"kind\": \"melee\", \"radius\": 8, \"value\": 5 }")]
    [DataRow("[]")]
    [DataRow("\"big\"")]
    [DataRow("[ 3 ]")]
    public void BannerAura_NotAListOfRows_IsSkipped(string value)
    {
        var config = LoadBanner(value);

        Assert.AreEqual(1, config.SkippedRows);
        Assert.AreEqual(0, config.BannerAuras.Count);
    }

    [TestMethod]
    public void BannerAura_OnACultureRowThatIsItselfSkipped_GoesWithIt()
    {
        var config = LoadBanner("[ " + Melee + " ]", "\"nonsense\": 1, ");

        Assert.AreEqual(1, config.SkippedRows, "the culture row is the one skip");
        Assert.AreEqual(0, config.BannerAuras.Count);
    }

    [TestMethod]
    public void BannerAura_ANullValue_IsNoBannerAuraAndNoProblem()
    {
        var config = LoadBanner("null");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(0, config.BannerAuras.Count);
    }

    // ---- the rally aura keeps loading as it did ----

    [TestMethod]
    public void RallyAura_StillLoadsAndBehavesAsBefore()
    {
        var config = Load("{ \"functions\": { \"shieldbearer\": { \"rallyAura\": { \"radius\": 8, \"moralePerSecond\": 1.5, \"ceiling\": 70 } } } }");

        var rally = config.Functions[TroopRoleFunction.Shieldbearer].RallyAura!;
        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(8f, rally.Radius);
        Assert.AreEqual(1.5f, rally.MoralePerSecond);
        Assert.AreEqual(70f, rally.Ceiling);
        Assert.IsNull(config.Functions[TroopRoleFunction.Shieldbearer].Auras, "the rally trait is not an aura row of the data; it is folded at build time");
    }

    [TestMethod]
    public void RallyAura_ANegativeRate_StillSkipsTheRow()
    {
        var config = Load("{ \"functions\": { \"shieldbearer\": { \"rallyAura\": { \"radius\": 8, \"moralePerSecond\": -1, \"ceiling\": 70 } } } }");

        Assert.AreEqual(1, config.SkippedRows);
    }

    [TestMethod]
    public void RallyAura_AndAurasOnOneRow_LoadTogether()
    {
        var config = Load("{ \"functions\": { \"shieldbearer\": { \"rallyAura\": { \"radius\": 8, \"moralePerSecond\": 1.5, \"ceiling\": 70 }, \"auras\": [ " + Melee + " ] } } }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.IsNotNull(config.Functions[TroopRoleFunction.Shieldbearer].RallyAura);
        Assert.AreEqual(1, config.Functions[TroopRoleFunction.Shieldbearer].Auras!.Count);
    }

    // ---- the support function ----

    [TestMethod]
    public void Support_IsAFunctionRowName()
    {
        var config = Load("{ \"functions\": { \"support\": { \"auras\": [ " + Melee + " ] } } }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.IsTrue(config.Functions.ContainsKey(TroopRoleFunction.Support));
    }

    [TestMethod]
    public void Support_ATroopOfTheGeneratedFile_Loads()
    {
        var config = Load("{}", "{ \"troops\": { \"a_drummer\": { \"weight\": \"light\", \"function\": \"support\" } } }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(TroopRoleFunction.Support, config.Troops["a_drummer"].Function);
    }

    [TestMethod]
    public void Support_TakesASlotInThePlayerFormationTable_ForTheLine()
    {
        var config = Load("{ \"playerFormations\": { \"enabled\": true, \"field\": { \"support\": \"Infantry\" }, \"siege\": { \"support\": \"Infantry\" } } }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(TaleWorlds.Core.FormationClass.Infantry, config.PlayerFormations.Field[TroopRoleFunction.Support]);
        Assert.AreEqual(TaleWorlds.Core.FormationClass.Infantry, config.PlayerFormations.Siege[TroopRoleFunction.Support]);
    }
}
