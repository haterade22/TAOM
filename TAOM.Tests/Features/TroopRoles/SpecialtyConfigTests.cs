using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// Culture specialties (#1670 slice 1a): the top-level "specialtyTiers" block and the "specialties" member of a culture row. A bad tier value
// skips that tier; a bad specialties member skips that member only, with one warning and one count, and the culture row and its sway stay.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SpecialtyConfigTests
{
    private const float Delta = 0.0001f;
    private const string Tiers = "\"specialtyTiers\": { \"rare\": 1.3, \"legendary\": 1.5 }";
    private const string Sway = "\"sway\": { \"casualtyLoss\": 0.5 }";

    private string _tempDir = null!;
    private string _configDir = null!;
    private IModLogger _logger = null!;
    private TroopRolesConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_Specialty_" + Path.GetRandomFileName());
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

    private TroopRolesConfig Load(string hand)
    {
        File.WriteAllText(Path.Combine(_configDir, "troop_roles.json"), "{ " + hand + " }");
        return _sut.GetConfig();
    }

    private TroopRolesConfig LoadCulture(string cultureMembers) => Load(Tiers + ", \"cultures\": { \"c\": { " + cultureMembers + " } }");

    private void AssertSkippedOnce(TroopRolesConfig config, string namesInTheWarning)
    {
        Assert.AreEqual(1, config.SkippedRows, "one skipped row");
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains(namesInTheWarning)));
    }

    [TestMethod]
    public void GetConfig_SpecialtyTiers_LoadBothFactors()
    {
        var config = Load(Tiers);

        Assert.AreEqual(2, config.SpecialtyTiers.Count);
        Assert.AreEqual(1.3f, config.SpecialtyTiers[TroopRoleTier.Rare], Delta);
        Assert.AreEqual(1.5f, config.SpecialtyTiers[TroopRoleTier.Legendary], Delta);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void GetConfig_NoSpecialtyTiersBlock_HasNoTiers()
    {
        var config = Load("\"cultures\": { \"c\": {} }");

        Assert.AreEqual(0, config.SpecialtyTiers.Count);
        Assert.IsTrue(config.Cultures["c"].Specialties.IsEmpty, "a culture with no specialties member has none");
        Assert.AreEqual(0, config.SkippedRows);
    }

    [DataTestMethod]
    [DataRow("NaN")]
    [DataRow("Infinity")]
    [DataRow("0.99")]
    [DataRow("3.01")]
    [DataRow("-1.5")]
    [DataRow("\"1.5\"")]
    [DataRow("{ \"factor\": 1.5 }")]
    public void GetConfig_ATierFactorThatIsNotANumberFromOneToThree_SkipsThatTierOnly(string factor)
    {
        var config = Load("\"specialtyTiers\": { \"rare\": 1.3, \"legendary\": " + factor + " }");

        Assert.IsFalse(config.SpecialtyTiers.ContainsKey(TroopRoleTier.Legendary));
        Assert.AreEqual(1.3f, config.SpecialtyTiers[TroopRoleTier.Rare], Delta, "the other tier still loads");
        AssertSkippedOnce(config, "legendary");
    }

    [DataTestMethod]
    [DataRow("1")]
    [DataRow("3")]
    public void GetConfig_ATierFactorAtEitherEndOfItsRange_Loads(string factor)
    {
        var config = Load("\"specialtyTiers\": { \"legendary\": " + factor + " }");

        Assert.AreEqual(float.Parse(factor, System.Globalization.CultureInfo.InvariantCulture), config.SpecialtyTiers[TroopRoleTier.Legendary], Delta);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [DataTestMethod]
    [DataRow("epic")]
    [DataRow("none")]
    [DataRow("Rare")]
    public void GetConfig_ATierNameThatIsNotATier_SkipsThatName(string name)
    {
        var config = Load("\"specialtyTiers\": { \"rare\": 1.3, \"" + name + "\": 1.5 }");

        Assert.AreEqual(1, config.SpecialtyTiers.Count);
        AssertSkippedOnce(config, name);
    }

    [TestMethod]
    public void GetConfig_SpecialtyTiersThatIsNotAnObject_SkipsTheBlock()
    {
        var config = Load("\"specialtyTiers\": [ 1.3, 1.5 ]");

        Assert.AreEqual(0, config.SpecialtyTiers.Count);
        AssertSkippedOnce(config, "specialtyTiers");
    }

    [TestMethod]
    public void GetConfig_ANoteKeyInSpecialtyTiers_IsIgnored()
    {
        var config = Load("\"specialtyTiers\": { \"_note\": \"x\", \"rare\": 1.3 }");

        Assert.AreEqual(1, config.SpecialtyTiers.Count);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void GetConfig_CultureSpecialties_LoadFunctionsAndWeightsWithTheirTiers()
    {
        var config = LoadCulture("\"specialties\": { \"_note\": \"x\", \"line\": \"legendary\", \"shock_cavalry\": \"rare\", \"heavy\": \"rare\" }, " + Sway);

        var specialties = config.Cultures["c"].Specialties;
        Assert.AreEqual(2, specialties.Functions.Count);
        Assert.AreEqual(TroopRoleTier.Legendary, specialties.Functions[TroopRoleFunction.Line]);
        Assert.AreEqual(TroopRoleTier.Rare, specialties.Functions[TroopRoleFunction.ShockCavalry]);
        Assert.AreEqual(1, specialties.Weights.Count);
        Assert.AreEqual(TroopRoleTier.Rare, specialties.Weights[TroopRoleWeight.Heavy]);
        Assert.IsFalse(specialties.IsEmpty);
        Assert.IsTrue(config.Sways.ContainsKey("c"), "the sway beside it loads");
        Assert.AreEqual(0, config.SkippedRows);
        _logger.DidNotReceive().LogWarning(Arg.Is<string>(s => s.Contains("skipped")));
    }

    [DataTestMethod]
    [DataRow("\"specialties\": { \"juggler\": \"rare\" }", "juggler")]
    [DataRow("\"specialties\": { \"Assassin\": \"rare\" }", "Assassin")]
    [DataRow("\"specialties\": { \"Machinery\": \"rare\" }", "Machinery")]
    [DataRow("\"specialties\": { \"commander\": \"rare\" }", "commander")]
    [DataRow("\"specialties\": { \"captain\": \"legendary\" }", "captain")]
    [DataRow("\"specialties\": { \"line\": \"epic\" }", "epic")]
    [DataRow("\"specialties\": { \"line\": \"none\" }", "none")]
    [DataRow("\"specialties\": { \"line\": 1.3 }", "line")]
    [DataRow("\"specialties\": { \"line\": null }", "line")]
    [DataRow("\"specialties\": [ \"line\" ]", "specialties")]
    [DataRow("\"specialties\": \"line\"", "specialties")]
    [DataRow("\"functions\": { \"line\": 1.2 }, \"specialties\": { \"line\": \"rare\" }", "functions")]
    [DataRow("\"weights\": { \"heavy\": 1.2 }, \"specialties\": { \"heavy\": \"rare\" }", "weights")]
    public void GetConfig_ABadSpecialtiesMember_SkipsThatMemberOnly_AndTheCultureRowAndItsSwayStay(string members, string namesInTheWarning)
    {
        var config = LoadCulture(members + ", " + Sway);

        Assert.IsTrue(config.Cultures.ContainsKey("c"), "the culture row stays");
        Assert.IsTrue(config.Cultures["c"].Specialties.IsEmpty, "the member is skipped whole");
        Assert.IsTrue(config.Sways.ContainsKey("c"), "the sway beside it stays");
        AssertSkippedOnce(config, "c.specialties");
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains(namesInTheWarning)));
    }

    [TestMethod]
    public void GetConfig_ASpecialtyNamingATierWhoseFactorWasSkipped_SkipsTheMember()
    {
        var config = Load("\"specialtyTiers\": { \"rare\": 1.3, \"legendary\": NaN }, \"cultures\": { \"c\": { \"specialties\": { \"line\": \"legendary\" } } }");

        Assert.IsTrue(config.Cultures["c"].Specialties.IsEmpty);
        Assert.AreEqual(2, config.SkippedRows, "the tier, then the member that names it");
    }

    [TestMethod]
    public void GetConfig_AFunctionsFactorOnAnotherRole_LoadsBesideTheSpecialties()
    {
        var config = LoadCulture("\"functions\": { \"shock\": 1.2 }, \"specialties\": { \"line\": \"rare\" }");

        Assert.AreEqual(1.2f, config.Cultures["c"].Functions[TroopRoleFunction.Shock], Delta);
        Assert.AreEqual(TroopRoleTier.Rare, config.Cultures["c"].Specialties.Functions[TroopRoleFunction.Line]);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void TryTier_TheThreeDataNames_ParseAndNothingElseDoes()
    {
        Assert.IsTrue(TroopRoleNames.TryTier("uncommon", out var uncommon));
        Assert.AreEqual(TroopRoleTier.Uncommon, uncommon);
        Assert.IsFalse(TroopRoleNames.TryTier("specialist", out _), "the old name is gone");
        Assert.IsTrue(TroopRoleNames.TryTier("rare", out var rare));
        Assert.AreEqual(TroopRoleTier.Rare, rare);
        Assert.IsTrue(TroopRoleNames.TryTier("legendary", out var legendary));
        Assert.AreEqual(TroopRoleTier.Legendary, legendary);
        Assert.IsFalse(TroopRoleNames.TryTier("none", out _));
        Assert.IsFalse(TroopRoleNames.TryTier(null, out _));
        Assert.IsFalse(TroopRoleNames.TryTier("Legendary", out _));
    }

    [TestMethod]
    public void TroopRoleTier_IsOrderedLowToHigh()
    {
        Assert.IsTrue(TroopRoleTier.None < TroopRoleTier.Uncommon);
        Assert.IsTrue(TroopRoleTier.Uncommon < TroopRoleTier.Rare);
        Assert.IsTrue(TroopRoleTier.Rare < TroopRoleTier.Legendary);
        Assert.AreEqual(0, (int)TroopRoleTier.None, "a profile's default is no tier");
    }
}
