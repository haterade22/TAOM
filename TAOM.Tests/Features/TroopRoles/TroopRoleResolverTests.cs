using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// A troop's traits: the weight row plus the function row, scaled by the culture row, plus the race row, with the
// troop's own override last. The ids in these tests are invented; the code under test names none.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class TroopRoleResolverTests
{
    private const float Delta = 0.0001f;

    private static ulong Bit(WeaponClass weaponClass) => 1UL << (int)weaponClass;

    [TestMethod]
    public void Resolve_WeightPlusFunction_AddsPercents()
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Line);
        config.Weights[TroopRoleWeight.Heavy] = new TraitSet
        {
            MissileWard = new ChanceRow { Chance = 0.1f },
            ArmorPiercing = new ShareRow { Share = 0.05f },
            BonusVs = new BonusVsRow { MountedPercent = 10, Races = new Dictionary<string, float> { ["troll"] = 5 } },
        };
        config.Functions[TroopRoleFunction.Line] = new TraitSet
        {
            MissileWard = new ChanceRow { Chance = 0.15f },
            ArmorPiercing = new ShareRow { Share = 0.1f },
            BonusVs = new BonusVsRow { MountedPercent = 30, Races = new Dictionary<string, float> { ["troll"] = 30 } },
        };

        var traits = Resolver(config, ("troll", TrollRaceId)).Resolve("t", null, HumanRaceId).Traits;

        Assert.AreEqual(0.25f, traits.MissileWardChance, Delta);
        Assert.AreEqual(0.15f, traits.ArmorPiercingShare, Delta);
        Assert.AreEqual(40f, traits.BonusVs!.MountedPercent, Delta);
        Assert.AreEqual(35f, traits.BonusVs.RacePercents[TrollRaceId], Delta);
    }

    [TestMethod]
    public void Resolve_ChargeFromBothRows_AddsStrengthAndTakesTheFunctionRowsSpeeds()
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Shock);
        config.Weights[TroopRoleWeight.Heavy] = Charge(10, 0.1f, minSpeed: 1f, fullSpeed: 2f);
        config.Functions[TroopRoleFunction.Shock] = Charge(25, 0.15f, minSpeed: 3f, fullSpeed: 6f);

        var charge = Resolver(config).Resolve("t", null, null).Traits.Charge!;

        Assert.AreEqual(35f, charge.DamagePercent, Delta);
        Assert.AreEqual(0.25f, charge.KnockdownChance, Delta);
        Assert.AreEqual(3f, charge.MinSpeed, Delta);
        Assert.AreEqual(6f, charge.FullSpeed, Delta);
    }

    [TestMethod]
    public void Resolve_ChargeFromTheWeightRowOnly_KeepsItsSpeeds()
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Line);
        config.Weights[TroopRoleWeight.Heavy] = Charge(10, 0.1f, minSpeed: 1f, fullSpeed: 2f);

        var charge = Resolver(config).Resolve("t", null, null).Traits.Charge!;

        Assert.AreEqual(1f, charge.MinSpeed, Delta);
        Assert.AreEqual(2f, charge.FullSpeed, Delta);
    }

    [TestMethod]
    public void Resolve_StaminaFromBothRows_Multiplies()
    {
        var config = OneTroop("t", TroopRoleWeight.Light, TroopRoleFunction.Skirmisher);
        config.Weights[TroopRoleWeight.Light] = new TraitSet { Stamina = new StaminaRow { Pool = 1.5f, Regen = 1.2f } };
        config.Functions[TroopRoleFunction.Skirmisher] = new TraitSet { Stamina = new StaminaRow { Pool = 2f, Regen = 0.5f } };

        var stamina = Resolver(config).Resolve("t", null, null).Traits.Stamina!;

        Assert.AreEqual(3f, stamina.Pool, Delta);
        Assert.AreEqual(0.6f, stamina.Regen, Delta);
    }

    [TestMethod]
    public void Resolve_RallyAuraInBothRows_TheLargerRateWins()
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Shieldbearer);
        config.Weights[TroopRoleWeight.Heavy] = new TraitSet { RallyAura = new RallyAuraRow { Radius = 20, MoralePerSecond = 3f, Ceiling = 90 } };
        config.Functions[TroopRoleFunction.Shieldbearer] = new TraitSet { RallyAura = new RallyAuraRow { Radius = 8, MoralePerSecond = 1.5f, Ceiling = 70 } };

        var rally = Resolver(config).Resolve("t", null, null).Traits.Rally!;

        Assert.AreEqual(3f, rally.MoralePerSecond, Delta);
        Assert.AreEqual(20f, rally.Radius, Delta);
        Assert.AreEqual(90f, rally.Ceiling, Delta);
    }

    [TestMethod]
    public void Resolve_CultureScale_MultipliesOnlyStrengthValues()
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Shieldbearer);
        config.Weights[TroopRoleWeight.Heavy] = new TraitSet
        {
            MissileWard = new ChanceRow { Chance = 0.1f },
            Stamina = new StaminaRow { Pool = 0.9f, Regen = 0.9f },
        };
        var shield = Charge(40, 0.3f);
        shield.MissileWard = new ChanceRow { Chance = 0.2f };
        shield.RallyAura = new RallyAuraRow { Radius = 8, MoralePerSecond = 1.5f, Ceiling = 70 };
        shield.WeakTo = new List<WeakToRow> { ThrustWeakness(50, "OneHandedPolearm") };
        shield.Stamina = new StaminaRow { Pool = 1.2f, Regen = 1f };
        config.Functions[TroopRoleFunction.Shieldbearer] = shield;
        config.Cultures["c"] = new CultureRow { Scale = 2f };
        config.Cultures["c"].Functions[TroopRoleFunction.Shieldbearer] = 1.5f;
        config.Cultures["c"].Weights[TroopRoleWeight.Heavy] = 0.5f;

        var traits = Resolver(config).Resolve("t", "c", null).Traits;

        Assert.AreEqual(2f * 0.5f * 0.1f + 2f * 1.5f * 0.2f, traits.MissileWardChance, Delta, "weight row by its multiplier, function row by its own");
        Assert.AreEqual(120f, traits.Charge!.DamagePercent, Delta);
        Assert.AreEqual(0.9f, traits.Charge.KnockdownChance, Delta);
        Assert.AreEqual(3f, traits.Charge.MinSpeed, Delta, "speeds are not scaled");
        Assert.AreEqual(6f, traits.Charge.FullSpeed, Delta);
        Assert.AreEqual(4.5f, traits.Rally!.MoralePerSecond, Delta);
        Assert.AreEqual(8f, traits.Rally.Radius, Delta, "radius is not scaled");
        Assert.AreEqual(70f, traits.Rally.Ceiling, Delta, "ceiling is not scaled");
        Assert.AreEqual(50f, traits.WeakTo[0].Percent, Delta, "a weakness is not a strength value");
        Assert.AreEqual(0.9f * (1f + 0.2f * 3f), traits.Stamina!.Pool, Delta, "the function's bonus is scaled by its factor (2 x 1.5), the weight's penalty is not");
        Assert.AreEqual(0.9f, traits.Stamina.Regen, Delta);
    }

    private static TroopRolesConfig StaminaConfig(TroopRoleWeight weight, TroopRoleFunction function, float poolOfWeight, float regenOfWeight, TroopRoleTier weightTier,
        TroopRoleTier functionTier = TroopRoleTier.None, float poolOfFunction = 1f)
    {
        var config = OneTroop("t", weight, function);
        config.SpecialtyTiers[TroopRoleTier.Rare] = 1.3f;
        config.SpecialtyTiers[TroopRoleTier.Legendary] = 1.5f;
        config.Weights[weight] = new TraitSet { Stamina = new StaminaRow { Pool = poolOfWeight, Regen = regenOfWeight } };
        if (poolOfFunction != 1f)
            config.Functions[function] = new TraitSet { Stamina = new StaminaRow { Pool = poolOfFunction, Regen = 1f } };
        var weights = new Dictionary<TroopRoleWeight, TroopRoleTier>();
        if (weightTier != TroopRoleTier.None)
            weights[weight] = weightTier;
        var functions = new Dictionary<TroopRoleFunction, TroopRoleTier>();
        if (functionTier != TroopRoleTier.None)
            functions[function] = functionTier;
        config.Cultures["c"] = new CultureRow { Specialties = new SpecialtyRow(functions, weights, TroopRoleTier.None) };
        return config;
    }

    [TestMethod]
    public void Resolve_ATierOnALightWeight_ScalesTheStaminaBonusOnly()
    {
        var config = StaminaConfig(TroopRoleWeight.Light, TroopRoleFunction.Line, 1.15f, 1.25f, TroopRoleTier.Rare);

        var stamina = Resolver(config).Resolve("t", "c", null).Traits.Stamina!;

        Assert.AreEqual(1f + 0.15f * 1.3f, stamina.Pool, Delta);
        Assert.AreEqual(1f + 0.25f * 1.3f, stamina.Regen, Delta);
    }

    [TestMethod]
    public void Resolve_ATierOnAHeavyWeight_KeepsTheStaminaPenalty()
    {
        var config = StaminaConfig(TroopRoleWeight.Heavy, TroopRoleFunction.Line, 0.9f, 0.9f, TroopRoleTier.Legendary);

        var stamina = Resolver(config).Resolve("t", "c", null).Traits.Stamina!;

        Assert.AreEqual(0.9f, stamina.Pool, Delta);
        Assert.AreEqual(0.9f, stamina.Regen, Delta);
    }

    [TestMethod]
    public void Resolve_NoTier_LeavesTheStaminaAsTheRowsGive()
    {
        var config = StaminaConfig(TroopRoleWeight.Light, TroopRoleFunction.Line, 1.15f, 1.25f, TroopRoleTier.None);

        var stamina = Resolver(config).Resolve("t", "c", null).Traits.Stamina!;

        Assert.AreEqual(1.15f, stamina.Pool, Delta);
        Assert.AreEqual(1.25f, stamina.Regen, Delta);
    }

    [TestMethod]
    public void Resolve_ATierOnAFunctionWithAStaminaRow_ScalesThatRowByTheFunctionsOwnFactor()
    {
        var config = StaminaConfig(TroopRoleWeight.Medium, TroopRoleFunction.Berserker, 1f, 1f, TroopRoleTier.None, TroopRoleTier.Legendary, poolOfFunction: 1.2f);

        var stamina = Resolver(config).Resolve("t", "c", null).Traits.Stamina!;

        Assert.AreEqual(1f + 0.2f * 1.5f, stamina.Pool, Delta);
    }

    [TestMethod]
    public void Resolve_AFunctionStaminaPenalty_IsNotScaledByATier()
    {
        var config = StaminaConfig(TroopRoleWeight.Medium, TroopRoleFunction.Berserker, 1f, 1f, TroopRoleTier.None, TroopRoleTier.Legendary, poolOfFunction: 0.8f);

        var stamina = Resolver(config).Resolve("t", "c", null).Traits.Stamina!;

        Assert.AreEqual(0.8f, stamina.Pool, Delta);
    }

    [TestMethod]
    public void Resolve_CultureWithNoRowForTheTroop_LeavesTheTraitsAlone()
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Line] = Ward(0.15f);
        config.Cultures["c"] = new CultureRow { Scale = 3f };

        Assert.AreEqual(0.15f, Resolver(config).Resolve("t", "other", null).Traits.MissileWardChance, Delta);
    }

    [TestMethod]
    public void Resolve_RaceBonusVsNames_BecomeRaceIds_AndAnUnknownNameIsDropped()
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Spear);
        config.Functions[TroopRoleFunction.Spear] = new TraitSet
        {
            BonusVs = new BonusVsRow { Races = new Dictionary<string, float> { ["troll"] = 30, ["unheard_of"] = 99 } },
        };

        var bonus = Resolver(config, ("troll", TrollRaceId)).Resolve("t", null, null).Traits.BonusVs!;

        CollectionAssert.AreEquivalent(new[] { TrollRaceId }, new List<int>(bonus.RacePercents.Keys));
        Assert.AreEqual(30f, bonus.RacePercents[TrollRaceId], Delta);
    }

    [TestMethod]
    public void Resolve_OverrideTrait_Replaces()
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Shock);
        config.Weights[TroopRoleWeight.Heavy] = Ward(0.1f);
        config.Functions[TroopRoleFunction.Shock] = Charge(25, 0.15f);
        config.TraitOverrides["t"] = Ward(0.6f);

        var traits = Resolver(config).Resolve("t", null, null).Traits;

        Assert.AreEqual(0.6f, traits.MissileWardChance, Delta, "the override replaces the whole trait, it does not add");
        Assert.AreEqual(25f, traits.Charge!.DamagePercent, Delta, "a trait the override does not name is kept");
    }

    [TestMethod]
    public void Resolve_OverrideWithAnEmptyWeakToList_ClearsIt()
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Line] = new TraitSet { WeakTo = new List<WeakToRow> { ThrustWeakness(50, "OneHandedPolearm") } };
        config.TraitOverrides["t"] = new TraitSet { WeakTo = new List<WeakToRow>() };

        Assert.AreEqual(0, Resolver(config).Resolve("t", null, null).Traits.WeakTo.Length);
    }

    [TestMethod]
    public void Resolve_OverrideForATroopWithNoRole_GivesItsTraitsAndNoRole()
    {
        var config = new TroopRolesConfig();
        config.TraitOverrides["t"] = Ward(0.4f);

        var profile = Resolver(config).Resolve("t", null, null);

        Assert.IsFalse(profile.HasRole);
        Assert.AreEqual(0.4f, profile.Traits.MissileWardChance, Delta);
    }

    [TestMethod]
    public void Resolve_RaceRow_AddsWeakTo_ForATroopWithNoRole()
    {
        var config = new TroopRolesConfig();
        config.Races["troll"] = new TraitSet
        {
            WeakTo = new List<WeakToRow> { ThrustWeakness(50, "OneHandedPolearm", "TwoHandedPolearm") },
        };

        var profile = Resolver(config, ("troll", TrollRaceId)).Resolve("troll_brute", "any", TrollRaceId);

        Assert.IsFalse(profile.HasRole);
        Assert.AreEqual(1, profile.Traits.WeakTo.Length);
        Assert.AreEqual(Bit(WeaponClass.OneHandedPolearm) | Bit(WeaponClass.TwoHandedPolearm), profile.Traits.WeakTo[0].WeaponClassMask);
        Assert.IsTrue(profile.Traits.WeakTo[0].ThrustOnly);
        Assert.AreEqual(50f, profile.Traits.WeakTo[0].Percent, Delta);
        Assert.IsTrue(profile.Traits.HasVictimTraits);
        Assert.IsFalse(profile.Traits.HasAttackerTraits);
    }

    [TestMethod]
    public void Resolve_RaceRow_ConcatenatesItsWeakToAfterTheRoleRows()
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Line] = new TraitSet { WeakTo = new List<WeakToRow> { ThrustWeakness(10, "Mace") } };
        config.Races["troll"] = new TraitSet { WeakTo = new List<WeakToRow> { ThrustWeakness(50, "Pick") } };

        var profile = Resolver(config, ("troll", TrollRaceId)).Resolve("t", null, TrollRaceId);

        Assert.IsTrue(profile.HasRole);
        Assert.AreEqual(2, profile.Traits.WeakTo.Length);
        Assert.AreEqual(Bit(WeaponClass.Mace), profile.Traits.WeakTo[0].WeaponClassMask);
        Assert.AreEqual(Bit(WeaponClass.Pick), profile.Traits.WeakTo[1].WeaponClassMask);
    }

    [TestMethod]
    public void Resolve_RaceRowNotScaledByCulture()
    {
        var config = new TroopRolesConfig();
        config.Races["troll"] = new TraitSet { BonusVs = new BonusVsRow { MountedPercent = 20 } };
        config.Cultures["c"] = new CultureRow { Scale = 3f };

        var bonus = Resolver(config, ("troll", TrollRaceId)).Resolve("t", "c", TrollRaceId).Traits.BonusVs!;

        Assert.AreEqual(20f, bonus.MountedPercent, Delta);
    }

    [TestMethod]
    public void Resolve_RaceRow_DoesNotTouchATroopOfAnotherRace()
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Line] = Ward(0.15f);
        config.Races["troll"] = new TraitSet { WeakTo = new List<WeakToRow> { ThrustWeakness(50, "Pick") } };

        var profile = Resolver(config, ("troll", TrollRaceId)).Resolve("t", null, HumanRaceId);

        Assert.AreEqual(0, profile.Traits.WeakTo.Length);
        Assert.AreEqual(0.15f, profile.Traits.MissileWardChance, Delta);
    }

    [TestMethod]
    public void Resolve_NoRow_ReturnsSharedNone()
    {
        var config = OneTroop("known", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        var sut = Resolver(config);

        Assert.AreSame(TroopRoleProfile.None, sut.Resolve("unknown", "c", HumanRaceId));
        Assert.AreSame(TroopRoleProfile.None, sut.Resolve(null, null, null));
        Assert.IsFalse(TroopRoleProfile.None.HasRole);
        Assert.AreSame(TroopTraits.None, TroopRoleProfile.None.Traits);
    }

    [TestMethod]
    public void Resolve_RowWithNoTraits_HasTheRoleAndTheSharedNoTraits()
    {
        var profile = Resolver(OneTroop("t", TroopRoleWeight.Light, TroopRoleFunction.Bowman)).Resolve("t", null, null);

        Assert.IsTrue(profile.HasRole);
        Assert.AreEqual(TroopRoleWeight.Light, profile.Weight);
        Assert.AreEqual(TroopRoleFunction.Bowman, profile.Function);
        Assert.AreSame(TroopTraits.None, profile.Traits);
        Assert.IsFalse(profile.Traits.HasAttackerTraits);
        Assert.IsFalse(profile.Traits.HasVictimTraits);
        Assert.IsFalse(profile.Traits.HasRally);
        Assert.IsFalse(profile.Traits.HasStamina);
    }

    [TestMethod]
    public void Resolve_Flags_FollowTheTraitsPresent()
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Shieldbearer);
        config.Functions[TroopRoleFunction.Shieldbearer] = new TraitSet
        {
            RallyAura = new RallyAuraRow { Radius = 8, MoralePerSecond = 1.5f, Ceiling = 70 },
            Stamina = new StaminaRow { Pool = 1.1f, Regen = 1f },
            ArmorPiercing = new ShareRow { Share = 0.2f },
        };

        var traits = Resolver(config).Resolve("t", null, null).Traits;

        Assert.IsTrue(traits.HasRally);
        Assert.IsTrue(traits.HasStamina);
        Assert.IsTrue(traits.HasAttackerTraits, "armour piercing is an attacker trait");
        Assert.IsFalse(traits.HasVictimTraits);
    }

    [TestMethod]
    public void Resolve_ClampsChanceAndShare()
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Berserker);
        var weight = Ward(0.8f);
        weight.ArmorPiercing = new ShareRow { Share = 0.7f };
        weight.ChargeImpact = new ChargeImpactRow { MinSpeed = 1, FullSpeed = 2, DamagePercent = 5, KnockdownChance = 0.8f };
        config.Weights[TroopRoleWeight.Heavy] = weight;
        var function = Ward(0.5f);
        function.ArmorPiercing = new ShareRow { Share = 0.6f };
        function.ChargeImpact = new ChargeImpactRow { MinSpeed = 1, FullSpeed = 2, DamagePercent = 5, KnockdownChance = 0.5f };
        config.Functions[TroopRoleFunction.Berserker] = function;
        config.Cultures["c"] = new CultureRow { Scale = 2f };

        var traits = Resolver(config).Resolve("t", "c", null).Traits;

        Assert.AreEqual(0.75f, traits.MissileWardChance, Delta, "the ward is held to its own cap, TraitValidator.MissileWardMax");
        Assert.AreEqual(1f, traits.ArmorPiercingShare, Delta);
        Assert.AreEqual(1f, traits.Charge!.KnockdownChance, Delta);
        Assert.AreEqual(20f, traits.Charge.DamagePercent, Delta, "a damage percent is not clamped to one");
    }

    [TestMethod]
    public void Resolve_RowWithAWeightNobodyDefined_StillHasTheRole()
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Line] = Ward(0.15f);

        var profile = Resolver(config).Resolve("t", null, null);

        Assert.IsTrue(profile.HasRole);
        Assert.AreEqual(0.15f, profile.Traits.MissileWardChance, Delta);
    }

    [TestMethod]
    public void Resolve_DoesNotChangeTheConfig()
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Line);
        config.Weights[TroopRoleWeight.Heavy] = Ward(0.1f);
        config.Functions[TroopRoleFunction.Line] = Ward(0.15f);
        config.Cultures["c"] = new CultureRow { Scale = 2f };
        var sut = Resolver(config);

        sut.Resolve("t", "c", null);
        var again = sut.Resolve("t", "c", null);

        Assert.AreEqual(0.5f, again.Traits.MissileWardChance, Delta);
        Assert.AreEqual(0.1f, config.Weights[TroopRoleWeight.Heavy].MissileWard!.Chance, Delta);
        Assert.AreEqual(0.15f, config.Functions[TroopRoleFunction.Line].MissileWard!.Chance, Delta);
    }

    private static TroopRolesConfig HeroConfig()
    {
        var config = new TroopRolesConfig();
        config.Functions[TroopRoleFunction.Captain] = Ward(0.2f);
        config.Functions[TroopRoleFunction.Commander] = Ward(0.4f);
        return config;
    }

    [TestMethod]
    public void Resolve_Hero_Captain_GetsFunctionRowOnly()
    {
        var config = HeroConfig();
        config.Weights[TroopRoleWeight.Medium] = Ward(0.9f);
        config.Cultures["c"] = new CultureRow { Scale = 2f };
        config.Cultures["c"].Functions[TroopRoleFunction.Captain] = 1.5f;
        config.Cultures["c"].Weights[TroopRoleWeight.Medium] = 7f;
        config.Races["troll"] = Ward(0.1f);

        var profile = Resolver(config, ("troll", TrollRaceId)).ResolveHero("lord", "c", TrollRaceId, isCommander: false);

        Assert.IsTrue(profile.HasRole);
        Assert.AreEqual(TroopRoleFunction.Captain, profile.Function);
        Assert.AreEqual(2f * 1.5f * 0.2f + 0.1f, profile.Traits.MissileWardChance, Delta, "the culture scales the function row, the race row adds unscaled, no weight row");
    }

    [TestMethod]
    public void Resolve_Hero_Commander_GetsCommanderRow()
    {
        var profile = Resolver(HeroConfig()).ResolveHero("lord", null, null, isCommander: true);

        Assert.IsTrue(profile.HasRole);
        Assert.AreEqual(TroopRoleFunction.Commander, profile.Function);
        Assert.AreEqual(0.4f, profile.Traits.MissileWardChance, Delta);
    }

    [TestMethod]
    public void Resolve_Hero_IgnoresGeneratedRowAndWeight()
    {
        var config = HeroConfig();
        config.Troops["lord"] = new TroopRoleRow(TroopRoleWeight.Heavy, TroopRoleFunction.Shieldbearer);
        config.Weights[TroopRoleWeight.Heavy] = Ward(0.3f);
        config.Functions[TroopRoleFunction.Shieldbearer] = Ward(0.5f);

        var profile = Resolver(config).ResolveHero("lord", null, null, isCommander: false);

        Assert.AreEqual(TroopRoleFunction.Captain, profile.Function);
        Assert.AreEqual(0.2f, profile.Traits.MissileWardChance, Delta);
    }

    [TestMethod]
    public void Resolve_Hero_NoFunctionRow_StillHasTheRoleAndNoTraits()
    {
        var profile = Resolver(new TroopRolesConfig()).ResolveHero("lord", null, null, isCommander: true);

        Assert.IsTrue(profile.HasRole);
        Assert.AreEqual(TroopRoleFunction.Commander, profile.Function);
        Assert.AreSame(TroopTraits.None, profile.Traits);
    }

    [TestMethod]
    public void HasAnyRows_FollowsTheConfig()
    {
        Assert.IsFalse(Resolver(new TroopRolesConfig()).HasAnyRows);
        Assert.IsTrue(Resolver(OneTroop("t", TroopRoleWeight.Light, TroopRoleFunction.Line)).HasAnyRows);
    }
}
