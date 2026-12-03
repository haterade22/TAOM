using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using System.Xml.Xsl;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using TAOM.Tests.Core;

namespace TAOM.Tests.Features.CulturalFeats;

[TestClass]
public class GarrisonTraitDataTests
{
    private const string StrongWalls = "taom_garrison_strong_walls";
    private const string ThinRanks = "taom_garrison_thin_ranks";
    private const string Costly = "taom_garrison_costly";
    private const string Hungry = "taom_garrison_hungry";
    private const string Frugal = "taom_garrison_frugal";
    private const string Muster = "taom_garrison_muster";
    private const string Stronghold = "taom_garrison_last_stronghold";

    private static readonly string[] XsltCultures = { "vlandia", "sturgia", "khuzait", "aserai", "battania", "empire" };

    private static readonly (string Culture, string[] Feats)[] Table =
    {
        ("gondor", new[] { StrongWalls }),
        ("erebor", new[] { StrongWalls }),
        ("eredluin", new[] { StrongWalls }),
        ("umbar", new[] { StrongWalls, Costly }),
        ("mordor", new[] { Muster, Hungry }),
        ("isengard", new[] { Muster, Hungry, Stronghold }),
        ("gundabad", new[] { Muster, Hungry }),
        ("dolguldur", new[] { Muster, Hungry, Stronghold }),
        ("goblin", new[] { Muster, Hungry, Stronghold }),
        ("bluecraig", new[] { Stronghold }),
        ("mistymountainorcs", new[] { Muster, Hungry }),
        ("rivendell", new[] { Stronghold, Frugal }),
        ("lindon", new[] { Stronghold, Frugal }),
        ("mirkwood", new[] { ThinRanks, Frugal }),
        ("lothlorien", new[] { Stronghold }),
        ("arthedain", new[] { ThinRanks }),
        ("cardolan", new[] { Stronghold }),
        ("rhudaur", new[] { Stronghold }),
        ("southrhovanion", new[] { Stronghold }),
        ("anduinvale", new[] { Stronghold }),
        ("angaladh", new[] { Stronghold }),
        ("vlandia", new[] { ThinRanks, Muster }),
        ("sturgia", new[] { Muster }),
        ("khuzait", new[] { Costly }),
        ("dorwinion", new[] { Costly }),
        ("aserai", new[] { Costly, Frugal }),
        ("battania", new[] { Frugal }),
        ("empire", new[] { ThinRanks, Frugal }),
        ("shaghana", new[] { Frugal }),
        ("abanissa", new[] { Frugal }),
    };

    private static readonly Dictionary<string, (string Text, bool Positive)> CardRows = new()
    {
        [StrongWalls] = ("+15% garrison size limit (Strong Walls)", true),
        [ThinRanks] = ("-15% garrison size limit (Few Defenders)", false),
        [Costly] = ("+15% garrison wages (Paid Guards)", false),
        [Hungry] = ("+25% garrison food use (Hungry Garrisons)", false),
        [Frugal] = ("-20% garrison food use (Lean Rations)", true),
        [Muster] = ("+1 garrison recruit a day (Ready Muster)", true),
        [Stronghold] = ("+50% walls against AI armies, the people eat 50% less in a siege, homeland only (Last Stronghold)", true),
    };

    private static string TraitName(string cardText) => cardText.Substring(cardText.IndexOf('('));

    private static string ModuleData() => CultureDataFixture.ModuleDataPath();

    private static string[] GarrisonFeats(XDocument doc, string cultureId) =>
        doc.Descendants("Culture")
            .Where(c => c.Attribute("id")?.Value == cultureId)
            .SelectMany(c => c.Elements("cultural_feats").Elements("feat"))
            .Select(f => f.Attribute("id")!.Value)
            .Where(id => id.StartsWith("taom_garrison_", StringComparison.Ordinal))
            .ToArray();

    private static string[] AllFeats(XDocument doc, string cultureId) =>
        doc.Descendants("Culture")
            .Where(c => c.Attribute("id")?.Value == cultureId)
            .SelectMany(c => c.Elements("cultural_feats").Elements("feat"))
            .Select(f => f.Attribute("id")!.Value)
            .ToArray();

    private static XDocument TransformedVanillaCultures()
    {
        var transform = CompiledXslt.Get(Path.Combine(ModuleData(), "spcultures.xslt"), XsltLoadStyle.FrameworkDefaults);
        var input = new XDocument(new XElement("SPCultures", XsltCultures.Select(id =>
            new XElement("Culture", new XAttribute("id", id),
                new XElement("cultural_feats", new XElement("feat", new XAttribute("id", "vanilla_placeholder")))))));
        var output = new XDocument();
        using (var writer = output.CreateWriter())
            transform.Transform(input.CreateReader(), null, writer);
        return output;
    }

    [TestMethod]
    public void TaomCultureFile_CarriesTheTableAtTheEndOfEachList()
    {
        var doc = XDocument.Load(Path.Combine(ModuleData(), "taom_spcultures.xml"));

        foreach (var (culture, feats) in Table.Where(t => !XsltCultures.Contains(t.Culture)))
        {
            var all = AllFeats(doc, culture);
            CollectionAssert.AreEqual(feats, GarrisonFeats(doc, culture), culture);
            CollectionAssert.AreEqual(feats, all.Skip(all.Length - feats.Length).ToArray(), culture + ": appended at the end of the list");
        }
    }

    [TestMethod]
    public void TaomCultureFile_NoOtherCultureCarriesAGarrisonTrait()
    {
        var doc = XDocument.Load(Path.Combine(ModuleData(), "taom_spcultures.xml"));
        var listed = Table.Select(t => t.Culture).ToHashSet();

        foreach (var culture in doc.Descendants("Culture").Select(c => c.Attribute("id")?.Value).Where(id => id != null && !listed.Contains(id)))
            Assert.AreEqual(0, GarrisonFeats(doc, culture!).Length, culture);
    }

    [TestMethod]
    public void ARealmNeverHasFewDefendersAndTheLastStronghold()
    {
        foreach (var (culture, feats) in Table)
            Assert.IsFalse(feats.Contains(ThinRanks) && feats.Contains(Stronghold), culture);
    }

    [TestMethod]
    public void SpculturesTransform_CarriesTheTableOfTheSixVanillaWrappedCultures_AfterTheirOtherFeats()
    {
        var output = TransformedVanillaCultures();

        foreach (var (culture, feats) in Table.Where(t => XsltCultures.Contains(t.Culture)))
        {
            var all = AllFeats(output, culture);
            CollectionAssert.AreEqual(feats, GarrisonFeats(output, culture), culture);
            CollectionAssert.AreEqual(feats, all.Skip(all.Length - feats.Length).ToArray(), culture + ": appended at the end of the list");
        }
    }

    [TestMethod]
    public void EveryTraitInTheTable_HasACardRow_AndEachIsUsedByAtLeastOneCulture()
    {
        var used = Table.SelectMany(t => t.Feats).Distinct().OrderBy(x => x).ToArray();

        CollectionAssert.AreEqual(CardRows.Keys.OrderBy(x => x).ToArray(), used);
    }

    [TestMethod]
    public void FactionCards_CarryOneRowPerTraitOfTheirCulture_WithThePositiveFlagOfTheTrait()
    {
        var root = JObject.Parse(File.ReadAllText(Path.Combine(ModuleData(), "factionmap", "factions.json")));
        var byCulture = Table.ToDictionary(t => t.Culture, t => t.Feats);
        int checkedCards = 0;

        foreach (var property in root.Properties())
        {
            var card = (JObject)property.Value;
            var bonuses = card["bonuses"] as JArray;
            if (bonuses == null)
                continue;

            var rows = bonuses.Select(b => (Text: Regex.Replace(b.Value<string>("text") ?? "", @"^\{=[^}]+\}", ""), Positive: b.Value<bool>("positive")))
                .Where(r => CardRows.Values.Any(v => r.Text.EndsWith(TraitName(v.Text), StringComparison.Ordinal)))
                .ToList();
            var culture = card.Value<string>("game_faction") ?? "";
            var expected = byCulture.TryGetValue(culture, out var feats) ? feats : Array.Empty<string>();

            Assert.AreEqual(expected.Length, rows.Count, property.Name + " (" + culture + ")");
            foreach (var feat in expected)
            {
                var (text, positive) = CardRows[feat];
                var matching = rows.Where(r => r.Text == text).ToList();
                Assert.AreEqual(1, matching.Count, property.Name + " row " + text);
                Assert.AreEqual(positive, matching[0].Positive, property.Name + " flag of " + text);
            }
            checkedCards++;
        }

        Assert.IsTrue(checkedCards >= 25, "cards with a bonus list were not found (" + checkedCards + ")");
    }

    [TestMethod]
    public void EveryCardText_IsTheEnglishRowOfItsKey()
    {
        var rows = XDocument.Load(Path.Combine(ModuleData(), "taom_module_strings.xml")).Descendants("string")
            .GroupBy(s => s.Attribute("id")!.Value).ToDictionary(g => g.Key, g => Regex.Replace(g.Last().Attribute("text")!.Value, @"^\{=[^}]+\}", ""));
        var wrong = new List<string>();
        int compared = 0;

        foreach (var value in JObject.Parse(File.ReadAllText(Path.Combine(ModuleData(), "factionmap", "factions.json"))).Descendants().OfType<JValue>())
        {
            var match = Regex.Match(value.Value as string ?? "", @"^\{=([^}]+)\}(.*)$", RegexOptions.Singleline);
            if (!match.Success || !rows.TryGetValue(match.Groups[1].Value, out var english))
                continue;
            compared++;
            if (english != match.Groups[2].Value)
                wrong.Add(match.Groups[1].Value + ": the card says \"" + match.Groups[2].Value + "\", the English row \"" + english + "\"");
        }

        Assert.IsTrue(compared >= 900, "texts compared: " + compared);
        Assert.AreEqual(0, wrong.Count, string.Join(Environment.NewLine, wrong));
    }

    [TestMethod]
    public void EveryCardRowAndFeatText_HasItsEnglishStringRow()
    {
        var strings = File.ReadAllText(Path.Combine(ModuleData(), "taom_module_strings.xml"));
        var factions = File.ReadAllText(Path.Combine(ModuleData(), "factionmap", "factions.json"));
        var keys = Regex.Matches(factions, @"\{=(taom_faction_[a-z_0-9]+_bonus_\d+)\}[^""]*(?:garrison|Last Stronghold)[^""]*")
            .Cast<Match>().Select(m => m.Groups[1].Value).ToList();

        Assert.IsTrue(keys.Count >= 40, "card rows found: " + keys.Count);
        foreach (var key in keys)
            StringAssert.Contains(strings, "id=\"" + key + "\"");
        foreach (var suffix in new[] { "sw", "tr", "co", "hu", "fr", "mu", "ls" })
        {
            StringAssert.Contains(strings, "id=\"taom_feat_garr_" + suffix + "\"");
            StringAssert.Contains(strings, "id=\"taom_feat_garr_" + suffix + "_desc\"");
        }
    }
}
