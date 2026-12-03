using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// Culture specialties through the resolver (#1670 slice 1a): a tier's factor replaces the culture's function or weight factor for that role
// and still multiplies the culture's scale; race rows, conditional entries and overrides stay unscaled; the profile carries the tier of its
// function and of its weight; a hero has none. The ids are invented.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SpecialtyResolverTests
{
    private const float Delta = 0.0001f;

    private static MissionConditions Night() => new MissionConditions(LightCondition.Night, WeatherCondition.Clear, GroundCondition.Plain, false);

    private static SpecialtyRow Specialties(Dictionary<TroopRoleFunction, TroopRoleTier>? functions = null, Dictionary<TroopRoleWeight, TroopRoleTier>? weights = null) =>
        new SpecialtyRow(functions ?? new Dictionary<TroopRoleFunction, TroopRoleTier>(), weights ?? new Dictionary<TroopRoleWeight, TroopRoleTier>());

    private static TroopRolesConfig HeavyLine(CultureRow culture)
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Line);
        config.Weights[TroopRoleWeight.Heavy] = Ward(0.1f);
        config.Functions[TroopRoleFunction.Line] = Ward(0.15f);
        config.SpecialtyTiers[TroopRoleTier.Rare] = 1.3f;
        config.SpecialtyTiers[TroopRoleTier.Legendary] = 1.5f;
        config.Cultures["c"] = culture;
        return config;
    }

    [TestMethod]
    public void Resolve_AFunctionSpecialty_ScalesTheFunctionRowByItsTierAndTheCulturesScale()
    {
        var culture = new CultureRow { Scale = 2f, Specialties = Specialties(new Dictionary<TroopRoleFunction, TroopRoleTier> { [TroopRoleFunction.Line] = TroopRoleTier.Legendary }) };

        var traits = Resolver(HeavyLine(culture)).Resolve("t", "c", null).Traits;

        Assert.AreEqual(2f * 0.1f + 2f * 1.5f * 0.15f, traits.MissileWardChance, Delta, "the weight row by the scale alone, the line row by the scale and the legendary factor");
    }

    [TestMethod]
    public void Resolve_AWeightSpecialty_ScalesTheWeightRowByItsTier()
    {
        var culture = new CultureRow { Specialties = Specialties(weights: new Dictionary<TroopRoleWeight, TroopRoleTier> { [TroopRoleWeight.Heavy] = TroopRoleTier.Rare }) };

        var traits = Resolver(HeavyLine(culture)).Resolve("t", "c", null).Traits;

        Assert.AreEqual(1.3f * 0.1f + 0.15f, traits.MissileWardChance, Delta);
    }

    [TestMethod]
    public void Resolve_ATierFactor_ReplacesTheCulturesOwnFactorForThatRole()
    {
        var culture = new CultureRow { Specialties = Specialties(new Dictionary<TroopRoleFunction, TroopRoleTier> { [TroopRoleFunction.Line] = TroopRoleTier.Rare },
            new Dictionary<TroopRoleWeight, TroopRoleTier> { [TroopRoleWeight.Heavy] = TroopRoleTier.Legendary }) };
        culture.Functions[TroopRoleFunction.Line] = 2f;
        culture.Weights[TroopRoleWeight.Heavy] = 2f;

        var traits = Resolver(HeavyLine(culture)).Resolve("t", "c", null).Traits;

        Assert.AreEqual(1.5f * 0.1f + 1.3f * 0.15f, traits.MissileWardChance, Delta, "the loader refuses a row that names both; the tier wins, it is never multiplied by the old factor");
    }

    [TestMethod]
    public void Resolve_NoSpecialtyForTheRole_TheCulturesOwnFactorStillApplies()
    {
        var culture = new CultureRow { Specialties = Specialties(new Dictionary<TroopRoleFunction, TroopRoleTier> { [TroopRoleFunction.Shock] = TroopRoleTier.Legendary }) };
        culture.Functions[TroopRoleFunction.Line] = 1.2f;

        var profile = Resolver(HeavyLine(culture)).Resolve("t", "c", null);

        Assert.AreEqual(0.1f + 1.2f * 0.15f, profile.Traits.MissileWardChance, Delta);
        Assert.AreEqual(TroopRoleTier.None, profile.FunctionTier);
        Assert.AreEqual(TroopRoleTier.None, profile.WeightTier);
    }

    [TestMethod]
    public void Resolve_ATierWithNoFactorInTheData_ScalesByOne()
    {
        var config = HeavyLine(new CultureRow { Specialties = Specialties(new Dictionary<TroopRoleFunction, TroopRoleTier> { [TroopRoleFunction.Line] = TroopRoleTier.Legendary }) });
        config.SpecialtyTiers.Remove(TroopRoleTier.Legendary);

        var profile = Resolver(config).Resolve("t", "c", null);

        Assert.AreEqual(0.25f, profile.Traits.MissileWardChance, Delta, "the loader never lets this happen; a config built by hand gets no factor, not a crash");
        Assert.AreEqual(TroopRoleTier.Legendary, profile.FunctionTier);
    }

    [TestMethod]
    public void Resolve_TheProfile_CarriesTheTierOfItsFunctionAndOfItsWeight()
    {
        var culture = new CultureRow { Specialties = Specialties(new Dictionary<TroopRoleFunction, TroopRoleTier> { [TroopRoleFunction.Line] = TroopRoleTier.Legendary },
            new Dictionary<TroopRoleWeight, TroopRoleTier> { [TroopRoleWeight.Heavy] = TroopRoleTier.Rare }) };
        var resolver = Resolver(HeavyLine(culture));

        var profile = resolver.Resolve("t", "c", null);
        var otherCulture = resolver.Resolve("t", "other", null);

        Assert.AreEqual(TroopRoleTier.Legendary, profile.FunctionTier);
        Assert.AreEqual(TroopRoleTier.Rare, profile.WeightTier);
        Assert.AreEqual(TroopRoleTier.None, otherCulture.FunctionTier, "a specialty is the culture's own");
        Assert.AreEqual(TroopRoleTier.None, otherCulture.WeightTier);
        Assert.AreEqual(TroopRoleTier.None, TroopRoleProfile.None.FunctionTier);
        Assert.AreEqual(TroopRoleTier.None, TroopRoleProfile.None.WeightTier);
    }

    [TestMethod]
    public void Resolve_ATroopWithNoRole_HasNoTierThoughItsCultureHasSpecialties()
    {
        var config = HeavyLine(new CultureRow { Specialties = Specialties(new Dictionary<TroopRoleFunction, TroopRoleTier> { [TroopRoleFunction.Line] = TroopRoleTier.Legendary }) });
        config.TraitOverrides["roleless"] = Ward(0.4f);

        var profile = Resolver(config).Resolve("roleless", "c", null);

        Assert.IsFalse(profile.HasRole);
        Assert.AreEqual(TroopRoleTier.None, profile.FunctionTier);
        Assert.AreEqual(0.4f, profile.Traits.MissileWardChance, Delta);
    }

    [TestMethod]
    public void Resolve_ASpecialty_DoesNotScaleTheRaceRowTheConditionalEntriesOrTheOverride()
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Shieldbearer);
        config.Functions[TroopRoleFunction.Shieldbearer] = new TraitSet { Might = new MightRow { MeleePercent = 10f } };
        config.SpecialtyTiers[TroopRoleTier.Legendary] = 1.5f;
        config.Cultures["c"] = new CultureRow { Specialties = Specialties(new Dictionary<TroopRoleFunction, TroopRoleTier> { [TroopRoleFunction.Shieldbearer] = TroopRoleTier.Legendary }) };
        config.Races["troll"] = Ward(0.2f);
        var night = new ConditionalRow(new ConditionWhen { Light = LightCondition.Night }, new TraitSet { Might = new MightRow { MeleePercent = 10f } }, null);
        config.FunctionConditionals[TroopRoleFunction.Shieldbearer] = new List<ConditionalRow> { night };
        config.CultureConditionals["c"] = new List<ConditionalRow> { night };
        config.TraitOverrides["t"] = new TraitSet { ArmorPiercing = new ShareRow { Share = 0.4f } };

        var traits = Resolver(config, ("troll", TrollRaceId)).Resolve("t", "c", TrollRaceId, Night()).Traits;

        Assert.AreEqual(1.5f * 10f + 10f + 10f, traits.Might!.MeleePercent, Delta, "the shieldbearer row scales (15), the two night entries add 10 each");
        Assert.AreEqual(0.2f, traits.MissileWardChance, Delta, "the race row is not scaled");
        Assert.AreEqual(0.4f, traits.ArmorPiercingShare, Delta, "the override is not scaled");
    }

    [TestMethod]
    public void ResolveHero_HasNoTier_AndNoTierFactor()
    {
        var config = new TroopRolesConfig();
        config.Functions[TroopRoleFunction.Captain] = Ward(0.2f);
        config.SpecialtyTiers[TroopRoleTier.Legendary] = 1.5f;
        config.Cultures["c"] = new CultureRow { Specialties = Specialties(new Dictionary<TroopRoleFunction, TroopRoleTier> { [TroopRoleFunction.Captain] = TroopRoleTier.Legendary },
            new Dictionary<TroopRoleWeight, TroopRoleTier> { [TroopRoleWeight.Medium] = TroopRoleTier.Legendary }) };

        var profile = Resolver(config).ResolveHero("lord", "c", null, isCommander: false);

        Assert.AreEqual(0.2f, profile.Traits.MissileWardChance, Delta, "the loader refuses a hero function in specialties; a config built by hand still gives a hero none");
        Assert.AreEqual(TroopRoleTier.None, profile.FunctionTier);
        Assert.AreEqual(TroopRoleTier.None, profile.WeightTier);
    }

    [TestMethod]
    public void SpecialtiesOf_ACultureWithSpecialties_ReturnsItsRoleToTierMap()
    {
        var specialties = Specialties(new Dictionary<TroopRoleFunction, TroopRoleTier> { [TroopRoleFunction.Line] = TroopRoleTier.Legendary },
            new Dictionary<TroopRoleWeight, TroopRoleTier> { [TroopRoleWeight.Heavy] = TroopRoleTier.Rare });

        var found = Resolver(HeavyLine(new CultureRow { Specialties = specialties })).SpecialtiesOf("c");

        Assert.AreEqual(TroopRoleTier.Legendary, found.Functions[TroopRoleFunction.Line]);
        Assert.AreEqual(TroopRoleTier.Rare, found.Weights[TroopRoleWeight.Heavy]);
    }

    [TestMethod]
    public void SpecialtiesOf_AnUnknownCultureANullCultureOrACultureWithNone_ReturnsTheEmptyMap()
    {
        var resolver = Resolver(HeavyLine(new CultureRow()));

        Assert.IsTrue(resolver.SpecialtiesOf("c").IsEmpty);
        Assert.IsTrue(resolver.SpecialtiesOf("unknown").IsEmpty);
        Assert.IsTrue(resolver.SpecialtiesOf(null).IsEmpty);
        Assert.AreSame(SpecialtyRow.Empty, resolver.SpecialtiesOf(null));
    }
}
