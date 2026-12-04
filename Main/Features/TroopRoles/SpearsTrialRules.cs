using System.Globalization;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// The times and the pass rule of the roles_spears step of the command trial (#1652 slice 10, docs/features/troop-roles.md): sixty Gundabad Spearmen charge sixty Rohan foot swordsmen, so
/// polearm thrusts of a reach troop land on men on foot, which is the one case the reach's knock-back seam can see. The step is a measurement: it passes when it ran (the gate was open, blows
/// reached the damage hook and at least one reach thrust landed), and the knock-back count and the ask count are reported, never required. Every requirement is positive, so a count that is
/// negative fails it.
/// </summary>
internal static class SpearsTrialRules
{
    /// <summary>The runner turns <c>hud_*.bmp</c> into a PNG (tools/run_fords_autorun.py), so the name starts with it.</summary>
    internal const string Picture = "hud_roles_spears.bmp";

    internal const float BattleWaitSeconds = RolesTrialRules.BattleWaitSeconds;

    /// <summary>Real seconds after the deployment ends at which the armies are ordered to charge: long enough for the formations to stand.</summary>
    internal const float DeploySeconds = 4f;

    /// <summary>Real seconds from the charge order at which the watch ends, when no side has broken: about ninety.</summary>
    internal const float WatchLimitSeconds = 90f;

    /// <summary>The counts and the live soldiers are read once in this many real seconds, not on every frame.</summary>
    internal const float ReadEverySeconds = RolesTrialRules.ReadEverySeconds;

    /// <summary>The share of its starting soldiers a side has lost when the watch ends.</summary>
    internal const float LossLimit = 0.7f;

    /// <summary>Damage-model calls that reached the damage hook, a crush-through contact with no blow included: with this many the melee is on, and its picture is taken.</summary>
    internal const long PictureCalls = 40;

    /// <summary>Real seconds after the charge at which the picture is taken whatever the counts say.</summary>
    internal const float PictureLatestSeconds = 45f;

    /// <summary>The step's budget in real seconds: the wait for the battle, the settling, the longest watch and ten seconds for the verdict, with the margin the other roles rows keep.</summary>
    internal const float BudgetSeconds = 140f;

    /// <summary>The watch ends at its limit, or when either side lost 70 percent. A loss that is no number never ends it; a time that is no number does.</summary>
    internal static bool WatchIsOver(float watched, float alliesLoss, float enemiesLoss) =>
        !(watched < WatchLimitSeconds) || alliesLoss >= LossLimit || enemiesLoss >= LossLimit;

    internal static bool PictureDue(float watched, long calls) => calls >= PictureCalls || !(watched < PictureLatestSeconds);

    /// <summary>The first requirement the battle did not meet, or null: the gate was open, blows reached the damage hook, and a reach troop's polearm thrust landed on a man on foot.</summary>
    internal static string? FirstUnmet(RolesReading reading)
    {
        var s = reading.Snapshot;
        if (!reading.Live)
            return "live";
        if (!(s.Calls > 0))
            return "calls";
        if (!(s.ReachThrusts > 0))
            return "reach_thrusts";
        return null;
    }

    internal static bool Passes(RolesReading reading) => FirstUnmet(reading) == null;

    /// <summary>The facts of the step's line: <c>why=</c> first when a requirement failed, then the spear counts, then what the watch saw.</summary>
    internal static string Facts(RolesReading reading, RolesFight fight)
    {
        var s = reading.Snapshot;
        var why = FirstUnmet(reading);
        return (why == null ? "" : "why=" + why + " ")
            + "live=" + (reading.Live ? "true" : "false") + " calls=" + Whole(s.Calls) + " reach_thrusts=" + Whole(s.ReachThrusts) + " reach_asks=" + Whole(s.ReachAsks)
            + " reach_knockbacks=" + Whole(s.ReachKnockbacks) + " nontip_blows=" + Whole(s.NonTipBlows) + " set_blows=" + Whole(s.SetBlows)
            + " seconds=" + SeatTrialRules.Num((float)s.Seconds)
            + " watched=" + SeatTrialRules.Num(fight.Watched) + " ended=" + (fight.ByLoss ? "loss" : "budget")
            + " allies_start=" + Whole(fight.AlliesStart) + " allies_left=" + Whole(fight.AlliesLeft)
            + " enemies_start=" + Whole(fight.EnemiesStart) + " enemies_left=" + Whole(fight.EnemiesLeft) + " pictures=" + Whole(fight.Pictures);
    }

    private static string Whole(long value) => value.ToString(CultureInfo.InvariantCulture);
}
