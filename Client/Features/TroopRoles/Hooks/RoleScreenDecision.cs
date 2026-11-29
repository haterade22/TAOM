using System;
using System.Runtime.CompilerServices;
using TAOM.Core.Logging;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// One answer per Order of Battle screen instance for the three Patch178 prefixes (#1649): the first prefix to ask runs the
/// activity check, and the others read what it said. A fault in the check is an answer too, "not active", so all three run
/// vanilla together; without this a fault in one prefix would leave the others skipping, and the cards would show saved
/// classes over role troops. The table holds each screen weakly. Main thread.
/// </summary>
public static class RoleScreenDecision
{
    private static readonly ConditionalWeakTable<object, StrongBox<bool>> Answers = new();

    /// <summary>True when the screen forms by role. <paramref name="activityCheck"/> runs at most once for a screen and never throws out of here.</summary>
    public static bool IsActive(object? screen, Func<bool> activityCheck)
    {
        if (screen == null)
            return false;
        if (Answers.TryGetValue(screen, out var known))
            return known.Value;
        var active = false;
        try
        {
            active = activityCheck();
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("TroopRoles", "RoleScreenDecision", ex);
        }
        Answers.Add(screen, new StrongBox<bool>(active));
        return active;
    }
}
