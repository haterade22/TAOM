using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.SpecialResources;
using TAOM.Features.SpecialResources.Domain;
using TAOM.Features.TroopProgression;
using Newtonsoft.Json;
using TAOM.Tests.Core;

namespace TAOM.Tests.Features.SpecialResources;

/// <summary>
/// Gates the shipped <c>troop_resource_costs.xml</c> against <c>special_resources_config.xml</c>.
/// Until #590 the row's <c>resource_id</c> was documentation only (every charge lands in the
/// PLAYER's resolved resource). The encyclopedia badge now reads it to pick the icon, so a row
/// naming a resource the config does not define would render a blank badge with no log.
/// </summary>
[TestClass]
public class TroopResourceCostDataTests
{
    private static XDocument Load(string fileName) =>
        XDocument.Load(Path.Combine(CultureDataFixture.ModuleDataPath(), "special_resources", fileName));

    private static Dictionary<string, string> IconByResourceId() =>
        Load("special_resources_config.xml").Root.Elements("Resource")
            .ToDictionary(r => (string)r.Attribute("id"), r => (string)r.Attribute("icon_sprite") ?? "");

    private static List<TroopResourceCostEntry> CostRows() =>
        Load("troop_resource_costs.xml").Root.Elements("Troop")
            .Select(t => new TroopResourceCostEntry(
                (string)t.Attribute("id"),
                (string)t.Attribute("resource_id"),
                (int)ParseFloat(t, "upgrade_cost"),
                ParseFloat(t, "daily_upkeep"),
                (int)ParseFloat(t, "recruit_cost"),
                (int)ParseFloat(t, "merchant_cost")))
            .ToList();

    private static float ParseFloat(XElement element, string attribute)
    {
        var raw = (string)element.Attribute(attribute);
        return string.IsNullOrEmpty(raw) ? 0f : float.Parse(raw, CultureInfo.InvariantCulture);
    }

    [TestMethod]
    public void EveryCostRow_ResourceId_NamesAConfiguredResource()
    {
        var known = IconByResourceId();
        var rows = CostRows();
        Assert.IsTrue(rows.Count > 0, "troop_resource_costs.xml has no rows");

        var unresolved = rows.Where(r => string.IsNullOrEmpty(r.ResourceId) || !known.ContainsKey(r.ResourceId))
            .Select(r => $"{r.TroopId} -> '{r.ResourceId}'").ToList();

        Assert.AreEqual(0, unresolved.Count,
            "Cost rows whose resource_id names no <Resource id> in special_resources_config.xml: " + string.Join(", ", unresolved));
    }

    // The emissary price of a troop is merchant_cost times the emissary_price_multiplier of the resource its row names.
    private static List<(string Troop, string Resource, int Price)> EmissaryPrices()
    {
        var resources = Load("special_resources_config.xml").Root.Elements("Resource").ToDictionary(
            r => (string)r.Attribute("id"),
            r => (int?)r.Attribute("emissary_price_multiplier") ?? 1);

        return CostRows().Where(c => c.MerchantCost > 0 && resources.ContainsKey(c.ResourceId))
            .Select(c => (c.TroopId, c.ResourceId, c.MerchantCost * resources[c.ResourceId]))
            .ToList();
    }

    [TestMethod]
    public void EveryEmissaryPrice_AfterTheMultiplier_FitsUnderEveryResourceCap()
    {
        // The buyer pays in the settlement owner's resource, which can differ from the troop's, so the price must
        // fit under the smallest cap of any resource.
        var smallestCap = Load("special_resources_config.xml").Root.Elements("Resource").Min(r => ParseFloat(r, "cap"));
        var prices = EmissaryPrices();
        Assert.IsTrue(prices.Count > 0, "no troop row carries a merchant_cost");

        var unaffordable = prices.Where(p => p.Price > smallestCap).Select(p => $"{p.Troop} costs {p.Price}, smallest cap {smallestCap}").ToList();

        Assert.AreEqual(0, unaffordable.Count,
            "An emissary price above a resource cap can never be paid: " + string.Join("; ", unaffordable));
    }

    [TestMethod]
    public void EveryEmissaryPrice_EqualsItsMerchantCost()
    {
        // The x20 multiplier of 2026-11-12 priced a Rohan rider at 360 Marks against about 25 Marks for a 50-man win.
        // Mike removed it on 2026-11-25: the shipped resources set no emissary_price_multiplier.
        var merchantCost = CostRows().ToDictionary(c => c.TroopId, c => c.MerchantCost);
        var scaled = EmissaryPrices().Where(p => p.Price != merchantCost[p.Troop])
            .Select(p => $"{p.Troop} costs {p.Price}, merchant_cost {merchantCost[p.Troop]}").ToList();

        Assert.AreEqual(0, scaled.Count, "Emissary prices scaled by a multiplier: " + string.Join("; ", scaled));
    }

    [TestMethod]
    public void EveryMarkedRow_ResolvesAnIconSprite()
    {
        var icons = IconByResourceId();
        var marked = CostRows().Where(SpecialResourceTroopBadge.IsShown).ToList();
        Assert.IsTrue(marked.Count > 0, "no row carries an upgrade, recruit or upkeep cost, so the badge can never show");

        var blank = marked
            .Where(r => !icons.TryGetValue(r.ResourceId, out var icon) || !icon.StartsWith("SpecialResources\\"))
            .Select(r => r.TroopId).ToList();

        Assert.AreEqual(0, blank.Count,
            $"Of {marked.Count} badged rows, these reach no SpecialResources\\ icon sprite: " + string.Join(", ", blank));
    }

    /// <summary>
    /// Gondor's elites were never wired (#600): until 2026-09-15 its rows were merchant-only, so a
    /// Gondor player promoted into Fountain Guards for gold and XP alone. Every troop at level 41 or
    /// above in <c>troops_gondor.xml</c> must carry both an upgrade cost and a daily upkeep, so a
    /// future L41+ Gondor troop added without a row fails here instead of shipping free.
    /// </summary>
    [TestMethod]
    public void EveryGondorTroopAtLevel41OrAbove_CarriesUpgradeCostAndDailyUpkeep()
    {
        var troopsPath = Path.Combine(CultureDataFixture.ModuleDataPath(), "troops", "troops_gondor.xml");
        var elites = XDocument.Load(troopsPath).Root.Elements("NPCCharacter")
            .Where(c => int.TryParse((string)c.Attribute("level"), out var level) && level >= 41)
            .Select(c => (string)c.Attribute("id"))
            .ToList();
        Assert.IsTrue(elites.Count > 0, "troops_gondor.xml has no troop at level 41 or above");

        var rows = CostRows().ToDictionary(r => r.TroopId);
        var free = elites
            .Where(id => !rows.TryGetValue(id, out var row) || row.UpgradeCost <= 0 || row.DailyUpkeep <= 0f)
            .ToList();

        Assert.AreEqual(0, free.Count,
            $"Of {elites.Count} Gondor troops at level 41+, these carry no upgrade_cost or no daily_upkeep: " + string.Join(", ", free));
    }

    /// <summary>
    /// The Ironpass ram line pays Gems from the Ram-Breaker (level 31) up. The two chariot troops were added
    /// beside the Ram Marshal with no row, so the Ram Vanguard had a free upgrade next to one that costs 5 Gems.
    /// Every troop an upgrade reaches from <c>ironpass_ram_breaker</c> must carry an upgrade cost and a daily
    /// upkeep, so a later branch of the line fails here. Erebor's other troops pay no Gems and are not read.
    /// </summary>
    [TestMethod]
    public void EveryTroopOnTheIronpassRamLineFromTheBreaker_CarriesUpgradeCostAndDailyUpkeep()
    {
        var troopsPath = Path.Combine(CultureDataFixture.ModuleDataPath(), "troops", "troops_erebor.xml");
        var upgrades = XDocument.Load(troopsPath).Root.Elements("NPCCharacter").ToDictionary(
            c => (string)c.Attribute("id"),
            c => c.Descendants("upgrade_target").Select(u => ((string)u.Attribute("id")).Replace("NPCCharacter.", "")).ToList());
        Assert.IsTrue(upgrades.ContainsKey("ironpass_ram_breaker"), "troops_erebor.xml has no ironpass_ram_breaker");

        var line = new List<string>();
        var open = new Queue<string>(new[] { "ironpass_ram_breaker" });
        while (open.Count > 0)
        {
            var id = open.Dequeue();
            if (line.Contains(id) || !upgrades.ContainsKey(id))
                continue;
            line.Add(id);
            foreach (var target in upgrades[id])
                open.Enqueue(target);
        }
        Assert.IsTrue(line.Count >= 5, "the ram line from the Ram-Breaker has fewer than 5 troops: " + string.Join(", ", line));

        var rows = CostRows().ToDictionary(r => r.TroopId);
        var free = line
            .Where(id => !rows.TryGetValue(id, out var row) || row.UpgradeCost <= 0 || row.DailyUpkeep <= 0f)
            .ToList();

        Assert.AreEqual(0, free.Count,
            $"Of {line.Count} troops on the Ironpass ram line from the Ram-Breaker, these carry no upgrade_cost or no daily_upkeep: " + string.Join(", ", free));
    }

    /// <summary>
    /// Every chariot is a special resource troop (Mike, 2026-11-30). Until then the Rhûn chariots were sold for War
    /// Banners and nothing else, so a Rhûn player upgraded Wainrider cavalry into them and kept them for free while the
    /// Erebor chariots paid Gems. A chariot is a troop that rides a chariot team in any slot of any set. Each one carries a
    /// recruit cost and a daily upkeep, and also an upgrade cost when another troop upgrades into it.
    /// </summary>
    [TestMethod]
    public void EveryChariotTroop_CarriesRecruitCostAndDailyUpkeep_AndUpgradeCostWhenATroopUpgradesIntoIt()
    {
        var teams = new HashSet<string> { "Item.taom_chariot_a", "Item.taom_ram_chariot_a" };
        var troops = Directory.GetFiles(Path.Combine(CultureDataFixture.ModuleDataPath(), "troops"), "*.xml")
            .SelectMany(f => XDocument.Load(f).Root.Elements("NPCCharacter")).ToList();
        var chariots = troops
            .Where(c => c.Descendants("equipment").Any(e => (string)e.Attribute("slot") == "Horse" && teams.Contains((string)e.Attribute("id"))))
            .Select(c => (string)c.Attribute("id"))
            .ToList();
        var upgradeTargets = new HashSet<string>(troops.SelectMany(c => c.Descendants("upgrade_target"))
            .Select(u => ((string)u.Attribute("id")).Replace("NPCCharacter.", "")));
        CollectionAssert.IsSubsetOf(
            new[] { "wainrider_raider_chariot", "wainrider_war_chariot", "wainrider_sun_chariot", "wainrider_swift_chariot", "wainrider_warlord_chariot", "rhun_khamul_black_chariot", "ironpass_ram_chariot", "ironpass_war_chariot", "ironpass_steel_chariot" },
            chariots, "a known chariot troop no longer rides a chariot team: " + string.Join(", ", chariots));

        var rows = CostRows().ToDictionary(r => r.TroopId);
        var free = chariots
            .Where(id => !rows.TryGetValue(id, out var row) || row.RecruitCost <= 0 || row.DailyUpkeep <= 0f
                         || (upgradeTargets.Contains(id) && row.UpgradeCost <= 0))
            .ToList();

        Assert.AreEqual(0, free.Count,
            $"Of {chariots.Count} chariot troops, these lack a recruit_cost, a daily_upkeep, or (as an upgrade target) an upgrade_cost: " + string.Join(", ", free));
    }

    /// <summary>
    /// Arthedain troops cost no special resource (Mike, 2026-10-21, #963). Its four elites were priced
    /// on Gondor's Castar band when the realm was cloned (2026-10-07). Any row for a troop in
    /// <c>troops_arthedain.xml</c> fails here, an Elite Emissary price included, so no cost, gate or
    /// badge can return.
    /// </summary>
    [TestMethod]
    public void NoArthedainTroop_CarriesASpecialResourceCost()
    {
        var troopsPath = Path.Combine(CultureDataFixture.ModuleDataPath(), "troops", "troops_arthedain.xml");
        var troops = new HashSet<string>(XDocument.Load(troopsPath).Root.Elements("NPCCharacter")
            .Select(c => (string)c.Attribute("id")));
        Assert.IsTrue(troops.Count > 0, "troops_arthedain.xml has no troop");

        var costed = CostRows().Where(r => troops.Contains(r.TroopId)).Select(r => r.TroopId).ToList();

        Assert.AreEqual(0, costed.Count,
            "Arthedain troops with a troop_resource_costs.xml row: " + string.Join(", ", costed));
    }

    /// <summary>
    /// The Black Numenorean rows shipped at 1.0 to 3.0 a day, ten to twenty times every other tree
    /// troop, and forty of them drained a top battle payout every day (#558). The tree-troop band
    /// tops out at 0.4 (Gondor L51); only the creatures sit above it by design: the elephant, the mumak, the
    /// spiders and, since 2026-09-25, both trolls (Mike: a high cost, upkeep 4 to 5).
    /// </summary>
    [TestMethod]
    public void NoTreeTroopUpkeep_ExceedsTheBandCeiling()
    {
        var creatures = new HashSet<string> { "harad_elephant_rider", "harad_mumakil_rider", "taom_spider_creature", "taom_spider_rider_brown", "taom_spider_rider_pale", "cave_troll", "hill_troll", "gundabad_mountain_troll" };
        var rows = CostRows().Where(r => r.DailyUpkeep > 0f && !creatures.Contains(r.TroopId)).ToList();
        Assert.IsTrue(rows.Count > 0, "no tree troop carries a daily_upkeep, so the ceiling gates nothing");

        var over = rows.Where(r => r.DailyUpkeep > 0.4f)
            .Select(r => $"{r.TroopId} ({r.DailyUpkeep.ToString(CultureInfo.InvariantCulture)})")
            .ToList();

        Assert.AreEqual(0, over.Count,
            "Tree troops whose daily_upkeep exceeds the 0.4 band ceiling: " + string.Join(", ", over));
    }

    /// <summary>
    /// <c>upgrade_cost</c> fires only on the party-screen upgrade (Patch26). A troop a notable can
    /// hand out directly never takes that path: TAOM's <c>TaomVolunteerModel</c> seeds an empty
    /// volunteer slot straight from the recruitment pools, and vanilla's <c>MaxVolunteerTier</c> cap
    /// gates only the growth of an occupied slot, never the seed. So a pooled upkeep troop with no
    /// <c>recruit_cost</c> is free to acquire and only ever costs upkeep. Found in review of #600:
    /// the Ithilien Ranger (10 percent at Minas Tirith and both Osgiliaths) and the Fountain Guard
    /// (clan_empire_west_1) shipped that way for a day. The rams and the creatures already pair
    /// the two costs; this pins the pairing for every pool, hand-written and JSON.
    /// </summary>
    [TestMethod]
    public void EveryVolunteerPooledUpkeepTroop_CarriesRecruitCost()
    {
        var pooled = new HashSet<string>(VolunteerRecruitmentService.AllPooledTroopIds());
        foreach (var path in Directory.GetFiles(Path.Combine(CultureDataFixture.ModuleDataPath(), "recruitment_pools"), "*.json"))
        {
            var root = JsonConvert.DeserializeObject<GondorRecruitmentJsonRoot>(File.ReadAllText(path));
            foreach (var group in root?.ChanceGroups ?? new List<GondorRecruitmentChanceGroup>())
                foreach (var id in group.Troops?.Keys ?? Enumerable.Empty<string>())
                    pooled.Add(id);
        }
        Assert.IsTrue(pooled.Count > 0, "no volunteer pool yielded a troop id, so the gate checks nothing");

        var free = CostRows()
            .Where(r => r.DailyUpkeep > 0f && pooled.Contains(r.TroopId) && r.RecruitCost <= 0)
            .Select(r => r.TroopId)
            .ToList();

        Assert.AreEqual(0, free.Count,
            "Volunteer-pooled troops that cost upkeep but nothing to recruit (upgrade_cost never fires on a notable pick): " + string.Join(", ", free));
    }
}
