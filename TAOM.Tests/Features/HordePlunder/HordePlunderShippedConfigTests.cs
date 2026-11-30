using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.HordePlunder;
using TAOM.Tests.Core;

namespace TAOM.Tests.Features.HordePlunder;

/// <summary>
/// Pins the shipped horde_plunder.json: every key must be a live culture or kingdom StringId (a dead key is silent at
/// every layer, xml-data.md "Config ID Cross-Reference"), the file must load with no reverted value, and the realms the
/// maintainer named (2026-11-28) must all be listed.
/// </summary>
[TestClass]
public class HordePlunderShippedConfigTests
{
    private static readonly string[] HordeRealms = { "gundabad", "mistymountainorcs", "goblin", "bluecraig" };

    private static (HordePlunderConfig Config, IModLogger Logger) LoadShipped()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(CultureDataFixture.ModuleDataPath());
        var logger = Substitute.For<IModLogger>();
        return (new HordePlunderConfigProvider(pathService, logger).GetConfig(), logger);
    }

    [TestMethod]
    public void ShippedConfig_LoadsWithNoWarning()
    {
        Assert.IsTrue(File.Exists(Path.Combine(CultureDataFixture.ModuleDataPath(), "configs", "horde_plunder.json")));
        var (_, logger) = LoadShipped();
        logger.DidNotReceive().LogWarning(Arg.Any<string>());
        logger.DidNotReceive().LogError(Arg.Any<string>());
    }

    [TestMethod]
    public void ShippedConfig_EveryCultureKey_IsAMainCulture()
    {
        var cultures = CultureDataFixture.MainCultureIds();
        var dead = LoadShipped().Config.Cultures.Keys.Where(k => !cultures.Contains(k)).ToList();
        Assert.AreEqual(0, dead.Count, "Cultures keys that are not culture StringIds: " + string.Join(", ", dead));
    }

    [TestMethod]
    public void ShippedConfig_EveryKingdomKey_IsAKingdom()
    {
        var kingdoms = CultureDataFixture.KingdomIds();
        var dead = LoadShipped().Config.KingdomRaidScoreMultipliers.Keys.Where(k => !kingdoms.Contains(k)).ToList();
        Assert.AreEqual(0, dead.Count, "KingdomRaidScoreMultipliers keys that are not kingdom StringIds: " + string.Join(", ", dead));
    }

    [TestMethod]
    public void ShippedConfig_ListsEveryHordeRealm_WithARealBonus()
    {
        var config = LoadShipped().Config;
        foreach (var id in HordeRealms)
        {
            Assert.IsTrue(config.Cultures.TryGetValue(id, out var entry), $"culture '{id}' missing from Cultures");
            Assert.IsTrue(entry.LootMultiplier > 1f, $"culture '{id}' has no loot bonus");
            Assert.IsTrue(entry.FoodPerRaid > 0, $"culture '{id}' has no food bonus");
            Assert.IsTrue(entry.ResourceRaidMultiplier > 1f, $"culture '{id}' has no resource bonus");
            Assert.IsTrue(config.KingdomRaidScoreMultipliers.TryGetValue(id, out var score) && score > 1f,
                $"kingdom '{id}' has no raid score bonus");
        }
    }
}
