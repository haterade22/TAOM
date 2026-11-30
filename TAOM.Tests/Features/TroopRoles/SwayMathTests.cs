using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;

// The arithmetic of morale sway (#1652 slices 5 and 6): the per-death loss and gain, the numbers factor, the drift and how it is applied, the
// chieftain's shake and the rage window. Numbers in, a number out, so every rule has a plain test and a value that is not a number never
// passes as one.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SwayMathTests
{
    private const float Delta = 0.0001f;

    private static SwayTrait Trait(float casualtyLoss = 1f, float killGain = 1f, float numbers = 0f, float winning = 0f, float leaderLoss = 0f, float rageSeconds = 0f, float ragePercent = 0f) =>
        new SwayTrait(casualtyLoss, killGain, numbers, winning, leaderLoss, rageSeconds, ragePercent);

    private static TeamReading Team(float ratio, float own = 0f, float enemy = 0f) => new TeamReading(true, ratio, own, enemy, false, false);

    [TestMethod]
    public void TheBounds_AreTheDesignsNumbers()
    {
        Assert.AreEqual(5f, SwayMath.DriftFloor, "the drift never takes morale under 5");
        Assert.AreEqual(1f, SwayMath.ShakeFloor, "the chieftain's shake never takes it under 1");
        Assert.AreEqual(0.5f, SwayMath.MinNumbersFactor);
        Assert.AreEqual(2f, SwayMath.MaxNumbersFactor);
        Assert.IsTrue(SwayMath.DriftFloor > 0.01f && SwayMath.ShakeFloor > 0.01f, "both are above the panic line (CommonAIComponent.MoraleThresholdForPanicking), so neither routs by itself");
    }

    // The numbers factor: the board's ratio is enemy over own, so a side that outnumbers its enemy has a ratio under one.

    [TestMethod]
    public void NumbersFactor_OutnumberingSideLosesLess()
    {
        Assert.AreEqual(0.7071f, SwayMath.NumbersFactor(0.5f, 1f), Delta, "two to one: ratio 0.5, factor 0.5 ^ 0.5");
        Assert.AreEqual(0.5f, SwayMath.NumbersFactor(0.5f, 2f), Delta, "a weight of 2 squares it away");
    }

    [TestMethod]
    public void NumbersFactor_OutnumberedSideLosesMore()
    {
        Assert.AreEqual(1.4142f, SwayMath.NumbersFactor(2f, 1f), Delta);
    }

    [TestMethod]
    public void NumbersFactor_EvenSides_IsOne()
    {
        Assert.AreEqual(1f, SwayMath.NumbersFactor(1f, 1.5f), Delta);
    }

    [TestMethod]
    public void NumbersFactor_ClampedHalfToTwo()
    {
        Assert.AreEqual(0.5f, SwayMath.NumbersFactor(0.25f, 1f), Delta, "exactly at the floor");
        Assert.AreEqual(0.5f, SwayMath.NumbersFactor(0.01f, 1f), Delta, "far under it");
        Assert.AreEqual(0.5f, SwayMath.NumbersFactor(0f, 1f), Delta, "no enemy at all is the floor, not zero");
        Assert.AreEqual(2f, SwayMath.NumbersFactor(4f, 1f), Delta, "exactly at the ceiling");
        Assert.AreEqual(2f, SwayMath.NumbersFactor(16f, 3f), Delta, "far over it");
    }

    [TestMethod]
    public void NumbersFactor_WeightZero_IsOneWhateverTheRatio()
    {
        Assert.AreEqual(1f, SwayMath.NumbersFactor(0.1f, 0f));
        Assert.AreEqual(1f, SwayMath.NumbersFactor(9f, 0f));
        Assert.AreEqual(1f, SwayMath.NumbersFactor(0f, 0f));
    }

    [TestMethod]
    public void NumbersFactor_NaNOrMissingBoard_IsOne()
    {
        Assert.AreEqual(1f, SwayMath.NumbersFactor(float.NaN, 1f), "a team the board has no ratio for");
        Assert.AreEqual(1f, SwayMath.NumbersFactor(-1f, 1f), "a ratio that cannot be one");
        Assert.AreEqual(1f, SwayMath.NumbersFactor(float.PositiveInfinity, 1f), "nor can this");
        Assert.AreEqual(1f, SwayMath.NumbersFactor(2f, float.NaN), "a weight that is not a number");
        Assert.AreEqual(1f, SwayMath.NumbersFactor(2f, -1f), "a weight below zero");
    }

    // Per-death loss and gain.

    [TestMethod]
    public void Loss_ScaledByDyingCultureAndNumbers()
    {
        var trait = Trait(casualtyLoss: 0.5f, numbers: 1f);

        Assert.AreEqual(2f, SwayMath.Loss(4f, trait, 1f), Delta, "even sides: only the culture's multiplier");
        Assert.AreEqual(1f, SwayMath.Loss(4f, trait, 0.25f), Delta, "outnumbering four to one: half of that again");
        Assert.AreEqual(4f, SwayMath.Loss(4f, trait, 4f), Delta, "outnumbered four to one: twice the factor, so 4 x 0.5 x 2");
    }

    [TestMethod]
    public void Loss_NoTraitOrAnEngineLossThatIsNotPositive_IsTheEnginesOwn()
    {
        Assert.AreEqual(4f, SwayMath.Loss(4f, null, 0.25f));
        Assert.AreEqual(0f, SwayMath.Loss(0f, Trait(casualtyLoss: 2f), 1f));
        Assert.IsTrue(float.IsNaN(SwayMath.Loss(float.NaN, Trait(casualtyLoss: 2f), 1f)), "a value that is not a number is returned as it was");
    }

    [TestMethod]
    public void Loss_ACultureThatCaresNothing_LosesNothing()
    {
        Assert.AreEqual(0f, SwayMath.Loss(4f, Trait(casualtyLoss: 0f), 1f));
    }

    [TestMethod]
    public void Loss_ATraitThatChangesNothing_IsTheEnginesOwnNumber()
    {
        Assert.AreEqual(4f, SwayMath.Loss(4f, Trait(), 0.1f), "numbers 0 and a multiplier of 1 leave the loss alone whatever the ratio");
    }

    [TestMethod]
    public void Gain_ScaledByKillerCulture()
    {
        Assert.AreEqual(6f, SwayMath.Gain(3f, Trait(killGain: 2f)), Delta);
        Assert.AreEqual(0f, SwayMath.Gain(3f, Trait(killGain: 0f)), Delta);
        Assert.AreEqual(3f, SwayMath.Gain(3f, Trait(killGain: 1f)), Delta);
    }

    [TestMethod]
    public void Gain_NullTraitOrABadEngineNumber_Unchanged()
    {
        Assert.AreEqual(3f, SwayMath.Gain(3f, null));
        Assert.AreEqual(0f, SwayMath.Gain(0f, Trait(killGain: 2f)));
        Assert.IsTrue(float.IsNaN(SwayMath.Gain(float.NaN, Trait(killGain: 2f))));
    }

    [TestMethod]
    public void Gain_IsNotScaledByTheNumbersFactor()
    {
        Assert.AreEqual(3f, SwayMath.Gain(3f, Trait(numbers: 3f)), Delta, "only the dying side's loss reads the board");
    }

    // The drift, in morale points a second.

    [TestMethod]
    public void Drift_WinningAndOutnumbering_IsPositive()
    {
        var drift = SwayMath.Drift(Trait(winning: 1f, numbers: 1f), Team(ratio: 0.25f, own: 0.1f, enemy: 0.4f));

        Assert.AreEqual(0.8f, drift, Delta, "0.3 from the removed shares, and 0.5 from four to one");
    }

    [TestMethod]
    public void Drift_LosingAndOutnumbered_IsNegative()
    {
        var drift = SwayMath.Drift(Trait(winning: 1f, numbers: 1f), Team(ratio: 4f, own: 0.4f, enemy: 0.1f));

        Assert.AreEqual(-0.8f, drift, Delta);
    }

    [TestMethod]
    public void Drift_TheNumbersTermAlone_IsHalfTheClampedLogTimesTheWeight()
    {
        Assert.AreEqual(0.25f, SwayMath.Drift(Trait(numbers: 1f), Team(ratio: 0.70710678f)), Delta, "own over enemy 1.41: log2 is 0.5, times 0.5");
        Assert.AreEqual(0.5f, SwayMath.Drift(Trait(numbers: 1f), Team(ratio: 0.5f)), Delta, "two to one: log2 is 1, times 0.5");
        Assert.AreEqual(0.5f, SwayMath.Drift(Trait(numbers: 1f), Team(ratio: 0.125f)), Delta, "the log is clamped to one, so eight to one reads as two to one");
        Assert.AreEqual(-0.5f, SwayMath.Drift(Trait(numbers: 1f), Team(ratio: 8f)), Delta, "and the same the other way");
        Assert.AreEqual(1f, SwayMath.Drift(Trait(numbers: 2f), Team(ratio: 0.5f)), Delta, "the weight multiplies it");
        Assert.AreEqual(0f, SwayMath.Drift(Trait(numbers: 1f), Team(ratio: 1f)), Delta, "even sides");
    }

    [TestMethod]
    public void Drift_TheWinningTermAlone_IsTheWeightTimesTheGapInRemovedShares()
    {
        Assert.AreEqual(0.3f, SwayMath.Drift(Trait(winning: 1f), Team(ratio: float.NaN, own: 0.1f, enemy: 0.4f)), Delta);
        Assert.AreEqual(-0.2f, SwayMath.Drift(Trait(winning: 1f), Team(ratio: float.NaN, own: 0.5f, enemy: 0.3f)), Delta);
    }

    [TestMethod]
    public void Drift_ClampedToOne()
    {
        Assert.AreEqual(1f, SwayMath.Drift(Trait(winning: 3f, numbers: 3f), Team(ratio: 0.1f, own: 0f, enemy: 0.9f)), Delta);
        Assert.AreEqual(-1f, SwayMath.Drift(Trait(winning: 3f, numbers: 3f), Team(ratio: 10f, own: 0.9f, enemy: 0f)), Delta);
    }

    [TestMethod]
    public void Drift_NoEnemyLeft_ReadsAsTheMostOutnumberingThereIs()
    {
        Assert.AreEqual(0.5f, SwayMath.Drift(Trait(numbers: 1f), Team(ratio: 0f)), Delta);
    }

    [TestMethod]
    public void Drift_NaNInputs_Zero()
    {
        Assert.AreEqual(0f, SwayMath.Drift(Trait(winning: 1f, numbers: 1f), Team(float.NaN, float.NaN, float.NaN)));
        Assert.AreEqual(0f, SwayMath.Drift(Trait(winning: 1f, numbers: 1f), Team(float.PositiveInfinity, float.PositiveInfinity, float.NegativeInfinity)));
    }

    [TestMethod]
    public void Drift_ATermWhoseInputIsNotANumber_IsLeftOut_NotTheWholeDrift()
    {
        Assert.AreEqual(0.5f, SwayMath.Drift(Trait(winning: 1f, numbers: 1f), Team(ratio: 0.5f, own: float.NaN, enemy: 0.2f)), Delta, "the shares are unusable, the ratio still counts");
        Assert.AreEqual(0.3f, SwayMath.Drift(Trait(winning: 1f, numbers: 1f), Team(ratio: float.NaN, own: 0.1f, enemy: 0.4f)), Delta, "the ratio is unusable, the shares still count");
        Assert.AreEqual(0.3f, SwayMath.Drift(Trait(winning: 1f, numbers: 1f), Team(ratio: -2f, own: 0.1f, enemy: 0.4f)), Delta, "a ratio below zero is no ratio");
    }

    [TestMethod]
    public void Drift_NaNWeights_Zero()
    {
        Assert.AreEqual(0f, SwayMath.Drift(Trait(winning: float.NaN, numbers: float.NaN), Team(0.25f, 0.1f, 0.4f)));
    }

    [TestMethod]
    public void Drift_ATeamTheBoardHasNotRead_Zero()
    {
        Assert.AreEqual(0f, SwayMath.Drift(Trait(winning: 1f, numbers: 1f), TeamReading.Unknown));
    }

    [TestMethod]
    public void Drift_WeightsZero_NoDriftWhateverTheBattle()
    {
        Assert.AreEqual(0f, SwayMath.Drift(Trait(casualtyLoss: 0.2f), Team(0.1f, 0f, 0.9f)));
    }

    // Applying a drift.

    [TestMethod]
    public void Apply_ADriftOverItsSeconds_MovesTheMorale()
    {
        Assert.AreEqual(51f, SwayMath.Apply(50f, 80f, 0.5f, 2f), Delta);
        Assert.AreEqual(49f, SwayMath.Apply(50f, 80f, -0.5f, 2f), Delta);
    }

    [TestMethod]
    public void Apply_NeverBelowFloor_NeverAboveCeiling()
    {
        Assert.AreEqual(100f, SwayMath.Apply(99.5f, 100f, 1f, 2f), Delta, "up to the ceiling the data names, not to the soldier's own initial morale");
        Assert.AreEqual(5f, SwayMath.Apply(5.5f, 100f, -1f, 2f), Delta, "down to the floor of five");
    }

    [TestMethod]
    public void Apply_ACeilingAboveTheSoldiersStart_LetsAWinnerRiseBeyondIt()
    {
        Assert.AreEqual(82f, SwayMath.Apply(80f, 100f, 1f, 2f), Delta, "a soldier who started at 80 and is at 80 now rises past it when the ceiling is 100");
        Assert.AreEqual(80f, SwayMath.Apply(79f, 80f, 1f, 2f), Delta, "a lower ceiling still stops the rise there");
    }

    [TestMethod]
    public void Apply_AtOrBeyondTheBounds_LeavesTheMoraleAlone()
    {
        Assert.AreEqual(100f, SwayMath.Apply(100f, 100f, 1f, 2f), "at the ceiling a rise does nothing");
        Assert.AreEqual(90f, SwayMath.Apply(90f, 80f, 1f, 2f), "above it (a rally put it there) it is not pulled down by a rise");
        Assert.AreEqual(5f, SwayMath.Apply(5f, 100f, -1f, 2f), "at the floor a fall does nothing");
        Assert.AreEqual(3f, SwayMath.Apply(3f, 100f, -1f, 2f), "under the floor it is not raised to it");
    }

    [TestMethod]
    public void Apply_ADropAboveTheCeiling_StillFalls()
    {
        Assert.AreEqual(89f, SwayMath.Apply(90f, 80f, -0.5f, 2f), Delta, "the ceiling is for a rise only");
    }

    [TestMethod]
    public void Apply_ACeilingNotAboveTheFloorOrNotANumber_LeavesTheMoraleAlone()
    {
        Assert.AreEqual(50f, SwayMath.Apply(50f, SwayMath.DriftFloor, 1f, 2f), "a ceiling at the floor leaves no room");
        Assert.AreEqual(50f, SwayMath.Apply(50f, 2f, 1f, 2f));
        Assert.AreEqual(50f, SwayMath.Apply(50f, float.NaN, 1f, 2f));
        Assert.AreEqual(50f, SwayMath.Apply(50f, float.NaN, -1f, 2f), "a fall too: the call is not trusted at all");
    }

    [TestMethod]
    public void DriftCeiling_TheDefaultIsTheEnginesOwnTop_AndTheRangeStartsAtHalf()
    {
        Assert.AreEqual(100f, SwayMath.DefaultDriftCeiling, "CommonAIComponent.Morale clamps to 0..100 (CommonAIComponent.cs:39-47)");
        Assert.AreEqual(50f, SwayMath.MinDriftCeiling);
        Assert.IsTrue(SwayMath.MinDriftCeiling > SwayMath.DriftFloor);
    }

    [TestMethod]
    public void Apply_ElapsedCapped()
    {
        Assert.AreEqual(54f, SwayMath.Apply(50f, 80f, 1f, 100f), Delta, "a stall of 100 s gives the four seconds the cap allows");
        Assert.AreEqual(54f, SwayMath.Apply(50f, 80f, 1f, 4f), Delta);
        Assert.AreEqual(46f, SwayMath.Apply(50f, 80f, -1f, 9f), Delta);
    }

    [TestMethod]
    public void Apply_ElapsedOrDriftNotANumber_LeavesTheMoraleAlone()
    {
        Assert.AreEqual(50f, SwayMath.Apply(50f, 80f, 1f, float.NaN));
        Assert.AreEqual(50f, SwayMath.Apply(50f, 80f, 1f, 0f));
        Assert.AreEqual(50f, SwayMath.Apply(50f, 80f, 1f, -2f));
        Assert.AreEqual(50f, SwayMath.Apply(50f, 80f, float.NaN, 2f));
        Assert.AreEqual(50f, SwayMath.Apply(50f, 80f, 0f, 2f));
    }

    [TestMethod]
    public void Apply_MoraleNotUsable_LeavesTheMoraleAlone()
    {
        Assert.AreEqual(-1f, SwayMath.Apply(-1f, 80f, 1f, 2f), "the engine's answer for an agent with no morale component");
        Assert.IsTrue(float.IsNaN(SwayMath.Apply(float.NaN, 80f, 1f, 2f)));
        Assert.AreEqual(50f, SwayMath.Apply(50f, float.NaN, 1f, 2f));
        Assert.AreEqual(50f, SwayMath.Apply(50f, 0f, 1f, 2f));
    }

    // The chieftain's shake.

    [TestMethod]
    public void Shake_FallsByTheLeaderLossTimesTheFearFactor()
    {
        Assert.AreEqual(30f, SwayMath.Shake(50f, 20f, 1f), Delta);
    }

    [TestMethod]
    public void Pass_ScaledByFearFactor()
    {
        Assert.AreEqual(40f, SwayMath.Shake(50f, 20f, 0.5f), Delta, "a troop that resists fear loses half");
        Assert.AreEqual(10f, SwayMath.Shake(50f, 20f, 2f), Delta, "a weak one loses twice");
        Assert.AreEqual(50f, SwayMath.Shake(50f, 20f, 0f), Delta, "a fear factor of zero is no loss");
    }

    [TestMethod]
    public void Pass_FloorAtOne()
    {
        Assert.AreEqual(1f, SwayMath.Shake(10f, 20f, 1f), Delta, "the event alone routs nobody: panic is under 0.01");
        Assert.AreEqual(1f, SwayMath.Shake(1.5f, 100f, 2f), Delta);
    }

    [TestMethod]
    public void Pass_AMoraleAtOrUnderTheFloor_IsNotRaisedToIt()
    {
        Assert.AreEqual(1f, SwayMath.Shake(1f, 20f, 1f));
        Assert.AreEqual(0.5f, SwayMath.Shake(0.5f, 20f, 1f));
        Assert.AreEqual(0.02f, SwayMath.Shake(0.02f, 20f, 1f), Delta);
    }

    [TestMethod]
    public void Shake_ValuesThatAreNotNumbers_LeaveTheMoraleAlone()
    {
        Assert.AreEqual(50f, SwayMath.Shake(50f, float.NaN, 1f));
        Assert.AreEqual(50f, SwayMath.Shake(50f, 20f, float.NaN));
        Assert.AreEqual(50f, SwayMath.Shake(50f, 0f, 1f));
        Assert.AreEqual(50f, SwayMath.Shake(50f, -5f, 1f), "a loss below zero is not a gain");
        Assert.AreEqual(50f, SwayMath.Shake(50f, 20f, -1f));
        Assert.IsTrue(float.IsNaN(SwayMath.Shake(float.NaN, 20f, 1f)));
        Assert.AreEqual(-1f, SwayMath.Shake(-1f, 20f, 1f), "no morale component");
    }

    // The rage window.

    [TestMethod]
    public void Rage_HoldsFromTheFallForItsSeconds_AndExpires()
    {
        var trait = Trait(rageSeconds: 60f, ragePercent: 25f);

        Assert.AreEqual(25f, SwayMath.RageMeleePercent(trait, 100f, 100f), "from the instant of the fall");
        Assert.AreEqual(25f, SwayMath.RageMeleePercent(trait, 100f, 159.9f));
        Assert.AreEqual(0f, SwayMath.RageMeleePercent(trait, 100f, 160f), "after exactly its seconds it is over");
        Assert.AreEqual(0f, SwayMath.RageMeleePercent(trait, 100f, 400f));
    }

    [TestMethod]
    public void Rage_BeforeTheFall_IsNothing()
    {
        Assert.AreEqual(0f, SwayMath.RageMeleePercent(Trait(rageSeconds: 60f, ragePercent: 25f), 100f, 99f));
    }

    [TestMethod]
    public void Rage_NoFallOrNoClock_IsNothing()
    {
        var trait = Trait(rageSeconds: 60f, ragePercent: 25f);

        Assert.AreEqual(0f, SwayMath.RageMeleePercent(trait, float.NaN, 100f), "the team's leader has not fallen");
        Assert.AreEqual(0f, SwayMath.RageMeleePercent(trait, 100f, float.NaN));
        Assert.AreEqual(0f, SwayMath.RageMeleePercent(trait, float.PositiveInfinity, 100f));
    }

    [TestMethod]
    public void Rage_OnlyForProfilesWhoseCultureRages()
    {
        Assert.AreEqual(0f, SwayMath.RageMeleePercent(null, 100f, 110f), "a culture with no sway row");
        Assert.AreEqual(0f, SwayMath.RageMeleePercent(Trait(leaderLoss: 20f), 100f, 110f), "a culture whose row shakes instead");
        Assert.AreEqual(0f, SwayMath.RageMeleePercent(Trait(numbers: 1f), 100f, 110f));
    }

    [TestMethod]
    public void Rage_TwoCulturesOfOneTeam_EachHoldsForItsOwnSeconds()
    {
        var short1 = Trait(rageSeconds: 30f, ragePercent: 10f);
        var long1 = Trait(rageSeconds: 90f, ragePercent: 40f);

        Assert.AreEqual(0f, SwayMath.RageMeleePercent(short1, 100f, 140f));
        Assert.AreEqual(40f, SwayMath.RageMeleePercent(long1, 100f, 140f));
    }

    // What a trait says it does, so the hooks test one flag.

    [TestMethod]
    public void Trait_Flags_NameWhatItChanges()
    {
        Assert.IsTrue(Trait(casualtyLoss: 0.5f).ScalesLoss);
        Assert.IsTrue(Trait(numbers: 1f).ScalesLoss, "the numbers factor scales the loss");
        Assert.IsFalse(Trait(killGain: 2f).ScalesLoss);
        Assert.IsTrue(Trait(killGain: 2f).ScalesGain);
        Assert.IsFalse(Trait().ScalesLoss || Trait().ScalesGain || Trait().DriftsMorale || Trait().HasLeaderLoss || Trait().HasRage);
        Assert.IsTrue(Trait(winning: 1f).DriftsMorale);
        Assert.IsTrue(Trait(numbers: 0.5f).DriftsMorale);
        Assert.IsTrue(Trait(leaderLoss: 5f).HasLeaderLoss);
        Assert.IsTrue(Trait(rageSeconds: 5f, ragePercent: 5f).HasRage);
        Assert.IsFalse(Trait(rageSeconds: 5f).HasRage, "a rage needs both its seconds and its percent");
    }
}
