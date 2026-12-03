using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TAOM.Client.Features.MapTour;

/// <summary>One place of the tour, in map coordinates.</summary>
internal sealed class MapTourStop
{
    public MapTourStop(string name, float x, float y) => (Name, X, Y) = (name, x, y);

    public string Name { get; }

    public float X { get; }

    public float Y { get; }
}

/// <summary>What the map's camera can show: the map's borders and the highest camera distance.</summary>
internal readonly struct MapTourLimits
{
    public MapTourLimits(float minX, float minY, float maxX, float maxY, float maxHeight) =>
        (MinX, MinY, MaxX, MaxY, MaxHeight) = (minX, minY, maxX, maxY, maxHeight);

    public float MinX { get; }

    public float MinY { get; }

    public float MaxX { get; }

    public float MaxY { get; }

    public float MaxHeight { get; }
}

/// <summary>The places, the camera distances ("heights") and the seconds of a tour (#1709).</summary>
internal sealed class MapTourPlan
{
    /// <summary>The closest zoom <c>MapCameraView.GetMapCameraInput</c> allows.</summary>
    internal const float MinHeight = 2.5f;

    public MapTourPlan(IReadOnlyList<MapTourStop> stops, IReadOnlyList<float> heights, double measureSeconds, double settleSeconds) =>
        (Stops, Heights, MeasureSeconds, SettleSeconds) = (stops, heights, measureSeconds, settleSeconds);

    public IReadOnlyList<MapTourStop> Stops { get; }

    public IReadOnlyList<float> Heights { get; }

    public double MeasureSeconds { get; }

    public double SettleSeconds { get; }

    /// <summary>The tour of one place that the console command runs when it is given no plan.</summary>
    internal static MapTourPlan Here(float x, float y) => new(new[] { new MapTourStop("here", x, y) }, new[] { 15f, 120f }, 8.0, 4.0);

    /// <summary>The first stop or height this map cannot show, or null. A NaN limit refuses everything.</summary>
    internal string? OutsideOf(MapTourLimits limits)
    {
        foreach (var stop in Stops)
            if (!(stop.X >= limits.MinX && stop.X <= limits.MaxX && stop.Y >= limits.MinY && stop.Y <= limits.MaxY))
                return "stop '" + stop.Name + "' is outside the map";

        foreach (var height in Heights.Where(h => !(h <= limits.MaxHeight)))
            return "height " + height.ToString(CultureInfo.InvariantCulture) + " is above the map's highest camera, "
                + limits.MaxHeight.ToString(CultureInfo.InvariantCulture);

        return null;
    }
}
