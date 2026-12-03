using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.ArmyTargeting.Ladder;
using TAOM.Tests.Core;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.ArmyTargeting.Ladder;

[TestClass]
public class FortValueShippedTableTests
{
    private static string ShippedModuleDataPath => RepoPaths.RepoPath("Main", "_Module", "ModuleData");

    private static List<string> ShippedFortIds()
    {
        var path = Path.Combine(ShippedModuleDataPath, "configs", "fort_values.json");
        var root = JObject.Parse(File.ReadAllText(path));
        var forts = (JObject)root["forts"]!;
        return forts.Properties().Select(p => p.Name).ToList();
    }

    private static (FortValueProvider Provider, IModLogger Logger) LoadShipped()
    {
        var paths = Substitute.For<IPathService>();
        paths.ModuleDataPath.Returns(ShippedModuleDataPath);
        var logger = Substitute.For<IModLogger>();
        return (new FortValueProvider(paths, logger), logger);
    }

    [TestMethod]
    public void ShippedTable_LoadsThroughProvider_WithoutWarningsOrErrors()
    {
        var ids = ShippedFortIds();
        var (provider, logger) = LoadShipped();

        var minasTirith = provider.Get("town_EW1");

        Assert.IsTrue(ids.Count > 200, $"expected over 200 forts, got {ids.Count}");
        Assert.AreEqual("empire_w", minasTirith.Home);
        Assert.AreEqual(FortTier.Crown, minasTirith.Tier);
        Assert.AreEqual(1.16f, minasTirith.Production, 0.0001f);
        logger.DidNotReceive().LogWarning(Arg.Any<string>());
        logger.DidNotReceive().LogError(Arg.Any<string>());
    }

    [TestMethod]
    public void ShippedTable_EveryKingdomOfTheGame_HasOneCrown()
    {
        var ids = ShippedFortIds();
        var (provider, _) = LoadShipped();

        var rows = ids.Select(id => (Id: id, Value: provider.Get(id))).ToList();
        Assert.IsTrue(rows.All(r => !string.IsNullOrEmpty(r.Value.Home)), "every shipped fort must have a home realm");
        CollectionAssert.AreEquivalent(
            CultureDataFixture.KingdomIds().ToList(), rows.Select(r => r.Value.Home!).Distinct().ToList());

        foreach (var group in rows.GroupBy(r => r.Value.Home!))
        {
            Assert.AreEqual(1, group.Count(r => r.Value.Tier == FortTier.Crown), group.Key);
        }
    }

    [TestMethod]
    public void ShippedTable_Rohan_HasEdorasFirstAndHelmsDeepSecond()
    {
        var (provider, _) = LoadShipped();

        Assert.AreEqual(FortTier.Crown, provider.Get("town_V1").Tier);
        Assert.AreEqual(FortTier.Key, provider.Get("town_V2").Tier);
    }
}
