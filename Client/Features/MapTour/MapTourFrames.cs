using System;
using System.Collections.Generic;
using System.Linq;

namespace TAOM.Client.Features.MapTour;

/// <summary>The frame times of one window, in milliseconds. A percentile is the nearest rank, so it is a frame that happened.</summary>
internal readonly struct MapTourFrames
{
    private const double SlowMs = 33.0;

    private MapTourFrames(double[] sorted)
    {
        Count = sorted.Length;
        Mean = sorted.Average();
        P50 = Rank(sorted, 0.50);
        P95 = Rank(sorted, 0.95);
        P99 = Rank(sorted, 0.99);
        Max = sorted[sorted.Length - 1];
        Over33 = sorted.Count(ms => ms > SlowMs);
    }

    public int Count { get; }

    public double Mean { get; }

    public double P50 { get; }

    public double P95 { get; }

    public double P99 { get; }

    public double Max { get; }

    public int Over33 { get; }

    /// <summary>The numbers of at least one frame.</summary>
    internal static MapTourFrames Of(IReadOnlyCollection<double> milliseconds) => new(milliseconds.OrderBy(ms => ms).ToArray());

    private static double Rank(double[] sorted, double share) => sorted[(int)Math.Ceiling(share * sorted.Length) - 1];
}
