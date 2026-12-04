using System;
using System.Collections.Generic;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// What a conditional entry asks of a mission: every key it names must hold. A key it does not name is not asked. The static keys
/// (light, weather, ground, siege) are checked once, when a profile is resolved, by <see cref="Matches"/>. The dynamic keys of
/// #1652 slice 3 (outnumbered, winning, leaderDead, still, shieldWall, inBody, healthBelow) are in <see cref="Dynamic"/> and are asked at
/// each use, <c>braced</c> among them since 2026-11-29. <see cref="Any"/> (#1720) stands alone and holds static conditions only.
/// </summary>
public sealed class ConditionWhen
{
    public LightCondition? Light { get; set; }

    public WeatherCondition? Weather { get; set; }

    /// <summary>Any one of these grounds.</summary>
    public IReadOnlyList<GroundCondition>? Grounds { get; set; }

    public bool? Siege { get; set; }

    /// <summary>Any one of these static conditions (#1720): one benefit even when several branches hold.</summary>
    public IReadOnlyList<ConditionWhen>? Any { get; set; }

    /// <summary>The dynamic keys, or null when the entry names none: then it is baked into the profile like any static entry.</summary>
    public DynamicCondition? Dynamic { get; set; }

    public bool HasDynamic => Dynamic != null;

    /// <summary>
    /// True when every named static key holds; the dynamic keys are not asked here. A value that is not a mission matches nothing, and a reading that is none matches no named
    /// value, so a rule never fires on a condition that was not read.
    /// </summary>
    public bool Matches(in MissionConditions conditions)
    {
        if (!conditions.InMission)
            return false;
        if (Any != null)
        {
            for (var i = 0; i < Any.Count; i++)
                if (Any[i].Matches(in conditions))
                    return true;
            return false;
        }
        if (Light.HasValue && Light.Value != conditions.Light)
            return false;
        if (Weather.HasValue && Weather.Value != conditions.Weather)
            return false;
        if (Siege.HasValue && Siege.Value != conditions.Siege)
            return false;
        return Grounds == null || Contains(Grounds, conditions.Ground);
    }

    private static bool Contains(IReadOnlyList<GroundCondition> grounds, GroundCondition ground)
    {
        for (var i = 0; i < grounds.Count; i++)
            if (grounds[i] == ground)
                return true;
        return false;
    }
}

/// <summary>
/// One conditional entry of a row: the traits it adds while its <see cref="When"/> holds. A culture's entry may name the functions it is
/// limited to; the others never do. The traits are a plain trait row added to the troop's, never scaled by a culture.
/// </summary>
public sealed class ConditionalRow
{
    public ConditionalRow(ConditionWhen when, TraitSet traits, IReadOnlyList<TroopRoleFunction>? functions, IReadOnlyList<string>? troops = null)
    {
        When = when;
        Traits = traits;
        Functions = functions;
        Troops = troops;
    }

    public ConditionWhen When { get; }

    public TraitSet Traits { get; }

    /// <summary>Null for no limit.</summary>
    public IReadOnlyList<TroopRoleFunction>? Functions { get; }

    /// <summary>Null for no troop-id limit (#1720).</summary>
    public IReadOnlyList<string>? Troops { get; }

    /// <summary>True when the entry has no function or troop-id limit, or each set limit names the troop.</summary>
    public bool AppliesTo(TroopRoleFunction? function, string? troopId = null)
    {
        if (Functions != null)
        {
            if (!function.HasValue)
                return false;
            var matched = false;
            for (var i = 0; i < Functions.Count; i++)
                if (Functions[i] == function.Value)
                {
                    matched = true;
                    break;
                }
            if (!matched)
                return false;
        }
        if (Troops != null)
        {
            if (troopId == null)
                return false;
            for (var i = 0; i < Troops.Count; i++)
                if (string.Equals(Troops[i], troopId, StringComparison.Ordinal))
                    return true;
            return false;
        }
        return true;
    }
}
