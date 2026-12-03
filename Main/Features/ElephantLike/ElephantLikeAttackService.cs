using System;
using TAOM.Core.Validation;

namespace TAOM.Features.ElephantLike;

/// <summary>
/// Shared elephant-like decision logic, with no TaleWorlds dependencies so it is fully unit-tested. The damage
/// formula and the facing gate are 1-for-1 with ADOD_Beasts (decompiled 2026-06-05); the cooldown model
/// (2026-06-10) is TAOM's — it replaced ADOD_Beasts's per-tick probability roll so the BT can sequence
/// trample → side attacks deterministically. Subclasses bind one creature's tuning constants
/// (<c>ElephantConfig</c> / <c>MumakilConfig</c>); the behavior-tree nodes supply the engine values
/// (facing dot, current time, blocking).
/// </summary>
public abstract class ElephantLikeAttackService : IElephantLikeAttackService
{
    private readonly string _monsterId;
    private readonly float _facingDot;
    private readonly int _trampleMinDamage;
    private readonly int _trampleMaxDamage;
    private readonly int _tuskMinDamage;
    private readonly int _tuskMaxDamage;
    private readonly float _blockedDamageMultiplier;

    protected ElephantLikeAttackService(
        string monsterId,
        float facingDot,
        int trampleMinDamage,
        int trampleMaxDamage,
        int tuskMinDamage,
        int tuskMaxDamage,
        float blockedDamageMultiplier)
    {
        _monsterId = monsterId;
        _facingDot = facingDot;
        _trampleMinDamage = trampleMinDamage;
        _trampleMaxDamage = trampleMaxDamage;
        _tuskMinDamage = tuskMinDamage;
        _tuskMaxDamage = tuskMaxDamage;
        _blockedDamageMultiplier = blockedDamageMultiplier;
    }

    public bool IsCreatureMonster(string? monsterId) => monsterId == _monsterId;

    public bool ShouldEngage(float facingDot, bool alreadyAttacking)
        => !alreadyAttacking && facingDot > _facingDot;

    public bool IsOffCooldown(float? lastFired, float now, double cooldownSeconds)
        => FiniteFloatValidator.IsFinite(now)
           && (lastFired is not float last || (FiniteFloatValidator.IsFinite(last) && now - last >= cooldownSeconds));

    /// <summary>The largest rider multiplier <see cref="ComputeInflictedDamage"/> applies. Real career stacks sit far
    /// below it; a value past it is corrupt data, and a large enough one would push the product past the int range,
    /// where the cast wraps to int.MinValue.</summary>
    public const float MaxRiderMultiplier = 10f;

    public int ComputeInflictedDamage(ElephantLikeAttackKind kind, bool targetBlocking, float roll, float riderMultiplier = 1f)
    {
        int min = kind == ElephantLikeAttackKind.Trample ? _trampleMinDamage : _tuskMinDamage;
        int max = kind == ElephantLikeAttackKind.Trample ? _trampleMaxDamage : _tuskMaxDamage;

        // Clamp the roll to [0,1]; an explicit NaN check is required because NaN comparisons are always false
        // (no float.IsFinite on .NET Framework 4.7.2). A NaN/below-range roll collapses to the band minimum.
        float r = float.IsNaN(roll) || roll < 0f ? 0f : (roll > 1f ? 1f : roll);

        int rolled = min + (int)Math.Round(r * (max - min));
        float mult = targetBlocking ? _blockedDamageMultiplier : 1f;
        // A positive requirement, so NaN fails it: a NaN, non-positive or past-the-cap multiplier lands the hit unscaled.
        float rider = FiniteFloatValidator.IsFiniteInRange(riderMultiplier, float.Epsilon, MaxRiderMultiplier) ? riderMultiplier : 1f;
        return (int)Math.Round(rolled * mult * rider);
    }
}
