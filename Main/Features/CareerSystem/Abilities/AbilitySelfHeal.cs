using System;
using TAOM.Core.Validation;
using TAOM.Features.CareerSystem.Domain;

namespace TAOM.Features.CareerSystem.Abilities;

public static class AbilitySelfHeal
{
    public const string CheckId = "taom.career.self-heal";
    public const string NoLiveCaster = "no-live-caster";
    public const string NotOwnedHere = "not-owned-here";
    public const string FullHealth = "full-health";
    public const string BadInput = "bad-input";

    public static void Apply(AbilityTemplateData? template, IAbilityExecutionContext context)
    {
        if (template == null || !FiniteFloatValidator.IsFinite(template.SelfHeal) || !(template.SelfHeal > 0f)) return;
        context.HealCaster(template.SelfHeal);
    }

    public static string? SkipReason(float health, float limit, float fraction)
    {
        if (!(health > 0f)) return BadInput;
        if (!FiniteFloatValidator.IsFinite(fraction) || !(fraction > 0f)) return BadInput;
        if (!FiniteFloatValidator.IsFinite(limit) || !(limit > 0f)) return BadInput;
        return health >= limit ? FullHealth : null;
    }

    public static float HealedHealth(float health, float limit, float fraction)
        => SkipReason(health, limit, fraction) == null ? Math.Min(limit, health + fraction * limit) : health;

    public static string SkipDetail(string reason) => "reason=" + reason;

    public static string PassDetail(float before, float after, float limit)
        => FormattableString.Invariant($"before={before:0.#} after={after:0.#} limit={limit:0.#}");
}
