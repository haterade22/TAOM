using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;

// The arithmetic of might and resist (#1652, slice 1): the attacker's damage changes by a percent for a melee blow or a
// missile, the victim takes a percent less of a damage type and of any missile. Both may be negative. Numbers and flags
// in, a number out: reading them off the engine's blow is the hooks' job.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class MightResistServiceTests
{
    private const float Delta = 0.0001f;
    private static readonly int Cut = (int)DamageTypes.Cut;
    private static readonly int Pierce = (int)DamageTypes.Pierce;
    private static readonly int Blunt = (int)DamageTypes.Blunt;

    private readonly TroopRoleService _sut = new TroopRoleService();

    private static TroopTraits Might(float melee, float missile = 0f) => new TroopTraits { Might = new MightTrait(melee, missile) };

    private static TroopTraits Resist(float cut = 0f, float pierce = 0f, float blunt = 0f, float missile = 0f) =>
        new TroopTraits { Resist = new ResistTrait(cut, pierce, blunt, missile) };

    private static TroopBlow Blow(bool melee = true, int damageType = -1, bool victimIsMount = false, float speed = 0f, ulong weaponClassBit = 0) =>
        new TroopBlow(speed, melee, victimIsMount, victimIsMount, 0, weaponClassBit, false, damageType);

    private float Scale(TroopTraits attacker, TroopTraits victim, TroopBlow blow, float damage = 100f) =>
        _sut.ScaleDamage(attacker, victim, in blow, damage);

    [TestMethod]
    public void TheDamageTypesTheServiceReads_AreTheEnginesOwnNumbers()
    {
        // AttackCollisionData.DamageType is an int of DamageTypes (Mission.cs:5522 casts it): cut 0, pierce 1, blunt 2.
        Assert.AreEqual(0, Cut);
        Assert.AreEqual(1, Pierce);
        Assert.AreEqual(2, Blunt);
        Assert.AreEqual(-1, (int)DamageTypes.Invalid);
    }

    [TestMethod]
    public void Might_Melee_ScalesMeleeOnly()
    {
        var attacker = Might(melee: 50f, missile: 0f);

        Assert.AreEqual(150f, Scale(attacker, TroopTraits.None, Blow(melee: true)), Delta);
        Assert.AreEqual(100f, Scale(attacker, TroopTraits.None, Blow(melee: false)), Delta);
    }

    [TestMethod]
    public void Might_Missile_ScalesMissileOnly()
    {
        var attacker = Might(melee: 0f, missile: 40f);

        Assert.AreEqual(140f, Scale(attacker, TroopTraits.None, Blow(melee: false)), Delta);
        Assert.AreEqual(100f, Scale(attacker, TroopTraits.None, Blow(melee: true)), Delta);
    }

    [TestMethod]
    public void Might_Negative_ReducesDamage()
    {
        Assert.AreEqual(75f, Scale(Might(melee: -25f), TroopTraits.None, Blow(melee: true)), Delta);
        Assert.AreEqual(60f, Scale(Might(melee: 0f, missile: -40f), TroopTraits.None, Blow(melee: false)), Delta);
    }

    [TestMethod]
    public void Might_Percent_IsOnTheSameScaleAsTheOtherTraits()
    {
        var attacker = new TroopTraits
        {
            Charge = new ChargeImpactTrait(3f, 6f, 40f, 0f),
            Might = new MightTrait(50f, 0f),
        };

        Assert.AreEqual(100f * 1.4f * 1.5f, Scale(attacker, TroopTraits.None, Blow(speed: 6f)), Delta, "charge, then might: factors multiply");
    }

    [DataTestMethod]
    [DataRow(0, 70f, 100f, 100f)]
    [DataRow(1, 100f, 70f, 100f)]
    [DataRow(2, 100f, 100f, 70f)]
    public void Resist_ByDamageType_ReducesThatTypeOnly(int type, float cut, float pierce, float blunt)
    {
        var victim = Resist(cut: type == 0 ? 30f : 0f, pierce: type == 1 ? 30f : 0f, blunt: type == 2 ? 30f : 0f);

        Assert.AreEqual(cut, Scale(TroopTraits.None, victim, Blow(damageType: Cut)), Delta, "cut blow");
        Assert.AreEqual(pierce, Scale(TroopTraits.None, victim, Blow(damageType: Pierce)), Delta, "pierce blow");
        Assert.AreEqual(blunt, Scale(TroopTraits.None, victim, Blow(damageType: Blunt)), Delta, "blunt blow");
    }

    [TestMethod]
    public void Resist_Cut_ReducesCutOnly()
    {
        var victim = Resist(cut: 40f);

        Assert.AreEqual(60f, Scale(TroopTraits.None, victim, Blow(damageType: Cut)), Delta);
        Assert.AreEqual(100f, Scale(TroopTraits.None, victim, Blow(damageType: Pierce)), Delta);
    }

    [TestMethod]
    public void Resist_Missile_AppliesToAnyMissile_NotToAMeleeBlow()
    {
        var victim = Resist(missile: 25f);

        Assert.AreEqual(75f, Scale(TroopTraits.None, victim, Blow(melee: false, damageType: Pierce)), Delta);
        Assert.AreEqual(75f, Scale(TroopTraits.None, victim, Blow(melee: false, damageType: Blunt)), Delta, "a thrown stone is a missile too");
        Assert.AreEqual(100f, Scale(TroopTraits.None, victim, Blow(melee: true, damageType: Pierce)), Delta);
    }

    [TestMethod]
    public void Resist_Missile_AndType_Multiply()
    {
        var victim = Resist(cut: 20f, pierce: 50f, missile: 50f);

        Assert.AreEqual(100f * 0.5f * 0.5f, Scale(TroopTraits.None, victim, Blow(melee: false, damageType: Pierce)), Delta, "an arrow: pierce and missile");
        Assert.AreEqual(100f * 0.5f * 0.8f, Scale(TroopTraits.None, victim, Blow(melee: false, damageType: Cut)), Delta, "a cutting missile: cut and missile");
        Assert.AreEqual(100f * 0.8f, Scale(TroopTraits.None, victim, Blow(melee: true, damageType: Cut)), Delta, "a cutting blow: cut only");
    }

    [TestMethod]
    public void Resist_Negative_Increases()
    {
        Assert.AreEqual(150f, Scale(TroopTraits.None, Resist(cut: -50f), Blow(damageType: Cut)), Delta);
        Assert.AreEqual(130f, Scale(TroopTraits.None, Resist(missile: -30f), Blow(melee: false, damageType: Pierce)), Delta);
    }

    [TestMethod]
    public void Resist_UnknownDamageType_AppliesOnlyTheMissilePercent()
    {
        var victim = Resist(cut: 30f, pierce: 30f, blunt: 30f, missile: 10f);

        Assert.AreEqual(100f, Scale(TroopTraits.None, victim, Blow(damageType: -1)), Delta, "no type, not a missile");
        Assert.AreEqual(90f, Scale(TroopTraits.None, victim, Blow(melee: false, damageType: -1)), Delta);
        Assert.AreEqual(100f, Scale(TroopTraits.None, victim, Blow(damageType: 3)), Delta, "a number past the enum is no type");
    }

    [TestMethod]
    public void Resist_VictimIsMount_Unchanged()
    {
        var victim = Resist(cut: 50f, missile: 50f);

        Assert.AreEqual(100f, Scale(TroopTraits.None, victim, Blow(damageType: Cut, victimIsMount: true)), Delta);
        Assert.AreEqual(100f, Scale(TroopTraits.None, victim, Blow(melee: false, damageType: Cut, victimIsMount: true)), Delta);
    }

    [TestMethod]
    public void Might_AndResist_Multiply()
    {
        Assert.AreEqual(100f * 1.5f * 0.6f, Scale(Might(50f), Resist(cut: 40f), Blow(damageType: Cut)), Delta);
    }

    [TestMethod]
    public void ScaleDamage_NeverBelowZero()
    {
        Assert.AreEqual(0f, Scale(Might(-150f), TroopTraits.None, Blow()), "a might below -100 would give a negative factor");
        Assert.AreEqual(0f, Scale(TroopTraits.None, Resist(cut: 150f), Blow(damageType: Cut)));
        Assert.AreEqual(0f, Scale(Might(-150f), Resist(cut: 150f), Blow(damageType: Cut)), "two negative factors would make a positive: the damage is still zero");
        Assert.AreEqual(0f, Scale(Might(10f), TroopTraits.None, Blow(), damage: -5f), "a negative damage in is zero out");
    }

    [TestMethod]
    public void ScaleDamage_NaNDamage_PassesThrough()
    {
        Assert.IsTrue(float.IsNaN(Scale(Might(50f), Resist(cut: 10f), Blow(damageType: Cut), damage: float.NaN)));
        Assert.IsTrue(float.IsNaN(Scale(TroopTraits.None, TroopTraits.None, Blow(), damage: float.NaN)), "as before");
    }

    [TestMethod]
    public void ScaleDamage_AppliedFlags_ReportMightAndResist()
    {
        var blow = Blow(damageType: Cut);

        _sut.ScaleDamage(Might(50f), TroopTraits.None, in blow, 100f, out var mightOnly);
        _sut.ScaleDamage(TroopTraits.None, Resist(cut: 20f), in blow, 100f, out var resistOnly);
        _sut.ScaleDamage(Might(50f), Resist(cut: 20f), in blow, 100f, out var both);
        _sut.ScaleDamage(TroopTraits.None, TroopTraits.None, in blow, 100f, out var none);

        Assert.AreEqual(DamageRules.Might, mightOnly);
        Assert.AreEqual(DamageRules.Resist, resistOnly);
        Assert.AreEqual(DamageRules.Might | DamageRules.Resist, both);
        Assert.AreEqual(DamageRules.None, none);
    }

    [TestMethod]
    public void ScaleDamage_AppliedFlags_AreSetOnlyWhenTheRuleCoversThisBlow()
    {
        var melee = Blow(melee: true, damageType: Pierce);
        var missile = Blow(melee: false, damageType: Pierce);

        _sut.ScaleDamage(Might(50f, 0f), TroopTraits.None, in missile, 100f, out var missileMight);
        _sut.ScaleDamage(TroopTraits.None, Resist(cut: 20f, missile: 0f), in melee, 100f, out var otherType);
        _sut.ScaleDamage(TroopTraits.None, Resist(cut: 20f, missile: 0f), in missile, 100f, out var missileOtherType);
        _sut.ScaleDamage(TroopTraits.None, Resist(cut: 20f, missile: 10f), in missile, 100f, out var missileRule);

        Assert.AreEqual(DamageRules.None, missileMight, "a melee might does nothing to a missile");
        Assert.AreEqual(DamageRules.None, otherType);
        Assert.AreEqual(DamageRules.None, missileOtherType);
        Assert.AreEqual(DamageRules.Resist, missileRule);
    }

    [TestMethod]
    public void ScaleDamage_AppliedFlags_ForAMountVictim_AreNotSet()
    {
        var blow = Blow(damageType: Cut, victimIsMount: true);

        _sut.ScaleDamage(TroopTraits.None, Resist(cut: 20f), in blow, 100f, out var applied);

        Assert.AreEqual(DamageRules.None, applied);
    }
}
