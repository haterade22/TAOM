using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;

// The damage traits' arithmetic. The service sees numbers and flags only; reading them off the engine's blow is the
// hooks' job (TroopRoleHooksTests). The ids and classes in these tests are invented or engine enums, and the code
// under test names no culture, troop or race.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class TroopRoleServiceTests
{
    private const float Delta = 0.0001f;
    private const int OtherRaceId = 3;
    private const int TrollRaceId = 7;

    private readonly TroopRoleService _sut = new TroopRoleService();

    private static ulong Bit(WeaponClass weaponClass) => 1UL << (int)weaponClass;

    private static TroopTraits Charge(float damagePercent, float knockdownChance = 0f, float minSpeed = 3f, float fullSpeed = 6f) =>
        new TroopTraits { Charge = new ChargeImpactTrait(minSpeed, fullSpeed, damagePercent, knockdownChance) };

    private static TroopTraits Bonus(float mountedPercent, params (int Race, float Percent)[] races)
    {
        var percents = new Dictionary<int, float>();
        foreach (var (race, percent) in races)
            percents[race] = percent;
        return new TroopTraits { BonusVs = new BonusVsTrait(mountedPercent, percents) };
    }

    private static TroopTraits Weak(params WeakToRule[] rules) =>
        new TroopTraits { WeakTo = rules };

    private static TroopTraits Ward(float chance) =>
        new TroopTraits { MissileWardChance = chance };

    private static TroopTraits Pierce(float share) =>
        new TroopTraits { ArmorPiercingShare = share };

    private static TroopBlow Blow(float speed = 0f, bool melee = true, bool victimMounted = false, bool victimIsMount = false,
        int victimRaceId = 0, ulong weaponClassBit = 0, bool thrust = false) =>
        new TroopBlow(speed, melee, victimMounted, victimIsMount, victimRaceId, weaponClassBit, thrust);

    private float Scale(TroopTraits attacker, TroopTraits victim, TroopBlow blow, float damage = 100f) =>
        _sut.ScaleDamage(attacker, victim, in blow, damage);

    [TestMethod]
    public void ScaleDamage_NoTraits_ReturnsTheDamage()
    {
        Assert.AreEqual(100f, Scale(TroopTraits.None, TroopTraits.None, Blow(speed: 9f, victimMounted: true, thrust: true)));
    }

    [TestMethod]
    public void ChargeImpact_BelowMinSpeed_NoBonus()
    {
        Assert.AreEqual(100f, Scale(Charge(40), TroopTraits.None, Blow(speed: 3f)), Delta, "at the minimum the factor is zero");
        Assert.AreEqual(100f, Scale(Charge(40), TroopTraits.None, Blow(speed: 1f)), Delta);
        Assert.AreEqual(100f, Scale(Charge(40), TroopTraits.None, Blow(speed: float.NaN)), "a speed that is not a number fails the gate");
    }

    [TestMethod]
    public void ChargeImpact_ScalesLinearly_ToFullSpeed()
    {
        Assert.AreEqual(120f, Scale(Charge(40), TroopTraits.None, Blow(speed: 4.5f)), Delta, "half way up is half the percent");
        Assert.AreEqual(140f, Scale(Charge(40), TroopTraits.None, Blow(speed: 6f)), Delta);
        Assert.AreEqual(140f, Scale(Charge(40), TroopTraits.None, Blow(speed: 12f)), Delta, "faster than full speed adds nothing");
    }

    [TestMethod]
    public void ChargeImpact_Missile_NoBonus()
    {
        Assert.AreEqual(100f, Scale(Charge(40), TroopTraits.None, Blow(speed: 6f, melee: false)));
    }

    [TestMethod]
    public void BonusVs_Rider_And_Mount_GetMountedPercent()
    {
        var spear = Bonus(30);

        Assert.AreEqual(130f, Scale(spear, TroopTraits.None, Blow(victimMounted: true)), Delta, "a rider");
        Assert.AreEqual(130f, Scale(spear, TroopTraits.None, Blow(victimMounted: true, victimIsMount: true)), Delta, "his mount");
        Assert.AreEqual(100f, Scale(spear, TroopTraits.None, Blow()), Delta, "a man on foot");
    }

    [TestMethod]
    public void BonusVs_Race_GetsRacePercent()
    {
        var spear = Bonus(30, (TrollRaceId, 50f));

        Assert.AreEqual(150f, Scale(spear, TroopTraits.None, Blow(victimRaceId: TrollRaceId)), Delta);
    }

    [TestMethod]
    public void BonusVs_RiderOfTheRace_GetsBothPercents()
    {
        var spear = Bonus(30, (TrollRaceId, 50f));

        Assert.AreEqual(180f, Scale(spear, TroopTraits.None, Blow(victimMounted: true, victimRaceId: TrollRaceId)), Delta);
    }

    [TestMethod]
    public void BonusVs_Race_VictimIsMount_NoRacePercent()
    {
        var spear = Bonus(0, (TrollRaceId, 50f));

        Assert.AreEqual(100f, Scale(spear, TroopTraits.None, Blow(victimMounted: true, victimIsMount: true, victimRaceId: TrollRaceId)), Delta,
            "the mount is not of its rider's race");
    }

    [TestMethod]
    public void BonusVs_FootVictimOfOtherRace_Unchanged()
    {
        var spear = Bonus(30, (TrollRaceId, 50f));

        Assert.AreEqual(100f, Scale(spear, TroopTraits.None, Blow(victimRaceId: OtherRaceId)), Delta);
    }

    [TestMethod]
    public void WeakTo_PolearmThrust_Raises()
    {
        var weak = Weak(new WeakToRule(Bit(WeaponClass.OneHandedPolearm) | Bit(WeaponClass.TwoHandedPolearm), thrustOnly: true, percent: 50f));

        Assert.AreEqual(150f, Scale(TroopTraits.None, weak, Blow(weaponClassBit: Bit(WeaponClass.TwoHandedPolearm), thrust: true)), Delta);
    }

    [TestMethod]
    public void WeakTo_PolearmSwing_Unchanged_WhenThrustOnly()
    {
        var weak = Weak(new WeakToRule(Bit(WeaponClass.OneHandedPolearm), thrustOnly: true, percent: 50f));

        Assert.AreEqual(100f, Scale(TroopTraits.None, weak, Blow(weaponClassBit: Bit(WeaponClass.OneHandedPolearm), thrust: false)), Delta);
    }

    [TestMethod]
    public void WeakTo_PolearmSwing_Raises_WhenNotThrustOnly()
    {
        var weak = Weak(new WeakToRule(Bit(WeaponClass.OneHandedPolearm), thrustOnly: false, percent: 50f));

        Assert.AreEqual(150f, Scale(TroopTraits.None, weak, Blow(weaponClassBit: Bit(WeaponClass.OneHandedPolearm), thrust: false)), Delta);
    }

    [TestMethod]
    public void WeakTo_OtherWeaponClassOrNone_Unchanged()
    {
        var weak = Weak(new WeakToRule(Bit(WeaponClass.OneHandedPolearm), thrustOnly: false, percent: 50f));

        Assert.AreEqual(100f, Scale(TroopTraits.None, weak, Blow(weaponClassBit: Bit(WeaponClass.OneHandedSword))), Delta);
        Assert.AreEqual(100f, Scale(TroopTraits.None, weak, Blow(weaponClassBit: 0UL)), Delta, "a bare hand has no weapon class");
    }

    [TestMethod]
    public void WeakTo_VictimIsMount_Unchanged()
    {
        var weak = Weak(new WeakToRule(Bit(WeaponClass.OneHandedPolearm), thrustOnly: false, percent: 50f));

        Assert.AreEqual(100f, Scale(TroopTraits.None, weak, Blow(weaponClassBit: Bit(WeaponClass.OneHandedPolearm), victimMounted: true, victimIsMount: true)), Delta);
    }

    [TestMethod]
    public void WeakTo_TwoRulesThatCover_AddTheirPercents()
    {
        var weak = Weak(
            new WeakToRule(Bit(WeaponClass.OneHandedPolearm), thrustOnly: false, percent: 50f),
            new WeakToRule(Bit(WeaponClass.OneHandedPolearm) | Bit(WeaponClass.Mace), thrustOnly: false, percent: 20f),
            new WeakToRule(Bit(WeaponClass.Mace), thrustOnly: false, percent: 90f));

        Assert.AreEqual(170f, Scale(TroopTraits.None, weak, Blow(weaponClassBit: Bit(WeaponClass.OneHandedPolearm))), Delta);
    }

    [TestMethod]
    public void ScaleDamage_AttackerAndVictimTraits_Multiply()
    {
        var weak = Weak(new WeakToRule(Bit(WeaponClass.OneHandedSword), thrustOnly: false, percent: 50f));
        var blow = Blow(speed: 6f, victimMounted: true, weaponClassBit: Bit(WeaponClass.OneHandedSword));
        var attacker = new TroopTraits { Charge = new ChargeImpactTrait(3f, 6f, 40f, 0f), BonusVs = new BonusVsTrait(30f, new Dictionary<int, float>()) };

        Assert.AreEqual(100f * 1.4f * 1.3f * 1.5f, Scale(attacker, weak, blow), Delta);
    }

    [TestMethod]
    public void ChargeKnockdown_NullWithoutTrait_TrueBelowChance()
    {
        Assert.IsNull(_sut.ChargeKnockdown(TroopTraits.None, 6f, 0f, 0f), "no trait, no opinion");
        Assert.IsNull(_sut.ChargeKnockdown(Charge(40, knockdownChance: 0f), 6f, 0f, 0f), "a charge with no knockdown chance has no opinion");
        Assert.IsTrue(_sut.ChargeKnockdown(Charge(40, knockdownChance: 0.3f), 6f, 0.29f, 0f));
        Assert.IsNull(_sut.ChargeKnockdown(Charge(40, knockdownChance: 0.3f), 6f, 0.31f, 0f), "a roll above the chance is no opinion, never false");
    }

    [TestMethod]
    public void CanKnockDown_OnlyAChargeWithAChanceAboveZero()
    {
        Assert.IsFalse(_sut.CanKnockDown(TroopTraits.None));
        Assert.IsFalse(_sut.CanKnockDown(Charge(40, knockdownChance: 0f)), "168 shock cavalry types have damage and no chance: the hook draws no roll for them");
        Assert.IsFalse(_sut.CanKnockDown(Charge(40, knockdownChance: float.NaN)));
        Assert.IsTrue(_sut.CanKnockDown(Charge(40, knockdownChance: 0.1f)));
    }

    [TestMethod]
    public void ChargeKnockdown_ChanceScalesWithSpeed()
    {
        var traits = Charge(40, knockdownChance: 0.4f);

        Assert.IsTrue(_sut.ChargeKnockdown(traits, 4.5f, 0.19f, 0f), "half speed is half the chance");
        Assert.IsNull(_sut.ChargeKnockdown(traits, 4.5f, 0.21f, 0f));
        Assert.IsNull(_sut.ChargeKnockdown(traits, 3f, 0f, 0f), "at the minimum speed the chance is zero");
        Assert.IsNull(_sut.ChargeKnockdown(traits, float.NaN, 0f, 0f), "a speed that is not a number fails the gate");
        Assert.IsNull(_sut.ChargeKnockdown(traits, 6f, float.NaN, 0f), "a roll that is not a number fails the gate");
    }

    [TestMethod]
    public void Ward_NoShield_Never()
    {
        Assert.IsFalse(_sut.WardsMissile(Ward(1f), shieldInHand: false, roll: 0f));
    }

    [TestMethod]
    public void Ward_NoTrait_Never()
    {
        Assert.IsFalse(_sut.WardsMissile(TroopTraits.None, shieldInHand: true, roll: 0f));
    }

    [TestMethod]
    public void Ward_RollBelowChance_Ignores_RollAbove_DoesNot()
    {
        Assert.IsTrue(_sut.WardsMissile(Ward(0.5f), shieldInHand: true, roll: 0.49f));
        Assert.IsFalse(_sut.WardsMissile(Ward(0.5f), shieldInHand: true, roll: 0.5f));
        Assert.IsFalse(_sut.WardsMissile(Ward(0.5f), shieldInHand: true, roll: float.NaN));
    }

    [TestMethod]
    public void PierceArmor_ReducesByShare_ClampedTo01()
    {
        Assert.AreEqual(75f, _sut.PierceArmor(Pierce(0.25f), 100f), Delta);
        Assert.AreEqual(0f, _sut.PierceArmor(Pierce(1.5f), 100f), Delta, "a share above one ignores all the armour");
        Assert.AreEqual(100f, _sut.PierceArmor(Pierce(-0.5f), 100f), Delta, "a share below zero changes nothing");
        Assert.AreEqual(100f, _sut.PierceArmor(Pierce(float.NaN), 100f), "a share that is not a number changes nothing");
        Assert.AreEqual(100f, _sut.PierceArmor(TroopTraits.None, 100f));
    }

    private DamageRules Applied(TroopTraits attacker, TroopTraits victim, TroopBlow blow)
    {
        _sut.ScaleDamage(attacker, victim, in blow, 100f, out var applied);
        return applied;
    }

    [TestMethod]
    public void ScaleDamage_NoTraits_AppliesNoRule()
    {
        Assert.AreEqual(DamageRules.None, Applied(TroopTraits.None, TroopTraits.None, Blow(speed: 9f, victimMounted: true, thrust: true)));
    }

    [TestMethod]
    public void ScaleDamage_ChargeAtSpeed_AppliesOnlyTheChargeRule()
    {
        Assert.AreEqual(DamageRules.Charge, Applied(Charge(40), TroopTraits.None, Blow(speed: 6f)));
        Assert.AreEqual(DamageRules.None, Applied(Charge(40), TroopTraits.None, Blow(speed: 2f)), "below the minimum speed it changed nothing");
    }

    [TestMethod]
    public void ScaleDamage_BonusAndWeakness_ApplyTheirOwnRules()
    {
        var weak = Weak(new WeakToRule(Bit(WeaponClass.OneHandedSword), thrustOnly: false, percent: 50f));

        Assert.AreEqual(DamageRules.Bonus, Applied(Bonus(30f), TroopTraits.None, Blow(victimMounted: true)));
        Assert.AreEqual(DamageRules.Weak, Applied(TroopTraits.None, weak, Blow(weaponClassBit: Bit(WeaponClass.OneHandedSword))));
        Assert.AreEqual(DamageRules.None, Applied(Bonus(30f), weak, Blow(weaponClassBit: Bit(WeaponClass.Dagger))), "the bonus needs a rider and the weakness needs its weapon");
    }

    [TestMethod]
    public void ScaleDamage_AllThreeRules_AreReportedTogether_AndTheDamageIsTheSame()
    {
        var weak = Weak(new WeakToRule(Bit(WeaponClass.OneHandedSword), thrustOnly: false, percent: 50f));
        var blow = Blow(speed: 6f, victimMounted: true, weaponClassBit: Bit(WeaponClass.OneHandedSword));
        var attacker = new TroopTraits { Charge = new ChargeImpactTrait(3f, 6f, 40f, 0f), BonusVs = new BonusVsTrait(30f, new Dictionary<int, float>()) };

        var damage = _sut.ScaleDamage(attacker, weak, in blow, 100f, out var applied);

        Assert.AreEqual(DamageRules.Charge | DamageRules.Bonus | DamageRules.Weak, applied);
        Assert.AreEqual(Scale(attacker, weak, blow), damage, "the four-argument overload answers the same number");
    }

    [TestMethod]
    public void ChargeKnockdown_TheVictimsKnockdownResist_LowersTheChance()
    {
        var traits = Charge(40, knockdownChance: 0.4f);

        Assert.IsTrue(_sut.ChargeKnockdown(traits, 6f, 0.39f, 0f), "no resist: the whole chance");
        Assert.IsTrue(_sut.ChargeKnockdown(traits, 6f, 0.19f, 50f), "half the chance at 50");
        Assert.IsNull(_sut.ChargeKnockdown(traits, 6f, 0.21f, 50f));
        Assert.IsNull(_sut.ChargeKnockdown(traits, 6f, 0f, 100f), "a full resist is never knocked down by a role charge");
        Assert.IsNull(_sut.ChargeKnockdown(traits, 6f, 0f, 250f));
        Assert.IsTrue(_sut.ChargeKnockdown(traits, 6f, 0.59f, -50f), "a negative resist raises it");
        Assert.IsTrue(_sut.ChargeKnockdown(traits, 6f, 0.39f, float.NaN), "a percent that is not a number changes nothing");
    }
}
