using System;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>The ranges of a poison row (#1652 slice 9): the health a second and the seconds it lasts.</summary>
public static class PoisonLimits
{
    public const float MinDamagePerSecond = 0.1f;

    public const float MaxDamagePerSecond = 20f;

    public const float MinSeconds = 1f;

    public const float MaxSeconds = 60f;
}

/// <summary>By how much the victim's poison resistance lowers the rate: a pure decision the poison tick and effect bar ask.</summary>
public static class PoisonRules
{
    /// <summary>
    /// What the victim's poison resistance does to the rate: one less the percent over a hundred, never below zero. A weakness raises it, held to the range
    /// of the row so that no value gives more than four times the rate. A percent that is not a number is no resistance.
    /// </summary>
    public static float ResistFactor(float percent) =>
        float.IsNaN(percent) ? 1f : Math.Max(0f, 1f - Math.Max(TraitValidator.ResistMin, percent) / 100f);
}
