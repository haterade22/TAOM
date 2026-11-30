using System.Collections.Generic;
using System.Globalization;
using TAOM.Core.Validation;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// The semantic check of a list of aura rows (#1652 slice 7): the <c>auras</c> trait and a culture's <c>bannerAura</c>. Every number is finite and in
/// its range, an attack speed aura is refused by name (its stat refresh is not measured yet), a ceiling belongs to a morale aura only. A bad row makes
/// the whole list bad, so half a source never loads. Returns the first problem, or null.
/// </summary>
public static class AuraValidator
{
    public static string? Problem(IReadOnlyList<AuraRow>? rows, string name)
    {
        if (rows == null)
            return null;
        if (rows.Count == 0)
            return name + " needs at least one aura";
        if (rows.Count > AuraLimits.MaxRowsPerList)
            return name + " holds at most " + AuraLimits.MaxRowsPerList + " rows";
        for (var i = 0; i < rows.Count; i++)
        {
            var problem = RowProblem(rows[i], name + "[" + i + "]");
            if (problem != null)
                return problem;
        }

        return null;
    }

    private static string? RowProblem(AuraRow? row, string at)
    {
        if (row == null)
            return at + " is empty";
        if (row.Kind == AuraNames.AttackSpeed)
            return at + ".kind attackSpeed is not built: its stat-refresh cost is not measured yet (#1652 slice 7)";
        if (!AuraNames.TryKind(row.Kind, out var kind))
            return at + ".kind must be morale, melee, charge or staminaRegen";
        var max = AuraLimits.MaxValueOf(kind);
        if (!FiniteFloatValidator.IsFiniteInRange(row.Radius, AuraLimits.MinRadius, AuraLimits.MaxRadius))
            return at + ".radius must be a number from " + Text(AuraLimits.MinRadius) + " to " + Text(AuraLimits.MaxRadius);
        if (!(FiniteFloatValidator.IsFinite(row.Value) && row.Value > 0f && row.Value <= max))
            return at + ".value must be a number above 0 and up to " + Text(max);
        if (row.GrowthPerMinute.HasValue && !FiniteFloatValidator.IsFiniteInRange(row.GrowthPerMinute.Value, 0f, max))
            return at + ".growthPerMinute must be a number from 0 to " + Text(max);
        if (row.Cap.HasValue && !FiniteFloatValidator.IsFiniteInRange(row.Cap.Value, row.Value, max))
            return at + ".cap must be a number from the value (" + Text(row.Value) + ") up to " + Text(max);
        if (row.StepSeconds.HasValue && !FiniteFloatValidator.IsFiniteInRange(row.StepSeconds.Value, AuraLimits.MinStepSeconds, AuraLimits.MaxStepSeconds))
            return at + ".stepSeconds must be a number from " + Text(AuraLimits.MinStepSeconds) + " to " + Text(AuraLimits.MaxStepSeconds);
        if (row.Ceiling.HasValue && kind != AuraKind.Morale)
            return at + ".ceiling belongs to a morale aura only";
        if (row.Ceiling.HasValue && !FiniteFloatValidator.IsFiniteInRange(row.Ceiling.Value, AuraLimits.MinCeiling, AuraLimits.MaxCeiling))
            return at + ".ceiling must be a number from " + Text(AuraLimits.MinCeiling) + " to " + Text(AuraLimits.MaxCeiling);
        return null;
    }

    private static string Text(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
