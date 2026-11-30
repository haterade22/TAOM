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

/// <summary>
/// The attacker's poison (#1652 slice 9): a missile of his that hits and does damage poisons the victim, who then loses <see cref="DamagePerSecond"/> health
/// a second for <see cref="Seconds"/> seconds (less by his poison resistance), never below one. Built once with the profile; immutable.
/// </summary>
public sealed class PoisonTrait
{
    public PoisonTrait(float damagePerSecond, float seconds)
    {
        DamagePerSecond = damagePerSecond;
        Seconds = seconds;
    }

    public float DamagePerSecond { get; }

    public float Seconds { get; }
}

/// <summary>Which hits poison, and by how much the victim's resistance lowers it: two small pure decisions the hit hook and the tick ask.</summary>
public static class PoisonRules
{
    /// <summary>
    /// True when a hit poisons: the attacker has the trait, the hit was a missile that was not blocked, it took health (<paramref name="damagedHp"/> is a number
    /// above zero: the engine's own figure of the health the blow removed), the victim is not a mount and the missile did not come from a siege engine.
    /// </summary>
    public static bool Applies(PoisonTrait? attacker, bool missile, bool blocked, float damagedHp, bool victimIsMount, bool siegeEngine) =>
        attacker != null && missile && !blocked && !victimIsMount && !siegeEngine && damagedHp > 0f;

    /// <summary>
    /// What the victim's poison resistance does to the rate: one less the percent over a hundred, never below zero. A weakness raises it, held to the range
    /// of the row so that no value gives more than four times the rate. A percent that is not a number is no resistance.
    /// </summary>
    public static float ResistFactor(float percent) =>
        float.IsNaN(percent) ? 1f : Math.Max(0f, 1f - Math.Max(TraitValidator.ResistMin, percent) / 100f);
}
