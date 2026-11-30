using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;

// The arithmetic of the two spear traits of #1652 slice 10: when a still spearman's thrust counts against a charging rider or mount, what it adds to the
// damage and to the rear chance, when a reach thrust adds knock-back penetration and when it softens a thrust that missed with the tip. Pure: plain numbers
// and flags in, a number or a verdict out. Every condition is broken alone, because a bonus that fires on one missing condition is the bug these guard
// against; every float that decides is tried as NaN, which must never satisfy a requirement.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SpearRulesTests
{
    private const float Delta = 0.0001f;

    private static readonly ulong OneHanded = 1UL << (int)WeaponClass.OneHandedPolearm;
    private static readonly ulong TwoHanded = 1UL << (int)WeaponClass.TwoHandedPolearm;
    private static readonly ulong LowGrip = 1UL << (int)WeaponClass.LowGripPolearm;
    private static readonly ulong Sword = 1UL << (int)WeaponClass.OneHandedSword;
    private static readonly ulong Javelin = 1UL << (int)WeaponClass.Javelin;

    private readonly TroopRoleService _sut = new TroopRoleService();

    private static SetSpearTrait Set(float mounted = 40f, float chance = 0.35f, float maxOwn = 0.5f, float minClosing = 3f) => new SetSpearTrait(mounted, chance, maxOwn, minClosing);

    /// <summary>A still foot soldier's polearm thrust at a rider doing six metres a second: every condition of the trait holds.</summary>
    private static TroopBlow Charge(float attackerSpeed = 0f, bool melee = true, bool thrust = true, ulong weapon = 0, bool attackerMounted = false, bool victimMounted = true,
        bool victimIsMount = false, float victimSpeed = 6f, bool nonTip = false) =>
        new TroopBlow(attackerSpeed, melee, victimMounted, victimIsMount, 0, weapon == 0 ? TwoHanded : weapon, thrust, 1, attackerMounted, victimSpeed, nonTip);

    private float Scale(TroopTraits attacker, TroopBlow blow, out DamageRules applied, float damage = 100f, TroopTraits? victim = null, float bane = 0f) =>
        _sut.ScaleDamage(attacker, victim ?? TroopTraits.None, in blow, damage, out applied, 0f, 0f, 0f, bane);

    private static TroopTraits Spearman(float mounted = 40f, float chance = 0.35f) => new TroopTraits { SetSpear = Set(mounted, chance) };

    // ---- setSpear: when it applies ----

    [TestMethod]
    public void SetSpear_AStillFootSpearmansThrustAtAChargingRider_RaisesTheDamageByThePercent()
    {
        var scaled = Scale(Spearman(), Charge(), out var applied);

        Assert.AreEqual(140f, scaled, Delta);
        Assert.AreEqual(DamageRules.SetSpear, applied);
    }

    [TestMethod]
    public void SetSpear_AThrustAtTheChargingMountItself_RaisesTheDamageToo()
    {
        var scaled = Scale(Spearman(), Charge(victimIsMount: true), out var applied);

        Assert.AreEqual(140f, scaled, Delta);
        Assert.AreEqual(DamageRules.SetSpear, applied);
    }

    [DataTestMethod]
    [DataRow("one-handed")]
    [DataRow("two-handed")]
    [DataRow("low-grip")]
    public void SetSpear_EachPolearmClass_Counts(string kind)
    {
        var bit = kind == "one-handed" ? OneHanded : kind == "two-handed" ? TwoHanded : LowGrip;

        Assert.AreEqual(140f, Scale(Spearman(), Charge(weapon: bit), out _), Delta, kind);
    }

    [TestMethod]
    public void SetSpear_TheSpeedLimitsAreInclusive_AtTheOwnSpeedLimitAndAtTheClosingSpeedItStillCounts()
    {
        Assert.AreEqual(140f, Scale(Spearman(), Charge(attackerSpeed: 0.5f, victimSpeed: 3f), out _), Delta);
    }

    [DataTestMethod]
    [DataRow("a swing, not a thrust")]
    [DataRow("a sword")]
    [DataRow("a javelin class")]
    [DataRow("a missile")]
    [DataRow("an attacker who moves")]
    [DataRow("an attacker just over the limit")]
    [DataRow("a mounted attacker")]
    [DataRow("a victim on foot")]
    [DataRow("a victim just under the closing speed")]
    [DataRow("a victim who backs away")]
    [DataRow("an attacker speed that is not a number")]
    [DataRow("a victim speed that is not a number")]
    [DataRow("a bare hand")]
    public void SetSpear_EachConditionBrokenAlone_GivesNoBonus(string broken)
    {
        var blow = broken switch
        {
            "a swing, not a thrust" => Charge(thrust: false),
            "a sword" => Charge(weapon: Sword),
            "a javelin class" => Charge(weapon: Javelin),
            "a missile" => Charge(melee: false),
            "an attacker who moves" => Charge(attackerSpeed: 3f),
            "an attacker just over the limit" => Charge(attackerSpeed: 0.51f),
            "a mounted attacker" => Charge(attackerMounted: true),
            "a victim on foot" => Charge(victimMounted: false),
            "a victim just under the closing speed" => Charge(victimSpeed: 2.99f),
            "a victim who backs away" => Charge(victimSpeed: -6f),
            "an attacker speed that is not a number" => Charge(attackerSpeed: float.NaN),
            "a victim speed that is not a number" => Charge(victimSpeed: float.NaN),
            _ => new TroopBlow(0f, true, true, false, 0, 0UL, true, 1, false, 6f, false),
        };

        var scaled = Scale(Spearman(), blow, out var applied);

        Assert.AreEqual(100f, scaled, Delta, broken);
        Assert.AreEqual(DamageRules.None, applied, broken);
    }

    [TestMethod]
    public void SetSpear_TheRowsOwnSpeeds_MoveTheLimits()
    {
        var loose = new TroopTraits { SetSpear = Set(maxOwn: 2f, minClosing: 8f) };

        Assert.AreEqual(140f, Scale(loose, Charge(attackerSpeed: 1.5f, victimSpeed: 8f), out _), Delta);
        Assert.AreEqual(100f, Scale(loose, Charge(attackerSpeed: 1.5f, victimSpeed: 7f), out _), Delta, "7 is under this row's closing speed of 8");
        Assert.AreEqual(100f, Scale(loose, Charge(attackerSpeed: 2.5f, victimSpeed: 9f), out _), Delta, "2.5 is over this row's own speed of 2");
    }

    [TestMethod]
    public void SetSpear_ATraitOfARearChanceAlone_AddsNoDamage()
    {
        var scaled = Scale(Spearman(mounted: 0f, chance: 0.4f), Charge(), out var applied);

        Assert.AreEqual(100f, scaled, Delta);
        Assert.AreEqual(DamageRules.None, applied);
    }

    [TestMethod]
    public void SetSpear_NoTrait_IsUnchanged()
    {
        Assert.AreEqual(100f, Scale(TroopTraits.None, Charge(), out var applied), Delta);
        Assert.AreEqual(DamageRules.None, applied);
    }

    // ---- setSpear: how it stacks ----

    [TestMethod]
    public void SetSpear_StacksWithBonusVsByMultiplication()
    {
        var attacker = new TroopTraits { SetSpear = Set(40f), BonusVs = new BonusVsTrait(30f, new Dictionary<int, float>()) };

        var scaled = Scale(attacker, Charge(), out var applied);

        Assert.AreEqual(182f, scaled, Delta, "100 x 1.3 (bonusVs, mounted) x 1.4 (setSpear), never 1.7");
        Assert.AreEqual(DamageRules.Bonus | DamageRules.SetSpear, applied);
    }

    [TestMethod]
    public void SetSpear_IsOneMoreFactor_AfterBane_AndMultipliesTheOthers()
    {
        var attacker = new TroopTraits { SetSpear = Set(40f), Might = new MightTrait(50f, 0f) };

        var scaled = Scale(attacker, Charge(), out var applied, bane: 50f);

        Assert.AreEqual(315f, scaled, Delta, "100 x 1.5 (might) x 1.5 (bane) x 1.4 (setSpear)");
        Assert.AreEqual(DamageRules.Might | DamageRules.Bane | DamageRules.SetSpear, applied);
    }

    [TestMethod]
    public void SetSpear_ADamageThatIsNotANumber_PassesThrough()
    {
        Assert.IsTrue(float.IsNaN(Scale(Spearman(), Charge(), out _, damage: float.NaN)));
    }

    [TestMethod]
    public void SetSpear_ABlowItChanged_IsNeverBelowZero()
    {
        Assert.AreEqual(0f, Scale(Spearman(), Charge(), out _, damage: -5f), Delta);
    }

    // ---- reach: the non-tip thrust ----

    private static TroopTraits Reaching(float penetration = 0.08f, float nonTip = 100f) => new TroopTraits { Reach = new ReachTrait(penetration, nonTip) };

    [TestMethod]
    public void Reach_APolearmThrustThatMissedWithTheTip_DoublesTheDamageAtOneHundredPercent()
    {
        var scaled = Scale(Reaching(), Charge(victimMounted: false, nonTip: true), out var applied, damage: 15f);

        Assert.AreEqual(30f, scaled, Delta, "the engine's 0.15 becomes 0.30 of the blow");
        Assert.AreEqual(DamageRules.NonTip, applied);
    }

    [TestMethod]
    public void Reach_TheFactorIsOnePlusThePercent_UpToTheTopOfTheRange()
    {
        Assert.AreEqual(60f, Scale(Reaching(nonTip: 500f), Charge(victimMounted: false, nonTip: true), out _, damage: 10f), Delta);
        Assert.AreEqual(12f, Scale(Reaching(nonTip: 20f), Charge(victimMounted: false, nonTip: true), out _, damage: 10f), Delta);
    }

    [DataTestMethod]
    [DataRow("a thrust that hit with the tip")]
    [DataRow("a swing")]
    [DataRow("a sword")]
    [DataRow("a missile")]
    [DataRow("a bare hand")]
    public void Reach_EachConditionBrokenAlone_LeavesTheDamage(string broken)
    {
        var blow = broken switch
        {
            "a thrust that hit with the tip" => Charge(victimMounted: false, nonTip: false),
            "a swing" => Charge(victimMounted: false, thrust: false, nonTip: true),
            "a sword" => Charge(victimMounted: false, weapon: Sword, nonTip: true),
            "a missile" => Charge(victimMounted: false, melee: false, nonTip: true),
            _ => new TroopBlow(0f, true, false, false, 0, 0UL, true, 1, false, float.NaN, true),
        };

        var scaled = Scale(Reaching(), blow, out var applied, damage: 15f);

        Assert.AreEqual(15f, scaled, Delta, broken);
        Assert.AreEqual(DamageRules.None, applied, broken);
    }

    [TestMethod]
    public void Reach_APenetrationAlone_AddsNoDamage()
    {
        Assert.AreEqual(15f, Scale(Reaching(nonTip: 0f), Charge(victimMounted: false, nonTip: true), out _, damage: 15f), Delta);
    }

    [TestMethod]
    public void Reach_ADamageThatIsNotANumber_PassesThrough()
    {
        Assert.IsTrue(float.IsNaN(Scale(Reaching(), Charge(victimMounted: false, nonTip: true), out _, damage: float.NaN)));
    }

    [TestMethod]
    public void Reach_AndSetSpear_MultiplyEachOther()
    {
        var attacker = new TroopTraits { SetSpear = Set(40f), Reach = new ReachTrait(0.08f, 100f) };

        var scaled = Scale(attacker, Charge(nonTip: true), out var applied, damage: 10f);

        Assert.AreEqual(28f, scaled, Delta, "10 x 1.4 x 2");
        Assert.AreEqual(DamageRules.SetSpear | DamageRules.NonTip, applied);
    }

    // ---- the rear chance ----

    [TestMethod]
    public void RearChance_EveryConditionHolding_IsTheRowsChance()
    {
        Assert.AreEqual(0.35f, SpearRules.RearChance(Set(), Charge(victimMounted: true, victimIsMount: true), tipHit: true, canRear: true), Delta);
    }

    [DataTestMethod]
    [DataRow("a mount that cannot rear")]
    [DataRow("a thrust that did not hit with the tip")]
    [DataRow("a rider, not the mount")]
    [DataRow("a slow mount")]
    [DataRow("a mount that is not a number fast")]
    [DataRow("a moving attacker")]
    [DataRow("a mounted attacker")]
    [DataRow("a swing")]
    [DataRow("a sword")]
    [DataRow("a missile")]
    [DataRow("a chance that is not a number")]
    [DataRow("a chance below zero")]
    public void RearChance_EachConditionBrokenAlone_IsZero(string broken)
    {
        var set = Set();
        var blow = Charge(victimMounted: true, victimIsMount: true);
        var tip = true;
        var canRear = true;
        switch (broken)
        {
            case "a mount that cannot rear": canRear = false; break;
            case "a thrust that did not hit with the tip": tip = false; break;
            case "a rider, not the mount": blow = Charge(victimMounted: true, victimIsMount: false); break;
            case "a slow mount": blow = Charge(victimIsMount: true, victimSpeed: 2f); break;
            case "a mount that is not a number fast": blow = Charge(victimIsMount: true, victimSpeed: float.NaN); break;
            case "a moving attacker": blow = Charge(victimIsMount: true, attackerSpeed: 2f); break;
            case "a mounted attacker": blow = Charge(victimIsMount: true, attackerMounted: true); break;
            case "a swing": blow = Charge(victimIsMount: true, thrust: false); break;
            case "a sword": blow = Charge(victimIsMount: true, weapon: Sword); break;
            case "a missile": blow = Charge(victimIsMount: true, melee: false); break;
            case "a chance that is not a number": set = Set(chance: float.NaN); break;
            default: set = Set(chance: -0.2f); break;
        }

        Assert.AreEqual(0f, SpearRules.RearChance(set, blow, tip, canRear), broken);
    }

    [TestMethod]
    public void RearChance_NoTrait_IsZero()
    {
        Assert.AreEqual(0f, SpearRules.RearChance(null, Charge(victimIsMount: true), tipHit: true, canRear: true));
    }

    [TestMethod]
    public void RearChance_NeedsNoWideGripNoLengthAndNoDamage_ARowOfNothingElseRearsAMount()
    {
        // The engine's own rule needs WideGrip, a weapon over 120 long and 15 damage; the blow here carries none of them, because the rule reads none.
        var oneHanded = Charge(weapon: OneHanded, victimIsMount: true);

        Assert.AreEqual(0.35f, SpearRules.RearChance(Set(), oneHanded, tipHit: true, canRear: true), Delta);
    }

    [DataTestMethod]
    [DataRow(0.20f, 0.35f, true)]
    [DataRow(0.00f, 0.35f, true)]
    [DataRow(0.35f, 0.35f, false)]
    [DataRow(0.90f, 0.35f, false)]
    [DataRow(0.20f, 0.00f, false)]
    [DataRow(0.00f, 0.00f, false)]
    [DataRow(0.20f, -1.00f, false)]
    public void Rears_TheRollMustBeUnderTheChance(float roll, float chance, bool expected)
    {
        Assert.AreEqual(expected, SpearRules.Rears(chance, roll));
    }

    [TestMethod]
    public void Rears_ARollOrAChanceThatIsNotANumber_IsFalse()
    {
        Assert.IsFalse(SpearRules.Rears(0.35f, float.NaN));
        Assert.IsFalse(SpearRules.Rears(float.NaN, 0.1f));
        Assert.IsFalse(SpearRules.Rears(float.NaN, float.NaN));
    }

    [DataTestMethod]
    [DataRow(-0.5f, 1f, true)]
    [DataRow(-0.35f, 1f, false)]
    [DataRow(-0.36f, 0.01f, true)]
    [DataRow(-0.9f, 0f, false)]
    [DataRow(-0.9f, -1f, false)]
    [DataRow(0.5f, 1f, false)]
    public void FacesTheSpear_TheEnginesTwoConditions_BladeAgainstTheHorsesFrontAndTheBlowAheadOfIt(float bladeDot, float aheadDot, bool expected)
    {
        Assert.AreEqual(expected, SpearRules.FacesTheSpear(bladeDot, aheadDot));
    }

    [TestMethod]
    public void FacesTheSpear_ADotThatIsNotANumber_IsFalse()
    {
        Assert.IsFalse(SpearRules.FacesTheSpear(float.NaN, 1f));
        Assert.IsFalse(SpearRules.FacesTheSpear(-0.9f, float.NaN));
    }

    // ---- reach: the knock-back penetration ----

    [TestMethod]
    public void KnockbackPenetration_APolearmThrustThatHitWithTheTip_IsTheTraitsPenetration()
    {
        var reach = new ReachTrait(0.08f, 100f);

        Assert.AreEqual(0.08f, SpearRules.KnockbackPenetration(reach, melee: true, thrust: true, tipHit: true, TwoHanded), Delta);
        Assert.AreEqual(0.08f, SpearRules.KnockbackPenetration(reach, melee: true, thrust: true, tipHit: true, OneHanded), Delta);
        Assert.AreEqual(0.08f, SpearRules.KnockbackPenetration(reach, melee: true, thrust: true, tipHit: true, LowGrip), Delta);
    }

    [DataTestMethod]
    [DataRow("a swing")]
    [DataRow("a thrust that missed with the tip")]
    [DataRow("a sword")]
    [DataRow("a bare hand")]
    [DataRow("a missile")]
    [DataRow("a penetration of nothing")]
    [DataRow("no trait")]
    public void KnockbackPenetration_EachConditionBrokenAlone_IsZero(string broken)
    {
        var reach = new ReachTrait(broken == "a penetration of nothing" ? 0f : 0.08f, 100f);
        var melee = broken != "a missile";
        var thrust = broken != "a swing";
        var tip = broken != "a thrust that missed with the tip";
        var weapon = broken == "a sword" ? Sword : broken == "a bare hand" ? 0UL : TwoHanded;

        Assert.AreEqual(0f, SpearRules.KnockbackPenetration(broken == "no trait" ? null : reach, melee, thrust, tip, weapon), broken);
    }

    [TestMethod]
    public void AddPenetration_AddsTheReachToTheEnginesOwn_AndLeavesTheEnginesAnswerWhenThereIsNone()
    {
        Assert.AreEqual(0.18f, SpearRules.AddPenetration(0.1f, 0.08f), Delta);
        Assert.AreEqual(0.08f, SpearRules.AddPenetration(0f, 0.08f), Delta);
        Assert.AreEqual(0.1f, SpearRules.AddPenetration(0.1f, 0f), Delta);
        Assert.AreEqual(0.1f, SpearRules.AddPenetration(0.1f, float.NaN), Delta);
    }

    [TestMethod]
    public void AddPenetration_AnEngineValueThatIsNotANumber_PassesThrough()
    {
        Assert.IsTrue(float.IsNaN(SpearRules.AddPenetration(float.NaN, 0.08f)));
    }

    [DataTestMethod]
    [DataRow(0, true)]
    [DataRow(1, true)]
    [DataRow(2, true)]
    [DataRow(3, true)]
    [DataRow(4, true)]
    [DataRow(5, true)]
    [DataRow(-1, false)]
    [DataRow(6, false)]
    [DataRow(7, false)]
    [DataRow(8, false)]
    public void IsKnockBackSpot_IsTheEnginesHeadToShouldersRange(int bodyPart, bool expected)
    {
        Assert.AreEqual(expected, SpearRules.IsKnockBackSpot(bodyPart));
    }

    [TestMethod]
    public void IsPolearm_IsTheThreePolearmClassesOnly()
    {
        Assert.IsTrue(SpearRules.IsPolearm(OneHanded) && SpearRules.IsPolearm(TwoHanded) && SpearRules.IsPolearm(LowGrip));
        Assert.IsFalse(SpearRules.IsPolearm(Sword));
        Assert.IsFalse(SpearRules.IsPolearm(Javelin));
        Assert.IsFalse(SpearRules.IsPolearm(0UL));
    }
}
