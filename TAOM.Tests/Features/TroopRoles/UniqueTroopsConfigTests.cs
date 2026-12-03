using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The unique troops (#1716): the top-level "uniqueTroops" block, a table of culture ids to lists of troop ids, and "unique" as a tier name. The block needs a unique
// factor in specialtyTiers (without one the whole block is skipped with one message); a bad culture value skips that culture, a bad or doubled id skips that id.
// The ids are invented.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class UniqueTroopsConfigTests
{
    private const string Tiers = "\"specialtyTiers\": { \"rare\": 1.3, \"legendary\": 1.5, \"unique\": 1.75 }";

    private string _tempDir = null!;
    private string _configDir = null!;
    private IModLogger _logger = null!;
    private TroopRolesConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_Unique_" + Path.GetRandomFileName());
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

    private TroopRolesConfig LoadBlock(string block, string tiers = Tiers) => Load(tiers + ", \"uniqueTroops\": " + block);

    [TestMethod]
    public void GetConfig_AUniqueTroopsBlock_LoadsItsIds_ByCultureInFileOrder_AndAsOneSet()
    {
        var config = LoadBlock("{ \"_note\": \"x\", \"c\": [ \"b\", \"a\" ], \"d\": [ \"z\" ] }");

        CollectionAssert.AreEqual(new[] { "b", "a" }, config.UniqueTroops["c"]);
        CollectionAssert.AreEqual(new[] { "z" }, config.UniqueTroops["d"]);
        CollectionAssert.AreEquivalent(new[] { "a", "b", "z" }, new List<string>(config.UniqueTroopIds));
        Assert.AreEqual(2, config.UniqueTroops.Count, "a note key is no culture");
        Assert.AreEqual(0, config.SkippedRows);
        _logger.DidNotReceive().LogWarning(Arg.Is<string>(s => s.Contains("uniqueTroops")));
    }

    [DataTestMethod]
    [DataRow("")]
    [DataRow(", \"uniqueTroops\": null")]
    public void GetConfig_NoBlockAndANullBlock_LoadNothing(string block)
    {
        var config = Load(Tiers + block);

        Assert.AreEqual(0, config.UniqueTroopIds.Count);
        Assert.AreEqual(0, config.UniqueTroops.Count);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [DataTestMethod]
    [DataRow("\"specialtyTiers\": { \"rare\": 1.3 }", 1)]
    [DataRow("\"specialtyTiers\": { \"unique\": 9 }", 2)]
    [DataRow("\"cultures\": {}", 1)]
    public void GetConfig_NoUniqueFactor_SkipsTheWholeBlockWithOneMessage(string tiers, int skipped)
    {
        var config = LoadBlock("{ \"c\": [ \"a\" ] }", tiers);

        Assert.AreEqual(0, config.UniqueTroopIds.Count);
        Assert.AreEqual(0, config.UniqueTroops.Count);
        Assert.AreEqual(skipped, config.SkippedRows, "the block, and for a factor out of range the tier too");
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("uniqueTroops") && s.Contains("unique tier")));
    }

    [TestMethod]
    public void GetConfig_ABlockThatIsNoObject_IsSkipped()
    {
        var config = LoadBlock("[ \"a\" ]");

        Assert.AreEqual(0, config.UniqueTroopIds.Count);
        Assert.AreEqual(1, config.SkippedRows);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("uniqueTroops")));
    }

    [TestMethod]
    public void GetConfig_ACultureThatIsNoList_IsSkipped_AndTheOthersLoad()
    {
        var config = LoadBlock("{ \"c\": \"a\", \"d\": [ \"z\" ] }");

        CollectionAssert.AreEqual(new[] { "z" }, new List<string>(config.UniqueTroopIds));
        Assert.IsFalse(config.UniqueTroops.ContainsKey("c"));
        Assert.AreEqual(1, config.SkippedRows);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("uniqueTroops") && s.Contains("c")));
    }

    [TestMethod]
    public void GetConfig_AnEntryThatIsNoTroopId_IsSkipped_AndTheRestOfTheListLoads()
    {
        var config = LoadBlock("{ \"c\": [ \"a\", 3, \"\", \"  \", null, [ \"x\" ], \"b\" ] }");

        CollectionAssert.AreEqual(new[] { "a", "b" }, config.UniqueTroops["c"]);
        Assert.AreEqual(5, config.SkippedRows, "one for each bad entry");
    }

    [TestMethod]
    public void GetConfig_AnIdNamedTwice_InOneCultureOrInTwo_IsSkippedTheSecondTime()
    {
        var config = LoadBlock("{ \"c\": [ \"a\", \"a\" ], \"d\": [ \"a\", \"b\" ] }");

        CollectionAssert.AreEqual(new[] { "a" }, config.UniqueTroops["c"]);
        CollectionAssert.AreEqual(new[] { "b" }, config.UniqueTroops["d"]);
        Assert.AreEqual(2, config.SkippedRows);
        _logger.Received(2).LogWarning(Arg.Is<string>(s => s.Contains("named twice")));
    }

    [TestMethod]
    public void GetConfig_UniqueIsATierName_ACultureMayNameForARole()
    {
        var config = Load(Tiers + ", \"cultures\": { \"c\": { \"specialties\": { \"beast\": \"unique\", \"assassin\": \"unique\" } } }");

        Assert.AreEqual(1.75f, config.SpecialtyTiers[TroopRoleTier.Unique]);
        Assert.AreEqual(TroopRoleTier.Unique, config.Cultures["c"].Specialties.Functions[TroopRoleFunction.Beast]);
        Assert.AreEqual(TroopRoleTier.Unique, config.Cultures["c"].Specialties.Assassin);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void GetConfig_ATierNamedUniqueWithoutAFactor_RejectsTheCulturesMember()
    {
        var config = Load("\"specialtyTiers\": { \"rare\": 1.3 }, \"cultures\": { \"c\": { \"specialties\": { \"beast\": \"unique\" } } }");

        Assert.IsTrue(config.Cultures["c"].Specialties.IsEmpty, "the member is rejected whole, as for any tier that did not load");
    }
}
