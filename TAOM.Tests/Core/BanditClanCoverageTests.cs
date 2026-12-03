using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace TAOM.Tests.Core;

/// <summary>
/// A <c>Culture is_bandit="true"</c> row makes no bandit clan. The engine resolves a hideout and each bandit spawn
/// through a <c>Faction is_bandit="true"</c> of that culture, so a culture without one gives hideouts no owner
/// (<c>docs/reviews/codex-adversarial-bandit-management-2026-05-27.prompt.md</c>). The clan also needs a home settlement
/// and a party template to spawn from.
/// </summary>
[TestClass]
public class BanditClanCoverageTests
{
    private static List<XElement> Rows(string element, params string[] path) =>
        XDocument.Load(Path.Combine(new[] { CultureDataFixture.ModuleDataPath() }.Concat(path).ToArray()))
            .Descendants(element).Where(e => (string?)e.Attribute("is_bandit") == "true").ToList();

    /// <summary>One message for each bandit culture without a clan that names a home and a party template.</summary>
    internal static List<string> Missing(IEnumerable<XElement> cultures, IReadOnlyCollection<XElement> clans)
    {
        var missing = new List<string>();
        foreach (var id in cultures.Select(c => (string)c.Attribute("id")!))
        {
            var own = clans.Where(f => string.Equals((string?)f.Attribute("culture"), "Culture." + id, StringComparison.OrdinalIgnoreCase)).ToList();
            if (own.Count == 0)
                missing.Add(id + ": no bandit clan");
            else if (!own.Any(f => !string.IsNullOrWhiteSpace((string?)f.Attribute("initial_home_settlement"))
                                   && !string.IsNullOrWhiteSpace((string?)f.Attribute("default_party_template"))))
                missing.Add(id + ": its clan has no initial_home_settlement or no default_party_template");
        }
        return missing;
    }

    [TestMethod]
    public void EveryBanditCulture_HasAClanWithAHomeAndAPartyTemplate()
    {
        var cultures = Rows("Culture", "taom_spcultures.xml");
        Assert.IsTrue(cultures.Any(c => (string?)c.Attribute("id") == "feral_orcs"), "the culture scan reads nothing");

        var missing = Missing(cultures, Rows("Faction", "characters", "clans.xml"));

        Assert.AreEqual(0, missing.Count, string.Join("; ", missing));
    }

    [DataTestMethod]
    [DataRow("<Faction culture='Culture.a' initial_home_settlement='Settlement.h' default_party_template='PartyTemplate.p'/>", 0)]
    [DataRow("<Faction culture='Culture.b' initial_home_settlement='Settlement.h' default_party_template='PartyTemplate.p'/>", 1)]
    [DataRow("<Faction culture='Culture.a' default_party_template='PartyTemplate.p'/>", 1)]
    [DataRow("<Faction culture='Culture.a' initial_home_settlement='Settlement.h' default_party_template=''/>", 1)]
    public void Missing_JudgesTheClanOfTheCulture(string clan, int expected)
    {
        var missing = Missing(new[] { XElement.Parse("<Culture id='a'/>") }, new[] { XElement.Parse(clan) });

        Assert.AreEqual(expected, missing.Count, string.Join("; ", missing));
    }
}
