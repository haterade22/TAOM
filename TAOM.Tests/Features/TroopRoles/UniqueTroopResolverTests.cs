using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The unique tier through the resolver (#1716): a troop of the uniqueTroops block takes the unique factor for his function and for his assassin mark, which is at
// least the tier his culture gives either; his weight keeps the culture's tier; the other troops of his role keep the culture's; a hero never has one. The ids are invented.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class UniqueTroopResolverTests
{
    private const float Delta = 0.0001f;

    private static SpecialtyRow Specialties(Dictionary<TroopRoleFunction, TroopRoleTier>? functions = null, Dictionary<TroopRoleWeight, TroopRoleTier>? weights = null,
        TroopRoleTier assassin = TroopRoleTier.None) =>
        new SpecialtyRow(functions ?? new Dictionary<TroopRoleFunction, TroopRoleTier>(), weights ?? new Dictionary<TroopRoleWeight, TroopRoleTier>(), assassin);

    /// <summary>Two heavy line troops of culture "c", "hero_of_c" listed and "plain_of_c" not, a line row of a missile ward 0.2 and a heavy row of a knockdown resist of 10.</summary>
    private static TroopRolesConfig TwoLineTroops(CultureRow? culture = null)
    {
        var config = OneTroop("hero_of_c", TroopRoleWeight.Heavy, TroopRoleFunction.Line);
        config.Troops["plain_of_c"] = new TroopRoleRow(TroopRoleWeight.Heavy, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Line] = Ward(0.2f);
        config.Weights[TroopRoleWeight.Heavy] = new TraitSet { Resist = new ResistRow { KnockdownPercent = 10f } };
        config.SpecialtyTiers[TroopRoleTier.Rare] = 1.3f;
        config.SpecialtyTiers[TroopRoleTier.Legendary] = 1.5f;
        config.SpecialtyTiers[TroopRoleTier.Unique] = 1.75f;
        config.Cultures["c"] = culture ?? new CultureRow();
        config.UniqueTroopIds.Add("hero_of_c");
        config.UniqueTroops["c"] = new List<string> { "hero_of_c" };
        return config;
    }

    [TestMethod]
    public void Resolve_AListedTroop_HasTheUniqueTierAndFactorForHisFunction()
    {
        var profile = Resolver(TwoLineTroops()).Resolve("hero_of_c", "c", HumanRaceId);

        Assert.AreEqual(TroopRoleTier.Unique, profile.FunctionTier);
        Assert.AreEqual(0.2f * 1.75f, profile.Traits.MissileWardChance, Delta);
        Assert.AreEqual(TroopRoleTier.None, profile.WeightTier);
    }

    [TestMethod]
    public void Resolve_ASiblingOfTheSameRoleAndCulture_KeepsTheCulturesTier()
    {
        var culture = new CultureRow { Specialties = Specialties(new Dictionary<TroopRoleFunction, TroopRoleTier> { [TroopRoleFunction.Line] = TroopRoleTier.Legendary }) };
        var resolver = Resolver(TwoLineTroops(culture));

        var plain = resolver.Resolve("plain_of_c", "c", HumanRaceId);
        var hero = resolver.Resolve("hero_of_c", "c", HumanRaceId);

        Assert.AreEqual(TroopRoleTier.Legendary, plain.FunctionTier);
        Assert.AreEqual(0.2f * 1.5f, plain.Traits.MissileWardChance, Delta);
        Assert.AreEqual(TroopRoleTier.Unique, hero.FunctionTier, "the higher of the culture's legendary and unique");
        Assert.AreEqual(0.2f * 1.75f, hero.Traits.MissileWardChance, Delta);
    }

    [TestMethod]
    public void Resolve_AListedTroopOfACultureThatNamesTheRoleUnique_IsUniqueOnce_NotScaledTwice()
    {
        var culture = new CultureRow { Specialties = Specialties(new Dictionary<TroopRoleFunction, TroopRoleTier> { [TroopRoleFunction.Line] = TroopRoleTier.Unique }) };

        var profile = Resolver(TwoLineTroops(culture)).Resolve("hero_of_c", "c", HumanRaceId);

        Assert.AreEqual(TroopRoleTier.Unique, profile.FunctionTier);
        Assert.AreEqual(0.2f * 1.75f, profile.Traits.MissileWardChance, Delta);
    }

    [TestMethod]
    public void Resolve_TheWeightKeepsTheCulturesTier_NotTheUniqueOne()
    {
        var culture = new CultureRow { Specialties = Specialties(weights: new Dictionary<TroopRoleWeight, TroopRoleTier> { [TroopRoleWeight.Heavy] = TroopRoleTier.Rare }) };
        var resolver = Resolver(TwoLineTroops(culture));

        var hero = resolver.Resolve("hero_of_c", "c", HumanRaceId);
        var plain = resolver.Resolve("plain_of_c", "c", HumanRaceId);

        Assert.AreEqual(TroopRoleTier.Rare, hero.WeightTier);
        Assert.AreEqual(10f * 1.3f, hero.Traits.ShockResist!.KnockdownPercent, Delta, "the heavy row at the culture's rare 1.3, as for his sibling");
        Assert.AreEqual(plain.Traits.ShockResist!.KnockdownPercent, hero.Traits.ShockResist.KnockdownPercent, Delta);
    }

    [TestMethod]
    public void Resolve_ACultureThatNamesTheRoleUnderFunctions_StillGivesTheListedTroopTheUniqueFactor()
    {
        var culture = new CultureRow();
        culture.Functions[TroopRoleFunction.Line] = 1.2f;
        var resolver = Resolver(TwoLineTroops(culture));

        Assert.AreEqual(0.2f * 1.2f, resolver.Resolve("plain_of_c", "c", HumanRaceId).Traits.MissileWardChance, Delta, "the plain factor still serves the others");
        Assert.AreEqual(0.2f * 1.75f, resolver.Resolve("hero_of_c", "c", HumanRaceId).Traits.MissileWardChance, Delta);
    }

    [TestMethod]
    public void Resolve_TheCulturesScaleStillMultipliesTheUniqueFactor()
    {
        var resolver = Resolver(TwoLineTroops(new CultureRow { Scale = 2f }));

        Assert.AreEqual(0.2f * 2f * 1.75f, resolver.Resolve("hero_of_c", "c", HumanRaceId).Traits.MissileWardChance, Delta);
    }

    [TestMethod]
    public void Resolve_AListedTroopOfACultureWithNoRow_IsStillUnique()
    {
        var config = TwoLineTroops();
        config.Cultures.Clear();

        var profile = Resolver(config).Resolve("hero_of_c", "c", HumanRaceId);

        Assert.AreEqual(TroopRoleTier.Unique, profile.FunctionTier);
        Assert.AreEqual(0.2f * 1.75f, profile.Traits.MissileWardChance, Delta);
    }

    [TestMethod]
    public void Resolve_NoUniqueBlockLoaded_NoTroopIsUnique()
    {
        var config = TwoLineTroops();
        config.SpecialtyTiers.Remove(TroopRoleTier.Unique);
        config.UniqueTroopIds.Clear();
        config.UniqueTroops.Clear();

        var profile = Resolver(config).Resolve("hero_of_c", "c", HumanRaceId);

        Assert.AreEqual(TroopRoleTier.None, profile.FunctionTier);
        Assert.AreEqual(0.2f, profile.Traits.MissileWardChance, Delta);
    }

    private static TroopRolesConfig MarkedBowmen(CultureRow culture)
    {
        var config = OneTroop("hero_of_c", TroopRoleWeight.Medium, TroopRoleFunction.Bowman);
        config.Troops["plain_of_c"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Bowman);
        config.AssassinTraits = new TraitSet { Might = new MightRow { MeleePercent = 15f, MissilePercent = 15f } };
        config.Assassins.Add("hero_of_c");
        config.Assassins.Add("plain_of_c");
        config.SpecialtyTiers[TroopRoleTier.Rare] = 1.3f;
        config.SpecialtyTiers[TroopRoleTier.Legendary] = 1.5f;
        config.SpecialtyTiers[TroopRoleTier.Unique] = 1.75f;
        config.Cultures["c"] = culture;
        config.UniqueTroopIds.Add("hero_of_c");
        return config;
    }

    [TestMethod]
    public void Resolve_AListedAssassin_HasTheMarkAtTheUniqueFactor_AndHisMarkTierIsUnique()
    {
        var culture = new CultureRow { Specialties = Specialties(assassin: TroopRoleTier.Rare) };
        var resolver = Resolver(MarkedBowmen(culture));

        var hero = resolver.Resolve("hero_of_c", "c", HumanRaceId);
        var plain = resolver.Resolve("plain_of_c", "c", HumanRaceId);

        Assert.IsTrue(hero.IsAssassin);
        Assert.AreEqual(TroopRoleTier.Unique, hero.AssassinTier);
        Assert.AreEqual(15f * 1.75f, hero.Traits.Might!.MeleePercent, Delta);
        Assert.AreEqual(TroopRoleTier.Rare, plain.AssassinTier);
        Assert.AreEqual(15f * 1.3f, plain.Traits.Might!.MeleePercent, Delta);
    }

    [TestMethod]
    public void Resolve_AListedAssassinOfACultureThatNamesNoMarkTier_TakesTheUniqueFactor_AndAnUnmarkedTroopHasNoMarkTier()
    {
        var config = MarkedBowmen(new CultureRow());
        config.Assassins.Remove("plain_of_c");
        var resolver = Resolver(config);

        Assert.AreEqual(15f * 1.75f, resolver.Resolve("hero_of_c", "c", HumanRaceId).Traits.Might!.MeleePercent, Delta);
        Assert.AreEqual(TroopRoleTier.None, resolver.Resolve("plain_of_c", "c", HumanRaceId).AssassinTier);
    }

    [TestMethod]
    public void Resolve_AUniqueCulturesMark_AppliesToItsAssassins_NotOnTheListToo()
    {
        var culture = new CultureRow { Specialties = Specialties(assassin: TroopRoleTier.Unique) };
        var config = MarkedBowmen(culture);
        config.UniqueTroopIds.Clear();

        var profile = Resolver(config).Resolve("plain_of_c", "c", HumanRaceId);

        Assert.AreEqual(TroopRoleTier.Unique, profile.AssassinTier);
        Assert.AreEqual(15f * 1.75f, profile.Traits.Might!.MeleePercent, Delta);
    }

    [TestMethod]
    public void Resolve_AnAssassinWithNoRole_StillCarriesHisCulturesMarkTier()
    {
        var culture = new CultureRow { Specialties = Specialties(assassin: TroopRoleTier.Rare) };
        var config = MarkedBowmen(culture);
        config.Troops.Remove("plain_of_c");

        var profile = Resolver(config).Resolve("plain_of_c", "c", HumanRaceId);

        Assert.IsFalse(profile.HasRole);
        Assert.IsTrue(profile.IsAssassin);
        Assert.AreEqual(TroopRoleTier.Rare, profile.AssassinTier);
        Assert.AreEqual(15f * 1.3f, profile.Traits.Might!.MeleePercent, Delta);
    }

    [TestMethod]
    public void ResolveHero_NeverHasATier_EvenWhenHisIdIsListed()
    {
        var config = TwoLineTroops();
        config.UniqueTroopIds.Add("some_hero");
        config.Functions[TroopRoleFunction.Captain] = Ward(0.3f);

        var profile = Resolver(config).ResolveHero("some_hero", "c", HumanRaceId, isCommander: false);

        Assert.AreEqual(TroopRoleTier.None, profile.FunctionTier);
        Assert.AreEqual(0.3f, profile.Traits.MissileWardChance, Delta);
    }

    [TestMethod]
    public void UniqueTroopsOf_ListsTheCulturesIdsWithTheirFunctions_InFileOrder_AndSkipsAnIdWithNoRow()
    {
        var config = TwoLineTroops();
        config.UniqueTroops["c"] = new List<string> { "hero_of_c", "ghost", "plain_of_c" };
        var resolver = Resolver(config);

        var found = resolver.UniqueTroopsOf("c");

        CollectionAssert.AreEqual(new[] { "hero_of_c", "plain_of_c" }, new List<string> { found[0].Id, found[1].Id });
        Assert.AreEqual(2, found.Count);
        Assert.AreEqual(TroopRoleFunction.Line, found[0].Function);
        Assert.AreEqual(0, resolver.UniqueTroopsOf("other").Count);
        Assert.AreEqual(0, resolver.UniqueTroopsOf(null).Count);
    }
}
