using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using TAOM.Tests.Infrastructure;

// Troop roles keep every culture, race and troop name in data. The first test is the "no Gundabad in code" gate:
// it reads the names the shipped files list and fails on any of them written as a string in the feature's code.
// The other two pin the shipped keys to things that exist, because a key that matches nothing is silent at every
// layer (the BannerBearers lesson, rca-banner-bearers-2026-07-16.md).

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class TroopRolesDataGateTests
{
    private static readonly string[] ReskinnedVanillaCultureIds = { "empire", "aserai", "vlandia", "khuzait", "sturgia", "battania" };

    private static string DataDir => RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troop_roles");

    private static JObject Hand() => JObject.Parse(File.ReadAllText(Path.Combine(DataDir, "troop_roles.json")));

    private static List<string> KeysOf(string section) =>
        ((JObject)Hand()[section]!).Properties().Select(p => p.Name).Where(name => !name.StartsWith("_", StringComparison.Ordinal)).ToList();

    private static List<string> GeneratedTroopIds() =>
        ((JObject)JObject.Parse(File.ReadAllText(Path.Combine(DataDir, "troop_roles_generated.json")))["troops"]!)
        .Properties().Select(p => p.Name).Where(name => !name.StartsWith("_", StringComparison.Ordinal)).ToList();

    internal static List<string> QuotedNamesIn(string source, IEnumerable<string> names) =>
        names.Where(name => source.Contains("\"" + name + "\"")).ToList();

    [TestMethod]
    public void TroopRolesCode_NamesNoCultureTroopOrRaceId()
    {
        var names = KeysOf("cultures").Concat(KeysOf("races")).Concat(KeysOf("overrides")).Concat(AssassinIds()).Concat(UniqueTroopIds()).Concat(MountItemIds()).Distinct().ToList();
        Assert.IsTrue(KeysOf("cultures").Count > 0 && KeysOf("races").Count > 0 && KeysOf("overrides").Count > 0 && AssassinIds().Count > 0 && UniqueTroopIds().Count > 0 && MountItemIds().Count > 0,
            "an empty list of names would pass every file");
        var files = RepoPaths.CSharpFiles("Main", "Client")
            .Where(f => f.Replace('\\', '/').Contains("/Main/Features/TroopRoles/") || f.Replace('\\', '/').Contains("/Client/Features/TroopRoles/"))
            .ToList();
        Assert.IsTrue(files.Count(f => f.Replace('\\', '/').Contains("/Main/Features/TroopRoles/")) >= 8, "the feature's Main files found: " + files.Count);
        Assert.IsTrue(files.Count(f => f.Replace('\\', '/').Contains("/Client/Features/TroopRoles/")) >= 4,
            "the feature's Client files found: the encyclopedia pages and the trial name no culture either");

        var offenders = files
            .SelectMany(file => QuotedNamesIn(RepoPaths.Text(file), names).Select(name => Path.GetFileName(file) + ": \"" + name + "\""))
            .ToList();

        Assert.AreEqual(0, offenders.Count,
            "culture, race and troop ids belong in troop_roles.json, never in C#: " + string.Join(", ", offenders));
    }

    [TestMethod]
    public void QuotedNamesIn_FindsAQuotedNameOnly()
    {
        var names = new[] { "gundabad" };

        Assert.AreEqual(1, QuotedNamesIn("const string C = \"gundabad\";", names).Count);
        Assert.AreEqual(0, QuotedNamesIn("// gundabad is data, not code", names).Count);
        Assert.AreEqual(0, QuotedNamesIn("\"gundabad_berserker\"", names).Count);
    }

    // A culture is defined by a Culture element of an SPCultures document: TAOM declares its own in
    // taom_spcultures.xml and re-skins six vanilla ones (the RaceAbilities test reads it the same way).
    [TestMethod]
    public void ShippedConfig_EveryCultureKeyIsARealCulture()
    {
        var document = XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "taom_spcultures.xml"));
        Assert.AreEqual("SPCultures", document.Root!.Name.LocalName);
        var defined = new HashSet<string>(
            document.Root.Elements("Culture").Select(c => (string?)c.Attribute("id")).Where(id => id != null)!,
            StringComparer.Ordinal);
        defined.UnionWith(ReskinnedVanillaCultureIds);
        var cultures = KeysOf("cultures");
        Assert.IsTrue(cultures.Count > 0, "an empty list of cultures would pass");

        var unknown = cultures.Where(culture => !defined.Contains(culture)).ToList();

        Assert.AreEqual(0, unknown.Count, "troop_roles.json names cultures nothing defines: " + string.Join(", ", unknown));
    }

    [TestMethod]
    public void ShippedConfig_EveryOverrideIsAGeneratedTroop()
    {
        var generated = new HashSet<string>(GeneratedTroopIds(), StringComparer.Ordinal);
        var overrides = KeysOf("overrides");
        Assert.IsTrue(overrides.Count > 0, "an empty list of overrides would pass");

        var unknown = overrides.Where(id => !generated.Contains(id)).ToList();

        Assert.AreEqual(0, unknown.Count, "overrides naming a troop with no generated row: " + string.Join(", ", unknown));
    }

    private static List<string> AssassinIds() =>
        ((JArray)Hand()["assassins"]!["troops"]!).Select(t => (string)t!).ToList();

    /// <summary>The troop ids of the uniqueTroops block (#1716), of every culture.</summary>
    private static List<string> UniqueTroopIds() =>
        ((JObject)Hand()["uniqueTroops"]!).Properties().Where(p => !p.Name.StartsWith("_", StringComparison.Ordinal)).SelectMany(p => p.Value.Select(t => (string)t!)).ToList();

    /// <summary>The mount item ids of classifier.mountRoles, without the Item. prefix: the war machine test reads them from the data (#1670 review L5-1).</summary>
    private static List<string> MountItemIds() =>
        ((JObject)Hand()["classifier"]!["mountRoles"]!).Properties().Select(p => p.Name).Where(name => !name.StartsWith("_", StringComparison.Ordinal))
        .Select(name => name.StartsWith("Item.", StringComparison.Ordinal) ? name.Substring("Item.".Length) : name).ToList();

    /// <summary>
    /// Design rule 12 for the mark (#1670 review L7-1): the row every listed troop takes names no missile might and no marksman, and the row only a troop whose
    /// function shoots takes names nothing else, so no line on the page of a berserker, a chariot or a guard speaks of a bow he does not have.
    /// </summary>
    [TestMethod]
    public void ShippedAssassins_TheMissilePartIsInTheRangedRowAlone()
    {
        var block = (JObject)Hand()["assassins"]!;
        var traits = (JObject)block["traits"]!;
        var ranged = (JObject)block["rangedTraits"]!;

        Assert.IsNull(traits["marksman"], "assassins.traits names a marksman row");
        Assert.IsNull(traits["might"]?["missilePercent"], "assassins.traits names a missile might");
        CollectionAssert.AreEquivalent(new[] { "might", "marksman" }, ranged.Properties().Select(p => p.Name).ToArray());
        Assert.IsNull(ranged["might"]!["meleePercent"], "assassins.rangedTraits names a melee might");
    }

    [TestMethod]
    public void ShippedAssassins_EveryIdIsAGeneratedTroop_AndNoneIsNamedTwice()
    {
        var generated = new HashSet<string>(GeneratedTroopIds(), StringComparer.Ordinal);
        var ids = AssassinIds();
        Assert.IsTrue(ids.Count > 0, "an empty list would pass");

        var unknown = ids.Where(id => !generated.Contains(id)).ToList();
        var twice = ids.GroupBy(id => id, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key).ToList();

        Assert.AreEqual(0, unknown.Count, "assassins naming a troop with no generated row: " + string.Join(", ", unknown));
        Assert.AreEqual(0, twice.Count, "assassins named twice: " + string.Join(", ", twice));
    }

    [TestMethod]
    public void ShippedAssassins_NoneIsOfARaceUnderClassifierRaceRoles()
    {
        var raceRoles = new HashSet<string>(((JObject)Hand()["classifier"]!["raceRoles"]!).Properties().Select(p => p.Name)
            .Where(name => !name.StartsWith("_", StringComparison.Ordinal)), StringComparer.Ordinal);
        Assert.IsTrue(raceRoles.Count > 0, "no race to test against");
        var races = CharacterRaces();
        Assert.AreEqual("cave_troll", races.TryGetValue("cave_troll", out var troll) ? troll : null, "the read found the trolls");
        var ids = AssassinIds();
        Assert.IsTrue(ids.All(races.ContainsKey), "every listed troop was found in a character file");

        var offenders = ids.Where(id => races[id] != null && raceRoles.Contains(races[id]!)).ToList();

        Assert.AreEqual(0, offenders.Count,
            "a troll's swing damage is replaced by Troll Strikes after the trait, so the mark's lines would be false on its page (RCA findings 1 and 8): "
            + string.Join(", ", offenders));
    }

    /// <summary>The race attribute of every NPCCharacter in every ModuleData XML file outside Languages, the first one seen for each id; null when it has none.</summary>
    private static Dictionary<string, string?> CharacterRaces()
    {
        var races = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(RepoPaths.RepoPath("Main", "_Module", "ModuleData"), "*.xml", SearchOption.AllDirectories))
        {
            if (file.Replace('\\', '/').Contains("/Languages/"))
                continue;
            XDocument doc;
            try { doc = XDocument.Load(file); }
            catch (System.Xml.XmlException) { continue; }
            foreach (var npc in doc.Descendants("NPCCharacter"))
                if ((string?)npc.Attribute("id") is { } id && !races.ContainsKey(id))
                    races[id] = (string?)npc.Attribute("race");
        }
        return races;
    }
}
