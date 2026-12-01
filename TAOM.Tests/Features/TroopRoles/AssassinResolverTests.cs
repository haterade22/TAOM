using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The assassin mark through the resolver (#1670 slice 2): the assassins row is added to a listed troop's merged traits, as two rows add, times the tier
// factor his culture gives the name "assassin" (one when it names none), before his override replaces what it names. It keeps his role, and the profile
// says he is marked. The ids are invented.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class AssassinResolverTests
{
    private const float Delta = 0.0001f;

    private static TraitSet Mark() => new TraitSet
    {
        Might = new MightRow { MeleePercent = 15f, MissilePercent = 15f },
        ArmorPiercing = new ShareRow { Share = 0.15f },
        Marksman = new MarksmanRow { ReloadPercent = 10f },
    };

    private static SpecialtyRow Specialties(TroopRoleTier assassin, Dictionary<TroopRoleFunction, TroopRoleTier>? functions = null) =>
        new SpecialtyRow(functions ?? new Dictionary<TroopRoleFunction, TroopRoleTier>(), new Dictionary<TroopRoleWeight, TroopRoleTier>(), assassin);

    /// <summary>A medium bowman "t" with the bowman row (piercing 0.05, reload 8), the mark's row, the two tiers, and "t" on the list.</summary>
    private static TroopRolesConfig MarkedBowman(CultureRow? culture = null)
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Bowman);
        config.Troops["u"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Bowman);
        config.Functions[TroopRoleFunction.Bowman] = new TraitSet { ArmorPiercing = new ShareRow { Share = 0.05f }, Marksman = new MarksmanRow { ReloadPercent = 8f } };
        config.SpecialtyTiers[TroopRoleTier.Rare] = 1.3f;
        config.SpecialtyTiers[TroopRoleTier.Legendary] = 1.5f;
        config.AssassinTraits = Mark();
        config.Assassins.Add("t");
        config.Cultures["c"] = culture ?? new CultureRow();
        return config;
    }

    [TestMethod]
    public void Resolve_AListedTroop_AddsTheRowToHisRolesTraits_AndKeepsHisRole()
    {
        var profile = Resolver(MarkedBowman()).Resolve("t", "c", HumanRaceId);

        Assert.IsTrue(profile.IsAssassin);
        Assert.AreEqual(TroopRoleFunction.Bowman, profile.Function, "the mark is no function");
        Assert.AreEqual(TroopRoleWeight.Medium, profile.Weight);
        Assert.AreEqual(0.05f + 0.15f, profile.Traits.ArmorPiercingShare, Delta, "shares add as two rows do");
        Assert.AreEqual(8f + 10f, profile.Traits.Marksman!.ReloadPercent, Delta);
        Assert.AreEqual(15f, profile.Traits.Might!.MeleePercent, Delta);
        Assert.AreEqual(15f, profile.Traits.Might.MissilePercent, Delta);
    }

    [TestMethod]
    public void Resolve_ATroopNotOnTheList_HasNoMark_AndNoRow()
    {
        var profile = Resolver(MarkedBowman()).Resolve("u", "c", HumanRaceId);

        Assert.IsFalse(profile.IsAssassin);
        Assert.AreEqual(0.05f, profile.Traits.ArmorPiercingShare, Delta);
        Assert.IsNull(profile.Traits.Might);
        Assert.IsFalse(TroopRoleProfile.None.IsAssassin);
    }

    [DataTestMethod]
    [DataRow(TroopRoleTier.Rare, 1.3f)]
    [DataRow(TroopRoleTier.Legendary, 1.5f)]
    public void Resolve_ACultureThatNamesAssassin_ScalesTheRowByThatTiersFactor(TroopRoleTier tier, float factor)
    {
        var profile = Resolver(MarkedBowman(new CultureRow { Specialties = Specialties(tier) })).Resolve("t", "c", HumanRaceId);

        Assert.AreEqual(15f * factor, profile.Traits.Might!.MeleePercent, Delta);
        Assert.AreEqual(15f * factor, profile.Traits.Might.MissilePercent, Delta);
        Assert.AreEqual(0.05f + 0.15f * factor, profile.Traits.ArmorPiercingShare, Delta, "the bowman row is no specialty here, so only the mark's share scales");
        Assert.AreEqual(8f + 10f * factor, profile.Traits.Marksman!.ReloadPercent, Delta);
    }

    [TestMethod]
    public void Resolve_TheMarksFactor_IsTheTierAlone_NotTheCulturesScaleNorItsFunctionFactor()
    {
        var culture = new CultureRow { Scale = 2f, Specialties = Specialties(TroopRoleTier.Rare) };
        culture.Functions[TroopRoleFunction.Bowman] = 1.2f;

        var profile = Resolver(MarkedBowman(culture)).Resolve("t", "c", HumanRaceId);

        Assert.AreEqual(15f * 1.3f, profile.Traits.Might!.MeleePercent, Delta, "the design: scaled by the culture's tier factor for the role name assassin, else 1");
        Assert.AreEqual(0.05f * 2f * 1.2f + 0.15f * 1.3f, profile.Traits.ArmorPiercingShare, Delta, "the bowman row still takes the scale and its own factor");
    }

    [TestMethod]
    public void Resolve_ACultureThatNamesNoAssassin_AddsTheRowAtOne_WhateverElseItNames()
    {
        var culture = new CultureRow { Specialties = Specialties(TroopRoleTier.None, new Dictionary<TroopRoleFunction, TroopRoleTier> { [TroopRoleFunction.Bowman] = TroopRoleTier.Legendary }) };

        var profile = Resolver(MarkedBowman(culture)).Resolve("t", "c", HumanRaceId);

        Assert.AreEqual(15f, profile.Traits.Might!.MeleePercent, Delta);
        Assert.AreEqual(0.05f * 1.5f + 0.15f, profile.Traits.ArmorPiercingShare, Delta, "the bowman tier reaches the bowman row only");
        Assert.AreEqual(TroopRoleTier.Legendary, profile.FunctionTier);
    }

    [TestMethod]
    public void Resolve_TheMarksFactor_IsTheTroopsOwnCultures()
    {
        var config = MarkedBowman(new CultureRow { Specialties = Specialties(TroopRoleTier.Legendary) });
        config.Cultures["other"] = new CultureRow();
        var resolver = Resolver(config);

        Assert.AreEqual(22.5f, resolver.Resolve("t", "c", HumanRaceId).Traits.Might!.MeleePercent, Delta);
        Assert.AreEqual(15f, resolver.Resolve("t", "other", HumanRaceId).Traits.Might!.MeleePercent, Delta);
        Assert.AreEqual(15f, resolver.Resolve("t", null, HumanRaceId).Traits.Might!.MeleePercent, Delta);
    }

    [TestMethod]
    public void Resolve_ATierWithNoFactorInTheData_AddsTheRowAtOne()
    {
        var config = MarkedBowman(new CultureRow { Specialties = Specialties(TroopRoleTier.Legendary) });
        config.SpecialtyTiers.Remove(TroopRoleTier.Legendary);

        Assert.AreEqual(15f, Resolver(config).Resolve("t", "c", HumanRaceId).Traits.Might!.MeleePercent, Delta, "the loader never lets this happen");
    }

    [TestMethod]
    public void Resolve_TheOverride_ReplacesWhatItNames_AfterTheMarkIsAdded()
    {
        var config = MarkedBowman(new CultureRow { Specialties = Specialties(TroopRoleTier.Rare) });
        config.TraitOverrides["t"] = new TraitSet
        {
            Might = new MightRow { MeleePercent = 5f },
            ChargeImpact = new ChargeImpactRow { MinSpeed = 2f, FullSpeed = 4.5f, DamagePercent = 30f },
        };

        var traits = Resolver(config).Resolve("t", "c", HumanRaceId).Traits;

        Assert.AreEqual(5f, traits.Might!.MeleePercent, Delta, "the override's might replaces the mark's whole");
        Assert.AreEqual(0f, traits.Might.MissilePercent, Delta);
        Assert.AreEqual(30f, traits.Charge!.DamagePercent, Delta, "the override's charge stands");
        Assert.AreEqual(0.05f + 0.15f * 1.3f, traits.ArmorPiercingShare, Delta, "a trait the override does not name keeps the mark");
    }

    [TestMethod]
    public void Resolve_AnOverrideOfAnotherTrait_KeepsTheMarksMightBesideIt()
    {
        var config = MarkedBowman();
        config.TraitOverrides["t"] = new TraitSet { ChargeImpact = new ChargeImpactRow { MinSpeed = 2f, FullSpeed = 4.5f, DamagePercent = 30f } };

        var traits = Resolver(config).Resolve("t", "c", HumanRaceId).Traits;

        Assert.AreEqual(30f, traits.Charge!.DamagePercent, Delta);
        Assert.AreEqual(0f, traits.Charge.KnockdownChance, Delta);
        Assert.AreEqual(15f, traits.Might!.MeleePercent, Delta);
    }

    [TestMethod]
    public void Resolve_AListWithNoRow_MarksNobody()
    {
        var config = MarkedBowman();
        config.AssassinTraits = null;

        var profile = Resolver(config).Resolve("t", "c", HumanRaceId);

        Assert.IsFalse(profile.IsAssassin, "the loader never keeps a list without its row; a config built by hand gets no mark");
        Assert.IsNull(profile.Traits.Might);
    }

    [TestMethod]
    public void Resolve_AListedTroopWithNoRole_StillCarriesTheMark()
    {
        var config = MarkedBowman();
        config.Assassins.Add("roleless");

        var profile = Resolver(config).Resolve("roleless", "c", HumanRaceId);

        Assert.IsFalse(profile.HasRole, "the data gates refuse a listed troop with no generated row");
        Assert.IsTrue(profile.IsAssassin);
        Assert.AreEqual(15f, profile.Traits.Might!.MeleePercent, Delta);
    }

    [TestMethod]
    public void ResolveHero_IsNeverMarked_EvenWhenHisIdIsListed()
    {
        var config = MarkedBowman(new CultureRow { Specialties = Specialties(TroopRoleTier.Legendary) });
        config.Assassins.Add("lord");

        var profile = Resolver(config).ResolveHero("lord", "c", HumanRaceId, isCommander: false);

        Assert.IsFalse(profile.IsAssassin, "the data gates refuse an id that is not a generated troop; a hero has no generated row");
        Assert.IsNull(profile.Traits.Might);
    }

    /// <summary>The shipped split (#1670 review L7-1): the part every assassin gets, and the missile part for a troop whose function shoots.</summary>
    private static TroopRolesConfig SplitMark(TroopRoleFunction function, CultureRow? culture = null)
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, function);
        config.SpecialtyTiers[TroopRoleTier.Legendary] = 1.5f;
        config.AssassinTraits = new TraitSet { Might = new MightRow { MeleePercent = 15f }, ArmorPiercing = new ShareRow { Share = 0.15f } };
        config.AssassinRangedTraits = new TraitSet { Might = new MightRow { MissilePercent = 15f }, Marksman = new MarksmanRow { ReloadPercent = 10f } };
        config.Assassins.Add("t");
        config.Cultures["c"] = culture ?? new CultureRow();
        return config;
    }

    [DataTestMethod]
    [DataRow(TroopRoleFunction.Bowman)]
    [DataRow(TroopRoleFunction.Crossbowman)]
    [DataRow(TroopRoleFunction.HorseArcher)]
    [DataRow(TroopRoleFunction.Skirmisher)]
    [DataRow(TroopRoleFunction.HybridArcher)]
    [DataRow(TroopRoleFunction.Longbowman)]
    [DataRow(TroopRoleFunction.MountedSkirmisher)]
    public void Resolve_AListedTroopWhoseFunctionShoots_TakesTheRangedRowToo(TroopRoleFunction function)
    {
        var traits = Resolver(SplitMark(function)).Resolve("t", "c", HumanRaceId).Traits;

        Assert.AreEqual(15f, traits.Might!.MeleePercent, Delta);
        Assert.AreEqual(15f, traits.Might.MissilePercent, Delta);
        Assert.AreEqual(10f, traits.Marksman!.ReloadPercent, Delta);
        Assert.AreEqual(0.15f, traits.ArmorPiercingShare, Delta);
    }

    [DataTestMethod]
    [DataRow(TroopRoleFunction.Line)]
    [DataRow(TroopRoleFunction.Shock)]
    [DataRow(TroopRoleFunction.Spear)]
    [DataRow(TroopRoleFunction.Berserker)]
    [DataRow(TroopRoleFunction.Guard)]
    [DataRow(TroopRoleFunction.MeleeCavalry)]
    [DataRow(TroopRoleFunction.ShockCavalry)]
    [DataRow(TroopRoleFunction.Support)]
    [DataRow(TroopRoleFunction.Beast)]
    [DataRow(TroopRoleFunction.Machinery)]
    [DataRow(TroopRoleFunction.Charioteer)]
    [DataRow(TroopRoleFunction.BeastRider)]
    [DataRow(TroopRoleFunction.Outrider)]
    [DataRow(TroopRoleFunction.Cataphract)]
    [DataRow(TroopRoleFunction.Pike)]
    [DataRow(TroopRoleFunction.Shieldbearer)]
    [DataRow(TroopRoleFunction.DualWielder)]
    public void Resolve_AListedTroopWhoseFunctionDoesNotShoot_TakesNoRangedRow(TroopRoleFunction function)
    {
        var traits = Resolver(SplitMark(function)).Resolve("t", "c", HumanRaceId).Traits;

        Assert.AreEqual(15f, traits.Might!.MeleePercent, Delta);
        Assert.AreEqual(0f, traits.Might.MissilePercent, Delta, "design rule 12: no missile line on the page of a troop that shoots nothing");
        Assert.IsNull(traits.Marksman, "and no stat pass for a reload he never makes");
        Assert.AreEqual(0.15f, traits.ArmorPiercingShare, Delta);
    }

    [TestMethod]
    public void Resolve_TheRangedRow_TakesTheSameTierFactorAsTheRow()
    {
        var culture = new CultureRow { Specialties = Specialties(TroopRoleTier.Legendary) };

        var traits = Resolver(SplitMark(TroopRoleFunction.Bowman, culture)).Resolve("t", "c", HumanRaceId).Traits;

        Assert.AreEqual(22.5f, traits.Might!.MeleePercent, Delta);
        Assert.AreEqual(22.5f, traits.Might.MissilePercent, Delta);
        Assert.AreEqual(15f, traits.Marksman!.ReloadPercent, Delta);
    }

    [TestMethod]
    public void Resolve_AListedTroopWithNoRole_TakesNoRangedRow()
    {
        var config = SplitMark(TroopRoleFunction.Bowman);
        config.Assassins.Add("roleless");

        var traits = Resolver(config).Resolve("roleless", "c", HumanRaceId).Traits;

        Assert.AreEqual(15f, traits.Might!.MeleePercent, Delta);
        Assert.AreEqual(0f, traits.Might.MissilePercent, Delta, "no function, so nothing says he shoots");
    }

    [TestMethod]
    public void Resolve_ARaceNamedOnlyInTheAssassinRows_GetsItsId()
    {
        var config = SplitMark(TroopRoleFunction.Bowman);
        config.AssassinTraits!.BonusVs = new BonusVsRow { Races = new Dictionary<string, float> { ["elf"] = 20f } };
        config.AssassinRangedTraits!.BonusVs = new BonusVsRow { Races = new Dictionary<string, float> { ["dwarf"] = 10f } };

        var traits = Resolver(config, ("elf", 3), ("dwarf", 4)).Resolve("t", "c", HumanRaceId).Traits;

        Assert.AreEqual(20f, traits.BonusVs!.RacePercents[3], Delta, "a race named only in assassins.traits is not dropped (outside review R1-F1)");
        Assert.AreEqual(10f, traits.BonusVs.RacePercents[4], Delta, "nor one named only in assassins.rangedTraits");
    }

    [TestMethod]
    public void HasAssassinMark_IsTrueOnlyWithARowAndAListedTroop()
    {
        var config = SplitMark(TroopRoleFunction.Bowman);
        Assert.IsTrue(Resolver(config).HasAssassinMark);

        config.Assassins.Clear();
        Assert.IsFalse(Resolver(config).HasAssassinMark, "an empty list marks nobody");

        config.Assassins.Add("t");
        config.AssassinTraits = null;
        Assert.IsFalse(Resolver(config).HasAssassinMark, "a block that did not load marks nobody");
    }

    [TestMethod]
    public void SpecialtiesOf_ACultureThatNamesAssassin_CarriesItsTier()
    {
        var resolver = Resolver(MarkedBowman(new CultureRow { Specialties = Specialties(TroopRoleTier.Legendary) }));

        Assert.AreEqual(TroopRoleTier.Legendary, resolver.SpecialtiesOf("c").Assassin);
        Assert.AreEqual(TroopRoleTier.None, resolver.SpecialtiesOf("unknown").Assassin);
    }
}
