using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Core;

namespace TAOM.Tests.Features.TroopWeight;

/// <summary>
/// A troll troop needs two rows that are keyed by its TROOP id, not by its race: its party weight and its War Spoils
/// cost. A troop with no row weighs 1.0 and costs nothing, and no validator reads either table, so a second troop of
/// a troll race (the Gundabad mountain troll, #1649) shipped a review away from both gaps.
/// </summary>
[TestClass]
public class TrollTroopRowsTests
{
    private static readonly string[] TrollRaces = { "cave_troll", "hill_troll" };

    private static List<(string Id, string Race)> TrollTroops()
    {
        var troops = new List<(string, string)>();
        var folder = Path.Combine(CultureDataFixture.ModuleDataPath(), "troops");
        foreach (var file in Directory.GetFiles(folder, "troops_*.xml"))
            foreach (var npc in XDocument.Load(file).Descendants("NPCCharacter"))
            {
                var race = (string?)npc.Attribute("race");
                var id = (string?)npc.Attribute("id");
                if (id != null && race != null && TrollRaces.Contains(race, StringComparer.Ordinal))
                    troops.Add((id, race));
            }
        return troops;
    }

    private static Dictionary<string, XElement> Rows(string folder, string file, string element) =>
        XDocument.Load(Path.Combine(CultureDataFixture.ModuleDataPath(), folder, file))
            .Descendants(element)
            .ToDictionary(e => (string)e.Attribute("id")!, e => e, StringComparer.Ordinal);

    [TestMethod]
    public void TheTroopFiles_HoldMoreThanOneTrollTroop()
    {
        var ids = TrollTroops().Select(t => t.Id).ToList();
        CollectionAssert.Contains(ids, "hill_troll");
        CollectionAssert.Contains(ids, "gundabad_mountain_troll");
    }

    [TestMethod]
    public void EveryTroopOfTheHillTrollRace_WeighsWhatTheHillTrollWeighs()
    {
        var weights = Rows("TroopWeights", "troop_weights.xml", "TroopWeight");
        Assert.IsTrue(weights.ContainsKey("hill_troll"), "the hill troll's own weight row is gone, so this test compares nothing");
        var expected = (string)weights["hill_troll"].Attribute("weight")!;

        var wrong = TrollTroops().Where(t => t.Race == "hill_troll")
            .Where(t => !weights.TryGetValue(t.Id, out var row) || (string)row.Attribute("weight")! != expected)
            .Select(t => t.Id).ToList();

        Assert.AreEqual(0, wrong.Count,
            $"These hill troll troops have no troop_weights.xml row of weight {expected}, so each takes one party slot: " + string.Join(", ", wrong));
    }

    [TestMethod]
    public void EveryTrollTroop_HasAResourceCostRowWithACostAndAnUpkeep()
    {
        var costs = Rows("special_resources", "troop_resource_costs.xml", "Troop");

        var wrong = TrollTroops()
            .Where(t => !costs.TryGetValue(t.Id, out var row) || !Positive(row, "recruit_cost") || !Positive(row, "daily_upkeep"))
            .Select(t => t.Id).ToList();

        Assert.AreEqual(0, wrong.Count,
            "These troll troops have no troop_resource_costs.xml row with a recruit_cost and a daily_upkeep, so a captured one is free to recruit and to keep: "
            + string.Join(", ", wrong));
    }

    private static bool Positive(XElement row, string attribute) =>
        float.TryParse((string?)row.Attribute(attribute), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value > 0f;
}
