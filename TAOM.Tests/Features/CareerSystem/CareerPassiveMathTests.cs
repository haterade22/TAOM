using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.CareerSystem;

namespace TAOM.Tests.Features.CareerSystem;

[TestClass]
public class CareerPassiveMathTests
{
    // ── BoostAmmo (the Ammo passive arithmetic, extracted from OnAgentBuild) ──

    [TestMethod]
    public void BoostAmmo_PositiveBonus_RoundsMultiplicativeIncrease()
    {
        // 30 * (1 + 0.10) = 33
        Assert.AreEqual(33, CareerPassiveMath.BoostAmmo(modifiedMaxAmount: 30, currentAmount: 30, bonus: 0.10f));
    }

    [TestMethod]
    public void BoostAmmo_ZeroBonus_ReturnsCurrentUnchanged()
    {
        Assert.AreEqual(30, CareerPassiveMath.BoostAmmo(30, 30, 0f));
    }

    [TestMethod]
    public void BoostAmmo_NegativeBonus_ReturnsCurrentUnchanged()
    {
        Assert.AreEqual(30, CareerPassiveMath.BoostAmmo(30, 30, -0.5f));
    }

    [TestMethod]
    public void BoostAmmo_BoostBelowCurrent_DoesNotShrink()
    {
        // 20 * 1.10 = 22, but current is already 40 → never shrink below current.
        Assert.AreEqual(40, CareerPassiveMath.BoostAmmo(modifiedMaxAmount: 20, currentAmount: 40, bonus: 0.10f));
    }

    [TestMethod]
    public void BoostAmmo_ExceedsShortMax_ClampsToShortMaxValue()
    {
        // 30000 * 1.5 = 45000 > short.MaxValue → clamp to 32767 (engine stores ammo as short).
        Assert.AreEqual(short.MaxValue, CareerPassiveMath.BoostAmmo(modifiedMaxAmount: 30000, currentAmount: 30000, bonus: 0.50f));
    }

    // ── ScaleHuntScore (#614: StealthBonus lowers an enemy lord's score for hunting the hero's party) ──

    [TestMethod]
    public void ScaleHuntScore_PositiveStealth_LowersScore()
    {
        Assert.AreEqual(0.80f, CareerPassiveMath.ScaleHuntScore(1.0f, 0.20f), 0.001f);
    }

    [TestMethod]
    public void ScaleHuntScore_ZeroStealth_ReturnsScoreUnchanged()
    {
        Assert.AreEqual(0.73f, CareerPassiveMath.ScaleHuntScore(0.73f, 0f), 0.001f);
    }

    [TestMethod]
    public void ScaleHuntScore_NegativeStealth_ReturnsScoreUnchanged()
    {
        Assert.AreEqual(0.73f, CareerPassiveMath.ScaleHuntScore(0.73f, -0.5f), 0.001f);
    }

    [TestMethod]
    public void ScaleHuntScore_NaNOrInfiniteStealth_ReturnsScoreUnchanged()
    {
        Assert.AreEqual(0.73f, CareerPassiveMath.ScaleHuntScore(0.73f, float.NaN), 0.001f);
        Assert.AreEqual(0.73f, CareerPassiveMath.ScaleHuntScore(0.73f, float.PositiveInfinity), 0.001f);
    }

    [TestMethod]
    public void ScaleHuntScore_StealthAboveOne_FloorsAtZero()
    {
        Assert.AreEqual(0f, CareerPassiveMath.ScaleHuntScore(0.73f, 1.5f), 0.001f);
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    [DataRow(0f)]
    [DataRow(-0.4f)]
    public void ScaleHuntScore_ScoreNotAPositiveFiniteNumber_ReturnsItUnchanged(float score)
    {
        Assert.AreEqual(score, CareerPassiveMath.ScaleHuntScore(score, 0.20f));
    }
}
