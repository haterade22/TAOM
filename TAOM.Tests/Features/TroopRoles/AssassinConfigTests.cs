using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The assassin mark (#1670 slice 2): the top-level "assassins" block, one trait row and a list of troop ids, and "assassin" as a role name in a culture's
// specialties. A bad block is skipped whole with one warning and one count, so no troop carries the mark without its row; a bad id in the list skips that
// id only. The ids are invented.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class AssassinConfigTests
{
    private const float Delta = 0.0001f;
    private const string Traits = "\"traits\": { \"might\": { \"meleePercent\": 15, \"missilePercent\": 15 }, \"armorPiercing\": { \"share\": 0.15 }, \"marksman\": { \"reloadPercent\": 10 } }";
    private const string Tiers = "\"specialtyTiers\": { \"rare\": 1.3, \"legendary\": 1.5 }";

    private string _tempDir = null!;
    private string _configDir = null!;
    private IModLogger _logger = null!;
    private TroopRolesConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_Assassin_" + Path.GetRandomFileName());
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

    private TroopRolesConfig LoadBlock(string members) => Load("\"assassins\": { " + members + " }");

    private void AssertBlockSkipped(TroopRolesConfig config, string namesInTheWarning)
    {
        Assert.IsNull(config.AssassinTraits, "no row");
        Assert.AreEqual(0, config.Assassins.Count, "no troop carries the mark without its row");
        Assert.AreEqual(1, config.SkippedRows, "one skipped row");
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("assassins") && s.Contains(namesInTheWarning)));
    }

    [TestMethod]
    public void GetConfig_AnAssassinsBlock_LoadsItsRowAndItsTroops()
    {
        var config = LoadBlock("\"_note\": \"x\", " + Traits + ", \"troops\": [ \"a\", \"b\" ]");

        Assert.IsNotNull(config.AssassinTraits);
        Assert.AreEqual(15f, config.AssassinTraits!.Might!.MeleePercent, Delta);
        Assert.AreEqual(15f, config.AssassinTraits.Might.MissilePercent, Delta);
        Assert.AreEqual(0.15f, config.AssassinTraits.ArmorPiercing!.Share, Delta);
        Assert.AreEqual(10f, config.AssassinTraits.Marksman!.ReloadPercent, Delta);
        CollectionAssert.AreEquivalent(new[] { "a", "b" }, new System.Collections.Generic.List<string>(config.Assassins));
        Assert.AreEqual(0, config.SkippedRows);
        Assert.IsTrue(config.HasAnyRows, "a mark alone is a row: a mission must not leave the feature off for it");
    }

    [TestMethod]
    public void GetConfig_NoAssassinsBlock_HasNoMarkAndNoRow()
    {
        var config = Load("\"cultures\": {}");

        Assert.IsNull(config.AssassinTraits);
        Assert.AreEqual(0, config.Assassins.Count);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void GetConfig_AnAssassinsBlockThatIsNull_IsAbsent_WithNoWarning()
    {
        var config = Load("\"assassins\": null");

        Assert.IsNull(config.AssassinTraits);
        Assert.AreEqual(0, config.SkippedRows, "a null block is no block, as a null specialtyTiers or specialties is");
        _logger.DidNotReceive().LogWarning(Arg.Is<string>(s => s.Contains("assassins")));
    }

    private const string RangedTraits = "\"rangedTraits\": { \"might\": { \"missilePercent\": 15 }, \"marksman\": { \"reloadPercent\": 10 } }";

    [TestMethod]
    public void GetConfig_ARangedTraitsRow_LoadsBesideTheRow()
    {
        var config = LoadBlock("\"traits\": { \"might\": { \"meleePercent\": 15 } }, " + RangedTraits + ", \"troops\": [ \"a\" ]");

        Assert.AreEqual(15f, config.AssassinTraits!.Might!.MeleePercent, Delta);
        Assert.AreEqual(15f, config.AssassinRangedTraits!.Might!.MissilePercent, Delta);
        Assert.AreEqual(10f, config.AssassinRangedTraits.Marksman!.ReloadPercent, Delta);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void GetConfig_NoRangedTraitsRow_LoadsTheBlockWithNone()
    {
        var config = LoadBlock(Traits + ", \"troops\": [ \"a\" ]");

        Assert.IsNull(config.AssassinRangedTraits);
        Assert.IsNotNull(config.AssassinTraits);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [DataTestMethod]
    [DataRow("\"rangedTraits\": [ 15 ]")]
    [DataRow("\"rangedTraits\": { \"might\": { \"missilePercent\": NaN } }")]
    [DataRow("\"rangedTraits\": { \"marksman\": { \"reload\": 10 } }")]
    public void GetConfig_ABadRangedTraitsRow_SkipsTheBlockWhole(string ranged)
    {
        var config = LoadBlock(Traits + ", " + ranged + ", \"troops\": [ \"a\" ]");

        Assert.IsNull(config.AssassinTraits, "all or nothing: no troop is marked with half its rows");
        Assert.IsNull(config.AssassinRangedTraits);
        Assert.AreEqual(0, config.Assassins.Count);
        Assert.AreEqual(1, config.SkippedRows);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("assassins") && s.Contains("rangedTraits")));
    }

    [TestMethod]
    public void GetConfig_ARangedTraitsRowThatIsNull_IsNoRow()
    {
        var config = LoadBlock(Traits + ", \"rangedTraits\": null, \"troops\": [ \"a\" ]");

        Assert.IsNull(config.AssassinRangedTraits);
        Assert.IsNotNull(config.AssassinTraits);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void GetConfig_AnAssassinsBlockThatIsNotAnObject_IsSkippedWhole()
    {
        AssertBlockSkipped(Load("\"assassins\": [ \"a\" ]"), "object");
    }

    [TestMethod]
    public void GetConfig_AMemberTheBlockDoesNotKnow_SkipsTheBlockWhole()
    {
        AssertBlockSkipped(LoadBlock(Traits + ", \"troop\": [ \"a\" ]"), "troop");
    }

    [DataTestMethod]
    [DataRow("\"troops\": [ \"a\" ]", "traits")]
    [DataRow("\"traits\": null, \"troops\": [ \"a\" ]", "traits")]
    [DataRow("\"traits\": [ 15 ], \"troops\": [ \"a\" ]", "traits")]
    public void GetConfig_ABlockWithNoTraitRow_IsSkippedWhole(string members, string namesInTheWarning)
    {
        AssertBlockSkipped(LoadBlock(members), namesInTheWarning);
    }

    [DataTestMethod]
    [DataRow("\"traits\": { \"might\": { \"meleePercent\": NaN } }, \"troops\": [ \"a\" ]")]
    [DataRow("\"traits\": { \"armorPiercing\": { \"share\": -0.1 } }, \"troops\": [ \"a\" ]")]
    [DataRow("\"traits\": { \"might\": { \"meleePercent\": 301 } }, \"troops\": [ \"a\" ]")]
    [DataRow("\"traits\": { \"swiftness\": { \"percent\": 5 } }, \"troops\": [ \"a\" ]")]
    [DataRow("\"traits\": { \"might\": { \"meleePercent\": 15 }, \"conditional\": [] }, \"troops\": [ \"a\" ]")]
    public void GetConfig_ATraitRowTheValidatorRefuses_SkipsTheBlockWhole_AndCountsItOnce(string members)
    {
        AssertBlockSkipped(LoadBlock(members), "traits");
    }

    [DataTestMethod]
    [DataRow(Traits)]
    [DataRow(Traits + ", \"troops\": \"a\"")]
    [DataRow(Traits + ", \"troops\": { \"a\": true }")]
    [DataRow(Traits + ", \"troops\": null")]
    public void GetConfig_ABlockWhoseTroopsIsNoList_IsSkippedWhole(string members)
    {
        AssertBlockSkipped(LoadBlock(members), "troops");
    }

    [DataTestMethod]
    [DataRow("\"\"")]
    [DataRow("\"  \"")]
    [DataRow("3")]
    [DataRow("null")]
    [DataRow("[ \"x\" ]")]
    public void GetConfig_AnEntryThatIsNoTroopId_SkipsThatEntryOnly(string entry)
    {
        var config = LoadBlock(Traits + ", \"troops\": [ \"a\", " + entry + ", \"b\" ]");

        CollectionAssert.AreEquivalent(new[] { "a", "b" }, new System.Collections.Generic.List<string>(config.Assassins));
        Assert.IsNotNull(config.AssassinTraits, "the row stays");
        Assert.AreEqual(1, config.SkippedRows);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("assassins.troops")));
    }

    [TestMethod]
    public void GetConfig_ATroopNamedTwice_IsKeptOnce_AndTheSecondIsCounted()
    {
        var config = LoadBlock(Traits + ", \"troops\": [ \"a\", \"b\", \"a\" ]");

        Assert.AreEqual(2, config.Assassins.Count);
        Assert.AreEqual(1, config.SkippedRows);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("assassins.troops") && s.Contains("'a'") && s.Contains("twice")));
    }

    [TestMethod]
    public void GetConfig_AnEmptyTroopList_LoadsTheRowAndMarksNobody()
    {
        var config = LoadBlock(Traits + ", \"troops\": []");

        Assert.IsNotNull(config.AssassinTraits);
        Assert.AreEqual(0, config.Assassins.Count);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [DataTestMethod]
    [DataRow("rare", TroopRoleTier.Rare)]
    [DataRow("legendary", TroopRoleTier.Legendary)]
    public void GetConfig_AssassinInACulturesSpecialties_LoadsAsTheMarksTier_NotAsAFunctionOrWeight(string tierName, TroopRoleTier tier)
    {
        var config = Load(Tiers + ", \"cultures\": { \"c\": { \"specialties\": { \"line\": \"rare\", \"assassin\": \"" + tierName + "\" } } }");

        var specialties = config.Cultures["c"].Specialties;
        Assert.AreEqual(tier, specialties.Assassin);
        Assert.AreEqual(1, specialties.Functions.Count, "only line");
        Assert.AreEqual(0, specialties.Weights.Count);
        Assert.IsFalse(specialties.IsEmpty);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void GetConfig_AssassinAloneInSpecialties_MakesTheRowNotEmpty()
    {
        var config = Load(Tiers + ", \"cultures\": { \"c\": { \"specialties\": { \"assassin\": \"rare\" } } }");

        Assert.IsFalse(config.Cultures["c"].Specialties.IsEmpty, "a culture whose only specialty is the mark still shows it");
        Assert.AreEqual(TroopRoleTier.None, SpecialtyRow.Empty.Assassin);
    }

    [DataTestMethod]
    [DataRow("\"epic\"")]
    [DataRow("1.5")]
    [DataRow("null")]
    public void GetConfig_AssassinWithATierThatIsNoKeyOfSpecialtyTiers_SkipsTheMember(string tier)
    {
        var config = Load(Tiers + ", \"cultures\": { \"c\": { \"specialties\": { \"assassin\": " + tier + " } } }");

        Assert.IsTrue(config.Cultures["c"].Specialties.IsEmpty);
        Assert.AreEqual(1, config.SkippedRows);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("c.specialties") && s.Contains("assassin")));
    }
}
