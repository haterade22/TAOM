using System;
using System.Collections.Generic;

namespace TAOM.Features.OrderFlagColour;

/// <summary>One selected formation as the marker facing sees it: its order position and the direction it faces.</summary>
internal readonly record struct FacingSource(float X, float Y, float DirX, float DirY);

/// <summary>
/// The arrowhead each order marker draws, and the facing it is turned to (docs/features/order-flag-colour.md). The shape is a filled
/// arrowhead with a notch at the back, 0.7 m long, pointing along local +y (the engine's forward, <c>Mat3.f</c>), centred on the soldier's
/// place. The facings are the base game's: the left normal of a drawn line, the largest formation's direction for a short line or a click,
/// a formation's own direction, and for a queued route the heading of the leg.
/// </summary>
internal static class OrderArrowhead
{
    /// <summary>Height above the marker's ground point, so the arrowhead does not flicker into the ground.</summary>
    internal const float Lift = 0.08f;

    /// <summary>The gap between formations on a drawn line (OrderController.cs:1216, <c>(formations.Count() - 1) * 1.5f</c>).</summary>
    private const float FormationGap = 1.5f;

    private static readonly (float X, float Y) Tip = (0f, 0.35f);
    private static readonly (float X, float Y) Left = (-0.26f, -0.35f);
    private static readonly (float X, float Y) Notch = (0f, -0.14f);
    private static readonly (float X, float Y) Right = (0.26f, -0.35f);

    /// <summary>Two triangles, three corners each, counter-clockwise seen from above.</summary>
    internal static IReadOnlyList<(float X, float Y)> Triangles { get; } = new[] { Tip, Left, Notch, Tip, Notch, Right };

    /// <summary>
    /// The facing of the markers of a drawn line from begin to end (<paramref name="dx"/>, <paramref name="dy"/>): the line's left normal
    /// (OrderController.cs:1318 and :1382, <c>new Vec2(-vec.y, vec.x).Normalized()</c>). A line shorter than <paramref name="minLength"/> is
    /// rebuilt across the largest formation's direction (:1234-1238), so its facing is that direction, the fallback. False when neither is usable.
    /// </summary>
    internal static bool LineFacing(float dx, float dy, float minLength, float fallbackX, float fallbackY, out float x, out float y)
    {
        var length = (float)Math.Sqrt(dx * dx + dy * dy);
        if (!(length >= minLength))
            return TryUnit(fallbackX, fallbackY, out x, out y);
        return TryUnit(-dy, dx, out x, out y);
    }

    /// <summary>
    /// The base game's short line threshold (OrderController.cs:1210-1217): the bipedal radius, or the summed minimum widths plus the gaps
    /// between formations (vertical layout), or the widest formation (horizontal layout), whichever is longer.
    /// </summary>
    internal static float MinLineLength(bool vertical, int count, float sumMinimumWidth, float maxWidth, float bipedalRadius)
    {
        var layout = vertical ? sumMinimumWidth + (count - 1) * FormationGap : maxWidth;
        return Math.Max(bipedalRadius, layout);
    }

    /// <summary>The index of the source whose order position is nearest the point; -1 when there is none.</summary>
    internal static int Nearest(IReadOnlyList<FacingSource> sources, float x, float y)
    {
        var best = -1;
        var bestDistance = float.MaxValue;
        for (var i = 0; i < sources.Count; i++)
        {
            var dx = sources[i].X - x;
            var dy = sources[i].Y - y;
            var distance = dx * dx + dy * dy;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }

        return best;
    }

    /// <summary>
    /// The heading at one point of a queued route: along the leg that arrives at it, and for the first point along the leg that leaves it.
    /// False for a lone point or a leg of no length.
    /// </summary>
    internal static bool RouteHeading(IReadOnlyList<(float X, float Y)> route, int index, out float x, out float y)
    {
        x = y = 0f;
        if (route.Count < 2 || index < 0 || index >= route.Count)
            return false;
        var from = index > 0 ? route[index - 1] : route[0];
        var to = index > 0 ? route[index] : route[1];
        return TryUnit(to.X - from.X, to.Y - from.Y, out x, out y);
    }

    /// <summary>The side axis (<c>Mat3.s</c>) for a unit facing on the ground: the facing turned a quarter clockwise, as the identity basis has it.</summary>
    internal static void Basis(float facingX, float facingY, out float sideX, out float sideY)
    {
        sideX = facingY;
        sideY = -facingX;
    }

    /// <summary>The vector scaled to length 1; false for a zero, infinite or NaN vector.</summary>
    internal static bool TryUnit(float x, float y, out float unitX, out float unitY)
    {
        unitX = unitY = 0f;
        var length = Math.Sqrt((double)x * x + (double)y * y);
        if (!(length > 1e-6) || double.IsInfinity(length))
            return false;
        unitX = (float)(x / length);
        unitY = (float)(y / length);
        return true;
    }
}
