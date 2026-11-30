using System.Globalization;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// The times and the pass rule of the roles_screen step of the command trial (#1649, docs/features/troop-roles.md): sixty Rohan riders on the player's side face forty Gundabad spearmen and
/// thirty Gundabad archers on the AI side, so the AI spear behaviour (a screen between the riders and its own archers, a brace when charged) runs, which it never does for the player's side. The
/// step is a measurement: it passes when the mission was live and the AI placed a screen or formed a brace at least once. Every other count is reported, never required. A count that is
/// negative or the sum of two that is not above zero fails it.
/// </summary>
internal static class ScreenTrialRules
{
    /// <summary>The runner turns <c>hud_*.bmp</c> into a PNG (tools/run_fords_autorun.py), so the name starts with it.</summary>
    internal const string Picture = "hud_roles_screen.bmp";

    internal const float BattleWaitSeconds = RolesTrialRules.BattleWaitSeconds;

    /// <summary>Real seconds after the deployment ends at which the armies are ordered to charge: long enough for the formations to stand.</summary>
    internal const float DeploySeconds = SpearsTrialRules.DeploySeconds;

    /// <summary>Real seconds from the charge order at which the watch ends, when no side has broken.</summary>
    internal const float WatchLimitSeconds = 100f;

    /// <summary>Real seconds after the charge order at which the one picture is taken: a fixed time, so the picture shows the fight and not the approach.</summary>
    internal const float PictureAtSeconds = 25f;

    /// <summary>The counts and the live soldiers are read once in this many real seconds, not on every frame.</summary>
    internal const float ReadEverySeconds = RolesTrialRules.ReadEverySeconds;

    /// <summary>The share of its starting soldiers a side has lost when the watch ends.</summary>
    internal const float LossLimit = 0.7f;

    /// <summary>The step's budget in real seconds: the wait for the battle, the settling, the longest watch and ten seconds for the verdict, with the margin the other roles rows keep.</summary>
    internal const float BudgetSeconds = 150f;

    /// <summary>The watch ends at its limit, or when either side lost 70 percent. A loss that is no number never ends it; a time that is no number does.</summary>
    internal static bool WatchIsOver(float watched, float alliesLoss, float enemiesLoss) =>
        !(watched < WatchLimitSeconds) || alliesLoss >= LossLimit || enemiesLoss >= LossLimit;

    /// <summary>True from <see cref="PictureAtSeconds"/> after the charge order on. A time that is no number is due.</summary>
    internal static bool PictureDue(float secondsSinceCharge) => !(secondsSinceCharge < PictureAtSeconds);

    /// <summary>The first requirement the battle did not meet, or null: the gate was open, and the AI placed a screen or formed a brace.</summary>
    internal static string? FirstUnmet(RolesReading reading)
    {
        if (!reading.Live)
            return "not_live";
        var s = reading.Snapshot;
        if (s.AiScreens < 0 || s.AiBraces < 0 || s.AiScreens + s.AiBraces <= 0)
            return "ai_idle";
        return null;
    }

    internal static bool Passes(RolesReading reading) => FirstUnmet(reading) == null;

    /// <summary>The facts of the step's line: <c>why=</c> first when a requirement failed, then the AI counts, then what the watch saw and how many enemy archers stood at its start and end.</summary>
    internal static string Facts(RolesReading reading, RolesFight fight, int archersStart, int archersLeft)
    {
        var s = reading.Snapshot;
        var why = FirstUnmet(reading);
        return (why == null ? "" : "why=" + why + " ")
            + "live=" + (reading.Live ? "true" : "false") + " calls=" + Whole(s.Calls) + " ai_screens=" + Whole(s.AiScreens) + " ai_braces=" + Whole(s.AiBraces) + " ai_rings=" + Whole(s.AiRings)
            + " set_blows=" + Whole(s.SetBlows) + " rears=" + Whole(s.Rears) + " bonus=" + Whole(s.Bonus)
            + " seconds=" + SeatTrialRules.Num((float)s.Seconds)
            + " watched=" + SeatTrialRules.Num(fight.Watched) + " ended=" + (fight.ByLoss ? "loss" : "budget")
            + " allies_start=" + Whole(fight.AlliesStart) + " allies_left=" + Whole(fight.AlliesLeft)
            + " enemies_start=" + Whole(fight.EnemiesStart) + " enemies_left=" + Whole(fight.EnemiesLeft)
            + " archers_start=" + Whole(archersStart) + " archers_left=" + Whole(archersLeft) + " pictures=" + Whole(fight.Pictures);
    }

    private static string Whole(long value) => value.ToString(CultureInfo.InvariantCulture);
}
