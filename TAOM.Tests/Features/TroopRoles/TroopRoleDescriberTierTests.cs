using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The player-facing words of culture specialties (#1670 slice 1b): the tier marker under the Role line of a troop page, the tier lines at
// the top of its hover, and the "Specialist roles" rows of a kingdom page. They build TextObjects, so they are tagged RequiresGame. The ids
// in the first tests are invented; the last two read the shipped files through the config provider and the resolver (RCA finding 5).

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class TroopRoleDescriberTierTests
{
    private const string LegendaryColor = "#FF8000FF";
    private const string RareColor = "#C28BFFFF";
    private const string UncommonColor = "#6FD66AFF";

    private static TroopRoleSubject Troop(string id, string culture = "c") => new TroopRoleSubject(id, culture, HumanRaceId, isHero: false);

    private static TroopRoleDescriber NewDescriber(TroopRolesConfig config, TaomSettings? settings = null) =>
        new TroopRoleDescriber(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(settings ?? new TaomSettings()));

    private static TroopRolesConfig HeavyLine(Dictionary<TroopRoleFunction, TroopRoleTier>? functions = null, Dictionary<TroopRoleWeight, TroopRoleTier>? weights = null)
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Line);
        config.SpecialtyTiers[TroopRoleTier.Rare] = 1.3f;
        config.SpecialtyTiers[TroopRoleTier.Legendary] = 1.5f;
        config.Cultures["c"] = new CultureRow
        {
            Specialties = new SpecialtyRow(functions ?? new Dictionary<TroopRoleFunction, TroopRoleTier>(), weights ?? new Dictionary<TroopRoleWeight, TroopRoleTier>()),
        };
        return config;
    }

    private static Dictionary<TroopRoleFunction, TroopRoleTier> Fn(TroopRoleFunction function, TroopRoleTier tier) =>
        new Dictionary<TroopRoleFunction, TroopRoleTier> { [function] = tier };

    private static Dictionary<TroopRoleWeight, TroopRoleTier> Wt(TroopRoleWeight weight, TroopRoleTier tier) =>
        new Dictionary<TroopRoleWeight, TroopRoleTier> { [weight] = tier };

    private static string[] Strings(IEnumerable<TaleWorlds.Localization.TextObject> lines) => lines.Select(l => l.ToString()).ToArray();

    [TestMethod]
    public void EveryTier_HasAKeyAnEnglishNameAndAColour()
    {
        var describer = NewDescriber(new TroopRolesConfig());
        var shown = Enum.GetValues(typeof(TroopRoleTier)).Cast<TroopRoleTier>().Where(t => t != TroopRoleTier.None).ToList();

        foreach (var tier in shown)
            Assert.AreEqual("taom_troop_tier_" + tier.ToString().ToLowerInvariant(), describer.TierText(tier).GetID());
        Assert.AreEqual("Uncommon", describer.TierText(TroopRoleTier.Uncommon).ToString());
        Assert.AreEqual(UncommonColor, TroopRoleDescriber.TierColor(TroopRoleTier.Uncommon));
        Assert.AreEqual("Rare", describer.TierText(TroopRoleTier.Rare).ToString());
        Assert.AreEqual("Legendary", describer.TierText(TroopRoleTier.Legendary).ToString());
        Assert.AreEqual(LegendaryColor, TroopRoleDescriber.TierColor(TroopRoleTier.Legendary));
        Assert.AreEqual(RareColor, TroopRoleDescriber.TierColor(TroopRoleTier.Rare));

        var colours = Enum.GetValues(typeof(TroopRoleTier)).Cast<TroopRoleTier>().Select(TroopRoleDescriber.TierColor).ToList();
        Assert.IsTrue(colours.All(c => Regex.IsMatch(c, "^#[0-9A-F]{8}$")), "Gauntlet parses a bound colour by Substring, so even the hidden tier's colour must be one: " + string.Join(", ", colours));
        Assert.AreEqual(colours.Count, colours.Distinct().Count(), "each tier has its own colour");
    }

    [TestMethod]
    public void TierOf_AFunctionSpecialty_IsTheFunctionsTier()
    {
        Assert.AreEqual(TroopRoleTier.Legendary, NewDescriber(HeavyLine(Fn(TroopRoleFunction.Line, TroopRoleTier.Legendary))).TierOf(Troop("t")));
    }

    [TestMethod]
    public void TierOf_AWeightSpecialtyOnly_IsTheWeightsTier()
    {
        Assert.AreEqual(TroopRoleTier.Rare, NewDescriber(HeavyLine(weights: Wt(TroopRoleWeight.Heavy, TroopRoleTier.Rare))).TierOf(Troop("t")));
    }

    [TestMethod]
    public void TierOf_BothParts_IsTheHigherWhicheverPartHasIt()
    {
        var weightHigher = HeavyLine(Fn(TroopRoleFunction.Line, TroopRoleTier.Rare), Wt(TroopRoleWeight.Heavy, TroopRoleTier.Legendary));
        var functionHigher = HeavyLine(Fn(TroopRoleFunction.Line, TroopRoleTier.Legendary), Wt(TroopRoleWeight.Heavy, TroopRoleTier.Rare));

        Assert.AreEqual(TroopRoleTier.Legendary, NewDescriber(weightHigher).TierOf(Troop("t")));
        Assert.AreEqual(TroopRoleTier.Legendary, NewDescriber(functionHigher).TierOf(Troop("t")));
    }

    [TestMethod]
    public void TierOf_NoSpecialtyForItsRoles_OrNoRole_IsNone()
    {
        var describer = NewDescriber(HeavyLine(Fn(TroopRoleFunction.Shock, TroopRoleTier.Legendary), Wt(TroopRoleWeight.Light, TroopRoleTier.Legendary)));

        Assert.AreEqual(TroopRoleTier.None, describer.TierOf(Troop("t")), "its culture names other roles");
        Assert.AreEqual(TroopRoleTier.None, describer.TierOf(Troop("t", "other")), "another culture");
        Assert.AreEqual(TroopRoleTier.None, describer.TierOf(Troop("unlisted")), "no role at all");
        Assert.IsNull(describer.TierMarker(Troop("t")));
        Assert.AreEqual(0, describer.TierLines(Troop("t")).Count);
    }

    [TestMethod]
    public void TierOf_AHero_IsNone()
    {
        var config = HeavyLine(Fn(TroopRoleFunction.Captain, TroopRoleTier.Legendary), Wt(TroopRoleWeight.Medium, TroopRoleTier.Legendary));
        var hero = new TroopRoleSubject("lord", "c", HumanRaceId, isHero: true);
        var describer = NewDescriber(config);

        Assert.AreEqual(TroopRoleTier.None, describer.TierOf(hero), "the loader refuses a hero function; a config built by hand still gives a hero none");
        Assert.IsNull(describer.TierMarker(hero));
        Assert.AreEqual(0, describer.TierLines(hero).Count);
    }

    [TestMethod]
    public void TierOf_TheSwitchOff_IsNone_AndNoMarkerNoLines()
    {
        var describer = NewDescriber(HeavyLine(Fn(TroopRoleFunction.Line, TroopRoleTier.Legendary)), new TaomSettings { EnableTroopRoles = false });

        Assert.AreEqual(TroopRoleTier.None, describer.TierOf(Troop("t")));
        Assert.IsNull(describer.TierMarker(Troop("t")));
        Assert.AreEqual(0, describer.TierLines(Troop("t")).Count);
    }

    [DataTestMethod]
    [DataRow(TroopRoleTier.Legendary, "Legendary role")]
    [DataRow(TroopRoleTier.Rare, "Rare role")]
    public void TierMarker_NamesTheHigherTier(TroopRoleTier tier, string expected)
    {
        var marker = NewDescriber(HeavyLine(Fn(TroopRoleFunction.Line, tier), Wt(TroopRoleWeight.Heavy, TroopRoleTier.Rare))).TierMarker(Troop("t"));

        Assert.AreEqual(expected, marker!.ToString());
    }

    [TestMethod]
    public void TierLines_OneLineForEachTieredPart_HighestFirst()
    {
        var weightHigher = HeavyLine(Fn(TroopRoleFunction.Line, TroopRoleTier.Rare), Wt(TroopRoleWeight.Heavy, TroopRoleTier.Legendary));
        var functionHigher = HeavyLine(Fn(TroopRoleFunction.Line, TroopRoleTier.Legendary), Wt(TroopRoleWeight.Heavy, TroopRoleTier.Rare));

        CollectionAssert.AreEqual(new[] { "Legendary: Heavy troops", "Rare: Melee Infantry" }, Strings(NewDescriber(weightHigher).TierLines(Troop("t"))));
        CollectionAssert.AreEqual(new[] { "Legendary: Melee Infantry", "Rare: Heavy troops" }, Strings(NewDescriber(functionHigher).TierLines(Troop("t"))));
    }

    [TestMethod]
    public void TierLines_BothPartsOfOneTier_TheFunctionFirst_AndAnUntieredPartHasNoLine()
    {
        var both = HeavyLine(Fn(TroopRoleFunction.Line, TroopRoleTier.Rare), Wt(TroopRoleWeight.Heavy, TroopRoleTier.Rare));
        var weightOnly = HeavyLine(weights: Wt(TroopRoleWeight.Heavy, TroopRoleTier.Rare));

        CollectionAssert.AreEqual(new[] { "Rare: Melee Infantry", "Rare: Heavy troops" }, Strings(NewDescriber(both).TierLines(Troop("t"))));
        CollectionAssert.AreEqual(new[] { "Rare: Heavy troops" }, Strings(NewDescriber(weightOnly).TierLines(Troop("t"))));
    }

    [TestMethod]
    public void SpecialtyLines_OneRowPerTier_HighestFirst_RolesInEnumOrderThenWeights_EachInItsColour()
    {
        var functions = new Dictionary<TroopRoleFunction, TroopRoleTier>
        {
            [TroopRoleFunction.Crossbowman] = TroopRoleTier.Rare,
            [TroopRoleFunction.Shieldbearer] = TroopRoleTier.Legendary,
            [TroopRoleFunction.Shock] = TroopRoleTier.Rare,
            [TroopRoleFunction.Line] = TroopRoleTier.Legendary,
        };
        var weights = new Dictionary<TroopRoleWeight, TroopRoleTier> { [TroopRoleWeight.Heavy] = TroopRoleTier.Rare };

        var lines = NewDescriber(HeavyLine(functions, weights)).SpecialtyLines("c");

        Assert.AreEqual(2, lines.Count);
        Assert.AreEqual(TroopRoleTier.Legendary, lines[0].Tier);
        Assert.AreEqual("Legendary: Melee Infantry, Shieldbearer", lines[0].Text.ToString());
        Assert.AreEqual(LegendaryColor, lines[0].Color);
        Assert.AreEqual(TroopRoleTier.Rare, lines[1].Tier);
        Assert.AreEqual("Rare: Shock Infantry, Crossbowman, Heavy troops", lines[1].Text.ToString());
        Assert.AreEqual(RareColor, lines[1].Color);
    }

    [TestMethod]
    public void SpecialtyLines_AllThreeTiers_ListLegendaryThenRareThenUncommon_TheUncommonRowGreen()
    {
        var functions = new Dictionary<TroopRoleFunction, TroopRoleTier>
        {
            [TroopRoleFunction.Line] = TroopRoleTier.Uncommon,
            [TroopRoleFunction.Shock] = TroopRoleTier.Legendary,
            [TroopRoleFunction.Shieldbearer] = TroopRoleTier.Rare,
        };
        var config = HeavyLine(functions);
        config.SpecialtyTiers[TroopRoleTier.Uncommon] = 1.15f;

        var lines = NewDescriber(config).SpecialtyLines("c");

        CollectionAssert.AreEqual(new[] { "Legendary: Shock Infantry", "Rare: Shieldbearer", "Uncommon: Melee Infantry" }, lines.Select(l => l.Text.ToString()).ToArray());
        Assert.AreEqual(UncommonColor, lines[2].Color);
    }

    [TestMethod]
    public void SpecialtyLines_ATierNobodyHas_GetsNoRow()
    {
        var lines = NewDescriber(HeavyLine(weights: Wt(TroopRoleWeight.Light, TroopRoleTier.Rare))).SpecialtyLines("c");

        Assert.AreEqual("Rare: Light troops", lines.Single().Text.ToString());
    }

    [TestMethod]
    public void SpecialtyLines_AnUnknownCultureANullCultureACultureWithNoneOrTheSwitchOff_AreEmpty()
    {
        var config = HeavyLine(Fn(TroopRoleFunction.Line, TroopRoleTier.Legendary));
        config.Cultures["plain"] = new CultureRow();
        var describer = NewDescriber(config);

        Assert.AreEqual(0, describer.SpecialtyLines("unknown").Count);
        Assert.AreEqual(0, describer.SpecialtyLines(null).Count);
        Assert.AreEqual(0, describer.SpecialtyLines("plain").Count);
        Assert.AreEqual(0, NewDescriber(config, new TaomSettings { EnableTroopRoles = false }).SpecialtyLines("c").Count);
    }

    [TestMethod]
    public void SpecialtiesTitle_IsKeyed()
    {
        var title = NewDescriber(new TroopRolesConfig()).SpecialtiesTitle();

        Assert.AreEqual("taom_troop_specialties_title", title.GetID());
        Assert.AreEqual("Specialist roles", title.ToString());
    }

    private static TroopRolesConfigProvider ShippedProvider()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        return new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>());
    }

    private static TroopRoleDescriber Shipped(TroopRolesConfigProvider provider) =>
        new TroopRoleDescriber(new TroopRoleResolver(provider, RaceManager()), new TroopRoleService(), new TroopRoleSettingsProvider(new TaomSettings()));

    [TestMethod]
    public void ShippedSpecialtyLines_EveryCultureThatNamesASpecialty_ShowsARow_AndNoOtherDoes()
    {
        var provider = ShippedProvider();
        var config = provider.GetConfig();
        var describer = Shipped(provider);
        var named = config.Cultures.Where(c => !c.Value.Specialties.IsEmpty).Select(c => c.Key).ToList();
        Assert.IsTrue(named.Count >= 20, "the shipped specialties did not load: " + named.Count);

        foreach (var culture in config.Cultures.Keys)
        {
            var lines = describer.SpecialtyLines(culture);
            if (named.Contains(culture))
                Assert.IsTrue(lines.Count > 0 && lines.All(l => l.Text.ToString().Length > 0), culture + " names a specialty and shows no row");
            else
                Assert.AreEqual(0, lines.Count, culture + " names none and shows a row");
        }
    }

    [DataTestMethod]
    [DataRow("orthanc_chosen", "isengard", "Uncommon role")]
    [DataRow("gondor_ith_veteran", "gondor", "Uncommon role")]
    [DataRow("urukhai_nazg_hai", "isengard", "Assassin, Legendary role")]
    [DataRow("urukhai_pikeman", "isengard", "Legendary role")]
    public void ShippedTierMarker_ReadsAsTheDataSays(string troop, string culture, string expected)
    {
        var marker = Shipped(ShippedProvider()).TierMarker(new TroopRoleSubject(troop, culture, HumanRaceId, isHero: false));

        Assert.AreEqual(expected, marker?.ToString(), troop);
    }

    [TestMethod]
    public void ShippedBearWarden_IsAnExtraHeavyBeast_WhosePageNamesTheMarkAndTheUniqueFunctionTier()
    {
        var describer = Shipped(ShippedProvider());
        var warden = new TroopRoleSubject("anduinvale_bear_warden", "anduinvale", HumanRaceId, isHero: false);

        Assert.AreEqual("Extra Heavy Beast", describer.RoleName(warden)!.ToString());
        Assert.AreEqual("Assassin, Unique role", describer.TierMarker(warden)?.ToString(), "an assassin whose culture names beast unique (legendary before 2026-12-03) and no assassin tier");
    }

    [TestMethod]
    public void ShippedTierMarker_ATroopWithNoTierAndNoMark_HasNone()
    {
        var describer = Shipped(ShippedProvider());
        var knight = new TroopRoleSubject("gondor_bel_infantry", "gondor", HumanRaceId, isHero: false);

        Assert.IsTrue(describer.RoleName(knight) != null, "the troop has a role, so a missing marker is the tier's doing");
        Assert.IsNull(describer.TierMarker(knight), "a Gondor light melee infantryman: Gondor names no line and no light tier, and he is not on the assassins list");
    }

    [TestMethod]
    public void ShippedWardLine_AHeavyShieldbearerOfALegendaryHeavyCulture_ShowsTheCappedChance()
    {
        var lines = Strings(Shipped(ShippedProvider()).TraitLines(new TroopRoleSubject("dg_khamul_shadow_guard", "dolguldur", HumanRaceId, isHero: false)));

        CollectionAssert.Contains(lines, "Missile ward: 75% chance to turn a missile with shield in hand", string.Join(" | ", lines));
    }

    [TestMethod]
    public void ShippedSpecialtyLines_Isengard_ReadsAsTheDataSays()
    {
        var lines = Shipped(ShippedProvider()).SpecialtyLines("isengard");

        CollectionAssert.AreEqual(new[]
        {
            "Unique: Berserker",
            "Legendary: Berserker, Pike Infantry, Heavy troops",
            "Rare: Shock Infantry, Spear Infantry, Crossbowman, Beast Rider",
            "Uncommon: Melee Infantry, Light troops, Medium troops, Assassin",
        }, lines.Select(l => l.Text.ToString()).ToArray());
    }
}
