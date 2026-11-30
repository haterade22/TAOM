using System;
using System.Collections.Generic;
using System.Globalization;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// The highest counts the probe soldiers showed (#1652 slice 10): how many could brace, had the toggle asked of them, held the bracing usage, met the passive usage conditions and
/// played the passive usage action, and how many blows of the probes landed on mounted enemies as passive blows. <see cref="Probes"/> is how many were armed. <see cref="Toggled"/>
/// is every toggle sent, a probe's retries included, so it lies from zero to <see cref="BraceProbeInputRules.MaxToggles"/> for each probe.
/// </summary>
internal readonly record struct BraceCounts(int Probes, int CanBrace, int Toggled, int UsageIsBrace, int PassiveMet, int ActionPassive, int MountHits);

/// <summary>
/// What the probe soldiers showed at the arming moment, before the input component was on any of them and before any claim: how many held the bracing usage, met the passive usage
/// conditions and played the passive usage action on their own. It separates what the AI did from what the probe did.
/// </summary>
internal readonly record struct BracePre(int UsageIsBrace, int PassiveMet, int ActionPassive);

/// <summary>
/// What the watch saw outside the counts: the real seconds the probes were armed, the nearest the enemy riders came (NaN when never read), the pictures taken, the counts before the
/// arming, and how many held the bracing usage at the last look of the hold (the highest is in <see cref="BraceCounts"/>).
/// </summary>
internal readonly record struct BraceWatch(float ArmedSeconds, float Nearest, int Pictures, BracePre Pre = default, int EndUsageIsBrace = 0);

/// <summary>
/// One look at the armed probes: the counts of that second, and three numbers only the log carries: the soldiers whose lower-body channel played the passive usage action, those whose
/// input callback ran at least once, and every blow on a mounted enemy (passive or not). <see cref="UsageNames"/> is the comma list of the distinct current item usages of the
/// probes' wielded weapons, at most <see cref="BraceProbeTrialRules.MaxUsageNames"/>.
/// </summary>
internal readonly record struct BraceLook(BraceCounts Counts, int ActionPassiveLower, int Called, int MountBlows, string UsageNames = "");

/// <summary>
/// The times and the pass rule of the brace probe of the command trial (#1652 slice 10, docs/features/troop-roles.md): forty pikemen without shields hold a line against forty riders, and
/// twelve of them are asked to brace through their AI input for six seconds once the riders are within forty metres. The step reports an experiment, so it passes when the probe ran,
/// whatever the brace counts are, and fails only with the reason it could not run. Every requirement is positive, so a count that is negative and a time that is no number fail it.
/// </summary>
internal static class BraceProbeTrialRules
{
    /// <summary>The runner turns <c>hud_*.bmp</c> into a PNG (tools/run_fords_autorun.py), so the name starts with it.</summary>
    internal const string Picture = "hud_brace_probe.bmp";

    internal const float BattleWaitSeconds = RolesTrialRules.BattleWaitSeconds;

    /// <summary>Real seconds after the deployment ends at which the line is ordered to hold.</summary>
    internal const float DeploySeconds = 4f;

    /// <summary>Real seconds from the hold order to the choice of probes: the line has time to form.</summary>
    internal const float SettleSeconds = 3f;

    internal const int ProbeLimit = 12;

    /// <summary>The most distinct usage names a log line lists.</summary>
    internal const int MaxUsageNames = 4;

    /// <summary>The probes are armed when the nearest enemy rider is this near a probe, in metres.</summary>
    internal const float ArmDistance = 40f;

    /// <summary>Real seconds from the choice of probes in which the riders must come within <see cref="ArmDistance"/>.</summary>
    internal const float ArmWaitSeconds = 50f;

    internal const float HoldSeconds = 6f;

    /// <summary>The distance to the riders and the counts are read once in this many real seconds, not on every frame.</summary>
    internal const float ReadEverySeconds = 1f;

    internal const float PictureAfterArmSeconds = 2f;

    /// <summary>The probes were armed for at least this many real seconds, or the probe did not run long enough to read.</summary>
    internal const float MinArmedSeconds = 3f;

    /// <summary>Real seconds left for the verdict after the longest watch.</summary>
    internal const float VerdictSeconds = 10f;

    /// <summary>The wait for the battle, the settling of the armies, the longest wait for the riders, the hold and the verdict, in real seconds: about ninety.</summary>
    internal const float BudgetSeconds = 95f;

    /// <summary>The probes are armed when the distance is a number at or below <see cref="ArmDistance"/>. A distance that is no number never arms.</summary>
    internal static bool ShouldArm(float nearest) => nearest <= ArmDistance;

    /// <summary>The hold ends at its limit. A time that is no number ends it too.</summary>
    internal static bool HoldIsOver(float armedFor) => !(armedFor < HoldSeconds);

    internal static bool PictureDue(float armedFor, int pictures) => pictures == 0 && armedFor >= PictureAfterArmSeconds;

    /// <summary>The smaller of two distances; a distance that is no number is left out, and NaN is the answer only while there is no other.</summary>
    internal static float Lowest(float best, float next)
    {
        if (float.IsNaN(next))
            return best;
        return float.IsNaN(best) || next < best ? next : best;
    }

    /// <summary>The larger of two counts: a soldier who braced and then fell still counts.</summary>
    internal static int Highest(int best, int next) => next > best ? next : best;

    /// <summary>
    /// The first requirement the probe did not meet, or null: some probe was armed, the probes were armed for at least <see cref="MinArmedSeconds"/>, and every count lies from zero
    /// to the number of probes (the blows from zero). The brace counts themselves are never a requirement.
    /// </summary>
    internal static string? FirstUnmet(BraceCounts c, BraceWatch w)
    {
        if (!(c.Probes > 0))
            return "no_probes";
        if (!(w.ArmedSeconds > 0f))
            return "never_armed";
        if (!(w.ArmedSeconds >= MinArmedSeconds))
            return "armed_short";
        if (!(InRange(c.CanBrace, c.Probes) && InRange(c.Toggled, c.Probes * BraceProbeInputRules.MaxToggles) && InRange(c.UsageIsBrace, c.Probes) && InRange(c.PassiveMet, c.Probes)
            && InRange(c.ActionPassive, c.Probes) && c.MountHits >= 0 && InRange(w.Pre.UsageIsBrace, c.Probes) && InRange(w.Pre.PassiveMet, c.Probes)
            && InRange(w.Pre.ActionPassive, c.Probes) && InRange(w.EndUsageIsBrace, c.Probes)))
            return "counts";
        return null;
    }

    internal static bool Passes(BraceCounts counts, BraceWatch watch) => FirstUnmet(counts, watch) == null;

    /// <summary>The facts of the step's line: <c>why=</c> first when the probe could not run, then the keys of the brief.</summary>
    internal static string Facts(BraceCounts c, BraceWatch w, string? why) =>
        (why == null ? "" : "why=" + why + " ")
        + "probes=" + Whole(c.Probes) + " can_brace=" + Whole(c.CanBrace) + " toggled=" + Whole(c.Toggled)
        + " pre_usage_is_brace=" + Whole(w.Pre.UsageIsBrace) + " pre_passive_met=" + Whole(w.Pre.PassiveMet) + " pre_action_passive=" + Whole(w.Pre.ActionPassive)
        + " usage_is_brace=" + Whole(c.UsageIsBrace) + " end_usage_is_brace=" + Whole(w.EndUsageIsBrace)
        + " passive_met=" + Whole(c.PassiveMet) + " action_passive=" + Whole(c.ActionPassive) + " mount_hits=" + Whole(c.MountHits)
        + " armed_seconds=" + SeatTrialRules.Num(w.ArmedSeconds) + " nearest=" + SeatTrialRules.Num(w.Nearest) + " pictures=" + Whole(w.Pictures);

    /// <summary>The line of one look while the probes are armed: the tag, the real seconds since the arming, and every count of that second.</summary>
    internal static string LogLine(float armedFor, BraceLook look)
    {
        var c = look.Counts;
        return "[BraceProbe] t=" + SeatTrialRules.Num(armedFor) + " probes=" + Whole(c.Probes) + " can_brace=" + Whole(c.CanBrace) + " usage_is_brace=" + Whole(c.UsageIsBrace)
            + " passive_met=" + Whole(c.PassiveMet) + " action_passive=" + Whole(c.ActionPassive) + " action_passive_ch0=" + Whole(look.ActionPassiveLower)
            + " toggled=" + Whole(c.Toggled) + " called=" + Whole(look.Called) + " mount_hits=" + Whole(c.MountHits) + " mount_blows=" + Whole(look.MountBlows)
            + " usage_names=" + look.UsageNames;
    }

    /// <summary>The distinct non-empty names in the order first seen, joined by commas, at most <see cref="MaxUsageNames"/>.</summary>
    internal static string DistinctNames(IEnumerable<string?> names)
    {
        var seen = new List<string>();
        foreach (var name in names)
        {
            if (!string.IsNullOrEmpty(name) && !seen.Contains(name!))
                seen.Add(name!);
            if (seen.Count >= MaxUsageNames)
                break;
        }

        return string.Join(",", seen);
    }

    private static bool InRange(int count, int probes) => count >= 0 && count <= probes;

    private static string Whole(int value) => value.ToString(CultureInfo.InvariantCulture);
}
