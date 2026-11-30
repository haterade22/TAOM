using System;
using System.Collections.Generic;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// Turns aura rows into immutable <see cref="AuraTrait"/>s (#1652 slice 7). A value, growth and cap that a culture's scale pushed past the top of the
/// kind are held to it; a row that is not usable (a kind that does not exist, a value that is not above zero) gives no trait, which the loader's check
/// has already refused, so this is a second line and not a way in.
/// </summary>
public static class AuraBuilder
{
    public static AuraTrait[] Build(IReadOnlyList<AuraRow>? rows)
    {
        if (rows == null || rows.Count == 0)
            return Array.Empty<AuraTrait>();
        var built = new List<AuraTrait>(rows.Count);
        foreach (var row in rows)
            if (BuildOne(row) is { } trait)
                built.Add(trait);
        return built.Count == 0 ? Array.Empty<AuraTrait>() : built.ToArray();
    }

    /// <summary>The rally trait first as a morale aura with no growth (left out when it pulses nothing: no reach or no rate), then the data's auras.</summary>
    public static AuraTrait[] WithRally(RallyAuraTrait? rally, AuraTrait[] auras)
    {
        var folded = Fold(rally);
        if (folded == null)
            return auras;
        var all = new AuraTrait[auras.Length + 1];
        all[0] = folded;
        Array.Copy(auras, 0, all, 1, auras.Length);
        return all;
    }

    private static AuraTrait? Fold(RallyAuraTrait? rally)
    {
        if (rally == null || !(rally.Radius > 0f) || !(rally.MoralePerSecond > 0f))
            return null;
        var radius = Math.Min(rally.Radius, AuraLimits.MaxRadius);
        return new AuraTrait(AuraKind.Morale, radius, rally.MoralePerSecond, 0f, rally.MoralePerSecond, AuraLimits.DefaultStepSeconds, rally.Ceiling, isRally: true);
    }

    private static AuraTrait? BuildOne(AuraRow? row)
    {
        if (row == null || !AuraNames.TryKind(row.Kind, out var kind) || float.IsNaN(row.Radius) || !(row.Value > 0f))
            return null;
        var max = AuraLimits.MaxValueOf(kind);
        var value = Math.Min(max, row.Value);
        var growth = row.GrowthPerMinute.HasValue && row.GrowthPerMinute.Value > 0f ? Math.Min(max, row.GrowthPerMinute.Value) : 0f;
        var cap = row.Cap.HasValue && !float.IsNaN(row.Cap.Value) ? Math.Max(value, Math.Min(max, row.Cap.Value)) : max;
        var step = row.StepSeconds.HasValue && !float.IsNaN(row.StepSeconds.Value)
            ? Math.Max(AuraLimits.MinStepSeconds, Math.Min(AuraLimits.MaxStepSeconds, row.StepSeconds.Value))
            : AuraLimits.DefaultStepSeconds;
        var ceiling = row.Ceiling.HasValue && !float.IsNaN(row.Ceiling.Value)
            ? Math.Max(AuraLimits.MinCeiling, Math.Min(AuraLimits.MaxCeiling, row.Ceiling.Value))
            : AuraLimits.DefaultCeiling;
        var radius = Math.Max(AuraLimits.MinRadius, Math.Min(AuraLimits.MaxRadius, row.Radius));
        return new AuraTrait(kind, radius, value, growth, cap, step, ceiling);
    }
}
