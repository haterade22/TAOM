using System.Globalization;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>What the watch of a thousand-soldier step measured: the frames from the charge to the end of the watch, and the live soldiers of both sides at their most and on average over the once-a-second reads.</summary>
internal readonly record struct ThousandWatch(FrameTally Frames, int SoldiersPeak, float SoldiersMean);

/// <summary>
/// The times and the pass rule of the two thousand-soldier steps of the command trial (#1649, docs/features/troop-roles.md "Performance"): five hundred Gundabad troops charge five
/// hundred Rohirrim, and the step records the length of every frame of the watch. <c>roles_thousand</c> runs with the roles on and <c>roles_thousand_off</c> with them off; the
/// difference between the two lines is the cost of the feature. Each is a measurement: it passes when the roles were in the state its name says, frames were counted and the field
/// held the soldiers. No frame time fails a step.
/// </summary>
internal static class ThousandTrialRules
{
    /// <summary>The runner turns <c>hud_*.bmp</c> into a PNG (tools/run_fords_autorun.py), so the name starts with it.</summary>
    internal const string Picture = "hud_roles_thousand.bmp";

    internal const float BattleWaitSeconds = RolesTrialRules.BattleWaitSeconds;

    /// <summary>Real seconds after the deployment ends at which the picture is taken: the formations stand.</summary>
    internal const float DeploySeconds = 6f;

    /// <summary>Real seconds between the picture and the charge order, so that the work of the picture is over before the first measured frame.</summary>
    internal const float PictureLeadSeconds = 2f;

    /// <summary>Real seconds from the charge order at which the watch ends, when no side has broken.</summary>
    internal const float WatchLimitSeconds = 120f;

    internal const float ReadEverySeconds = RolesTrialRules.ReadEverySeconds;

    /// <summary>The share of its starting soldiers a side has lost when the watch ends.</summary>
    internal const float LossLimit = 0.7f;

    /// <summary>The live soldiers of both sides the field must have held at one read, of the 1,001 the rosters name: below it the battle size kept part of an army back, and the step measured a smaller battle.</summary>
    internal const int MinFieldSoldiers = 900;

    /// <summary>The same for the large battle (<see cref="RolesTrialRows.Full"/>), of the 1,851 soldiers its rosters name.</summary>
    internal const int MinFullFieldSoldiers = 1700;

    /// <summary>The step's budget in real seconds: the wait for the battle, the settling, the longest watch and ten seconds for the verdict, with a margin for slow frames.</summary>
    internal const float BudgetSeconds = 200f;

    /// <summary>The watch ends at its limit, or when either side lost its share. A loss that is no number never ends it; a time that is no number does.</summary>
    internal static bool WatchIsOver(float watched, float alliesLoss, float enemiesLoss) =>
        !(watched < WatchLimitSeconds) || alliesLoss >= LossLimit || enemiesLoss >= LossLimit;

    /// <summary>
    /// The first requirement the step did not meet, or null. The roles step needs the gate open and blows at the damage hook; the control needs the gate closed, or it measured
    /// the same thing as the roles step. Both need frames and a field that held <paramref name="field"/> soldiers.
    /// </summary>
    internal static string? FirstUnmet(RolesReading reading, bool off, ThousandWatch watch, int field = MinFieldSoldiers)
    {
        if (off && reading.Live)
            return "roles_on";
        if (!off && !reading.Live)
            return "live";
        if (!off && !(reading.Snapshot.Calls > 0))
            return "calls";
        if (!(watch.Frames.Frames > 0))
            return "frames";
        if (!(watch.SoldiersPeak >= field))
            return "field";
        return null;
    }

    internal static bool Passes(RolesReading reading, bool off, ThousandWatch watch, int field = MinFieldSoldiers) => FirstUnmet(reading, off, watch, field) == null;

    /// <summary>The facts of the step's line: <c>why=</c> first when a requirement failed, then the state of the roles, the frame times, the field, the timed work of the roles and what the watch saw.</summary>
    internal static string Facts(RolesReading reading, bool off, ThousandWatch watch, RolesFight fight, int field = MinFieldSoldiers)
    {
        var s = reading.Snapshot;
        var f = watch.Frames;
        var why = FirstUnmet(reading, off, watch, field);
        return (why == null ? "" : "why=" + why + " ")
            + "roles=" + (off ? "off" : "on") + " live=" + (reading.Live ? "true" : "false") + " calls=" + Whole(s.Calls)
            + " frames=" + Whole(f.Frames) + " fps=" + Num(f.FramesPerSecond) + " frame_mean_ms=" + Num(f.MeanMs)
            + " frame_p50_ms=" + Num(f.ShareMarkMs(0.5f)) + " frame_p95_ms=" + Num(f.ShareMarkMs(0.95f)) + " frame_p99_ms=" + Num(f.ShareMarkMs(0.99f))
            + " frame_slowest_ms=" + Num(f.SlowestMs) + " frame_slowest_at=" + Num(f.SlowestAtSeconds) + " frames_over_33ms=" + Whole(f.SlowFrames)
            + " soldiers_peak=" + Whole(watch.SoldiersPeak) + " soldiers_mean=" + Num(watch.SoldiersMean)
            + " rally_total_ms=" + Num((float)s.RallyTotalMs) + " rally_slowest_ms=" + Num((float)s.RallySlowestMs)
            + " drift_total_ms=" + Num((float)s.DriftTotalMs) + " drift_slowest_ms=" + Num((float)s.DriftSlowestMs)
            + " effects=" + (s.EffectsOn ? "on" : "off") + " effect_hits=" + Whole(s.EffectHits) + " effects_total_ms=" + Num((float)s.EffectTotalMs)
            + " watched=" + Num(fight.Watched) + " ended=" + (fight.ByLoss ? "loss" : "budget")
            + " allies_start=" + Whole(fight.AlliesStart) + " allies_left=" + Whole(fight.AlliesLeft)
            + " enemies_start=" + Whole(fight.EnemiesStart) + " enemies_left=" + Whole(fight.EnemiesLeft) + " pictures=" + Whole(fight.Pictures);
    }

    private static string Num(float value) => SeatTrialRules.Num(value);

    private static string Whole(long value) => value.ToString(CultureInfo.InvariantCulture);
}
