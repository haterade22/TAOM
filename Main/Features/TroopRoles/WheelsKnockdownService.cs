using System;
using TAOM.Core.Validation;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>Axis-aligned bounding box around a chariot's swept wheel strips, used to skip far enemies before the exact strip test.</summary>
public readonly struct WheelSweepBox
{
    public WheelSweepBox(float minX, float maxX, float minY, float maxY, float minZ, float maxZ)
    {
        MinX = minX;
        MaxX = maxX;
        MinY = minY;
        MaxY = maxY;
        MinZ = minZ;
        MaxZ = maxZ;
    }

    public float MinX { get; }

    public float MaxX { get; }

    public float MinY { get; }

    public float MaxY { get; }

    public float MinZ { get; }

    public float MaxZ { get; }

    public bool Contains(float x, float y, float z) =>
        x >= MinX && x <= MaxX && y >= MinY && y <= MaxY && z >= MinZ && z <= MaxZ;
}

/// <summary>Precomputed finite geometry of one moving chariot look: the wheels where the cart stands now, and the way they made since its last look.</summary>
public readonly struct CartSweep
{
    public CartSweep(float prevX, float prevY, float prevZ, float currX, float currY, float currZ,
        float headingX, float headingY, float moveX, float moveY, float moveLength,
        float near, float far, float length, WheelSweepBox box)
    {
        PrevX = prevX;
        PrevY = prevY;
        PrevZ = prevZ;
        CurrX = currX;
        CurrY = currY;
        CurrZ = currZ;
        HeadingX = headingX;
        HeadingY = headingY;
        MoveX = moveX;
        MoveY = moveY;
        MoveLength = moveLength;
        Near = near;
        Far = far;
        Length = length;
        Box = box;
    }

    public float PrevX { get; }

    public float PrevY { get; }

    public float PrevZ { get; }

    public float CurrX { get; }

    public float CurrY { get; }

    public float CurrZ { get; }

    public float HeadingX { get; }

    public float HeadingY { get; }

    public float MoveX { get; }

    public float MoveY { get; }

    public float MoveLength { get; }

    public float Near { get; }

    public float Far { get; }

    public float Length { get; }

    public WheelSweepBox Box { get; }
}

/// <summary>
/// Pure rules for chariot wheel knockdowns (#1719): no TaleWorlds types (ADR-007). Checks the way the cart made, builds the swept side strips and bounding box,
/// computes effective knockdown chance from role/race/shield-wall/set-spear modifiers, and computes non-lethal scaled blow damage. Every non-finite input fails closed.
/// </summary>
public sealed class WheelsKnockdownService
{
    private const float MinDirectionLength = 0.0001f;

    /// <summary>
    /// Builds the finite swept geometry and bounding box for a cart that moved from its last look to this one; returns false when it made less than <paramref name="minSpeed"/>
    /// metres a second along its own heading (slow, reversing, turning in place, or stuck with its team still at a gallop), more than any cart drives (it was set down elsewhere), or any input is not finite. The speed is measured on the ground plan.
    /// </summary>
    public bool TryBuildSweep(float prevX, float prevY, float prevZ, float elapsedSeconds,
        float currX, float currY, float currZ, float fwdX, float fwdY,
        float minSpeed, float near, float far, float length, out CartSweep sweep)
    {
        sweep = default;
        if (!FiniteFloatValidator.IsFinite(prevX) || !FiniteFloatValidator.IsFinite(prevY) || !FiniteFloatValidator.IsFinite(prevZ)
            || !FiniteFloatValidator.IsFinite(currX) || !FiniteFloatValidator.IsFinite(currY) || !FiniteFloatValidator.IsFinite(currZ)
            || !FiniteFloatValidator.IsFinite(near) || !FiniteFloatValidator.IsFinite(far) || !FiniteFloatValidator.IsFinite(length)
            || near < 0f || !(far > near) || !(length > 0f)
            || !FiniteFloatValidator.IsFinite(elapsedSeconds) || !(elapsedSeconds > 0f)
            || !FiniteFloatValidator.IsFinite(minSpeed) || !(minSpeed > 0f))
            return false;
        var fwdLen = (float)Math.Sqrt(fwdX * fwdX + fwdY * fwdY);
        if (!FiniteFloatValidator.IsFinite(fwdLen) || !(fwdLen > MinDirectionLength))
            return false;

        var hx = fwdX / fwdLen;
        var hy = fwdY / fwdLen;
        var dx = currX - prevX;
        var dy = currY - prevY;
        var moveLen = (float)Math.Sqrt(dx * dx + dy * dy);
        var forwardSpeed = (dx * hx + dy * hy) / elapsedSeconds;
        if (!FiniteFloatValidator.IsFinite(moveLen) || !FiniteFloatValidator.IsFinite(forwardSpeed) || !(forwardSpeed >= minSpeed) || forwardSpeed > EffectLimits.WheelsWayMax)
            return false;
        var mx = dx / moveLen;
        var my = dy / moveLen;

        var reach = far + length;
        var minX = Math.Min(currX, prevX) - reach;
        var maxX = Math.Max(currX, prevX) + reach;
        var minY = Math.Min(currY, prevY) - reach;
        var maxY = Math.Max(currY, prevY) + reach;
        var minZ = Math.Min(currZ, prevZ) - EffectLimits.WheelsVerticalTolerance;
        var maxZ = Math.Max(currZ, prevZ) + EffectLimits.WheelsVerticalTolerance;
        if (!FiniteFloatValidator.IsFinite(minX) || !FiniteFloatValidator.IsFinite(maxX)
            || !FiniteFloatValidator.IsFinite(minY) || !FiniteFloatValidator.IsFinite(maxY)
            || !FiniteFloatValidator.IsFinite(minZ) || !FiniteFloatValidator.IsFinite(maxZ))
            return false;

        sweep = new CartSweep(prevX, prevY, prevZ, currX, currY, currZ, hx, hy, mx, my, moveLen, near, far, length,
            new WheelSweepBox(minX, maxX, minY, maxY, minZ, maxZ));
        return true;
    }

    /// <summary>True when a victim lies inside either side strip beside the wheels (<c>length</c> before and behind the axle) or beside the way they made, within 1.5 m vertically; outputs unit outward direction away from the wheel.</summary>
    public bool TryInStrip(in CartSweep sweep, float victimX, float victimY, float victimZ, out float awayX, out float awayY)
    {
        awayX = 0f;
        awayY = 0f;
        if (!FiniteFloatValidator.IsFinite(victimX) || !FiniteFloatValidator.IsFinite(victimY) || !FiniteFloatValidator.IsFinite(victimZ))
            return false;
        if (!sweep.Box.Contains(victimX, victimY, victimZ))
            return false;

        if (Math.Abs(victimZ - sweep.CurrZ) <= EffectLimits.WheelsVerticalTolerance)
        {
            var rx = victimX - sweep.CurrX;
            var ry = victimY - sweep.CurrY;
            var along = rx * sweep.HeadingX + ry * sweep.HeadingY;
            if (Math.Abs(along) <= sweep.Length)
            {
                var side = rx * (-sweep.HeadingY) + ry * sweep.HeadingX;
                var absSide = Math.Abs(side);
                if (absSide >= sweep.Near && absSide <= sweep.Far)
                {
                    var sign = side >= 0f ? 1f : -1f;
                    awayX = -sweep.HeadingY * sign;
                    awayY = sweep.HeadingX * sign;
                    return true;
                }
            }
        }

        var wx = victimX - sweep.PrevX;
        var wy = victimY - sweep.PrevY;
        var way = wx * sweep.MoveX + wy * sweep.MoveY;
        if (way < -sweep.Length || way > sweep.MoveLength)
            return false;
        var segZ = sweep.PrevZ + Math.Max(0f, way / sweep.MoveLength) * (sweep.CurrZ - sweep.PrevZ);
        var off = wx * (-sweep.MoveY) + wy * sweep.MoveX;
        if (Math.Abs(victimZ - segZ) > EffectLimits.WheelsVerticalTolerance || Math.Abs(off) < sweep.Near || Math.Abs(off) > sweep.Far)
            return false;
        var outward = off >= 0f ? 1f : -1f;
        awayX = -sweep.MoveY * outward;
        awayY = sweep.MoveX * outward;
        return true;
    }

    /// <summary>Effective knockdown chance: base chance capped at 0.75, scaled by role knockdown resist, divided by race multiplier, and halved for shield wall or setSpear.</summary>
    public float EffectiveChance(float baseChance, float knockdownResistPercent, float raceKnockdownMultiplier, bool shieldedWall, bool hasSetSpear)
    {
        if (!FiniteFloatValidator.IsFinite(baseChance)
            || !FiniteFloatValidator.IsFinite(knockdownResistPercent)
            || !FiniteFloatValidator.IsFinite(raceKnockdownMultiplier)
            || !(baseChance > 0f)
            || !(raceKnockdownMultiplier > 0f))
            return 0f;
        var capped = Math.Min(baseChance, EffectLimits.WheelsChanceMax);
        var resistShare = Math.Max(0f, Math.Min(2f, 1f - knockdownResistPercent / 100f));
        var chance = capped * resistShare / raceKnockdownMultiplier;
        if (shieldedWall || hasSetSpear)
            chance *= 0.5f;
        return FiniteFloatValidator.IsFinite(chance) ? Math.Max(0f, Math.Min(1f, chance)) : 0f;
    }

    /// <summary>True when a finite roll in [0, 1) falls below a positive finite chance.</summary>
    public bool RollWins(float chance, float roll) =>
        FiniteFloatValidator.IsFinite(chance) && FiniteFloatValidator.IsFinite(roll) && chance > 0f && roll >= 0f && roll < chance;

    /// <summary>
    /// The blow's damage: at least 1, because the engine drops a blow of 0 with its fall (Agent.HandleBlow, v1.5.7 line 5486), and never the last point of health,
    /// so a man with less than 2 health is left alone (false).
    /// </summary>
    public bool TryBlowDamage(float baseDamage, float woundShare, float victimHealth, out int damage)
    {
        damage = 0;
        if (!FiniteFloatValidator.IsFinite(baseDamage) || !FiniteFloatValidator.IsFinite(woundShare) || !FiniteFloatValidator.IsFinite(victimHealth)
            || baseDamage < 0f || woundShare < 0f || !(victimHealth >= 2f))
            return false;
        damage = Math.Min(Math.Max(1, (int)Math.Round(baseDamage * woundShare)), (int)victimHealth - 1);
        return damage >= 1;
    }
}
