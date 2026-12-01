using TAOM.Core.Validation;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// The limits and the arithmetic of the marksman trait (#1649): a percent on a ranged troop's reload speed, and a percent off his missile spread and his AI
/// aim error. Both are applied to values the engine has just written, in the two agent stat models, so nothing here keeps state. A value or a percent that
/// is no finite number leaves the engine's value as it is.
/// </summary>
public static class MarksmanMath
{
    public const float ReloadMin = -50f;

    public const float ReloadMax = 100f;

    public const float AccuracyMin = -100f;

    public const float AccuracyMax = 90f;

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
}
