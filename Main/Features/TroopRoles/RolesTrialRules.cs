using System.Globalization;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>One read of the roles in the battle: whether the gate is open, and the mission's counts so far (<see cref="TroopRoleSnapshot"/>).</summary>
internal readonly record struct RolesReading(bool Live, TroopRoleSnapshot Snapshot);

/// <summary>What the watch saw of the two armies: real seconds since the charge, how it ended, the live soldiers of each side at the start and at the end, and the pictures taken.</summary>
internal readonly record struct RolesFight(float Watched, bool ByLoss, int AlliesStart, int AlliesLeft, int EnemiesStart, int EnemiesLeft, int Pictures);

/// <summary>
/// The times and the pass rule of the roles step of the command trial (#1649, docs/features/troop-roles.md). Every requirement
/// is positive, so a count that is negative and a time that is no number fail it; what the rule leaves out (a ward, a rally,
/// a pierce) a battle may not show, and the line reports it.
/// </summary>
internal static class RolesTrialRules
{
    /// <summary>The runner turns <c>hud_*.bmp</c> into a PNG (tools/run_fords_autorun.py), so the names start with it.</summary>
    internal const string StartPicture = "hud_roles_start.bmp";

    internal const string FightPicture = "hud_roles_fight.bmp";

    internal const float BattleWaitSeconds = 20f;

    /// <summary>Real seconds after the deployment ends at which the first picture is taken: the formations stand apart before the charge.</summary>
    internal const float StartPictureSeconds = 4f;

    /// <summary>Real seconds from the charge order at which the watch ends, when no side has broken.</summary>
    internal const float WatchLimitSeconds = 150f;

    /// <summary>The counts and the live soldiers are read once in this many real seconds, not on every frame.</summary>
    internal const float ReadEverySeconds = 1f;

    /// <summary>The share of its starting soldiers a side has lost when the watch ends.</summary>
    internal const float LossLimit = 0.7f;

    /// <summary>Blows whose damage a trait changed: with this many the fight is on, and its picture is taken.</summary>
    internal const int FightPictureScaled = 40;

    /// <summary>Real seconds after the charge at which the fight picture is taken whatever the counts say.</summary>
    internal const float FightPictureLatestSeconds = 60f;

    /// <summary>The share of <paramref name="start"/> that is gone; not a number when the side started with nobody.</summary>
    internal static float Loss(int start, int left) => start > 0 ? 1f - (float)left / start : float.NaN;

    /// <summary>The watch ends at its limit, or when either side lost its share. A loss that is no number never ends it; a time that is no number does.</summary>
    internal static bool WatchIsOver(float watched, float alliesLoss, float enemiesLoss) =>
        !(watched < WatchLimitSeconds) || alliesLoss >= LossLimit || enemiesLoss >= LossLimit;

    internal static bool FightPictureDue(float watched, long scaled) => scaled >= FightPictureScaled || !(watched < FightPictureLatestSeconds);

    /// <summary>
    /// The first requirement the battle did not meet, or null: the gate was open, blows reached the damage hook, a trait changed
    /// a blow's damage, the player's troops were placed by role, no more were warded than were rolled, no more were knocked down
    /// than were rolled, and the live seconds are a positive number.
    /// </summary>
    internal static string? FirstUnmet(RolesReading reading)
    {
        var s = reading.Snapshot;
        if (!reading.Live)
            return "live";
        if (!(s.Calls > 0))
            return "calls";
        if (!(s.Scaled > 0))
            return "scaled";
        if (!(s.Placed > 0))
            return "placed";
        if (!(s.Warded >= 0 && s.Warded <= s.WardRolls))
            return "warded";
        if (!(s.Knockdowns >= 0 && s.Knockdowns <= s.KnockdownRolls))
            return "knockdowns";
        if (!(s.Seconds > 0d && s.Seconds < double.PositiveInfinity))
            return "seconds";
        return null;
    }

    internal static bool Passes(RolesReading reading) => FirstUnmet(reading) == null;

    /// <summary>The facts of the step's line: <c>why=</c> first when a requirement failed, then the counts of the brief, then what the watch saw.</summary>
    internal static string Facts(RolesReading reading, RolesFight fight)
    {
        var s = reading.Snapshot;
        var why = FirstUnmet(reading);
        return (why == null ? "" : "why=" + why + " ")
            + "live=" + (reading.Live ? "true" : "false") + " calls=" + Whole(s.Calls) + " scaled=" + Whole(s.Scaled) + " charge=" + Whole(s.Charge)
            + " bonus=" + Whole(s.Bonus) + " weak=" + Whole(s.Weak) + " might=" + Whole(s.Might) + " resist=" + Whole(s.Resist) + " dynamic=" + Whole(s.Dynamic) + " bane=" + Whole(s.Bane) + " knock=" + Whole(s.KnockResisted) + " stagger=" + Whole(s.StaggerResisted) + " fear=" + Whole(s.FearResisted)
            + " sway_deaths=" + Whole(s.SwayDeaths) + " drift_visits=" + Whole(s.DriftVisits) + " shaken=" + Whole(s.Shaken) + " rage_blows=" + Whole(s.RageBlows) + " aura_sources=" + Whole(s.AuraSources) + " aura_melee=" + Whole(s.AuraMeleeBlows) + " aura_charge=" + Whole(s.AuraChargeBlows) + " poison_hits=" + Whole(s.PoisonHits) + " poison_blades=" + Whole(s.PoisonBlades) + " poison_health=" + s.PoisonHealth.ToString("0.0", CultureInfo.InvariantCulture) + " set_blows=" + Whole(s.SetBlows) + " rears=" + Whole(s.Rears) + " reach_knockbacks=" + Whole(s.ReachKnockbacks) + " ward_rolls=" + Whole(s.WardRolls) + " warded=" + Whole(s.Warded)
            + " kd_rolls=" + Whole(s.KnockdownRolls) + " knockdowns=" + Whole(s.Knockdowns) + " pierced=" + Whole(s.Pierced)
            + " rally_allies=" + Whole(s.RallyAllies) + " placed=" + Whole(s.Placed) + " commanders=" + Whole(s.Commanders)
            + " seconds=" + SeatTrialRules.Num((float)s.Seconds)
            + " watched=" + SeatTrialRules.Num(fight.Watched) + " ended=" + (fight.ByLoss ? "loss" : "budget")
            + " allies_start=" + Whole(fight.AlliesStart) + " allies_left=" + Whole(fight.AlliesLeft)
            + " enemies_start=" + Whole(fight.EnemiesStart) + " enemies_left=" + Whole(fight.EnemiesLeft) + " pictures=" + Whole(fight.Pictures)
            + " rally_slowest_ms=" + s.RallySlowestMs.ToString("0.000", CultureInfo.InvariantCulture)
            + " rally_slowest_at=" + s.RallySlowestAt.ToString("0.0", CultureInfo.InvariantCulture);
    }

    private static string Whole(long value) => value.ToString(CultureInfo.InvariantCulture);
}
