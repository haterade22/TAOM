using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.Elephant;
using TAOM.Features.ElephantLike;

// War-elephant attack — pure decision-service tests. The service has no TaleWorlds dependencies, so every
// branch is reachable without mocks; the engine values (facing dot, current time, blocking) are supplied by
// the behavior-tree nodes in-game. The 2026-06-10 cooldown rework replaced the upstream pack's per-tick probability roll
// (ShouldAiTrample) with deterministic cooldowns (ShouldEngage + IsOffCooldown) — the BT decides cadence.

namespace TAOM.Tests.Features.Elephant;

[TestClass]
public class ElephantAttackServiceTests
{
    private ElephantAttackService _sut = null!;

    [TestInitialize]
    public void Setup() => _sut = new ElephantAttackService();

    // ------------------------------------------------------------------ IsCreatureMonster

    [TestMethod]
    public void IsCreatureMonster_ElephantId_ReturnsTrue()
        => Assert.IsTrue(_sut.IsCreatureMonster(ElephantConfig.ElephantMonsterId));

    [TestMethod]
    public void IsCreatureMonster_OtherId_ReturnsFalse()
        => Assert.IsFalse(_sut.IsCreatureMonster("horse"));

    [TestMethod]
    public void IsCreatureMonster_Null_ReturnsFalse()
        => Assert.IsFalse(_sut.IsCreatureMonster(null));

    // ------------------------------------------------------------------ ShouldEngage (facing + anim gates)

    [TestMethod]
    public void ShouldEngage_FacingTargetNotAttacking_ReturnsTrue()
        => Assert.IsTrue(_sut.ShouldEngage(facingDot: 0.9f, alreadyAttacking: false));

    [TestMethod]
    public void ShouldEngage_AlreadyAttacking_ReturnsFalse()
        => Assert.IsFalse(_sut.ShouldEngage(0.9f, alreadyAttacking: true));

    [TestMethod]
    public void ShouldEngage_NotFacingTarget_ReturnsFalse()
        => Assert.IsFalse(_sut.ShouldEngage(facingDot: 0.1f, alreadyAttacking: false));

    [TestMethod]
    public void ShouldEngage_FacingDotExactlyAtThreshold_ReturnsFalse()
        // Strict "> TrampleFacingDot" (the upstream pack uses `> 0.25f`), so exactly at the threshold does not engage.
        => Assert.IsFalse(_sut.ShouldEngage(facingDot: ElephantConfig.TrampleFacingDot, alreadyAttacking: false));

    [TestMethod]
    public void ShouldEngage_NoEnemyFoundSentinel_ReturnsFalse()
        // The BT scan reports -1 when no live enemy is within trigger range — must never engage.
        => Assert.IsFalse(_sut.ShouldEngage(facingDot: -1f, alreadyAttacking: false));

    // ------------------------------------------------------------------ IsOffCooldown

    private const float Now = 1000f;

    [TestMethod]
    public void IsOffCooldown_NeverFired_ReturnsTrue()
        => Assert.IsTrue(_sut.IsOffCooldown(lastFired: null, now: Now, cooldownSeconds: 10.0));

    [TestMethod]
    public void IsOffCooldown_JustFired_ReturnsFalse()
        => Assert.IsFalse(_sut.IsOffCooldown(lastFired: Now, now: Now, cooldownSeconds: 10.0));

    [TestMethod]
    public void IsOffCooldown_PartiallyElapsed_ReturnsFalse()
        => Assert.IsFalse(_sut.IsOffCooldown(lastFired: Now - 5, now: Now, cooldownSeconds: 10.0));

    [TestMethod]
    public void IsOffCooldown_ExactlyAtCooldown_ReturnsTrue()
        // Inclusive ">= cooldown" — the attack becomes available the moment the window closes.
        => Assert.IsTrue(_sut.IsOffCooldown(lastFired: Now - 10, now: Now, cooldownSeconds: 10.0));

    [TestMethod]
    public void IsOffCooldown_FullyElapsed_ReturnsTrue()
        => Assert.IsTrue(_sut.IsOffCooldown(lastFired: Now - 60, now: Now, cooldownSeconds: 10.0));

    [TestMethod]
    public void IsOffCooldown_LastFiredInFuture_ReturnsFalse()
        // A bad stamp: a future lastFired must read as ON cooldown, not off.
        => Assert.IsFalse(_sut.IsOffCooldown(lastFired: Now + 30, now: Now, cooldownSeconds: 10.0));

    [DataTestMethod]
    [DataRow(null, float.NaN)]
    [DataRow(null, float.PositiveInfinity)]
    [DataRow(100f, float.NaN)]
    [DataRow(100f, float.PositiveInfinity)]
    [DataRow(float.NaN, 1000f)]
    [DataRow(float.NegativeInfinity, 1000f)]
    public void IsOffCooldown_NonFiniteTime_ReturnsFalse(float? lastFired, float now)
        => Assert.IsFalse(_sut.IsOffCooldown(lastFired, now, cooldownSeconds: 5.0));

    // ------------------------------------------------------------------ ComputeInflictedDamage
    // Per-hit randomized damage (2026-06-15): each hit rolls in [min,max] by attack kind. The roll is a
    // [0,1] float supplied by the BT node (MBRandom.RandomFloat) so the service stays pure. Trample 50-100,
    // tusk (SideAttack) 50-75; a shield block scales the rolled value to BlockedDamageMultiplier (0.25).
    // One test per (kind × boundary) cell per feedback_per_branch_dispatch_test_enumeration.

    [TestMethod]
    public void ComputeInflictedDamage_TrampleRollZero_ReturnsMin()
        => Assert.AreEqual(50, _sut.ComputeInflictedDamage(ElephantLikeAttackKind.Trample, targetBlocking: false, roll: 0f));

    [TestMethod]
    public void ComputeInflictedDamage_TrampleRollMax_ReturnsMax()
        => Assert.AreEqual(100, _sut.ComputeInflictedDamage(ElephantLikeAttackKind.Trample, targetBlocking: false, roll: 1f));

    [TestMethod]
    public void ComputeInflictedDamage_TrampleRollHalf_ReturnsMidpoint()
        // 50 + round(0.5 * (100-50)) = 50 + 25 = 75.
        => Assert.AreEqual(75, _sut.ComputeInflictedDamage(ElephantLikeAttackKind.Trample, targetBlocking: false, roll: 0.5f));

    [TestMethod]
    public void ComputeInflictedDamage_TrampleBlockingMaxRoll_ScaledToQuarter()
        // round(100 * 0.25) = 25.
        => Assert.AreEqual(25, _sut.ComputeInflictedDamage(ElephantLikeAttackKind.Trample, targetBlocking: true, roll: 1f));

    [TestMethod]
    public void ComputeInflictedDamage_SideAttackRollZero_ReturnsMin()
        => Assert.AreEqual(50, _sut.ComputeInflictedDamage(ElephantLikeAttackKind.SideAttack, targetBlocking: false, roll: 0f));

    [TestMethod]
    public void ComputeInflictedDamage_SideAttackRollMax_ReturnsMax()
        => Assert.AreEqual(75, _sut.ComputeInflictedDamage(ElephantLikeAttackKind.SideAttack, targetBlocking: false, roll: 1f));

    [TestMethod]
    public void ComputeInflictedDamage_SideAttackBlockingMaxRoll_ScaledToQuarter()
        // round(75 * 0.25 = 18.75) = 19.
        => Assert.AreEqual(19, _sut.ComputeInflictedDamage(ElephantLikeAttackKind.SideAttack, targetBlocking: true, roll: 1f));

    [TestMethod]
    public void ComputeInflictedDamage_RollNaN_TreatedAsMin()
        // Defensive: a NaN roll must not slip past the band (NaN comparisons are always false). Clamp → min.
        => Assert.AreEqual(50, _sut.ComputeInflictedDamage(ElephantLikeAttackKind.Trample, targetBlocking: false, roll: float.NaN));

    [TestMethod]
    public void ComputeInflictedDamage_RollAboveOne_ClampedToMax()
        // Defensive: an out-of-range roll clamps to [0,1] → max, never above the band.
        => Assert.AreEqual(100, _sut.ComputeInflictedDamage(ElephantLikeAttackKind.Trample, targetBlocking: false, roll: 5f));

    [TestMethod]
    public void ComputeInflictedDamage_RollBelowZero_ClampedToMin()
        => Assert.AreEqual(50, _sut.ComputeInflictedDamage(ElephantLikeAttackKind.Trample, targetBlocking: false, roll: -3f));
}
