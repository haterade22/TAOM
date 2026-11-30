using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.HordePlunder;

namespace TAOM.Tests.Features.HordePlunder;

[TestClass]
public class HordePlunderConfigProviderTests
{
    private string _tempDir = null!;
    private string _configDir = null!;
    private IModLogger _logger = null!;
    private HordePlunderConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_HordePlunder_" + Path.GetRandomFileName());
        _configDir = Path.Combine(_tempDir, "configs");
        Directory.CreateDirectory(_configDir);

        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(_tempDir);
        _logger = Substitute.For<IModLogger>();
        _sut = new HordePlunderConfigProvider(pathService, _logger);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    private void WriteConfig(string json) => File.WriteAllText(Path.Combine(_configDir, "horde_plunder.json"), json);

    [TestMethod]
    public void GetConfig_ValidFile_ParsesAllFields()
    {
        WriteConfig(@"{ ""Enabled"": true, ""ApplyToPlayer"": false, ""ApplyToAi"": true,
            ""Cultures"": { ""gundabad"": { ""LootMultiplier"": 2.0, ""FoodPerRaid"": 20, ""ResourceRaidMultiplier"": 2.0 } },
            ""KingdomRaidScoreMultipliers"": { ""gundabad"": 1.5 } }");

        var config = _sut.GetConfig();

        Assert.IsTrue(config.Enabled);
        Assert.IsFalse(config.ApplyToPlayer);
        Assert.IsTrue(config.ApplyToAi);
        var entry = config.Cultures["gundabad"];
        Assert.AreEqual(2f, entry.LootMultiplier);
        Assert.AreEqual(20, entry.FoodPerRaid);
        Assert.AreEqual(2f, entry.ResourceRaidMultiplier);
        Assert.AreEqual(1.5f, config.KingdomRaidScoreMultipliers["gundabad"]);
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [TestMethod]
    public void GetConfig_MissingFile_ReturnsInertDefaultsAndWarns()
    {
        var config = _sut.GetConfig();

        Assert.AreEqual(0, config.Cultures.Count);
        Assert.AreEqual(0, config.KingdomRaidScoreMultipliers.Count);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("not found")));
    }

    [TestMethod]
    public void GetConfig_MalformedJson_ReturnsInertDefaults()
    {
        WriteConfig("{ not json");

        var config = _sut.GetConfig();

        Assert.AreEqual(0, config.Cultures.Count);
        _logger.Received().LogError(Arg.Any<string>());
    }

    [TestMethod]
    public void GetConfig_LootMultiplierBelowOne_RevertsToOne()
    {
        WriteConfig(@"{ ""Cultures"": { ""gundabad"": { ""LootMultiplier"": 0.5, ""FoodPerRaid"": 20, ""ResourceRaidMultiplier"": 2.0 } } }");

        Assert.AreEqual(1f, _sut.GetConfig().Cultures["gundabad"].LootMultiplier);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("LootMultiplier")));
    }

    [TestMethod]
    public void GetConfig_LootMultiplierAboveMax_RevertsToOne()
    {
        WriteConfig(@"{ ""Cultures"": { ""gundabad"": { ""LootMultiplier"": 50.0 } } }");

        Assert.AreEqual(1f, _sut.GetConfig().Cultures["gundabad"].LootMultiplier);
    }

    [TestMethod]
    public void GetConfig_LootMultiplierNaN_RevertsToOne()
    {
        WriteConfig(@"{ ""Cultures"": { ""gundabad"": { ""LootMultiplier"": ""NaN"" } } }");

        Assert.AreEqual(1f, _sut.GetConfig().Cultures["gundabad"].LootMultiplier);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("LootMultiplier")));
    }

    [TestMethod]
    public void GetConfig_NegativeFood_RevertsToZero()
    {
        WriteConfig(@"{ ""Cultures"": { ""gundabad"": { ""FoodPerRaid"": -5 } } }");

        Assert.AreEqual(0, _sut.GetConfig().Cultures["gundabad"].FoodPerRaid);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("FoodPerRaid")));
    }

    [TestMethod]
    public void GetConfig_FoodAboveMax_RevertsToZero()
    {
        WriteConfig(@"{ ""Cultures"": { ""gundabad"": { ""FoodPerRaid"": 100000 } } }");

        Assert.AreEqual(0, _sut.GetConfig().Cultures["gundabad"].FoodPerRaid);
    }

    [TestMethod]
    public void GetConfig_ResourceMultiplierBelowOne_RevertsToOne()
    {
        WriteConfig(@"{ ""Cultures"": { ""gundabad"": { ""ResourceRaidMultiplier"": 0.0 } } }");

        Assert.AreEqual(1f, _sut.GetConfig().Cultures["gundabad"].ResourceRaidMultiplier);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("ResourceRaidMultiplier")));
    }

    [TestMethod]
    public void GetConfig_ResourceMultiplierAboveMax_RevertsToOne()
    {
        WriteConfig(@"{ ""Cultures"": { ""gundabad"": { ""ResourceRaidMultiplier"": 11.0 } } }");

        Assert.AreEqual(1f, _sut.GetConfig().Cultures["gundabad"].ResourceRaidMultiplier);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("ResourceRaidMultiplier")));
    }

    [TestMethod]
    public void GetConfig_WhitespaceCultureKey_IsDropped()
    {
        WriteConfig(@"{ ""Cultures"": { "" "": { ""FoodPerRaid"": 20 } } }");

        Assert.AreEqual(0, _sut.GetConfig().Cultures.Count);
        _logger.Received().LogWarning(Arg.Any<string>());
    }

    [TestMethod]
    public void GetConfig_WhitespaceKingdomKey_IsDropped()
    {
        WriteConfig(@"{ ""KingdomRaidScoreMultipliers"": { "" "": 1.5 } }");

        Assert.AreEqual(0, _sut.GetConfig().KingdomRaidScoreMultipliers.Count);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("KingdomRaidScoreMultipliers")));
    }

    [TestMethod]
    public void GetConfig_ResourceMultiplierInfinity_RevertsToOne()
    {
        WriteConfig(@"{ ""Cultures"": { ""gundabad"": { ""ResourceRaidMultiplier"": ""Infinity"" } } }");

        Assert.AreEqual(1f, _sut.GetConfig().Cultures["gundabad"].ResourceRaidMultiplier);
    }

    [TestMethod]
    public void GetConfig_NullCultureEntry_IsDropped()
    {
        WriteConfig(@"{ ""Cultures"": { ""gundabad"": null } }");

        Assert.IsFalse(_sut.GetConfig().Cultures.ContainsKey("gundabad"));
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("gundabad")));
    }

    [TestMethod]
    public void GetConfig_RaidScoreBelowOne_IsDropped()
    {
        WriteConfig(@"{ ""KingdomRaidScoreMultipliers"": { ""gundabad"": 0.5 } }");

        Assert.IsFalse(_sut.GetConfig().KingdomRaidScoreMultipliers.ContainsKey("gundabad"));
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("KingdomRaidScoreMultipliers")));
    }

    [TestMethod]
    public void GetConfig_RaidScoreNaN_IsDropped()
    {
        WriteConfig(@"{ ""KingdomRaidScoreMultipliers"": { ""gundabad"": ""NaN"" } }");

        Assert.IsFalse(_sut.GetConfig().KingdomRaidScoreMultipliers.ContainsKey("gundabad"));
    }

    [TestMethod]
    public void GetConfig_RaidScoreAboveMax_IsDropped()
    {
        WriteConfig(@"{ ""KingdomRaidScoreMultipliers"": { ""gundabad"": 11.0 } }");

        Assert.IsFalse(_sut.GetConfig().KingdomRaidScoreMultipliers.ContainsKey("gundabad"));
    }

    [TestMethod]
    public void GetConfig_AnyReversion_LogsSummaryWarning()
    {
        WriteConfig(@"{ ""Cultures"": { ""gundabad"": { ""FoodPerRaid"": -5 } } }");

        _sut.GetConfig();

        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("invalid values")));
    }

    [TestMethod]
    public void GetConfig_NullDictionaries_BecomeEmpty()
    {
        WriteConfig(@"{ ""Cultures"": null, ""KingdomRaidScoreMultipliers"": null }");

        var config = _sut.GetConfig();

        Assert.AreEqual(0, config.Cultures.Count);
        Assert.AreEqual(0, config.KingdomRaidScoreMultipliers.Count);
    }
}
