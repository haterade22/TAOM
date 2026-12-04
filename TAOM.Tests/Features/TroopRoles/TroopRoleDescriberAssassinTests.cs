using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The player-facing words of the assassin mark (#1670 slice 2): the marker row under the Role line reads "Assassin" in the legendary colour, joined with
// the tier when the troop has one, and a kingdom page lists "Assassin" among the specialist roles of a culture that names it. They build TextObjects, so
// they are tagged RequiresGame. The ids of the first tests are invented; the last ones read the shipped files through the provider and the resolver.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class TroopRoleDescriberAssassinTests
{
    private const string LegendaryColor = "#FF8000FF";
    private const string UniqueColor = "#FF3B2EFF";
    private const string RareColor = "#C28BFFFF";

    private static TroopRoleSubject Troop(string id, string culture = "c") => new TroopRoleSubject(id, culture, HumanRaceId, isHero: false);

    private static TroopRoleDescriber NewDescriber(TroopRolesConfig config, TaomSettings? settings = null) =>
        new TroopRoleDescriber(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(settings ?? new TaomSettings()));

    /// <summary>Two medium bowmen, "t" on the list and "u" not, in culture "c" whose specialties are the given ones.</summary>
    private static TroopRolesConfig Bowmen(TroopRoleTier bowmanTier = TroopRoleTier.None, TroopRoleTier assassinTier = TroopRoleTier.None)
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Bowman);
        config.Troops["u"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Bowman);
        config.SpecialtyTiers[TroopRoleTier.Rare] = 1.3f;
        config.SpecialtyTiers[TroopRoleTier.Legendary] = 1.5f;
        config.AssassinTraits = new TraitSet { Might = new MightRow { MeleePercent = 15f, MissilePercent = 15f } };
        config.Assassins.Add("t");
        var functions = new Dictionary<TroopRoleFunction, TroopRoleTier>();
        if (bowmanTier != TroopRoleTier.None)
            functions[TroopRoleFunction.Bowman] = bowmanTier;
        config.Cultures["c"] = new CultureRow { Specialties = new SpecialtyRow(functions, new Dictionary<TroopRoleWeight, TroopRoleTier>(), assassinTier) };
        return config;
    }

    [TestMethod]
    public void AssassinText_IsKeyed()
    {
        var text = NewDescriber(new TroopRolesConfig()).AssassinText();

        Assert.AreEqual("taom_troop_assassin", text.GetID());
        Assert.AreEqual("Assassin", text.ToString());
    }

    [TestMethod]
    public void TierMarker_AnAssassinWithNoTier_ReadsAssassin_InTheLegendaryColour()
    {
        var describer = NewDescriber(Bowmen());

        Assert.AreEqual("Assassin", describer.TierMarker(Troop("t"))!.ToString());
        Assert.AreEqual(LegendaryColor, describer.MarkerColor(Troop("t")));
        Assert.AreEqual(TroopRoleTier.None, describer.TierOf(Troop("t")), "the mark is no tier");
    }

    [DataTestMethod]
    [DataRow(TroopRoleTier.Rare, "Assassin, Rare role")]
    [DataRow(TroopRoleTier.Legendary, "Assassin, Legendary role")]
    public void TierMarker_AnAssassinWithATier_ReadsAssassinThenTheTier_InTheLegendaryColour(TroopRoleTier bowmanTier, string expected)
    {
        var describer = NewDescriber(Bowmen(bowmanTier));

        Assert.AreEqual(expected, describer.TierMarker(Troop("t"))!.ToString());
        Assert.AreEqual(LegendaryColor, describer.MarkerColor(Troop("t")), "the mark outranks a rare tier's purple");
    }

    [TestMethod]
    public void TierMarker_ATroopNotOnTheList_ReadsOnlyItsTier_InTheTiersColour()
    {
        var describer = NewDescriber(Bowmen(TroopRoleTier.Rare, TroopRoleTier.Rare));

        Assert.AreEqual("Rare role", describer.TierMarker(Troop("u"))!.ToString());
        Assert.AreEqual(RareColor, describer.MarkerColor(Troop("u")));
        Assert.IsNull(NewDescriber(Bowmen()).TierMarker(Troop("u")), "no tier and no mark: the row is hidden");
        Assert.AreEqual(TroopRoleDescriber.TierColor(TroopRoleTier.None), NewDescriber(Bowmen()).MarkerColor(Troop("u")));
    }

    [TestMethod]
    public void TierMarker_TheSwitchOff_HidesTheMark()
    {
        var describer = NewDescriber(Bowmen(), new TaomSettings { EnableTroopRoles = false });

        Assert.IsNull(describer.TierMarker(Troop("t")));
        Assert.AreEqual(TroopRoleDescriber.TierColor(TroopRoleTier.None), describer.MarkerColor(Troop("t")));
    }

    [TestMethod]
    public void TierLines_TheMarkAddsNoTierLine()
    {
        Assert.AreEqual(0, NewDescriber(Bowmen(assassinTier: TroopRoleTier.Legendary)).TierLines(Troop("t")).Count, "the hover's trait lines already print the mark's might, piercing and reload, also when the culture tiers the mark");
    }

    [TestMethod]
    public void SpecialtyLines_ACultureThatNamesAssassin_ListsItLastInItsTiersRow()
    {
        var lines = NewDescriber(Bowmen(TroopRoleTier.Rare, TroopRoleTier.Rare)).SpecialtyLines("c");

        Assert.AreEqual("Rare: Archer, Assassin", lines.Single().Text.ToString());
        Assert.AreEqual(RareColor, lines.Single().Color);
    }

    [TestMethod]
    public void SpecialtyLines_AssassinAlone_GetsItsOwnTiersRow()
    {
        var lines = NewDescriber(Bowmen(TroopRoleTier.Rare, TroopRoleTier.Legendary)).SpecialtyLines("c");

        CollectionAssert.AreEqual(new[] { "Legendary: Assassin", "Rare: Archer" }, lines.Select(l => l.Text.ToString()).ToArray());
        Assert.AreEqual(LegendaryColor, lines[0].Color);
    }

    [TestMethod]
    public void SpecialtyLines_ACultureThatNamesAssassin_WhenNoMarkLoaded_DoesNotListIt()
    {
        var config = Bowmen(TroopRoleTier.Rare, TroopRoleTier.Legendary);
        config.AssassinTraits = null;

        var lines = NewDescriber(config).SpecialtyLines("c");

        CollectionAssert.AreEqual(new[] { "Rare: Archer" }, lines.Select(l => l.Text.ToString()).ToArray(),
            "the page names no mark the battle never gives (outside review R1-F5)");
    }

    private static TroopRoleDescriber Shipped()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        var provider = new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>());
        return new TroopRoleDescriber(new TroopRoleResolver(provider, RaceManager()), new TroopRoleService(), new TroopRoleSettingsProvider(new TaomSettings()));
    }

    [TestMethod]
    public void Shipped_AGondorHybridArcherOnTheList_ReadsAssassinAndHisUniqueRole_WithTheMarksNumbersInTheHover()
    {
        var describer = Shipped();
        var ranger = new TroopRoleSubject("gondor_ithilien_ranger", "gondor", HumanRaceId, isHero: false);

        Assert.AreEqual("Assassin, Unique role", describer.TierMarker(ranger)!.ToString());
        Assert.AreEqual(UniqueColor, describer.MarkerColor(ranger), "a unique function is drawn red, not the assassin's orange");
        var lines = describer.TraitLines(ranger).Select(l => l.ToString()).ToList();
        CollectionAssert.Contains(lines, "Might: +44% melee damage", "the hybrid archer's 10 and the mark's 15, times the unique 1.75, is 43.75 shown whole: " + string.Join(" | ", lines));
        CollectionAssert.Contains(lines, "Might: +26% missile damage", "the mark's 15 times 1.75 is 26.25, shown whole");
        CollectionAssert.Contains(lines, "Armour piercing: ignores 32% of the armour of the man hit", "the hybrid archer's 0.03 and the mark's 0.15, both times 1.75, is 31.5 shown whole (the even neighbour)");
        CollectionAssert.Contains(lines, "Quick hands: reloads 24% faster", "the hybrid archer's 4 and the mark's 10, both times 1.75, is 24.5 shown whole (the even neighbour)");
    }

    [DataTestMethod]
    [DataRow("urukhai_berserker", "isengard")]
    [DataRow("harad_elephant_rider", "aserai")]
    [DataRow("gondor_mt_fountain_guard", "gondor")]
    public void Shipped_AnAssassinWhoShootsNothing_ShowsNoReloadAndNoMissileMight(string troopId, string culture)
    {
        var lines = Shipped().TraitLines(new TroopRoleSubject(troopId, culture, HumanRaceId, isHero: false)).Select(l => l.ToString()).ToList();
        var text = string.Join(" | ", lines);

        Assert.IsTrue(lines.Any(l => l.StartsWith("Might: +", System.StringComparison.Ordinal) && l.EndsWith("melee damage", System.StringComparison.Ordinal)), text);
        Assert.IsFalse(lines.Any(l => l.Contains("missile damage")), "design rule 12: " + text);
        Assert.IsFalse(lines.Any(l => l.Contains("reloads")), "design rule 12: " + text);
    }

    [TestMethod]
    public void Shipped_AKingdomThatNamesAssassin_ListsIt_AndOneThatDoesNot_DoesNot()
    {
        var describer = Shipped();

        Assert.AreEqual("Unique: Hybrid Archer, Shock Cavalry, Shieldbearer, Marksman | Legendary: Shock Cavalry, Hybrid Archer, Assassin | Rare: Shock Infantry, Melee Cavalry, Marksman, Heavy troops | Uncommon: Spear Infantry, Crossbowman, Outrider, Shieldbearer, Medium troops",
            string.Join(" | ", describer.SpecialtyLines("gondor").Select(l => l.Text.ToString())));
        Assert.AreEqual("Unique: Shock Infantry, Shieldbearer, Shock Cavalry, Archer | Legendary: Shock Infantry, Heavy troops, Assassin | Rare: Melee Infantry, Archer, Beast Rider, Shieldbearer | Uncommon: Medium troops",
            string.Join(" | ", describer.SpecialtyLines("dolguldur").Select(l => l.Text.ToString())));
        Assert.IsFalse(describer.SpecialtyLines("khuzait").Any(l => l.Text.ToString().Contains("Assassin")), "Khuzait has assassins (the chariots) but no assassin specialty");
    }
}
