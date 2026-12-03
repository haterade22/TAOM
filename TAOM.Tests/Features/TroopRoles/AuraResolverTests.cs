using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// What the resolver makes of the aura rows of #1652 slice 7: a support troop by override, a culture's scale on a function's aura, an aura baked from a
// static conditional entry, the banner aura of a culture on the profile of every troop of that culture, and the rally trait still resolving as before.
// The ids are invented; the code under test names none.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class AuraResolverTests
{
    private const float Delta = 0.0001f;

    private static AuraRow Row(string kind = "melee", float radius = 8f, float value = 5f, float? growth = null) =>
        new AuraRow { Kind = kind, Radius = radius, Value = value, GrowthPerMinute = growth };

    private static TraitSet Auras(params AuraRow[] rows) => new TraitSet { Auras = rows.ToList() };

    private static TroopRolesConfig Config(TroopRoleFunction function = TroopRoleFunction.Support)
    {
        var config = OneTroop("t", TroopRoleWeight.Light, function);
        config.Cultures["c"] = new CultureRow { Scale = 1f };
        return config;
    }

    private static TroopRoleProfile Resolve(TroopRolesConfig config, in MissionConditions conditions = default, string culture = "c") =>
        Resolver(config).Resolve("t", culture, HumanRaceId, in conditions);

    [TestMethod]
    public void Resolve_ASupportTroopWithAnAuraOverride_IsASourceWithThatAura()
    {
        var config = Config();
        config.TraitOverrides["t"] = Auras(Row("melee", value: 6f), Row("staminaRegen", value: 30f));

        var profile = Resolve(config);

        Assert.AreEqual(TroopRoleFunction.Support, profile.Function);
        Assert.IsTrue(profile.HasRole);
        Assert.IsTrue(profile.Traits.HasAuraSource);
        CollectionAssert.AreEqual(new[] { AuraKind.Melee, AuraKind.StaminaRegen }, profile.Traits.Auras.Select(a => a.Kind).ToArray());
    }

    [TestMethod]
    public void Resolve_ASupportTroopWithNoAuraRow_IsNotASource()
    {
        var profile = Resolve(Config());

        Assert.IsFalse(profile.Traits.HasAuraSource, "the function is a name; the aura is a trait");
    }

    [TestMethod]
    public void Resolve_AFunctionRowsAura_ReachesEveryTroopOfThatFunction_AndNoOther()
    {
        var config = Config(TroopRoleFunction.Shieldbearer);
        config.Troops["other"] = new TroopRoleRow(TroopRoleWeight.Light, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Shieldbearer] = Auras(Row());
        var resolver = Resolver(config);

        Assert.IsTrue(resolver.Resolve("t", "c", HumanRaceId).Traits.HasAuras);
        Assert.IsFalse(resolver.Resolve("other", "c", HumanRaceId).Traits.HasAuras);
    }

    [TestMethod]
    public void Resolve_ACulturesScale_MultipliesTheValueGrowthAndCapOfAFunctionsAura_NotItsRadius()
    {
        var config = Config(TroopRoleFunction.Shieldbearer);
        config.Cultures["c"] = new CultureRow { Scale = 2f };
        config.Functions[TroopRoleFunction.Shieldbearer] = Auras(new AuraRow { Kind = "melee", Radius = 8f, Value = 5f, GrowthPerMinute = 3f, Cap = 20f });

        var aura = Resolve(config).Traits.Auras.Single();

        Assert.AreEqual(10f, aura.Value, Delta);
        Assert.AreEqual(6f, aura.GrowthPerMinute, Delta);
        Assert.AreEqual(40f, aura.Cap, Delta);
        Assert.AreEqual(8f, aura.Radius, Delta);
    }

    [TestMethod]
    public void Resolve_ACulturesScaleOnAnOverridesAura_DoesNotApply_TheOverrideWinsAsItIs()
    {
        var config = Config();
        config.Cultures["c"] = new CultureRow { Scale = 3f };
        config.TraitOverrides["t"] = Auras(Row("melee", value: 5f));

        Assert.AreEqual(5f, Resolve(config).Traits.Auras.Single().Value, Delta);
    }

    [TestMethod]
    public void Resolve_AnOverridesAuras_ReplaceTheFunctionRowsWhole()
    {
        var config = Config();
        config.Functions[TroopRoleFunction.Support] = Auras(Row("melee", value: 5f), Row("charge", value: 5f));
        config.TraitOverrides["t"] = Auras(Row("morale", value: 1f));

        var auras = Resolve(config).Traits.Auras;

        Assert.AreEqual(1, auras.Length);
        Assert.AreEqual(AuraKind.Morale, auras[0].Kind);
    }

    [TestMethod]
    public void Resolve_AWeightRowsAndAFunctionRowsAuras_AreBothKept()
    {
        var config = Config();
        config.Weights[TroopRoleWeight.Light] = Auras(Row("melee", value: 5f));
        config.Functions[TroopRoleFunction.Support] = Auras(Row("charge", value: 5f));

        Assert.AreEqual(2, Resolve(config).Traits.Auras.Length);
    }

    [TestMethod]
    public void Resolve_AStaticConditionalEntryWithAnAura_IsBakedWhileItsConditionHolds()
    {
        var config = Config();
        config.FunctionConditionals[TroopRoleFunction.Support] = new List<ConditionalRow>
        {
            new ConditionalRow(new ConditionWhen { Light = LightCondition.Night }, Auras(Row("morale", value: 1f)), null),
        };
        var night = new MissionConditions(LightCondition.Night, WeatherCondition.Clear, GroundCondition.Plain, false);
        var day = new MissionConditions(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Plain, false);

        Assert.IsTrue(Resolve(config, in night).Traits.HasAuras, "an aura that only a night battle gives");
        Assert.IsFalse(Resolve(config, in day).Traits.HasAuras);
        Assert.IsFalse(Resolve(config).Traits.HasAuras, "and the encyclopedia's neutral conditions show no conditional row");
    }

    // ---- the banner aura on the profile ----

    [TestMethod]
    public void Resolve_ACulturesBannerAura_IsOnTheProfileOfEveryTroopOfThatCulture()
    {
        var config = Config(TroopRoleFunction.Line);
        config.BannerAuras["c"] = AuraBuilder.Build(new[] { Row("morale", value: 1f, growth: 0.5f) });

        var profile = Resolve(config);

        Assert.AreEqual(1, profile.BannerAuras.Length);
        Assert.AreEqual(0.5f, profile.BannerAuras[0].GrowthPerMinute, Delta);
        Assert.IsFalse(profile.Traits.HasAuraSource, "a bearer is a source only while he carries the banner: the profile alone makes none");
    }

    [TestMethod]
    public void Resolve_ATroopWithNoRoleRaceOrOverride_StillCarriesItsCulturesBannerAura()
    {
        var config = new TroopRolesConfig();
        config.BannerAuras["c"] = AuraBuilder.Build(new[] { Row() });

        var profile = Resolver(config).Resolve("unlisted", "c", HumanRaceId);

        Assert.AreNotSame(TroopRoleProfile.None, profile);
        Assert.IsFalse(profile.HasRole);
        Assert.AreEqual(1, profile.BannerAuras.Length);
        Assert.IsTrue(profile.Traits.IsEmpty);
    }

    [TestMethod]
    public void Resolve_ATroopOfACultureWithNoBannerAura_HasNone_AndTheSharedNoneProfileWhereItHadOne()
    {
        var config = new TroopRolesConfig();
        config.BannerAuras["c"] = AuraBuilder.Build(new[] { Row() });

        Assert.AreSame(TroopRoleProfile.None, Resolver(config).Resolve("unlisted", "other", HumanRaceId));
        Assert.AreEqual(0, Resolver(config).Resolve("unlisted", null, HumanRaceId).BannerAuras.Length);
        Assert.AreEqual(0, TroopRoleProfile.None.BannerAuras.Length);
    }

    [TestMethod]
    public void ResolveHero_ACulturesBannerAura_IsOnAHerosProfileToo_HeCanPickAStandardUp()
    {
        var config = new TroopRolesConfig();
        config.BannerAuras["c"] = AuraBuilder.Build(new[] { Row() });

        var profile = Resolver(config).ResolveHero("hero", "c", HumanRaceId, isCommander: false);

        Assert.AreEqual(1, profile.BannerAuras.Length);
    }

    [TestMethod]
    public void Resolve_TheBannerAuraAloneOpensTheFeature()
    {
        var config = new TroopRolesConfig();
        config.BannerAuras["c"] = AuraBuilder.Build(new[] { Row() });

        Assert.IsTrue(Resolver(config).HasAnyRows);
    }

    // ---- the rally trait resolves as before ----

    [TestMethod]
    public void RallyAura_StillResolvesAsATraitOfTheFunction_AndFoldsIntoTheSourceList()
    {
        var config = Config(TroopRoleFunction.Shieldbearer);
        config.Functions[TroopRoleFunction.Shieldbearer] = new TraitSet { RallyAura = new RallyAuraRow { Radius = 8f, MoralePerSecond = 1.5f, Ceiling = 70f } };

        var traits = Resolve(config).Traits;

        Assert.IsTrue(traits.HasRally);
        Assert.AreEqual(8f, traits.Rally!.Radius);
        Assert.AreEqual(1.5f, traits.Rally.MoralePerSecond);
        Assert.AreEqual(70f, traits.Rally.Ceiling);
        Assert.IsTrue(traits.HasAuraSource);
        Assert.IsTrue(traits.SourceAuras.Single().IsRally);
    }

    [TestMethod]
    public void RallyAura_AndAnAuraOnOneTroop_ArePulsedFromOneList()
    {
        var config = Config(TroopRoleFunction.Shieldbearer);
        config.Functions[TroopRoleFunction.Shieldbearer] = new TraitSet { RallyAura = new RallyAuraRow { Radius = 8f, MoralePerSecond = 1.5f, Ceiling = 70f } };
        config.TraitOverrides["t"] = Auras(Row("melee", value: 4f));

        var traits = Resolve(config).Traits;

        Assert.AreEqual(2, traits.SourceAuras.Length);
        Assert.IsTrue(traits.SourceAuras[0].IsRally);
        Assert.AreEqual(AuraKind.Melee, traits.SourceAuras[1].Kind);
    }
}
