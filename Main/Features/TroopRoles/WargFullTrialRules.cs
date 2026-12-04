using System.Globalization;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>What the warg battle's host read at one moment: the live wargs, and the bites the warg code has started and landed since the process began (the step takes differences).</summary>
internal readonly record struct WargFullReading(int WargsLive, long BitesStarted, long BitesLanded);

/// <summary>What the watch of the warg battle measured: the frames, the live soldiers, the live wargs at the start, at most and at the end, the bites of the watch, and when the first bite began.</summary>
internal readonly record struct WargFullWatch(
    FrameTally Frames, int SoldiersPeak, float SoldiersMean, int WargsStart, int WargsPeak, int WargsEnd, long BitesStarted, long BitesLanded, float ContactAtSeconds, int Windows);

/// <summary>
/// The times, the window line and the pass rule of the warg battle of the command trial (#1717, docs/features/warg-combat.md "The warg battle of the command trial (#1717)"): 180 warg riders and 700 orcs on foot charge 880
/// Rohirrim on foot, and the step watches as <see cref="ThousandTrialRules"/> does, with the tick profiler in its full mode. Every <see cref="WindowSeconds"/> it writes one window line
/// with the frame time, the live wargs and the bites of that window, so that a reader can set them beside the <c>[TickProfile]</c> and <c>[MissionPerf]</c> lines of the same seconds
/// (<c>tools/warg_scan_windows.py</c> does). It is a measurement: it passes when the watch had frames, the field held the soldiers, the wargs stood on it and they bit, and no frame time fails it.
/// </summary>
internal static class WargFullTrialRules
{
    /// <summary>The runner turns <c>hud_*.bmp</c> into a PNG (tools/run_fords_autorun.py), so the name starts with it.</summary>
    internal const string Picture = "hud_warg_full.bmp";

    /// <summary>Real seconds of one window line. The profiler writes its lines every five seconds too.</summary>
    internal const float WindowSeconds = 5f;

    /// <summary>The live soldiers of both sides the field must have held at one read, of the 1,761 the rosters name (the same share as the large battle's 1,700 of 1,851).</summary>
    internal const int MinFieldSoldiers = 1620;

    /// <summary>The peak live wargs the field must have held over the watch, of the 180 the roster names: below it the battle size kept riders back and the step measured fewer beasts.</summary>
    internal const int MinWargs = 150;

    /// <summary>The first requirement the step did not meet, or null.</summary>
    internal static string? FirstUnmet(WargFullWatch watch)
    {
        if (!(watch.Frames.Frames > 0))
            return "frames";
        if (!(watch.SoldiersPeak >= MinFieldSoldiers))
            return "field";
        if (!(watch.WargsPeak >= MinWargs))
            return "wargs";
        if (!(watch.BitesStarted > 0))
            return "contact";
        return null;
    }

    internal static bool Passes(WargFullWatch watch) => FirstUnmet(watch) == null;

    /// <summary>One window of the watch: its number, the seconds since the charge at which it closed, its frames and their mean and 95 percent mark, the live wargs and soldiers at its last read, and the bites of the window.</summary>
    internal static string WindowLine(int window, float atSeconds, FrameTally frames, int wargsLive, int soldiers, long bitesStarted, long bitesLanded) =>
        "[SeatTrial] warg_window n=" + Whole(window) + " at=" + Num(atSeconds) + " frames=" + Whole(frames.Frames)
        + " frame_mean_ms=" + Num(frames.MeanMs) + " frame_p95_ms=" + Num(frames.ShareMarkMs(0.95f))
        + " wargs_live=" + Whole(wargsLive) + " soldiers=" + Whole(soldiers) + " bites_started=" + Whole(bitesStarted) + " bites_landed=" + Whole(bitesLanded);

    /// <summary>The facts of the step's line: <c>why=</c> first when a requirement failed, then the frame times, the field, the wargs, the bites and what the watch saw.</summary>
    internal static string Facts(WargFullWatch watch, RolesFight fight)
    {
        var f = watch.Frames;
        var why = FirstUnmet(watch);
        return (why == null ? "" : "why=" + why + " ")
            + "frames=" + Whole(f.Frames) + " fps=" + Num(f.FramesPerSecond) + " frame_mean_ms=" + Num(f.MeanMs)
            + " frame_p50_ms=" + Num(f.ShareMarkMs(0.5f)) + " frame_p95_ms=" + Num(f.ShareMarkMs(0.95f)) + " frame_p99_ms=" + Num(f.ShareMarkMs(0.99f))
            + " frame_slowest_ms=" + Num(f.SlowestMs) + " frame_slowest_at=" + Num(f.SlowestAtSeconds) + " frames_over_33ms=" + Whole(f.SlowFrames)
            + " soldiers_peak=" + Whole(watch.SoldiersPeak) + " soldiers_mean=" + Num(watch.SoldiersMean)
            + " wargs_start=" + Whole(watch.WargsStart) + " wargs_peak=" + Whole(watch.WargsPeak) + " wargs_end=" + Whole(watch.WargsEnd)
            + " bites_started=" + Whole(watch.BitesStarted) + " bites_landed=" + Whole(watch.BitesLanded)
            + " contact_at=" + Num(watch.ContactAtSeconds) + " windows=" + Whole(watch.Windows)
            + " watched=" + Num(fight.Watched) + " ended=" + (fight.ByLoss ? "loss" : "budget")
            + " allies_start=" + Whole(fight.AlliesStart) + " allies_left=" + Whole(fight.AlliesLeft)
            + " enemies_start=" + Whole(fight.EnemiesStart) + " enemies_left=" + Whole(fight.EnemiesLeft) + " pictures=" + Whole(fight.Pictures);
    }

    private static string Num(float value) => SeatTrialRules.Num(value);

    private static string Whole(long value) => value.ToString(CultureInfo.InvariantCulture);
}
