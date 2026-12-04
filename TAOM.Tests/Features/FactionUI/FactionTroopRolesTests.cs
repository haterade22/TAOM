using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using TAOM.Features;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Features.TroopRoles;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Features.FactionUI.FactionScreen;
using TAOM.Features.FactionUI.UI.FactionScreen;
using static TAOM.Tests.Infrastructure.RepoPaths;

namespace TAOM.Tests.Features.FactionUI;

/// <summary>
/// #1671 B7. The Troops section of the faction screen's left column: one row for each tier the kingdom
/// names, hidden when it names none. The rows come from the kingdom page's own lookup
/// (<c>TroopRoleDescriber.SpecialtyLines</c>), so these tests pin only the screen's side of it.
/// </summary>
[TestClass]
public class FactionTroopRolesTests
{
    private static FactionInfo Info(params FactionTroopRoleRow[] rows)
    {
        var info = new FactionInfo { Key = "k" };
        info.TroopRoles.AddRange(rows);
        return info;
    }

    private static TroopRolesConfig CulturedConfig()
    {
        var config = TroopRolesTestData.OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Line);
        config.SpecialtyTiers[TroopRoleTier.Rare] = 1.3f;
        config.SpecialtyTiers[TroopRoleTier.Legendary] = 1.5f;
        config.Cultures["c"] = new CultureRow
        {
            Specialties = new SpecialtyRow(
                new Dictionary<TroopRoleFunction, TroopRoleTier> { [TroopRoleFunction.Line] = TroopRoleTier.Legendary, [TroopRoleFunction.Shock] = TroopRoleTier.Rare },
                new Dictionary<TroopRoleWeight, TroopRoleTier> { [TroopRoleWeight.Heavy] = TroopRoleTier.Rare }),
        };
        return config;
    }

    private static FactionTroopRoles Source(bool enabled) =>
        new FactionTroopRoles(new TroopRoleDescriber(TroopRolesTestData.Resolver(CulturedConfig()), new TroopRoleService(),
            new TroopRoleSettingsProvider(new TaomSettings { EnableTroopRoles = enabled })));

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void RowsFor_CultureWithTiers_ReadsTheKingdomPagesLines_TierNameAndRolesApart()
    {
        var rows = Source(enabled: true).RowsFor("c");

        CollectionAssert.AreEqual(new[] { "Legendary", "Rare" }, rows.Select(r => r.TierName).ToList());
        Assert.AreEqual("Melee Infantry", rows[0].Roles);
        Assert.AreEqual("Shock Infantry, Heavy troops", rows[1].Roles);
        Assert.AreEqual("#FF8000FF", rows[0].Color);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void RowsFor_CultureWithUniqueTroops_ShowsTheUniqueRowFirst_WithTheRolesAndTheTroopNames()
    {
        var config = CulturedConfig();
        config.SpecialtyTiers[TroopRoleTier.Unique] = 1.75f;
        config.Troops["u"] = new TroopRoleRow(TroopRoleWeight.Heavy, TroopRoleFunction.Shieldbearer);
        config.UniqueTroopIds.Add("u");
        config.UniqueTroops["c"] = new List<string> { "u" };
        var names = NSubstitute.Substitute.For<TAOM.Adapters.ITroopNameAdapter>();
        names.NameOf("u").Returns("[Realm] Royal Warden");
        var source = new FactionTroopRoles(new TroopRoleDescriber(TroopRolesTestData.Resolver(config), new TroopRoleService(),
            new TroopRoleSettingsProvider(new TaomSettings()), names));

        var rows = source.RowsFor("c");

        CollectionAssert.AreEqual(new[] { "Unique", "Legendary", "Rare" }, rows.Select(r => r.TierName).ToList());
        Assert.AreEqual("Royal Warden", rows[0].Roles);
        Assert.AreEqual("#FF3B2EFF", rows[0].Color);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void RowsFor_UnknownCulture_IsEmpty()
    {
        Assert.AreEqual(0, Source(enabled: true).RowsFor("unknown").Count);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void RowsFor_SwitchOff_IsEmpty()
    {
        Assert.AreEqual(0, Source(enabled: false).RowsFor("c").Count);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Detail_ShowsOneRowForEachTierInTheOrderTheCatalogGave()
    {
        var detail = new FactionDetailVM(Info(
            new FactionTroopRoleRow("Legendary", "Berserker, Pike Infantry", "#FF8000FF"),
            new FactionTroopRoleRow("Rare", "Crossbowman", "#C28BFFFF"),
            new FactionTroopRoleRow("Uncommon", "Melee Infantry", "#6FD66AFF")));

        Assert.IsTrue(detail.HasTroopRoles);
        CollectionAssert.AreEqual(new[] { "Legendary", "Rare", "Uncommon" }, detail.TroopRoles.Select(r => r.TierName).ToList());
        Assert.AreEqual("Berserker, Pike Infantry", detail.TroopRoles[0].Roles);
        Assert.AreEqual("#C28BFFFF", detail.TroopRoles[1].Color);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Detail_HidesTheSection_WhenTheKingdomNamesNoTier()
    {
        var detail = new FactionDetailVM(Info());

        Assert.IsFalse(detail.HasTroopRoles);
        Assert.AreEqual(0, detail.TroopRoles.Count);
    }

    [TestMethod]
    public void Prefab_TroopsSection_FollowsTheDifficultyLine_InTheSectionBrush_WithTheBulletAndTheTierColour()
    {
        var root = XDocument.Parse(ReadSource("Main/_Module/GUI/PreFabs/FactionUI/TAOMFactionScreen.xml")).Root!;
        var difficultyText = root.Descendants().First(e => (string?)e.Attribute("Text") == "@DifficultyText");
        var children = difficultyText.Parent!.Elements().ToList();
        var difficulty = children.FindIndex(e => (string?)e.Attribute("Text") == "@DifficultyText");
        Assert.IsTrue(difficulty >= 0, "the difficulty line is missing");

        var section = children.Skip(difficulty + 1).First(e => (string?)e.Attribute("IsVisible") == "@HasTroopRoles" && e.Name == "ListPanel");
        var heading = section.Descendants("FrontEndTextWidget").First();
        Assert.AreEqual("Preview.Section", (string?)heading.Attribute("Brush"));
        Assert.IsTrue(((string?)heading.Attribute("LocalizedText") ?? "").StartsWith("{=taom_fui_troops}"));
        var row = section.Descendants("ListPanel").First(e => (string?)e.Attribute("DataSource") == "{TroopRoles}");
        var template = row.Element("ItemTemplate")!;
        Assert.IsTrue(template.Descendants().Any(e => (string?)e.Attribute("Sprite") == "fs_bullet"), "no bullet");
        Assert.IsTrue(template.Descendants().Any(e => (string?)e.Attribute("Brush.FontColor") == "@Color"), "no tier colour");
        Assert.IsTrue(children.Take(difficulty).All(e => (string?)e.Attribute("IsVisible") != "@HasTroopRoles"), "the section must come after the Difficulty line");
    }
}
