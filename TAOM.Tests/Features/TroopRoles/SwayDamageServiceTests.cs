using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The rage of #1652 slice 6 in the damage arithmetic: the percent joins the attacker's might percent for a melee blow, before the clamp, and
// the blow it changed carries its own flag so the sway line can count it. No rage is a service that answers as it did.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SwayDamageServiceTests
{
    private const float Delta = 0.0001f;

    private readonly TroopRoleService _sut = new TroopRoleService();

    private static TroopBlow Blow(bool melee = true, bool victimIsMount = false) => new TroopBlow(0f, melee, victimIsMount, victimIsMount, 0, 0UL, false, 0);

    private static TroopTraits Might(float melee, float missile = 0f) => new TroopTraits { Might = new MightTrait(melee, missile) };

    private float Scale(TroopTraits attacker, TroopBlow blow, float rage, out DamageRules applied, float damage = 100f) =>
        _sut.ScaleDamage(attacker, TroopTraits.None, in blow, damage, out applied, rage);

    [TestMethod]
    public void Rage_AMeleeBlowFromARagingAttacker_IsRaisedByItsPercent()
    {
        var scaled = Scale(TroopTraits.None, Blow(), 25f, out var applied);

        Assert.AreEqual(125f, scaled, Delta);
        Assert.AreEqual(DamageRules.Rage, applied);
    }

    [TestMethod]
    public void Rage_AMissile_IsNotRaised()
    {
        var scaled = Scale(TroopTraits.None, Blow(melee: false), 25f, out var applied);

        Assert.AreEqual(100f, scaled, Delta);
        Assert.AreEqual(DamageRules.None, applied);
    }

    [TestMethod]
    public void Rage_AddsToTheAttackersOwnMightPercent_NotAFactorOnTopOfIt()
    {
        var scaled = Scale(Might(melee: 10f), Blow(), 25f, out var applied);

        Assert.AreEqual(135f, scaled, Delta, "10 and 25 add to 35 percent; two factors would give 137.5");
        Assert.AreEqual(DamageRules.Might | DamageRules.Rage, applied);
    }

    [TestMethod]
    public void Rage_OnAnAttackerWhoseMightIsNegative_CancelsPartOfIt()
    {
        var scaled = Scale(Might(melee: -30f), Blow(), 20f, out var applied);

        Assert.AreEqual(90f, scaled, Delta);
        Assert.IsTrue((applied & DamageRules.Rage) != 0);
    }

    [TestMethod]
    public void Rage_NoPercent_ChangesNothing_AndRaisesNoFlag()
    {
        var scaled = Scale(Might(melee: 10f), Blow(), 0f, out var applied);

        Assert.AreEqual(110f, scaled, Delta);
        Assert.AreEqual(DamageRules.Might, applied);
    }

    [TestMethod]
    public void Rage_APercentThatIsNotPositiveOrNotANumber_ChangesNothing()
    {
        Assert.AreEqual(100f, Scale(TroopTraits.None, Blow(), -20f, out var a), Delta);
        Assert.AreEqual(DamageRules.None, a);
        Assert.AreEqual(100f, Scale(TroopTraits.None, Blow(), float.NaN, out var b), Delta);
        Assert.AreEqual(DamageRules.None, b);
    }

    [TestMethod]
    public void Rage_TheSumWithMight_IsHeldToTheRangeOfOneRow()
    {
        var scaled = Scale(Might(melee: 290f), Blow(), 100f, out _);

        Assert.AreEqual(400f, scaled, Delta, "300 percent at most");
    }

    [TestMethod]
    public void Rage_AgainstAMount_StillRaisesTheAttackersDamage()
    {
        Assert.AreEqual(120f, Scale(TroopTraits.None, Blow(victimIsMount: true), 20f, out _), Delta, "rage is the attacker's, whoever he strikes");
    }

    [TestMethod]
    public void Rage_BesideADynamicMight_DoesNotRaiseTheDynamicFlag()
    {
        var blow = Blow();
        var inputs = default(DynamicInputs);

        var scaled = _sut.ScaleDamage(TroopTraits.None, TroopTraits.None, in blow, in inputs, in inputs, 100f, out var applied, 25f);

        Assert.AreEqual(125f, scaled, Delta);
        Assert.AreEqual(DamageRules.Rage, applied, "the dynamic flag is for a rule with a condition, not for the rage");
    }

    [TestMethod]
    public void ScaleDamage_WithNoRage_AnswersAsItDid()
    {
        var blow = Blow();
        var traits = Might(melee: 50f);

        var plain = _sut.ScaleDamage(traits, TroopTraits.None, in blow, 100f, out var plainApplied);
        var zero = _sut.ScaleDamage(traits, TroopTraits.None, in blow, 100f, out var zeroApplied, 0f);

        Assert.AreEqual(plain, zero);
        Assert.AreEqual(plainApplied, zeroApplied);
    }
}
