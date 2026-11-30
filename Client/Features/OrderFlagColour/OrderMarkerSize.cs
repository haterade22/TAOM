using System;
using System.Linq;

namespace TAOM.Features.OrderFlagColour;

/// <summary>
/// How large each order marker is drawn (docs/features/order-flag-colour.md). Up close the arrowhead keeps its own 0.7 m; past
/// <see cref="GrowFrom"/> metres from the camera it grows in step with the distance, so it covers about the same part of the screen from the
/// Seat's height as from the ground, up to <see cref="MaxScale"/> times. It never grows past the soldier spacing of the selected formations:
/// its width fits the gap between files and its length the gap between ranks, so neighbouring arrowheads may touch but never overlap.
/// </summary>
internal static class OrderMarkerSize
{
    /// <summary>The camera distance, in metres, up to which a marker keeps its own size.</summary>
    internal const float GrowFrom = 25f;

    /// <summary>The largest scale, whatever the distance.</summary>
    internal const float MaxScale = 6f;

    /// <summary>The arrowhead's own length along its facing, in metres.</summary>
    internal static float Length { get; } = OrderArrowhead.Triangles.Max(p => p.Y) - OrderArrowhead.Triangles.Min(p => p.Y);

    /// <summary>The arrowhead's own width across its facing, in metres.</summary>
    internal static float Width { get; } = OrderArrowhead.Triangles.Max(p => p.X) - OrderArrowhead.Triangles.Min(p => p.X);

    /// <summary>
    /// The largest scale the soldier spacing allows: the file pitch (centre to centre across a rank) over the width, and the rank pitch (centre
    /// to centre down a file) over the length, whichever is smaller. A pitch that is not a positive finite number sets no limit; with none,
    /// only <see cref="MaxScale"/> holds.
    /// </summary>
    internal static float Cap(float filePitch, float rankPitch)
    {
        var cap = MaxScale;
        if (Usable(filePitch))
            cap = Math.Min(cap, filePitch / Width);
        if (Usable(rankPitch))
            cap = Math.Min(cap, rankPitch / Length);
        return cap;
    }

    /// <summary>The scale of a marker at the camera distance, within the cap; never below 1, and 1 for a distance that is not a number.</summary>
    internal static float Scale(float distance, float cap)
    {
        if (!(distance > GrowFrom))
            return 1f;
        var limit = cap > 1f ? Math.Min(cap, MaxScale) : 1f;
        return Math.Min(distance / GrowFrom, limit);
    }

    private static bool Usable(float pitch) => pitch > 0f && !float.IsInfinity(pitch);
}
