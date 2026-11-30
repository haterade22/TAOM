using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The arithmetic of the five resistances of #1652 slice 4. The engine decides a knockdown, a knock-back and a dismount by
// "damage >= max health x Max(0, resistance - penetration)" (MissionCombatMechanicsHelper.DecideCombatEffect), and a stagger by
// "damage <= threshold" (DecideAgentShrugOffBlow), so a role raises the resistance or the threshold by a percent, as a Race Ability
// does (RaceAbilityService.Times). Fear scales the dread drain by one less the percent. Every gate is a positive requirement, so a
// value that is not a number is left as it was.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class ShockResistServiceTests
{
    private const float Delta = 0.0001f;

    private readonly TroopRoleService _sut = new TroopRoleService();

    // ---- a knock resistance, and a stagger threshold ----

    [DataTestMethod]
    [DataRow(0.5f, 100f, 1.0f)]
    [DataRow(0.5f, 50f, 0.75f)]
    [DataRow(0.5f, 0f, 0.5f)]
    [DataRow(0.5f, -50f, 0.25f)]
    [DataRow(0.5f, 300f, 2.0f)]
    [DataRow(0.5f, -90f, 0.05f)]
    public void ScaleResistance_RaisesTheResistanceByThePercent(float resistance, float percent, float expected)
    {
        Assert.AreEqual(expected, _sut.ScaleResistance(resistance, percent), Delta);
    }

    [DataTestMethod]
    [DataRow(1000f, 4.0f)]
    [DataRow(300f, 4.0f)]
    [DataRow(-90f, 0.1f)]
    [DataRow(-100f, 0.1f)]
    [DataRow(-500f, 0.1f)]
    [DataRow(float.PositiveInfinity, 4.0f)]
    [DataRow(float.NegativeInfinity, 0.1f)]
    public void ScaleResistance_APercentBeyondTheRowsRange_IsHeldToIt_SoItNeverReachesZeroNorTurnsNegative(float percent, float factor)
    {
        var scaled = _sut.ScaleResistance(1f, percent);

        Assert.AreEqual(factor, scaled, Delta);
        Assert.IsTrue(scaled > 0f);
    }

    [TestMethod]
    public void ScaleResistance_APercentThatIsNotANumber_LeavesTheResistanceAsItWas()
    {
        Assert.AreEqual(0.7f, _sut.ScaleResistance(0.7f, float.NaN));
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(0f)]
    [DataRow(-0.5f)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.MaxValue)]
    [DataRow(1e30f)]
    public void ScaleResistance_AResistanceThatIsNotPositiveAndFinite_IsReturnedUnchanged(float resistance)
    {
        var scaled = _sut.ScaleResistance(resistance, 100f);

        Assert.IsTrue(float.IsNaN(resistance) ? float.IsNaN(scaled) : scaled == resistance, "the engine's answer for a non-human is float.MaxValue and must stay it");
    }

    [TestMethod]
    public void ScaleResistance_JustUnderTheLimit_StaysFinite()
    {
        var scaled = _sut.ScaleResistance(TroopRoleService.UnboundedResistance * 0.99f, 300f);

        Assert.IsTrue(scaled > 0f && scaled < float.MaxValue);
    }

    [DataTestMethod]
    [DataRow(10f, 50f, 15f)]
    [DataRow(10f, -50f, 5f)]
    [DataRow(10f, 0f, 10f)]
    public void ScaleStaggerThreshold_RaisesTheThresholdByThePercent(float threshold, float percent, float expected)
    {
        Assert.AreEqual(expected, _sut.ScaleStaggerThreshold(threshold, percent), Delta);
    }

    [TestMethod]
    public void ScaleStaggerThreshold_NaNPercent_LeavesItAsItWas()
    {
        Assert.AreEqual(10f, _sut.ScaleStaggerThreshold(10f, float.NaN));
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(0f)]
    [DataRow(-3f)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.MaxValue)]
    public void ScaleStaggerThreshold_AThresholdThatIsNotPositiveAndFinite_IsReturnedUnchanged(float threshold)
    {
        var scaled = _sut.ScaleStaggerThreshold(threshold, 100f);

        Assert.IsTrue(float.IsNaN(threshold) ? float.IsNaN(scaled) : scaled == threshold);
    }

    // ---- fear ----

    [DataTestMethod]
    [DataRow(0f, 1f)]
    [DataRow(25f, 0.75f)]
    [DataRow(50f, 0.5f)]
    [DataRow(100f, 0f)]
    [DataRow(-50f, 1.5f)]
    [DataRow(-100f, 2f)]
    public void FearFactor_IsOneLessThePercent(float percent, float expected)
    {
        Assert.AreEqual(expected, _sut.FearFactor(percent), Delta);
    }

    [DataTestMethod]
    [DataRow(150f)]
    [DataRow(300f)]
    [DataRow(float.PositiveInfinity)]
    public void FearFactor_AResistanceOfAHundredOrMore_IsNoDrain_NeverNegative(float percent)
    {
        Assert.AreEqual(0f, _sut.FearFactor(percent));
    }

    [DataTestMethod]
    [DataRow(-101f)]
    [DataRow(-300f)]
    [DataRow(float.NegativeInfinity)]
    public void FearFactor_AWeaknessBeyondDouble_IsHeldToTwo(float percent)
    {
        Assert.AreEqual(2f, _sut.FearFactor(percent));
    }

    [TestMethod]
    public void FearFactor_APercentThatIsNotANumber_IsNoChange()
    {
        Assert.AreEqual(1f, _sut.FearFactor(float.NaN));
    }
}
