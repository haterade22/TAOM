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
        var names = KeysOf("cultures").Concat(KeysOf("races")).Concat(KeysOf("overrides")).Distinct().ToList();
        Assert.IsTrue(KeysOf("cultures").Count > 0 && KeysOf("races").Count > 0 && KeysOf("overrides").Count > 0,
            "an empty list of names would pass every file");
        var files = RepoPaths.CSharpFiles("Main")
            .Where(f => f.Replace('\\', '/').Contains("/Main/Features/TroopRoles/"))
            .ToList();
        Assert.IsTrue(files.Count >= 8, "the feature's files found: " + files.Count);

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
}
