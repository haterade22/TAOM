using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Muster;

/// <summary>Turning troops and resolved TroopTraits into board PieceStats: muster eligibility, sizing, traits, role rules and weapons.</summary>
[TestClass]
public class PieceFactoryTests
{
    private static readonly MusterRules Rules = MusterRules.Default;

    [TestMethod]
    public void CanMuster_ExcludedProfiles_ReturnsFalseAndAllowsFieldRoles()
    {
        var excluded = new[]
        {
            TroopRoleProfile.None,
            Profile(TroopRoleWeight.Colossal, TroopRoleFunction.Beast),
            Profile(TroopRoleWeight.ExtraHeavy, TroopRoleFunction.BeastRider),
            Profile(TroopRoleWeight.Medium, TroopRoleFunction.Charioteer),
            Profile(TroopRoleWeight.Medium, TroopRoleFunction.Machinery),
            Profile(TroopRoleWeight.Heavy, TroopRoleFunction.Commander),
            Profile(TroopRoleWeight.Heavy, TroopRoleFunction.Captain),
        };

        foreach (var profile in excluded)
            Assert.IsFalse(PieceFactory.CanMuster(profile), $"Expected {profile.Weight}/{profile.Function} (hasRole={profile.HasRole}) to be excluded.");

        Assert.IsTrue(PieceFactory.CanMuster(Profile(TroopRoleWeight.Medium, TroopRoleFunction.Line)));
        Assert.IsTrue(PieceFactory.CanMuster(Profile(TroopRoleWeight.Light, TroopRoleFunction.Bowman)));
        Assert.IsTrue(PieceFactory.CanMuster(Profile(TroopRoleWeight.Heavy, TroopRoleFunction.ShockCavalry)));
        Assert.IsTrue(PieceFactory.CanMuster(Profile(TroopRoleWeight.ExtraHeavy, TroopRoleFunction.Beast)));
    }

    [TestMethod]
    public void Create_FootMountedAndGiant_SetsFiguresDiceAndHitPoints()
    {
        var factory = new PieceFactory(Rules);
        const int level = 15;
        const int tier = 3;

        var lightFoot = factory.Create(Troop(level: level), Profile(TroopRoleWeight.Light, TroopRoleFunction.Line), "Line");
        var mediumFoot = factory.Create(Troop(level: level), Profile(TroopRoleWeight.Medium, TroopRoleFunction.Line), "Line");
        var heavyFoot = factory.Create(Troop(level: level), Profile(TroopRoleWeight.Heavy, TroopRoleFunction.Line), "Line");
        var mounted = factory.Create(Troop(level: level, mounted: true), Profile(TroopRoleWeight.Medium, TroopRoleFunction.MeleeCavalry), "MeleeCavalry");
        var giant = factory.Create(Troop(level: level, hasShield: true), Profile(TroopRoleWeight.ExtraHeavy, TroopRoleFunction.Beast), "Beast");

        Assert.AreEqual(Rules.FootFigures, mediumFoot.Figures);
        Assert.AreEqual(1, mediumFoot.DicePerFigure);
        Assert.AreEqual(Rules.HpBase + tier + Rules.HpLight, lightFoot.HpPerFigure);
        Assert.AreEqual(Rules.HpBase + tier, mediumFoot.HpPerFigure);
        Assert.AreEqual(Rules.HpBase + tier + Rules.HpHeavy, heavyFoot.HpPerFigure);

        Assert.AreEqual(Rules.MountedFigures, mounted.Figures);
        Assert.AreEqual(1, mounted.DicePerFigure);
        Assert.AreEqual(Rules.HpBase + tier + Rules.HpMounted, mounted.HpPerFigure);

        Assert.AreEqual(1, giant.Figures);
        Assert.AreEqual(Rules.GiantDice, giant.DicePerFigure);
        Assert.AreEqual((Rules.HpBase + tier) * Rules.GiantHpFactor, giant.HpPerFigure);
        Assert.AreEqual(0, giant.ShieldDefence);
    }

    [TestMethod]
    public void Create_DamageDefenceAndSpecialTraits_ReachBoardValues()
    {
        var factory = new PieceFactory(Rules);
        var traits = new TroopTraits
        {
            Might = new MightTrait(meleePercent: 25f, missilePercent: 15f),
            Charge = new ChargeImpactTrait(3f, 8f, damagePercent: 40f, knockdownChance: 0.35f),
            BonusVs = new BonusVsTrait(mountedPercent: 30f, new Dictionary<int, float> { [2] = 20f }, beastPercent: 25f),
            WeakTo = new[] { new WeakToRule(1UL << 5, thrustOnly: false, percent: 18f) },
            ArmorPiercingShare = 0.4f,
            MissileWardChance = 0.3f,
            Resist = new ResistTrait(cutPercent: 10f, piercePercent: 15f, bluntPercent: 20f, missilePercent: 25f),
            ShockResist = new ShockResistTrait(knockdownPercent: 40f, 0f, 0f, 0f, 0f),
            ShieldBreakPercent = 50f,
            HoldsNerve = true,
            Rally = new RallyAuraTrait(radius: 12f, moralePerSecond: 1f, ceiling: 80f),
            Stun = new StunTrait(chance: 0.25f, weaponClassMask: 1UL << 7),
            SetSpear = new SetSpearTrait(mountedPercent: 55f, rearChance: 0.45f, maxOwnSpeed: 0.5f, minClosingSpeed: 3f),
        };
        var polearm = new WeaponFacts(WeaponFamily.Polearm, WeaponClassId: 7, DamageKind.Pierce);
        var withShield = factory.Create(
            Troop(hasShield: true, weapons: new[] { polearm }),
            Profile(TroopRoleWeight.Medium, TroopRoleFunction.Spear, traits),
            "Spear");
        var withoutShield = factory.Create(
            Troop(hasShield: false, weapons: new[] { new WeaponFacts(WeaponFamily.OneHanded, WeaponClassId: 2, DamageKind.Cut) }),
            Profile(TroopRoleWeight.Medium, TroopRoleFunction.Line, traits),
            "Line");

        Assert.AreEqual(25, withShield.MeleePercent);
        Assert.AreEqual(15, withShield.MissilePercent);
        Assert.AreEqual(40, withShield.ChargePercent);
        Assert.AreEqual(35, withShield.ChargeStaggerPercent);
        Assert.AreEqual(30, withShield.VersusMountedPercent);
        Assert.AreEqual(25, withShield.VersusBeastPercent);
        Assert.AreEqual(20, withShield.VersusRacePercent[2]);
        Assert.AreEqual(18, withShield.WeakToClassPercent[5]);
        Assert.AreEqual(40, withShield.ArmourPiercePercent);
        Assert.AreEqual(30, withShield.WardPercent);
        Assert.AreEqual(0, withoutShield.WardPercent);
        Assert.AreEqual(10, withShield.ResistCutPercent);
        Assert.AreEqual(15, withShield.ResistPiercePercent);
        Assert.AreEqual(20, withShield.ResistBluntPercent);
        Assert.AreEqual(25, withShield.ResistMissilePercent);
        Assert.AreEqual(40, withShield.ResistStaggerPercent);
        Assert.IsTrue(withShield.BreaksShields);
        Assert.IsTrue(withShield.HoldsNerve);
        Assert.AreEqual(3, withShield.RallyRadius);
        Assert.AreEqual(25, withShield.StunPercent);
        Assert.AreEqual(0, withoutShield.StunPercent);
        Assert.IsTrue(withShield.SetsSpear);
        Assert.AreEqual(55, withShield.SetSpearPercent);
        Assert.AreEqual(45, withShield.SetSpearRearPercent);
        Assert.IsFalse(withoutShield.SetsSpear);
    }

    [TestMethod]
    public void Create_MarksmanTrait_AddsMissileAttackAndExtendsBowRangeByOneHex()
    {
        var factory = new PieceFactory(Rules);
        var weapons = new[]
        {
            new WeaponFacts(WeaponFamily.Bow, 10, DamageKind.Pierce),
            new WeaponFacts(WeaponFamily.OneHanded, 2, DamageKind.Cut),
        };
        var plain = factory.Create(
            Troop(weapons: weapons),
            Profile(TroopRoleWeight.Light, TroopRoleFunction.Bowman, TroopTraits.None),
            "Bowman");
        var marksmanNoRange = factory.Create(
            Troop(weapons: weapons),
            Profile(TroopRoleWeight.Light, TroopRoleFunction.Bowman, new TroopTraits { Marksman = new MarksmanTrait(10f, 10f, 0f) }),
            "Bowman");
        var longbow = factory.Create(
            Troop(weapons: weapons),
            Profile(TroopRoleWeight.Light, TroopRoleFunction.Longbowman, new TroopTraits { Marksman = new MarksmanTrait(10f, 10f, 20f) }),
            "Longbowman");

        Assert.AreEqual(0, plain.MissileAttack);
        Assert.AreEqual(Rules.BowRange, plain.Missile!.Range);
        Assert.AreEqual(1, marksmanNoRange.MissileAttack);
        Assert.AreEqual(Rules.BowRange, marksmanNoRange.Missile!.Range);
        Assert.AreEqual(1, longbow.MissileAttack);
        Assert.AreEqual(Rules.BowRange + 1, longbow.Missile!.Range);
    }

    [TestMethod]
    public void Create_EffectTraits_MapToMeleeAndMissileEffectsWithBoardRounds()
    {
        var factory = new PieceFactory(Rules);
        var traits = new TroopTraits
        {
            Bleed = new StackTrait(step: 2f, cap: 6f, seconds: 6f),
            Sunder = new StackTrait(step: 10f, cap: 25f, seconds: 9f),
            Demoralize = new StackTrait(step: 2f, cap: 4f, seconds: 1f),
            Suppress = new StackTrait(step: 1f, cap: 3f, seconds: 6f),
            Slow = new StackTrait(step: 15f, cap: 30f, seconds: 6f),
            Poison = new StackTrait(step: 1.5f, cap: 1.5f, seconds: 9f),
        };
        var stats = factory.Create(
            Troop(weapons: new[]
            {
                new WeaponFacts(WeaponFamily.Bow, 10, DamageKind.Pierce),
                new WeaponFacts(WeaponFamily.OneHanded, 2, DamageKind.Cut),
            }),
            Profile(TroopRoleWeight.Light, TroopRoleFunction.Bowman, traits),
            "Bowman");

        var bleed = stats.MeleeEffects.Single(e => e.Effect == BoardEffect.Bleed);
        Assert.AreEqual(6, bleed.Step);
        Assert.AreEqual(18, bleed.Cap);
        Assert.AreEqual(2, bleed.Rounds);

        var sunder = stats.MeleeEffects.Single(e => e.Effect == BoardEffect.Sunder);
        Assert.AreEqual(2, sunder.Step);
        Assert.AreEqual(5, sunder.Cap);
        Assert.AreEqual(3, sunder.Rounds);

        var demoralize = stats.MeleeEffects.Single(e => e.Effect == BoardEffect.Demoralize);
        Assert.AreEqual(2, demoralize.Step);
        Assert.AreEqual(4, demoralize.Cap);
        Assert.AreEqual(1, demoralize.Rounds);

        var meleeSlow = stats.MeleeEffects.Single(e => e.Effect == BoardEffect.Slow);
        Assert.AreEqual(1, meleeSlow.Step);
        Assert.AreEqual(2, meleeSlow.Cap);
        Assert.AreEqual(2, meleeSlow.Rounds);

        var suppress = stats.MissileEffects.Single(e => e.Effect == BoardEffect.Suppress);
        Assert.AreEqual(1, suppress.Step);
        Assert.AreEqual(3, suppress.Cap);
        Assert.AreEqual(2, suppress.Rounds);

        var missileSlow = stats.MissileEffects.Single(e => e.Effect == BoardEffect.Slow);
        Assert.AreEqual(1, missileSlow.Step);
        Assert.AreEqual(2, missileSlow.Cap);
        Assert.AreEqual(2, missileSlow.Rounds);

        var poison = stats.MissileEffects.Single(e => e.Effect == BoardEffect.Poison);
        Assert.AreEqual(3, poison.Step);
        Assert.AreEqual(3, poison.Cap);
        Assert.AreEqual(3, poison.Rounds);
    }

    [TestMethod]
    public void Create_RolesWithBoardRules_SetBattleLineSlipAwayExtraMoveAndStrikeBacks()
    {
        var factory = new PieceFactory(Rules);

        var line = factory.Create(Troop(), Profile(TroopRoleWeight.Medium, TroopRoleFunction.Line), "Line");
        var shieldbearer = factory.Create(Troop(hasShield: true), Profile(TroopRoleWeight.Heavy, TroopRoleFunction.Shieldbearer), "Shieldbearer");
        var dualWielder = factory.Create(Troop(), Profile(TroopRoleWeight.Light, TroopRoleFunction.DualWielder), "DualWielder");
        var skirmisher = factory.Create(Troop(), Profile(TroopRoleWeight.Light, TroopRoleFunction.Skirmisher), "Skirmisher");
        var mountedSkirmisher = factory.Create(Troop(mounted: true), Profile(TroopRoleWeight.Light, TroopRoleFunction.MountedSkirmisher), "MountedSkirmisher");
        var outrider = factory.Create(Troop(mounted: true), Profile(TroopRoleWeight.Light, TroopRoleFunction.Outrider), "Outrider");
        var lightCav = factory.Create(Troop(mounted: true), Profile(TroopRoleWeight.Light, TroopRoleFunction.MeleeCavalry), "MeleeCavalry");
        var bowman = factory.Create(Troop(), Profile(TroopRoleWeight.Light, TroopRoleFunction.Bowman), "Bowman");

        Assert.IsTrue(line.HoldsLine);
        Assert.IsTrue(shieldbearer.HoldsLine);
        Assert.IsFalse(dualWielder.HoldsLine);
        Assert.IsFalse(lightCav.HoldsLine);

        Assert.IsTrue(skirmisher.SlipsAway);
        Assert.IsTrue(mountedSkirmisher.SlipsAway);
        Assert.IsTrue(outrider.SlipsAway);
        Assert.IsFalse(line.SlipsAway);

        Assert.AreEqual(lightCav.Move + 1, outrider.Move);

        Assert.AreEqual(1, line.StrikeBacks);
        Assert.AreEqual(2, shieldbearer.StrikeBacks);
        Assert.AreEqual(2, dualWielder.StrikeBacks);
        Assert.AreEqual(0, bowman.StrikeBacks);
        Assert.AreEqual(0, skirmisher.StrikeBacks);
    }

    [TestMethod]
    public void Create_WeaponsByRole_PicksExpectedMeleeAndMissileWeapons()
    {
        var factory = new PieceFactory(Rules);
        var sword = new WeaponFacts(WeaponFamily.OneHanded, 1, DamageKind.Cut);
        var axe = new WeaponFacts(WeaponFamily.TwoHanded, 2, DamageKind.Cut);
        var spear = new WeaponFacts(WeaponFamily.Polearm, 3, DamageKind.Pierce);
        var bow = new WeaponFacts(WeaponFamily.Bow, 4, DamageKind.Pierce);
        var crossbow = new WeaponFacts(WeaponFamily.Crossbow, 5, DamageKind.Pierce);
        var javelin = new WeaponFacts(WeaponFamily.Thrown, 6, DamageKind.Pierce);

        var line = factory.Create(Troop(weapons: new[] { axe, sword, bow }), Profile(TroopRoleWeight.Medium, TroopRoleFunction.Line), "Line");
        var shock = factory.Create(Troop(weapons: new[] { sword, axe }), Profile(TroopRoleWeight.Heavy, TroopRoleFunction.Shock), "Shock");
        var spearman = factory.Create(Troop(weapons: new[] { sword, spear }), Profile(TroopRoleWeight.Medium, TroopRoleFunction.Spear), "Spear");
        var lancer = factory.Create(Troop(mounted: true, weapons: new[] { spear }), Profile(TroopRoleWeight.Heavy, TroopRoleFunction.ShockCavalry), "ShockCavalry");
        var unarmed = factory.Create(Troop(weapons: new WeaponFacts[0]), Profile(TroopRoleWeight.Light, TroopRoleFunction.Line), "Line");
        var bowman = factory.Create(Troop(weapons: new[] { bow, sword }), Profile(TroopRoleWeight.Light, TroopRoleFunction.Bowman), "Bowman");
        var crossbowman = factory.Create(Troop(weapons: new[] { crossbow, sword }), Profile(TroopRoleWeight.Medium, TroopRoleFunction.Crossbowman), "Crossbowman");
        var skirmisher = factory.Create(Troop(weapons: new[] { javelin, sword }), Profile(TroopRoleWeight.Light, TroopRoleFunction.Skirmisher), "Skirmisher");

        Assert.AreEqual(WeaponFamily.OneHanded, line.Melee.Family);
        Assert.IsTrue(line.Melee.Repeats);
        Assert.IsNull(line.Missile);

        Assert.AreEqual(WeaponFamily.TwoHanded, shock.Melee.Family);
        Assert.IsFalse(shock.Melee.Repeats);

        Assert.AreEqual(WeaponFamily.Polearm, spearman.Melee.Family);
        Assert.IsTrue(spearman.Melee.Repeats);

        Assert.AreEqual(WeaponFamily.Polearm, lancer.Melee.Family);
        Assert.IsFalse(lancer.Melee.Repeats);

        Assert.AreEqual(WeaponFamily.Unarmed, unarmed.Melee.Family);

        Assert.IsNotNull(bowman.Missile);
        Assert.AreEqual(WeaponFamily.Bow, bowman.Missile.Family);
        Assert.AreEqual(Rules.BowRange, bowman.Missile.Range);
        Assert.IsTrue(bowman.Missile.Repeats);

        Assert.IsNotNull(crossbowman.Missile);
        Assert.AreEqual(WeaponFamily.Crossbow, crossbowman.Missile.Family);
        Assert.AreEqual(Rules.CrossbowRange, crossbowman.Missile.Range);
        Assert.IsFalse(crossbowman.Missile.Repeats);
        Assert.AreEqual(2, crossbowman.Missile.MinActions);

        Assert.IsNotNull(skirmisher.Missile);
        Assert.AreEqual(WeaponFamily.Thrown, skirmisher.Missile.Family);
        Assert.AreEqual(Rules.ThrownRange, skirmisher.Missile.Range);
        Assert.IsTrue(skirmisher.Missile.Repeats);
    }

    [TestMethod]
    public void Create_AllRoles_SetsExpectedRoleCall()
    {
        var factory = new PieceFactory(Rules);
        var expected = new Dictionary<TroopRoleFunction, RoleCall>
        {
            [TroopRoleFunction.Line] = RoleCall.Watch,
            [TroopRoleFunction.Shieldbearer] = RoleCall.Watch,
            [TroopRoleFunction.Spear] = RoleCall.Watch,
            [TroopRoleFunction.Pike] = RoleCall.Watch,
            [TroopRoleFunction.Support] = RoleCall.Watch,
            [TroopRoleFunction.Captain] = RoleCall.Watch,
            [TroopRoleFunction.Commander] = RoleCall.Watch,
            [TroopRoleFunction.Bowman] = RoleCall.Volley,
            [TroopRoleFunction.Longbowman] = RoleCall.Volley,
            [TroopRoleFunction.Crossbowman] = RoleCall.Volley,
            [TroopRoleFunction.HybridArcher] = RoleCall.Volley,
            [TroopRoleFunction.Shock] = RoleCall.Shove,
            [TroopRoleFunction.Berserker] = RoleCall.Shove,
            [TroopRoleFunction.DualWielder] = RoleCall.Shove,
            [TroopRoleFunction.Beast] = RoleCall.Shove,
            [TroopRoleFunction.Skirmisher] = RoleCall.Skirmish,
            [TroopRoleFunction.MountedSkirmisher] = RoleCall.Skirmish,
            [TroopRoleFunction.Outrider] = RoleCall.Skirmish,
            [TroopRoleFunction.HorseArcher] = RoleCall.Skirmish,
            [TroopRoleFunction.MeleeCavalry] = RoleCall.Skirmish,
            [TroopRoleFunction.ShockCavalry] = RoleCall.Skirmish,
            [TroopRoleFunction.BeastRider] = RoleCall.Skirmish,
            [TroopRoleFunction.Machinery] = RoleCall.None,
            [TroopRoleFunction.Charioteer] = RoleCall.None,
        };

        foreach (var pair in expected)
        {
            var stats = factory.Create(Troop(), Profile(TroopRoleWeight.Medium, pair.Key), pair.Key.ToString());
            Assert.AreEqual(pair.Value, stats.Call, $"Unexpected RoleCall for {pair.Key}.");
        }
    }

    [TestMethod]
    public void Create_TheSameTroopInTwoKingdoms_TakesThePriceOfItsOwnKingdom()
    {
        var factory = new PieceFactory(Rules);
        var profile = Profile(TroopRoleWeight.Medium, TroopRoleFunction.Line);

        var squad = factory.Create(Troop() with { CultureId = "goblin" }, profile, "Line");

        Assert.AreEqual(PieceCost.Of(squad, "goblin"), squad.Cost);
        Assert.AreNotEqual(PieceCost.Of(squad), squad.Cost);
    }

    private static TroopRoleProfile Profile(TroopRoleWeight weight, TroopRoleFunction function, TroopTraits? traits = null) =>
        new(hasRole: true, weight, function, traits ?? TroopTraits.None);

    private static TroopFacts Troop(int level = 10, bool mounted = false, bool hasShield = false, int armourSum = 75, WeaponFacts[]? weapons = null) => new()
    {
        Id = "test_troop",
        Name = "Test Troop",
        CultureId = "test_culture",
        RaceId = 0,
        Level = level,
        Mounted = mounted,
        HasShield = hasShield,
        ArmourSum = armourSum,
        Weapons = weapons ?? new[] { new WeaponFacts(WeaponFamily.OneHanded, 1, DamageKind.Cut) },
    };
}
