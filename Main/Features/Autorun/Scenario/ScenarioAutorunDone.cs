using System.Globalization;
using System.Text;

namespace TAOM.Features.Autorun.Scenario;

/// <summary>What a finished run knows, for the done file and the outcome line. Days are <see cref="ScenarioRules.UnknownDay"/> when never read.</summary>
internal sealed record ScenarioRunFacts(string Reason, int DayStart, int DayEnd, int InquiriesHidden, int NoticesHidden,
    int EventWindowsClosed, int TimeResets, string Prepared, double WallSeconds, string Started, string Ended)
{
    /// <summary>The story mission verdict (Won, Lost, Undecided), or "-" when none came; only the story kind reads it.</summary>
    public string Verdict { get; init; } = "-";

    public double MissionSeconds { get; init; }

    /// <summary>Why the map tour ended, or "-" when the run ended before the tour did (it never started, or the wall limit came first); only a plan with a map tour reads it.</summary>
    public string MapTour { get; init; } = "-";

    /// <summary>Exact elapsed campaign days when the map settled and at finish; <c>campaign-load</c> counts real days from these.</summary>
    public double ElapsedStart { get; init; } = double.NaN;

    public double ElapsedEnd { get; init; } = double.NaN;
}

/// <summary>
/// The text of the files the autorun leaves for the launcher: <c>autorun_done.txt</c> (one <c>key=value</c> per line, written once;
/// <c>reason=ok</c> is the only success) and <c>autorun_status.txt</c> (the heartbeat, rewritten every few seconds). Pure.
/// </summary>
internal static class ScenarioAutorunDone
{
    internal const string DoneFile = "autorun_done.txt";
    internal const string StatusFile = "autorun_status.txt";
    internal const string ReasonOk = "ok";

    internal static string Status(string phase, double wall, int day, AutorunScreen screen, bool timeLocked) =>
        "phase=" + phase + "\nwall=" + F1(wall) + "\nday=" + day.ToString(CultureInfo.InvariantCulture) + "\nscreen=" + screen
        + "\ntime_locked=" + (timeLocked ? 1 : 0) + "\n";

    internal static int DaysRun(ScenarioPlan plan, ScenarioRunFacts facts) =>
        plan.Kind == ScenarioPlan.KindCampaignLoad
            ? ScenarioRules.RealDaysRun(facts.ElapsedStart, facts.ElapsedEnd)
            : ScenarioRules.DaysRun(facts.DayStart, facts.DayEnd);

    internal static string Text(ScenarioPlan plan, ScenarioRunFacts facts)
    {
        var text = new StringBuilder();
        Line(text, "reason", facts.Reason);
        Line(text, "kind", plan.Kind);
        Line(text, "scenario", plan.Scenario);
        Line(text, "culture", plan.Culture);
        var load = plan.Kind == ScenarioPlan.KindCampaignLoad;
        Line(text, "creation", load ? "none" : "skipped");
        Line(text, "day_start", Int(facts.DayStart));
        Line(text, "day_end", Int(facts.DayEnd));
        var story = plan.Kind == ScenarioPlan.KindStoryMission;
        var offer = plan.Kind == ScenarioPlan.KindStoryOffer;
        if (!story && !offer)
        {
            Line(text, "days_run", Int(DaysRun(plan, facts)));
            Line(text, "days_wanted", Int(plan.Days));
            if (plan.MapTour != null)
                Line(text, "map_tour", facts.MapTour);
        }

        Line(text, "inquiries_hidden", Int(facts.InquiriesHidden));
        Line(text, "notices_hidden", Int(facts.NoticesHidden));
        Line(text, "event_windows_closed", Int(facts.EventWindowsClosed));
        Line(text, "time_resets", Int(facts.TimeResets));
        Line(text, "prepared", facts.Prepared.Replace('\r', ' ').Replace('\n', ' '));
        Line(text, "wall_seconds", F1(facts.WallSeconds));
        Line(text, "started", facts.Started);
        Line(text, "ended", facts.Ended);
        if (load)
            Line(text, "save", plan.SaveName);
        if (story || offer)
        {
            if (story)
                Line(text, "mission", plan.MissionId);
            else
            {
                Line(text, "event", plan.EventId);
                Line(text, "choice", plan.Choice);
            }

            Line(text, "verdict", facts.Verdict);
            Line(text, "mission_seconds", F1(facts.MissionSeconds));
        }

        return text.ToString();
    }

    private static void Line(StringBuilder text, string key, string value) => text.Append(key).Append('=').Append(value).Append('\n');

    private static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);

    internal static string F1(double value) => value.ToString("F1", CultureInfo.InvariantCulture);
}
