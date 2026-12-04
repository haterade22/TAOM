using System.Globalization;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// One read of the outnumbered step's battle (#1652 slice 4): whether the gate is open, the mission's counts so far (<see cref="TroopRoleSnapshot"/>) and the highest
/// ratio of enemy soldiers to own that the team board gave the player's team during the watch (NaN when it was never read).
/// </summary>
internal readonly record struct OutnumberedReading(bool Live, TroopRoleSnapshot Snapshot, float PlayerRatio);

/// <summary>
/// The times and the pass rule of the outnumbered step of the command trial (#1652 slice 4, docs/features/troop-roles.md): sixty troops against one hundred
/// eighty, so the board reads the player's side at three to one and a dynamic rule (Last Stand) changes blows. Every requirement is positive, so a count that is
/// negative and a ratio that is no number fail it. The hold-nerve count is reported and not required: the morale model asks the role's term before the culture's
/// (<c>TaomBattleMoraleModel.CanPanicDueToMorale</c>), so a soldier at the floor of his morale while outnumbered counts as held, but the two troop types are tier
/// seven and the culture never routs from tier six, so they would not rout without the rule either, and a battle with no soldier at the floor shows none.
/// </summary>
internal static class OutnumberedTrialRules
{
    /// <summary>The runner turns <c>hud_*.bmp</c> into a PNG (tools/run_fords_autorun.py), so the name starts with it.</summary>
    internal const string Picture = "hud_roles_outnumbered.bmp";

    internal const float BattleWaitSeconds = RolesTrialRules.BattleWaitSeconds;

    /// <summary>Real seconds after the deployment ends at which the armies are ordered to charge: long enough for the formations to stand.</summary>
    internal const float DeploySeconds = 4f;

    /// <summary>Real seconds from the charge order at which the watch ends, when no side has broken: about two minutes.</summary>
    internal const float WatchLimitSeconds = 120f;

    /// <summary>The counts and the live soldiers are read once in this many real seconds, not on every frame.</summary>
    internal const float ReadEverySeconds = RolesTrialRules.ReadEverySeconds;

    /// <summary>The share of its starting soldiers the player's side has lost when the watch ends: the small side may be beaten.</summary>
    internal const float AlliesLossLimit = 0.8f;

    /// <summary>The share of its starting soldiers the enemy has lost when the watch ends.</summary>
    internal const float EnemiesLossLimit = 0.7f;

    /// <summary>The ratio from which a team is outnumbered, as Last Stand's entry names it: the player's side must have been read at this or more.</summary>
    internal const float RequiredRatio = 2f;

    /// <summary>Damage-model calls that reached the damage hook, a crush-through contact with no blow included: with this many the melee is on, and its picture is taken.</summary>
    internal const long PictureCalls = 40;

    /// <summary>Real seconds after the charge at which the picture is taken whatever the counts say.</summary>
    internal const float PictureLatestSeconds = 45f;

    /// <summary>The watch ends at its limit, or when the player's side lost 80 percent or the enemy 70. A loss that is no number never ends it; a time that is no number does.</summary>
    internal static bool WatchIsOver(float watched, float alliesLoss, float enemiesLoss) =>
        !(watched < WatchLimitSeconds) || alliesLoss >= AlliesLossLimit || enemiesLoss >= EnemiesLossLimit;

    internal static bool PictureDue(float watched, long calls) => calls >= PictureCalls || !(watched < PictureLatestSeconds);

    /// <summary>The larger of two ratios; a ratio that is no number is left out, and NaN is the answer only while there is no other.</summary>
    internal static float Highest(float best, float next)
    {
        if (float.IsNaN(next))
            return best;
        return float.IsNaN(best) || next > best ? next : best;
    }

    /// <summary>
    /// The first requirement the battle did not meet, or null: the gate was open, blows reached the damage hook, the team board ticked, the player's side was read at
    /// <see cref="RequiredRatio"/> or more, and a dynamic rule changed a blow.
    /// </summary>
    internal static string? FirstUnmet(OutnumberedReading reading)
    {
        var s = reading.Snapshot;
        if (!reading.Live)
            return "live";
        if (!(s.Calls > 0))
            return "calls";
        if (!(s.BoardTicks > 0))
            return "board_ticks";
        if (!(reading.PlayerRatio >= RequiredRatio))
            return "player_ratio";
        if (!(s.Dynamic > 0))
            return "dynamic";
        return null;
    }

    internal static bool Passes(OutnumberedReading reading) => FirstUnmet(reading) == null;

    /// <summary>The facts of the step's line: <c>why=</c> first when a requirement failed, then the counts of the brief, then what the watch saw.</summary>
    internal static string Facts(OutnumberedReading reading, RolesFight fight)
    {
        var s = reading.Snapshot;
        var why = FirstUnmet(reading);
        return (why == null ? "" : "why=" + why + " ")
            + "live=" + (reading.Live ? "true" : "false") + " calls=" + Whole(s.Calls) + " dynamic=" + Whole(s.Dynamic) + " might=" + Whole(s.Might)
            + " resist=" + Whole(s.Resist) + " player_ratio=" + Ratio(reading.PlayerRatio) + " board_ticks=" + Whole(s.BoardTicks) + " held=" + Whole(s.NerveHeld)
            + " seconds=" + SeatTrialRules.Num((float)s.Seconds)
            + " watched=" + SeatTrialRules.Num(fight.Watched) + " ended=" + (fight.ByLoss ? "loss" : "budget")
            + " allies_start=" + Whole(fight.AlliesStart) + " allies_left=" + Whole(fight.AlliesLeft)
            + " enemies_start=" + Whole(fight.EnemiesStart) + " enemies_left=" + Whole(fight.EnemiesLeft) + " pictures=" + Whole(fight.Pictures);
    }

    /// <summary>Two decimals, the invariant culture, and <c>nan</c> for a ratio that is not a number.</summary>
    private static string Ratio(float value) => float.IsNaN(value) ? "nan" : value.ToString("0.00", CultureInfo.InvariantCulture);

    private static string Whole(long value) => value.ToString(CultureInfo.InvariantCulture);
}
