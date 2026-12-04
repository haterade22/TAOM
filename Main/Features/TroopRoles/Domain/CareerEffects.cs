using System;
using System.Collections.Generic;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>One named theme of the <c>careers</c> block (#1690 slice 5): what a career adds to the hits of its hero, and to the hits of the soldiers of his party, on top of their own role.</summary>
public sealed class CareerTheme
{
    public CareerTheme(string name, TroopTraits hero, TroopTraits troops)
    {
        Name = name;
        Hero = hero;
        Troops = troops;
    }

    public string Name { get; }

    public TroopTraits Hero { get; }

    public TroopTraits Troops { get; }
}

/// <summary>
/// The <c>careers</c> block of troop_roles.json, built (#1690 slice 5). The themes are named by the data; the three maps pick one for a career's archetype, for a culture's soldiers and for
/// a career's hero. No career, culture or archetype is named in code. Read once for the process, like the whole file.
/// </summary>
public sealed class CareerEffectsConfig
{
    public Dictionary<string, CareerTheme> Themes { get; } = new Dictionary<string, CareerTheme>(StringComparer.Ordinal);

    public Dictionary<string, CareerTheme> ByArchetype { get; } = new Dictionary<string, CareerTheme>(StringComparer.Ordinal);

    public Dictionary<string, CareerTheme> TroopsByCulture { get; } = new Dictionary<string, CareerTheme>(StringComparer.Ordinal);

    public Dictionary<string, CareerTheme> HeroByCareer { get; } = new Dictionary<string, CareerTheme>(StringComparer.Ordinal);

    /// <summary>True when the block gave at least one theme, so a mission has something to lead with.</summary>
    public bool HasRows => Themes.Count > 0;

    /// <summary>The hero's theme: the career's own row, else the archetype's, else none.</summary>
    public CareerTheme? HeroTheme(string careerId, string? archetype)
    {
        if (HeroByCareer.TryGetValue(careerId, out var own))
            return own;
        return archetype != null && ByArchetype.TryGetValue(archetype, out var theme) ? theme : null;
    }

    /// <summary>The soldiers' theme: the row of the first culture of the career that has one, else the archetype's, else none.</summary>
    public CareerTheme? TroopsTheme(string? archetype, IEnumerable<string>? cultures)
    {
        if (cultures != null)
            foreach (var culture in cultures)
                if (TroopsByCulture.TryGetValue(culture, out var byCulture))
                    return byCulture;
        return archetype != null && ByArchetype.TryGetValue(archetype, out var theme) ? theme : null;
    }
}

/// <summary>The sum of a soldier's own effects and a career's share of them (#1690 slice 5).</summary>
public static class CareerEffectRules
{
    /// <summary>
    /// The effects of <paramref name="own"/> with <paramref name="share"/> added: step and cap add, each held to its limit, and the longer seconds stay. Only the effects are carried:
    /// nothing but the hit hook may read the result. A man with no effect of his own gets the share itself.
    /// </summary>
    public static TroopTraits Add(TroopTraits own, TroopTraits share) =>
        !own.HasMeleeEffect && own.Suppress == null && own.Poison == null
            ? share
            : new TroopTraits
            {
                Bleed = Sum(own.Bleed, share.Bleed, EffectLimits.BleedStepMax, EffectLimits.BleedCapMax),
                Puncture = own.Puncture == null ? null : Sum(own.Puncture, share.Bleed, EffectLimits.BleedStepMax, EffectLimits.BleedCapMax),
                Sunder = Sum(own.Sunder, share.Sunder, EffectLimits.SunderStepMax, EffectLimits.SunderCapMax),
                Suppress = Sum(own.Suppress, share.Suppress, EffectLimits.MoraleStepMax, EffectLimits.MoraleCapMax),
                Demoralize = Sum(own.Demoralize, share.Demoralize, EffectLimits.MoraleStepMax, EffectLimits.MoraleCapMax),
                Slow = Sum(own.Slow, share.Slow, EffectLimits.SlowStepMax, EffectLimits.SlowCapMax),
                Unsteady = own.Unsteady,
                Poison = own.Poison,
                PoisonBlade = own.PoisonBlade,
            };

    private static StackTrait? Sum(StackTrait? own, StackTrait? share, float stepMax, float capMax)
    {
        if (share == null)
            return own;
        if (own == null)
            return share;
        return new StackTrait(Math.Min(stepMax, own.Step + share.Step), Math.Min(capMax, own.Cap + share.Cap), Math.Max(own.Seconds, share.Seconds));
    }
}
