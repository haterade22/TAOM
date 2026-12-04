using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// A variant (#1691) is added to the function row at factor one, before the culture's factor, so a tier multiplies the sum. The ids are invented.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class FunctionVariantResolverTests
{
    private const float Delta = 0.0001f;

    private static TroopRolesConfig Config(params string[] variants)
    {
        var config = new TroopRolesConfig();
        config.Troops["t"] = new TroopRoleRow(TroopRoleWeight.Heavy, TroopRoleFunction.Shieldbearer, variants);
        config.Functions[TroopRoleFunction.Shieldbearer] = Ward(0.4f);
        config.FunctionVariants[TroopRoleFunction.Shieldbearer] = new Dictionary<string, TraitSet>
        {
            ["elite"] = new TraitSet
            {
                MissileWard = new ChanceRow { Chance = 0.1f },
                RallyAura = new RallyAuraRow { Radius = 8, MoralePerSecond = 1.5f, Ceiling = 70 },
            },
            ["spear"] = new TraitSet { Resist = new ResistRow { KnockdownPercent = 10 } },
        };
        return config;
    }

    [TestMethod]
    public void Resolve_AVariant_IsAddedBeforeTheCultureFactor()
    {
        var config = Config("elite");
        var culture = new CultureRow();
        culture.Specialties = new SpecialtyRow(new Dictionary<TroopRoleFunction, TroopRoleTier> { [TroopRoleFunction.Shieldbearer] = TroopRoleTier.Rare },
            new Dictionary<TroopRoleWeight, TroopRoleTier>());
        config.Cultures["c"] = culture;
        config.SpecialtyTiers[TroopRoleTier.Rare] = 1.3f;

        var traits = Resolver(config).Resolve("t", "c", null).Traits;

        Assert.AreEqual(0.65f, traits.MissileWardChance, Delta, "(0.4 + 0.1) x 1.3");
        Assert.AreEqual(1.5f * 1.3f, traits.Rally!.MoralePerSecond, Delta, "the rally is scaled too");
    }

    [TestMethod]
    public void Resolve_TwoVariants_AddUp()
    {
        var traits = Resolver(Config("elite", "spear")).Resolve("t", null, null).Traits;

        Assert.AreEqual(0.5f, traits.MissileWardChance, Delta);
        Assert.AreEqual(10f, traits.ShockResist!.KnockdownPercent, Delta);
        Assert.IsNotNull(traits.Rally);
    }

    [TestMethod]
    public void Resolve_ATroopWithNoVariant_HasTheBareRow()
    {
        var traits = Resolver(Config()).Resolve("t", null, null).Traits;

        Assert.AreEqual(0.4f, traits.MissileWardChance, Delta);
        Assert.IsNull(traits.Rally);
    }

    [TestMethod]
    public void Resolve_AVariantTheFunctionHasNoTableFor_IsIgnored()
    {
        var config = Config("elite");
        config.FunctionVariants.Clear();

        var traits = Resolver(config).Resolve("t", null, null).Traits;

        Assert.AreEqual(0.4f, traits.MissileWardChance, Delta);
    }

    [TestMethod]
    public void ResolveHero_TakesNoVariant()
    {
        var config = Config("elite");
        config.Functions[TroopRoleFunction.Captain] = Ward(0.2f);
        config.FunctionVariants[TroopRoleFunction.Captain] = new Dictionary<string, TraitSet> { ["elite"] = Ward(0.3f) };

        var traits = Resolver(config).ResolveHero("h", null, null, isCommander: false).Traits;

        Assert.AreEqual(0.2f, traits.MissileWardChance, Delta);
    }

    [TestMethod]
    public void HasAnyEffect_IsTrueForEachEffectAlone_AndFalseWithNone()
    {
        Assert.IsFalse(Resolver(Config("elite")).HasAnyEffect);
        Assert.AreEqual(12, EffectRows.Count, "bleed, puncture, sunder, stun, suppress, demoralize, slow, wheels, unsteady, chargeDefence, fearless and reckless");

        foreach (var effect in EffectRows)
        {
            var config = Config("elite");
            var set = new TraitSet();
            effect.SetValue(set, effect.PropertyType == typeof(StunRow)
                ? new StunRow { Chance = 0.1f }
                : effect.PropertyType == typeof(WheelsRow) ? new WheelsRow { Chance = 0.4f }
                : effect.PropertyType == typeof(UnsteadyRow) ? new UnsteadyRow { Chance = 0.2f }
                : effect.PropertyType == typeof(ChargeDefenceRow) ? new ChargeDefenceRow { ArcDegrees = 120f, MaxChargerWeight = 550f }
                : effect.PropertyType == typeof(RecklessRow) ? new RecklessRow { Chance = 0.4f }
                : effect.PropertyType == typeof(bool?) ? (object)true : new StackRow { Step = 5, Cap = 20, Seconds = 4 });
            config.Functions[TroopRoleFunction.Spear] = set;

            Assert.IsTrue(Resolver(config).HasAnyEffect, effect.Name);
        }
    }

    [TestMethod]
    public void HasAnyEffect_IsTrueWhenOnlyAVariantHasTraits()
    {
        var config = Config("elite");
        config.FunctionVariants[TroopRoleFunction.Shieldbearer]["elite"] = new TraitSet { Bleed = new StackRow { Step = 5, Cap = 20, Seconds = 4 } };

        Assert.IsTrue(Resolver(config).HasAnyEffect);
    }
}
