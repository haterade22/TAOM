using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The melee and charge auras of #1652 slice 7 in the damage arithmetic. The melee percent joins the attacker's might percent for a melee blow, before the
// row range is applied (as the rage of slice 6 does); the charge percent joins the charge impact's own damage percent, so it acts only for an attacker that
// has a charge trait, and grows with his speed as that trait does. Each blow a boost changed carries its own flag so the check line can count it.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class AuraDamageServiceTests
{
    private const float Delta = 0.0001f;

    private readonly TroopRoleService _sut = new TroopRoleService();

    private static TroopBlow Blow(bool melee = true, float speed = 0f) => new TroopBlow(speed, melee, false, false, 0, 0UL, false, 0);

    private static TroopTraits Might(float melee) => new TroopTraits { Might = new MightTrait(melee, 0f) };

    private static TroopTraits Charging(float damagePercent = 25f) => new TroopTraits { Charge = new ChargeImpactTrait(3f, 6f, damagePercent, 0f) };

    private float Scale(TroopTraits attacker, TroopBlow blow, float auraMelee, float auraCharge, out DamageRules applied, float damage = 100f, float rage = 0f) =>
        _sut.ScaleDamage(attacker, TroopTraits.None, in blow, damage, out applied, rage, auraMelee, auraCharge);

    // ---- melee ----

    [TestMethod]
    public void AuraMelee_AMeleeBlow_IsRaisedByItsPercent()
    {
        var scaled = Scale(TroopTraits.None, Blow(), 10f, 0f, out var applied);

        Assert.AreEqual(110f, scaled, Delta);
        Assert.AreEqual(DamageRules.AuraMelee, applied);
    }

    [TestMethod]
    public void AuraMelee_ScalesMeleeOnly_AMissileIsLeftAlone()
    {
        var scaled = Scale(TroopTraits.None, Blow(melee: false), 10f, 0f, out var applied);

        Assert.AreEqual(100f, scaled, Delta);
        Assert.AreEqual(DamageRules.None, applied);
    }

    [TestMethod]
    public void AuraMelee_AddsToTheAttackersMightPercent_NotAFactorOnTopOfIt()
    {
        var scaled = Scale(Might(10f), Blow(), 5f, 0f, out var applied);

        Assert.AreEqual(115f, scaled, Delta, "10 and 5 add to 15 percent; two factors would give 115.5");
        Assert.AreEqual(DamageRules.Might | DamageRules.AuraMelee, applied);
    }

    [TestMethod]
    public void AuraMelee_AndARage_AddTogether_EachCountedForItself()
    {
        var scaled = Scale(TroopTraits.None, Blow(), 10f, 0f, out var applied, rage: 20f);

        Assert.AreEqual(130f, scaled, Delta);
        Assert.AreEqual(DamageRules.AuraMelee | DamageRules.Rage, applied);
    }

    [TestMethod]
    public void AuraMelee_OnAnAttackerWhoseMightIsNegative_CancelsPartOfIt()
    {
        var scaled = Scale(Might(-30f), Blow(), 20f, 0f, out var applied);

        Assert.AreEqual(90f, scaled, Delta);
        Assert.AreEqual(DamageRules.Might | DamageRules.AuraMelee, applied);
    }

    [TestMethod]
    public void AuraMelee_TheSumIsHeldToTheRangeOfOneRow()
    {
        var scaled = Scale(Might(295f), Blow(), 100f, 0f, out _);

        Assert.AreEqual(400f, scaled, Delta, "might never passes 300 percent, an aura or no aura");
    }

    [TestMethod]
    public void AuraMelee_ThatTakesTheSumUnderTheFloor_NeverGivesANegativeFactor()
    {
        var scaled = Scale(Might(-90f), Blow(), 0.001f, 0f, out _);

        Assert.IsTrue(scaled >= 0f);
    }

    [DataTestMethod]
    [DataRow(0f)]
    [DataRow(-5f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    public void AuraMelee_APercentThatIsNotAPositiveNumber_ChangesNothing(float percent)
    {
        var scaled = Scale(Might(10f), Blow(), percent, 0f, out var applied);

        Assert.AreEqual(110f, scaled, Delta);
        Assert.AreEqual(DamageRules.Might, applied);
    }

    [TestMethod]
    public void AuraMelee_ADamageThatIsNotANumber_PassesThrough()
    {
        var scaled = Scale(TroopTraits.None, Blow(), 10f, 0f, out _, damage: float.NaN);

        Assert.IsTrue(float.IsNaN(scaled));
    }

    [TestMethod]
    public void AuraMelee_ANegativeDamage_IsHeldAtZero_AsEveryMightIs()
    {
        var scaled = Scale(TroopTraits.None, Blow(), 10f, 0f, out _, damage: -5f);

        Assert.AreEqual(0f, scaled);
    }

    // ---- charge ----

    [TestMethod]
    public void AuraCharge_AddsToTheChargePercent_ForAnAttackerWithChargeImpact()
    {
        var plain = Scale(Charging(25f), Blow(speed: 6f), 0f, 0f, out _);
        var scaled = Scale(Charging(25f), Blow(speed: 6f), 0f, 10f, out var applied);

        Assert.AreEqual(125f, plain, Delta);
        Assert.AreEqual(135f, scaled, Delta, "25 and 10 add to 35 percent at full speed");
        Assert.AreEqual(DamageRules.Charge | DamageRules.AuraCharge, applied);
    }

    [TestMethod]
    public void AuraCharge_GrowsWithTheChargeCurve_AsTheTraitsOwnPercentDoes()
    {
        var scaled = Scale(Charging(25f), Blow(speed: 4.5f), 0f, 10f, out _);

        Assert.AreEqual(117.5f, scaled, Delta, "half way up the charge: half of 35 percent");
    }

    [TestMethod]
    public void AuraCharge_AnAttackerWithNoChargeImpact_GainsNothing()
    {
        var scaled = Scale(TroopTraits.None, Blow(speed: 6f), 0f, 10f, out var applied);

        Assert.AreEqual(100f, scaled, Delta);
        Assert.AreEqual(DamageRules.None, applied);
    }

    [TestMethod]
    public void AuraCharge_BelowTheChargesMinimumSpeed_ChangesNoBlow_SoCountsNone()
    {
        var scaled = Scale(Charging(25f), Blow(speed: 2f), 0f, 10f, out var applied);

        Assert.AreEqual(100f, scaled, Delta);
        Assert.AreEqual(DamageRules.None, applied, "a blow the boost did not change is not counted");
    }

    [TestMethod]
    public void AuraCharge_AMissile_IsNotACharge()
    {
        var scaled = Scale(Charging(25f), Blow(melee: false, speed: 6f), 0f, 10f, out var applied);

        Assert.AreEqual(100f, scaled, Delta);
        Assert.AreEqual(DamageRules.None, applied);
    }

    [DataTestMethod]
    [DataRow(0f)]
    [DataRow(-5f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    public void AuraCharge_APercentThatIsNotAPositiveNumber_ChangesNothing(float percent)
    {
        var scaled = Scale(Charging(25f), Blow(speed: 6f), 0f, percent, out var applied);

        Assert.AreEqual(125f, scaled, Delta);
        Assert.AreEqual(DamageRules.Charge, applied);
    }

    [TestMethod]
    public void AuraCharge_ADamageThatIsNotANumber_PassesThrough()
    {
        var scaled = Scale(Charging(25f), Blow(speed: 6f), 0f, 10f, out _, damage: float.NaN);

        Assert.IsTrue(float.IsNaN(scaled));
    }

    [TestMethod]
    public void AuraCharge_ASpeedThatIsNotANumber_IsNoChargeAtAll()
    {
        var scaled = Scale(Charging(25f), Blow(speed: float.NaN), 0f, 10f, out var applied);

        Assert.AreEqual(100f, scaled, Delta);
        Assert.AreEqual(DamageRules.None, applied);
    }

    // ---- both, and the old paths ----

    [TestMethod]
    public void AuraMeleeAndAuraCharge_MultiplyAsTheDamageKindsDo()
    {
        var scaled = Scale(Charging(25f), Blow(speed: 6f), 10f, 10f, out var applied);

        Assert.AreEqual(100f * 1.35f * 1.10f, scaled, Delta);
        Assert.AreEqual(DamageRules.Charge | DamageRules.AuraCharge | DamageRules.AuraMelee, applied);
    }

    [TestMethod]
    public void NoAura_TheOldOverloadsAnswerAsTheyDid()
    {
        var blow = Blow(speed: 6f);

        Assert.AreEqual(125f, _sut.ScaleDamage(Charging(25f), TroopTraits.None, in blow, 100f), Delta);
        Assert.AreEqual(125f, _sut.ScaleDamage(Charging(25f), TroopTraits.None, in blow, 100f, out var applied), Delta);
        Assert.AreEqual(DamageRules.Charge, applied);
    }

    [TestMethod]
    public void TheDynamicOverload_CarriesTheAurasToo()
    {
        var blow = Blow(speed: 6f);
        var inputs = default(DynamicInputs);

        var scaled = _sut.ScaleDamage(Charging(25f), TroopTraits.None, in blow, in inputs, in inputs, 100f, out var applied, 0f, 10f, 10f);

        Assert.AreEqual(100f * 1.35f * 1.10f, scaled, Delta);
        Assert.AreEqual(DamageRules.Charge | DamageRules.AuraCharge | DamageRules.AuraMelee, applied);
    }

    // ---- the factor Stamina asks for ----

    [TestMethod]
    public void RegenFactor_IsOnePlusThePercent()
    {
        Assert.AreEqual(1.25f, _sut.RegenFactor(25f), Delta);
        Assert.AreEqual(3f, _sut.RegenFactor(200f), Delta);
    }

    [DataTestMethod]
    [DataRow(0f)]
    [DataRow(-30f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    public void RegenFactor_APercentThatIsNotAPositiveNumber_IsNoBoost(float percent)
    {
        Assert.AreEqual(1f, _sut.RegenFactor(percent));
    }

    // ---- morale: the rally's own rule, with a strength that grew ----

    [TestMethod]
    public void MoraleGain_IsTheStrengthTimesTheSeconds_ToTheCeiling()
    {
        Assert.AreEqual(2f, _sut.MoraleGain(2f, 70f, isSource: false, alreadyRallied: false, morale: 60f, elapsed: 1f), Delta);
        Assert.AreEqual(1f, _sut.MoraleGain(2f, 70f, false, false, morale: 69f, elapsed: 1f), Delta, "the rest of the way to the ceiling");
        Assert.AreEqual(0f, _sut.MoraleGain(2f, 70f, false, false, morale: 70f, elapsed: 1f), "at the ceiling nothing");
    }

    [TestMethod]
    public void MoraleGain_NothingForTheSource_ForAnAllyAlreadyRalliedThisRound_OrForNumbersThatAreNone()
    {
        Assert.AreEqual(0f, _sut.MoraleGain(2f, 70f, true, false, 50f, 1f));
        Assert.AreEqual(0f, _sut.MoraleGain(2f, 70f, false, true, 50f, 1f), "the first morale source of a round gives, a stronger one that comes second does not");
        Assert.AreEqual(0f, _sut.MoraleGain(float.NaN, 70f, false, false, 50f, 1f));
        Assert.AreEqual(0f, _sut.MoraleGain(2f, 70f, false, false, -1f, 1f), "the engine's -1 is no morale");
        Assert.AreEqual(0f, _sut.MoraleGain(2f, 70f, false, false, 50f, 0f));
    }

    [TestMethod]
    public void RallyGain_IsMoraleGainOfTheRallyRow_AsItWas()
    {
        var rally = new RallyAuraTrait(8f, 1.5f, 70f);

        Assert.AreEqual(_sut.MoraleGain(1.5f, 70f, false, false, 60f, 1f), _sut.RallyGain(rally, false, false, 60f, 1f));
        Assert.AreEqual(1.5f, _sut.RallyGain(rally, false, false, 60f, 1f), Delta);
    }
}
