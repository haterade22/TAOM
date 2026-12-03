using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Features.MissionPerf;

/// <summary>
/// The row of the far_cost step of the command trial: fields the 950 against 900 armies of roles_full, holds the Seat
/// camera still with AI paused, and times live option and visibility arms in one game run.
/// </summary>
internal static class FarCostTrialRows
{
    internal const string FarCost = "far_cost";

    internal static readonly IReadOnlyList<SeatTrialStep> Rows = new[]
    {
        new SeatTrialStep(FarCost, Array.Empty<string>(), FarCostTrialRules.BudgetSeconds),
    };

    /// <summary>The first chosen step that is neither far_cost nor enter when far_cost is in the list; null when the list may run.</summary>
    internal static string? StepThatCannotShareAFarCostBattle(IReadOnlyList<string> chosen)
    {
        if (!chosen.Any(IsFarCostStep))
            return null;
        return chosen.FirstOrDefault(name => !IsFarCostStep(name) && name != "enter");
    }

    private static bool IsFarCostStep(string name) => Rows.Any(row => row.Name == name);

    /// <summary>True when the step list names far_cost.</summary>
    internal static bool NamedIn(string? steps) =>
        (steps ?? "").Split(',').Select(SeatTrialSteps.NameOf).Any(IsFarCostStep);
}
