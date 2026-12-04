using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Features.SkeletonBuffer;

/// <summary>
/// The rows of the <c>helmets_full_off</c> and <c>helmets_full</c> steps of the command trial (#1728):
/// 1,500 Erebor dwarf foot soldiers on each side, Large Battles at 3,400 slots and Host Size Limit at 4,080 slots,
/// run either singly or one after the other in one launch.
/// </summary>
internal static class HelmetsTrialRows
{
    internal const string FullOff = "helmets_full_off";
    internal const string Full = "helmets_full";

    internal static readonly IReadOnlyList<SeatTrialStep> Rows = new[]
    {
        new SeatTrialStep(FullOff, Array.Empty<string>(), HelmetsTrialRules.BudgetSeconds),
        new SeatTrialStep(Full, Array.Empty<string>(), HelmetsTrialRules.BudgetSeconds),
    };

    internal static bool IsHelmetsStep(string name) => name == FullOff || name == Full;

    /// <summary>The first chosen step that is neither a helmets step nor <c>enter</c> when a helmets step is in the list; null when the list may run.</summary>
    internal static string? StepThatCannotShareAHelmetsBattle(IReadOnlyList<string> chosen)
    {
        if (!chosen.Any(IsHelmetsStep))
            return null;
        return chosen.FirstOrDefault(name => !IsHelmetsStep(name) && name != "enter");
    }

    /// <summary>True when the step list names <c>helmets_full_off</c> or <c>helmets_full</c>.</summary>
    internal static bool NamedIn(string? steps) =>
        (steps ?? "").Split(',').Select(SeatTrialSteps.NameOf).Any(IsHelmetsStep);

    /// <summary>The named helmets steps in table order (<c>helmets_full_off</c>, then <c>helmets_full</c>), each once.</summary>
    internal static IReadOnlyList<string> OrderedNamedIn(string? steps)
    {
        var names = new HashSet<string>((steps ?? "").Split(',').Select(SeatTrialSteps.NameOf), StringComparer.Ordinal);
        return Rows.Select(row => row.Name).Where(names.Contains).ToList();
    }
}
