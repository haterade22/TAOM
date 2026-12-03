using TAOM.Core.Validation;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// The limits and the arithmetic of the marksman trait (#1649): a percent on a ranged troop's reload speed, and a percent off his missile spread and his AI
/// aim error. Both are applied to values the engine has just written, in the two agent stat models, so nothing here keeps state. A value or a percent that
/// is no finite number leaves the engine's value as it is.
/// <para>
/// The range percent (#1680) rests on the engine's own rule for the range an AI soldier has, read in the native code of v1.5.7: the range is the smaller of the
/// flight range (speed squared over 9.806) and one fixed width over the tangent of an angle (0x692C20), and that angle is the larger of half of
/// <c>WeaponInaccuracy + AiShooterError</c> and half of one over the weapon's missile speed (0x692B80). For a bow the angle is the limit, so the range grows by
/// the percent when that sum is divided by one plus the percent, until it reaches one over the missile speed; under that floor only the bow's own speed sets
/// the range (<see cref="ReachFactor"/>). The engine has a second AI error, <c>AiShooterErrorWoRangeUpdate</c>, which the native shot of an AI soldier adds
/// beside <c>AiShooterError</c> when it is above zero (0x5DFFB0) and which the range angle does not read. So the sum is lowered by moving a share of
/// <c>AiShooterError</c> into that value (<see cref="RangeShift"/>): the range grows and the shot is as wide as it was. <c>WeaponInaccuracy</c>, the missile's
/// speed and its damage are not changed.
/// </para>
/// </summary>
public static class MarksmanMath
{
    public const float ReloadMin = -50f;

    public const float ReloadMax = 100f;

    public const float AccuracyMin = -100f;

    public const float AccuracyMax = 90f;

    /// <summary>A bonus only: a row may not shorten the range.</summary>
    public const float RangeMin = 0f;

    public const float RangeMax = 50f;

    /// <summary>The growth the range check counts as a gain: more than a tenth of a percent.</summary>
    public const float GainStep = 1.001f;

    /// <summary>The engine's reload speed, raised by the percent (or lowered, below zero).</summary>
    public static float Reload(float speed, float percent)
    {
        if (percent == 0f)
            return speed;
        var scaled = speed * (1f + percent / 100f);
        return FiniteFloatValidator.IsFinite(scaled) ? scaled : speed;
    }

    /// <summary>The engine's spread or aim error, lowered by the percent (or raised, below zero), and never below zero.</summary>
    public static float Spread(float value, float percent)
    {
        if (percent == 0f)
            return value;
        var scaled = value * (1f - percent / 100f);
        if (!FiniteFloatValidator.IsFinite(scaled))
            return value;
        return scaled > 0f ? scaled : 0f;
    }

    /// <summary>
    /// The share of <c>AiShooterError</c> a range percent moves into <c>AiShooterErrorWoRangeUpdate</c>: the amount that brings
    /// <c>WeaponInaccuracy + AiShooterError</c> down to that sum over one plus the percent, and never more than the AI error holds, so a soldier whose
    /// weapon is wide and whose AI error is small gains less than the percent. Zero, which moves nothing, for a percent that is not above zero or is no
    /// finite number, for an AI error that is not above zero, and for a share that is not a finite number above zero.
    /// </summary>
    public static float RangeShift(float inaccuracy, float aiError, float percent)
    {
        if (!(percent > 0f) || float.IsInfinity(percent) || !(aiError > 0f))
            return 0f;
        var shift = (inaccuracy + aiError) * (1f - 1f / (1f + percent / 100f));
        if (!(shift > 0f) || float.IsInfinity(shift))
            return 0f;
        return shift < aiError ? shift : aiError;
    }

    /// <summary>True when a range read after the stat update is above the one read before it by more than <see cref="GainStep"/>. A reading that is no positive finite number is no gain.</summary>
    public static bool Gained(float before, float after) =>
        before > 0f && after > before * GainStep && !float.IsInfinity(after);

    /// <summary>
    /// The factor the engine's rule gives the range for a range percent, from the sum of the two values before the percent and the weapon's missile speed: one
    /// plus the percent while the sum times the speed stays above it, that product when the bow's speed floor stops the gain short, and one (no gain) when the
    /// product is one or less, the percent is not above zero or a number is no number. The check line uses it to tell a soldier on his bow's floor from a hook that did nothing.
    /// </summary>
    public static float ReachFactor(float spreadSumBefore, float percent, float missileSpeed)
    {
        var product = spreadSumBefore * missileSpeed;
        if (!(percent > 0f) || !(product > 1f) || float.IsInfinity(product))
            return 1f;
        var full = 1f + percent / 100f;
        return product < full ? product : full;
    }
}
