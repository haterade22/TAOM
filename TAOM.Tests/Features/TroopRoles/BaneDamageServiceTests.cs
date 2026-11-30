using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The bane of #1652 slice 8 in the damage arithmetic: the percent the hook read from the weapon and the victim's race is one more factor, after might
// and resist and before the final clamp. It never reaches a mount, a percent that is not positive is no bane, and a blow it changed carries its own flag.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class BaneDamageServiceTests
{
    private const float Delta = 0.0001f;

    private readonly TroopRoleService _sut = new TroopRoleService();

    private static TroopBlow Blow(bool melee = true, bool victimIsMount = false) => new TroopBlow(0f, melee, victimIsMount, victimIsMount, 0, 0UL, false, 0);

    private float Scale(TroopTraits attacker, TroopTraits victim, TroopBlow blow, float bane, out DamageRules applied, float damage = 100f) =>
        _sut.ScaleDamage(attacker, victim, in blow, damage, out applied, 0f, 0f, 0f, bane);

    [TestMethod]
    public void Bane_APercent_RaisesTheDamageByIt()
    {
        var scaled = Scale(TroopTraits.None, TroopTraits.None, Blow(), 40f, out var applied);

        Assert.AreEqual(140f, scaled, Delta);
        Assert.AreEqual(DamageRules.Bane, applied);
    }

    [TestMethod]
    public void Bane_AMissileBlow_IsRaisedToo()
    {
        Assert.AreEqual(150f, Scale(TroopTraits.None, TroopTraits.None, Blow(melee: false), 50f, out var applied), Delta);
        Assert.AreEqual(DamageRules.Bane, applied);
    }

    [TestMethod]
    public void Bane_MultipliesAfterMightAndResist_AsOneFactorOfItsOwn()
    {
        var attacker = new TroopTraits { Might = new MightTrait(50f, 0f) };
        var withResist = new TroopTraits { Resist = new ResistTrait(20f, 20f, 20f, 20f) };

        var scaled = Scale(attacker, withResist, new TroopBlow(0f, true, false, false, 0, 0UL, false, damageType: 0), 100f, out var applied);

        Assert.AreEqual(240f, scaled, Delta, "100 x 1.5 (might) x 0.8 (resist) x 2 (bane)");
        Assert.AreEqual(DamageRules.Might | DamageRules.Resist | DamageRules.Bane, applied);
    }

    [TestMethod]
    public void Bane_AddsNothingToMight_ItIsAFactorNotAPercentOfTheSameSum()
    {
        var attacker = new TroopTraits { Might = new MightTrait(100f, 0f) };

        var scaled = Scale(attacker, TroopTraits.None, Blow(), 100f, out _);

        Assert.AreEqual(400f, scaled, Delta, "2 x 2: percents of one kind add, the kinds multiply");
    }

    [TestMethod]
    public void Bane_VictimIsAMount_NoBane()
    {
        var scaled = Scale(TroopTraits.None, TroopTraits.None, Blow(victimIsMount: true), 100f, out var applied);

        Assert.AreEqual(100f, scaled, Delta);
        Assert.AreEqual(DamageRules.None, applied);
    }

    [TestMethod]
    public void Bane_NotAPositiveNumber_IsNoBane()
    {
        foreach (var percent in new[] { 0f, -10f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            var scaled = Scale(TroopTraits.None, TroopTraits.None, Blow(), percent, out var applied);

            Assert.AreEqual(100f, scaled, Delta, "percent " + percent);
            Assert.AreEqual(DamageRules.None, applied);
        }
    }

    [TestMethod]
    public void Bane_NaNDamage_PassesThrough()
    {
        var scaled = Scale(TroopTraits.None, TroopTraits.None, Blow(), 50f, out _, damage: float.NaN);

        Assert.IsTrue(float.IsNaN(scaled));
    }

    [TestMethod]
    public void Bane_TheFinalClamp_NeverReturnsLessThanZeroForABlowItChanged()
    {
        var scaled = Scale(TroopTraits.None, TroopTraits.None, Blow(), 100f, out _, damage: -5f);

        Assert.AreEqual(0f, scaled);
    }

    [TestMethod]
    public void Bane_NoPercent_LeavesANegativeDamageAsItWas()
    {
        Assert.AreEqual(-5f, Scale(TroopTraits.None, TroopTraits.None, Blow(), 0f, out _, damage: -5f), "the clamp belongs to the traits that changed the blow");
    }

    [TestMethod]
    public void Bane_WithTheDynamicOverload_IsTheSameFactor()
    {
        var blow = Blow();
        var inputs = default(DynamicInputs);

        var scaled = _sut.ScaleDamage(TroopTraits.None, TroopTraits.None, in blow, in inputs, in inputs, 100f, out var applied, 0f, 0f, 0f, 30f);

        Assert.AreEqual(130f, scaled, Delta);
        Assert.AreEqual(DamageRules.Bane, applied);
    }
}
