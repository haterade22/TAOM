using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Features;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The role and the trait lines on the encyclopedia troop page (#1649). The page is a campaign screen with no mission, so the
// describer reads the resolver directly, never the mission cache and never the gate. These build engine characters and
// TextObjects, so they are tagged RequiresGame (tests.md "Test categories"). The ids in these tests are invented.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class TroopRoleDescriberTests
{
    private static TroopRoleSubject Troop(string id, string culture = "c", int race = HumanRaceId) =>
        new TroopRoleSubject(id, culture, race, isHero: false);

    private static TroopRoleSubject Hero(string id) => new TroopRoleSubject(id, null, HumanRaceId, isHero: true);

    private static TroopRoleDescriber NewDescriber(TroopRolesConfig config, TaomSettings? settings = null, params (string Name, int Id)[] races) =>
        new TroopRoleDescriber(Resolver(config, races), new TroopRoleService(), new TroopRoleSettingsProvider(settings ?? new TaomSettings()));

    private static string[] Lines(TroopRoleDescriber describer, TroopRoleSubject troop) =>
        describer.TraitLines(troop).Select(l => l.ToString()).ToArray();

    private static TroopRolesConfig EveryTrait()
    {
        var config = OneTroop("all", TroopRoleWeight.Heavy, TroopRoleFunction.Shock);
        config.Functions[TroopRoleFunction.Shock] = new TraitSet
        {
            ChargeImpact = new ChargeImpactRow { MinSpeed = 3f, FullSpeed = 6f, DamagePercent = 40f, KnockdownChance = 0.25f },
            BonusVs = new BonusVsRow { MountedPercent = 30f, Races = new Dictionary<string, float> { ["troll"] = 20f } },
            WeakTo = new List<WeakToRow> { ThrustWeakness(50f, "OneHandedPolearm", "TwoHandedPolearm") },
            MissileWard = new ChanceRow { Chance = 0.15f },
            ArmorPiercing = new ShareRow { Share = 0.1f },
            RallyAura = new RallyAuraRow { Radius = 8f, MoralePerSecond = 1.5f, Ceiling = 70f },
            Stamina = new StaminaRow { Pool = 1.15f, Regen = 0.9f },
        };
        return config;
    }

    [TestMethod]
    public void RoleName_WeightAndFunction_IsTheTwoWordsInOrder()
    {
        var describer = NewDescriber(OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Shock));

        Assert.AreEqual("Heavy Shock Infantry", describer.RoleName(Troop("t"))!.ToString());
    }

    [TestMethod]
    public void RoleName_AnotherTroop_ReadsItsOwnRow()
    {
        var config = OneTroop("t", TroopRoleWeight.Light, TroopRoleFunction.HorseArcher);

        Assert.AreEqual("Light Horse Archer", NewDescriber(config).RoleName(Troop("t"))!.ToString());
    }

    [TestMethod]
    public void RoleName_HeroFunctionOnly_IsTheCaptain_WithNoWeight()
    {
        var config = OneTroop("lord", TroopRoleWeight.Heavy, TroopRoleFunction.Guard);

        Assert.AreEqual("Captain", NewDescriber(config).RoleName(Hero("lord"))!.ToString(), "a hero's generated row is not read, and he has no weight");
    }

    [TestMethod]
    public void RoleName_NoRole_Null()
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Shock);
        config.Races["troll"] = new TraitSet { BonusVs = new BonusVsRow { MountedPercent = 20 } };
        var describer = NewDescriber(config, null, ("troll", TrollRaceId));

        Assert.IsNull(describer.RoleName(Troop("unlisted")), "no row at all");
        Assert.IsNull(describer.RoleName(Troop("troll_brute", race: TrollRaceId)), "a race row gives traits and no role");
    }

    [TestMethod]
    public void RoleName_ToggleOff_Null_AndNoTraitLines()
    {
        var describer = NewDescriber(EveryTrait(), new TaomSettings { EnableTroopRoles = false });

        Assert.IsNull(describer.RoleName(Troop("all")));
        Assert.AreEqual(0, describer.TraitLines(Troop("all")).Count);
    }

    [TestMethod]
    public void RoleName_NeedsNeitherAMissionNorAnOpenGate()
    {
        var previous = TroopRoleHooks.Runtime;
        try
        {
            TroopRoleHooks.Runtime = null;
            var describer = NewDescriber(OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Line));

            Assert.AreEqual("Medium Melee Infantry", describer.RoleName(Troop("t"))!.ToString());
        }
        finally
        {
            TroopRoleHooks.Runtime = previous;
        }
    }

    [TestMethod]
    public void TraitLines_OneLinePerTrait()
    {
        var lines = Lines(NewDescriber(EveryTrait(), null, ("troll", TrollRaceId)), Troop("all"));

        Assert.AreEqual(8, lines.Length, string.Join(" | ", lines));
        Assert.AreEqual(8, lines.Distinct().Count(), "no line repeats");
    }

    [TestMethod]
    public void TraitLines_PercentsFromProfile()
    {
        var lines = Lines(NewDescriber(EveryTrait(), null, ("troll", TrollRaceId)), Troop("all"));

        CollectionAssert.AreEquivalent(new[]
        {
            "Charge: up to +40% melee damage and a 25% chance to knock a man down at full speed",
            "Against riders and mounts: +30% damage",
            "Against certain peoples: up to +20% damage",
            "Weak to polearm thrusts: +50% damage taken",
            "Missile ward: 15% chance to turn a missile with shield in hand",
            "Armour piercing: ignores 10% of the armour of the man hit",
            "Rally: allies within 8 m regain morale, up to a morale of 70",
            "Stamina: 115% of the usual pool and 90% of the usual recovery rate",
        }, lines);
    }

    [TestMethod]
    public void TraitLines_TheCulturesScale_IsInThePercents()
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Line] = Ward(0.15f);
        config.Cultures["c"] = new CultureRow { Scale = 2f };

        Assert.AreEqual("Missile ward: 30% chance to turn a missile with shield in hand", Lines(NewDescriber(config), Troop("t")).Single());
    }

    [TestMethod]
    public void TraitLines_TheRallyRadius_IsTheOneTheAuraReaches()
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Guard);
        config.Functions[TroopRoleFunction.Guard] = new TraitSet { RallyAura = new RallyAuraRow { Radius = 40f, MoralePerSecond = 1f, Ceiling = 60f } };

        StringAssert.Contains(Lines(NewDescriber(config), Troop("t")).Single(), "within 15 m", "the service caps a radius in the data at its maximum");
    }

    [DataTestMethod]
    [DataRow(0.25f, 40f, "Charge: up to +40% melee damage and a 25% chance to knock a man down at full speed")]
    [DataRow(0f, 40f, "Charge: up to +40% melee damage at full speed")]
    [DataRow(0.3f, 0f, "Charge: a 30% chance to knock a man down at full speed")]
    public void TraitLines_ChargeWords_FollowWhichNumbersAreSet(float knockdown, float damage, string expected)
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Shock);
        config.Functions[TroopRoleFunction.Shock] = Charge(damage, knockdown);

        Assert.AreEqual(expected, Lines(NewDescriber(config), Troop("t")).Single());
    }

    [DataTestMethod]
    [DataRow(true, new[] { "OneHandedPolearm", "TwoHandedPolearm", "LowGripPolearm" }, "Weak to polearm thrusts: +50% damage taken")]
    [DataRow(false, new[] { "OneHandedPolearm" }, "Weak to polearms: +50% damage taken")]
    [DataRow(true, new[] { "OneHandedSword" }, "Weak to some weapon thrusts: +50% damage taken")]
    [DataRow(false, new[] { "OneHandedSword", "OneHandedPolearm" }, "Weak to some weapons: +50% damage taken")]
    public void TraitLines_WeaknessWords_FollowTheWeaponsAndTheThrust(bool thrustOnly, string[] classes, string expected)
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Line] = new TraitSet
        {
            WeakTo = new List<WeakToRow> { new WeakToRow { WeaponClasses = new List<string>(classes), ThrustOnly = thrustOnly, Percent = 50f } },
        };

        Assert.AreEqual(expected, Lines(NewDescriber(config), Troop("t")).Single());
    }

    [TestMethod]
    public void TraitLines_AHeroCaptainWithARally_ShowsTheRally()
    {
        var config = new TroopRolesConfig();
        config.Functions[TroopRoleFunction.Captain] = new TraitSet { RallyAura = new RallyAuraRow { Radius = 8f, MoralePerSecond = 1f, Ceiling = 70f } };

        Assert.AreEqual("Rally: allies within 8 m regain morale, up to a morale of 70", Lines(NewDescriber(config), Hero("lord")).Single());
    }

    [TestMethod]
    public void TraitLines_TheStaminaLine_ShowsTheScaledBonusAndTheUnscaledPenalty()
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Line] = new TraitSet { Stamina = new StaminaRow { Pool = 1.15f, Regen = 0.9f } };
        config.Cultures["c"] = new CultureRow { Scale = 2f };

        Assert.AreEqual("Stamina: 130% of the usual pool and 90% of the usual recovery rate", Lines(NewDescriber(config), Troop("t")).Single());
    }

    [TestMethod]
    public void TraitLines_AStaminaRowThatChangesNothing_GetsNoLine()
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Line] = new TraitSet { Stamina = new StaminaRow { Pool = 1f, Regen = 1.004f } };

        Assert.AreEqual(0, NewDescriber(config).TraitLines(Troop("t")).Count);
    }

    [TestMethod]
    public void TraitLines_BonusAgainstRacesOnly_HasNoMountedLine()
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Spear);
        config.Functions[TroopRoleFunction.Spear] = new TraitSet { BonusVs = new BonusVsRow { Races = new Dictionary<string, float> { ["troll"] = 30f, ["other"] = 10f } } };

        var lines = Lines(NewDescriber(config, null, ("troll", TrollRaceId), ("other", 9)), Troop("t"));

        CollectionAssert.AreEqual(new[] { "Against certain peoples: up to +30% damage" }, lines);
    }

    [TestMethod]
    public void TraitLines_TwoWeaknessRules_GiveTwoLines()
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Line] = new TraitSet
        {
            WeakTo = new List<WeakToRow> { ThrustWeakness(50f, "OneHandedPolearm"), ThrustWeakness(20f, "OneHandedSword") },
        };

        var lines = Lines(NewDescriber(config), Troop("t"));

        CollectionAssert.AreEqual(new[] { "Weak to polearm thrusts: +50% damage taken", "Weak to some weapon thrusts: +20% damage taken" }, lines);
    }

    [TestMethod]
    public void TraitLines_NoTraitsOrNoRow_AreEmpty()
    {
        var describer = NewDescriber(OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Line));

        Assert.AreEqual(0, describer.TraitLines(Troop("t")).Count);
        Assert.AreEqual(0, describer.TraitLines(Troop("unlisted")).Count);
    }

    [TestMethod]
    public void EveryWeightAndFunction_HasAKey()
    {
        var describer = NewDescriber(new TroopRolesConfig());

        foreach (TroopRoleWeight weight in Enum.GetValues(typeof(TroopRoleWeight)))
        {
            var id = describer.WeightText(weight).GetID();
            Assert.AreEqual("taom_troop_weight_" + weight.ToString().ToLowerInvariant(), id);
        }

        var seen = new HashSet<string>();
        foreach (TroopRoleFunction function in Enum.GetValues(typeof(TroopRoleFunction)))
        {
            var text = describer.FunctionText(function);
            Assert.AreEqual("taom_troop_function_" + TroopRoleNames.NameOf(function), text.GetID());
            Assert.IsTrue(seen.Add(text.ToString()), function + " must have its own English name");
        }

        Assert.AreEqual("taom_troop_role_label", describer.RoleLabel().GetID());
        Assert.AreEqual("Role", describer.RoleLabel().ToString());
    }

    [TestMethod]
    public void TraitLines_ATroopWithAShieldBreak_ShowsItAfterTheCharge_InWholePercent()
    {
        var config = OneTroop("mauler", TroopRoleWeight.Medium, TroopRoleFunction.Shock);
        var shock = Charge(25f, 0.15f);
        shock.ShieldBreak = new ShieldBreakRow { DamagePercent = 51.6f };
        config.Functions[TroopRoleFunction.Shock] = shock;

        var lines = Lines(NewDescriber(config), Troop("mauler"));

        Assert.AreEqual(2, lines.Length);
        Assert.AreEqual("Shield breaker: +52% damage to a shield that blocks its melee blow", lines[1]);
    }

    [TestMethod]
    public void TraitLines_AShieldBreakThatRoundsToZero_ShowsNoLine()
    {
        var config = OneTroop("mauler", TroopRoleWeight.Medium, TroopRoleFunction.Shock);
        config.Functions[TroopRoleFunction.Shock] = new TraitSet { ShieldBreak = new ShieldBreakRow { DamagePercent = 0.4f } };

        Assert.AreEqual(0, Lines(NewDescriber(config), Troop("mauler")).Length);
    }

    [TestMethod]
    public void TraitLines_AWarMachine_ShowsItsRamAndItsAnimalsWeakness_AndItsRoleName()
    {
        var config = OneTroop("chariot", TroopRoleWeight.Medium, TroopRoleFunction.Machinery);
        config.Functions[TroopRoleFunction.Machinery] = new TraitSet
        {
            RamCharge = new RamChargeRow { DamagePercent = 130f },
            MountWeakness = new MountWeaknessRow { MissilePercent = 200f },
        };
        var describer = NewDescriber(config);

        CollectionAssert.AreEqual(
            new[] { "Ram charge: +130% damage to whatever it runs down", "Its animals are weak to missiles: they take 200% more damage" },
            Lines(describer, Troop("chariot")));
        Assert.AreEqual("Medium Machinery", describer.RoleName(Troop("chariot"))!.ToString());
    }

    [TestMethod]
    public void TraitLines_ACharioteer_ShowsTheSameRamAndWeaknessLines_AndItsOwnRoleName()
    {
        var config = OneTroop("chariot", TroopRoleWeight.Medium, TroopRoleFunction.Charioteer);
        config.Functions[TroopRoleFunction.Charioteer] = new TraitSet
        {
            RamCharge = new RamChargeRow { DamagePercent = 130f },
            MountWeakness = new MountWeaknessRow { MissilePercent = 200f },
        };
        var describer = NewDescriber(config);

        CollectionAssert.AreEqual(
            new[] { "Ram charge: +130% damage to whatever it runs down", "Its animals are weak to missiles: they take 200% more damage" },
            Lines(describer, Troop("chariot")));
        Assert.AreEqual("Medium Charioteer", describer.RoleName(Troop("chariot"))!.ToString());
    }

    [TestMethod]
    public void EveryFunction_HasTheNameThePlayerSees()
    {
        var describer = NewDescriber(new TroopRolesConfig());
        var expected = new Dictionary<TroopRoleFunction, string>
        {
            [TroopRoleFunction.Line] = "Melee Infantry",
            [TroopRoleFunction.Shock] = "Shock Infantry",
            [TroopRoleFunction.Spear] = "Spear Infantry",
            [TroopRoleFunction.Skirmisher] = "Skirmisher",
            [TroopRoleFunction.Berserker] = "Berserker",
            [TroopRoleFunction.Guard] = "Guard",
            [TroopRoleFunction.Bowman] = "Archer",
            [TroopRoleFunction.Crossbowman] = "Crossbowman",
            [TroopRoleFunction.MeleeCavalry] = "Cuirassier",
            [TroopRoleFunction.ShockCavalry] = "Lancer",
            [TroopRoleFunction.HorseArcher] = "Horse Archer",
            [TroopRoleFunction.Support] = "Support",
            [TroopRoleFunction.Commander] = "Commander",
            [TroopRoleFunction.Captain] = "Captain",
            [TroopRoleFunction.Beast] = "Beast",
            [TroopRoleFunction.Machinery] = "Machinery",
            [TroopRoleFunction.Charioteer] = "Charioteer",
            [TroopRoleFunction.BeastRider] = "Beast Rider",
            [TroopRoleFunction.Outrider] = "Outrider",
            [TroopRoleFunction.Cataphract] = "Cataphract",
            [TroopRoleFunction.MountedSkirmisher] = "Mounted Skirmisher",
            [TroopRoleFunction.Pike] = "Pike Infantry",
            [TroopRoleFunction.Shieldbearer] = "Shieldbearer",
            [TroopRoleFunction.DualWielder] = "Dual Wielder",
            [TroopRoleFunction.HybridArcher] = "Hybrid Archer",
            [TroopRoleFunction.Longbowman] = "Longbowman",
        };

        Assert.AreEqual(Enum.GetValues(typeof(TroopRoleFunction)).Length, expected.Count, "a new function needs its name here");
        foreach (var pair in expected)
            Assert.AreEqual(pair.Value, describer.FunctionText(pair.Key).ToString());
        Assert.AreEqual("Light", describer.WeightText(TroopRoleWeight.Light).ToString());
        Assert.AreEqual("Medium", describer.WeightText(TroopRoleWeight.Medium).ToString());
        Assert.AreEqual("Heavy", describer.WeightText(TroopRoleWeight.Heavy).ToString());
    }
}
