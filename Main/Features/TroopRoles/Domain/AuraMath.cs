using System;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// The growth of an aura (#1652 slice 7): strength(t) = min(cap, value + growthPerMinute x minutes), where the time is the seconds the source has
/// been a source, rounded down to whole steps so a value changes at most once a step. Numbers in, a number out; every guard is a positive
/// requirement, so a time or a growth that is not a number gives the base value.
/// </summary>
public static class AuraMath
{
    /// <summary>The strength after <paramref name="aliveSeconds"/> as a source.</summary>
    public static float Strength(AuraTrait trait, float aliveSeconds)
    {
        var grown = trait.Value;
        if (trait.GrowthPerMinute > 0f && trait.StepSeconds > 0f && IsFinite(aliveSeconds) && aliveSeconds > 0f && IsFinite(trait.GrowthPerMinute))
        {
            var steps = (float)Math.Floor(aliveSeconds / trait.StepSeconds);
            grown += trait.GrowthPerMinute * (steps * trait.StepSeconds / 60f);
        }

        return IsFinite(grown) ? Math.Min(trait.Cap, grown) : trait.Value;
    }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}
