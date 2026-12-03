using System;
using System.Globalization;

namespace TAOM.Client.Features.MapTour;

/// <summary>One measured window: the models shown or hidden, its frames and its processor time.</summary>
internal sealed class MapTourHalf
{
    public MapTourHalf(bool hidden, MapTourFrames frames, MapTourCpu cpu, int hiddenModels, int shownAgain) =>
        (Hidden, Frames, Cpu, HiddenModels, ShownAgain) = (hidden, frames, cpu, hiddenModels, shownAgain);

    public bool Hidden { get; }

    public MapTourFrames Frames { get; }

    public MapTourCpu Cpu { get; }

    public int HiddenModels { get; }

    /// <summary>How many of the hidden models the game had shown again by itself when the window ended.</summary>
    public int ShownAgain { get; }
}

/// <summary>The <c>[MapTour]</c> log lines, which tools/run_scenario.py copies and judges.</summary>
internal static class MapTourLines
{
    private const string Prefix = "[MapTour] ";

    internal static string Start(MapTourPlan plan) =>
        FormattableString.Invariant($"{Prefix}start stops={plan.Stops.Count} heights={plan.Heights.Count} seconds={plan.MeasureSeconds}");

    /// <summary>The ground behind the camera raised it, so it looks down steeper than it does over free ground. Both halves have the same view.</summary>
    internal static string Raised(MapTourStop stop, float height, float tilt) =>
        FormattableString.Invariant($"{Prefix}raised stop={stop.Name} height={height:F1} tilt={tilt:F1} expected={MapTourCameraPose.TiltAt(height):F1}");

    internal static string Half(MapTourStop stop, float height, float tilt, int settlements, MapTourHalf half) =>
        FormattableString.Invariant($"{Prefix}stop={stop.Name} x={stop.X:F1} y={stop.Y:F1} height={height:F1} tilt={tilt:F1} models={(half.Hidden ? "hidden" : "shown")} ")
        + FormattableString.Invariant($"frames={half.Frames.Count} mean_ms={half.Frames.Mean:F3} p50_ms={half.Frames.P50:F3} p95_ms={half.Frames.P95:F3} ")
        + FormattableString.Invariant($"p99_ms={half.Frames.P99:F3} max_ms={half.Frames.Max:F3} over_33={half.Frames.Over33} main_cpu_ms={half.Cpu.Main:F3} ")
        + FormattableString.Invariant($"second_cpu_ms={half.Cpu.Second:F3} third_cpu_ms={half.Cpu.Third:F3} process_cpu_ms={half.Cpu.Process:F3} ")
        + FormattableString.Invariant($"settlements={settlements} second_thread={half.Cpu.SecondThreadId} third_thread={half.Cpu.ThirdThreadId} ")
        + FormattableString.Invariant($"hidden_models={half.HiddenModels} shown_again={half.ShownAgain}");

    /// <summary>Shown less hidden, so a plus is what the models cost. The second thread is the busiest one of the shown half, in both halves.</summary>
    internal static string Cost(MapTourStop stop, float height, MapTourHalf shown, MapTourHalf hidden) =>
        FormattableString.Invariant($"{Prefix}cost stop={stop.Name} height={height:F1} mean_ms={Signed(shown.Frames.Mean - hidden.Frames.Mean)} ")
        + FormattableString.Invariant($"main_cpu_ms={Signed(shown.Cpu.Main - hidden.Cpu.Main)} ")
        + FormattableString.Invariant($"second_cpu_ms={Signed(shown.Cpu.Second - hidden.Cpu.OfThread(shown.Cpu.SecondThreadId))}");

    internal static string End(string reason) => Prefix + "end reason=" + reason;

    internal static string Failure(string what, Exception ex) => Prefix + what + " failed: " + ex;

    private static string Signed(double value) => value.ToString("+0.000;-0.000;+0.000", CultureInfo.InvariantCulture);
}
