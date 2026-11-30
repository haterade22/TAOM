using System;
using System.Collections.Generic;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Features.OrderFlagColour;

namespace TAOM.Client.Adapters;

/// <summary>
/// The facing the order markers of the current drawing are turned to (docs/features/order-flag-colour.md). The base game places every marker
/// with an identity rotation (OrderTroopPlacer.cs:515-516) and its simulations hand back positions only, so each drawing method's prefix sets
/// the facing here first: one facing for a drawn line or a facing order, or the selected formations' own directions for the destination and
/// forming previews, of which each marker takes the nearest. Patch179's postfix on <c>AddOrderPositionEntity</c> reads it for each marker, and
/// each drawing method's finalizer clears it. The placer draws from the mission screen tick; the state is thread-static all the same, as two
/// patches on one call chain share it.
/// </summary>
internal static class OrderMarkerFacing
{
    [ThreadStatic]
    private static List<FacingSource>? _sources;

    [ThreadStatic]
    private static bool _hasOne;

    [ThreadStatic]
    private static float _x;

    [ThreadStatic]
    private static float _y;

    private static List<FacingSource> Sources => _sources ??= new List<FacingSource>();

    /// <summary>The facing of the markers of a drawn line, as <c>OrderController.SimulateNewOrderWithPositionAndDirection</c> lays it out.</summary>
    internal static bool TryLine(OrderController? controller, Vec2 begin, Vec2 end, bool vertical, out Vec2 facing)
    {
        facing = Vec2.Zero;
        var selected = controller?.SelectedFormations;
        if (selected == null)
            return false;

        var count = 0;
        var sumMinimum = 0f;
        var maxWidth = 0f;
        Formation? largest = null;
        foreach (var formation in selected)
        {
            if (formation.CountOfUnitsWithoutDetachedOnes <= 0)
                continue;
            count++;
            sumMinimum += formation.MinimumWidth;
            maxWidth = System.Math.Max(maxWidth, formation.Width);
            if (largest == null || formation.CountOfUnitsWithoutDetachedOnes > largest.CountOfUnitsWithoutDetachedOnes)
                largest = formation;
        }

        if (largest == null)
            return false;
        var minLength = OrderArrowhead.MinLineLength(vertical, count, sumMinimum, maxWidth,
            ManagedParameters.Instance.GetManagedParameter(ManagedParametersEnum.BipedalRadius));
        var fallback = largest.Direction;
        if (!OrderArrowhead.LineFacing(end.x - begin.x, end.y - begin.y, minLength, fallback.x, fallback.y, out var x, out var y))
            return false;
        facing = new Vec2(x, y);
        return true;
    }

    /// <summary>A drawn line: every marker faces the line's front.</summary>
    internal static void SetLine(OrderController? controller, Vec2 begin, Vec2 end, bool vertical)
    {
        if (TryLine(controller, begin, end, vertical, out var facing))
            SetOne(facing.x, facing.y);
        else
            Clear();
    }

    /// <summary>A facing order: every marker faces the way the order turns the formations (OrderTroopPlacer.cs:297).</summary>
    internal static void SetLookAt(OrderController? controller, Vec2 target)
    {
        var selected = controller?.SelectedFormations;
        if (selected == null || selected.Count == 0)
        {
            Clear();
            return;
        }

        var direction = OrderController.GetOrderLookAtDirection(selected, target);
        if (OrderArrowhead.TryUnit(direction.x, direction.y, out var x, out var y))
            SetOne(x, y);
        else
            Clear();
    }

    /// <summary>The destination and forming previews: each marker faces the direction of the nearest selected formation.</summary>
    internal static void SetOwnDirections(OrderController? controller)
    {
        Clear();
        var selected = controller?.SelectedFormations;
        if (selected == null)
            return;
        foreach (var formation in selected)
        {
            if (formation.CountOfUnitsWithoutDetachedOnes <= 0)
                continue;
            var at = formation.OrderPosition;
            var direction = formation.Direction;
            Sources.Add(new FacingSource(at.x, at.y, direction.x, direction.y));
        }
    }

    internal static void Clear()
    {
        _hasOne = false;
        _sources?.Clear();
    }

    /// <summary>The facing for a marker at the point; false when the drawing set none.</summary>
    internal static bool TryAt(Vec2 point, out float x, out float y)
    {
        if (_hasOne)
        {
            x = _x;
            y = _y;
            return true;
        }

        var sources = _sources;
        var nearest = sources == null ? -1 : OrderArrowhead.Nearest(sources, point.x, point.y);
        if (nearest < 0)
        {
            x = y = 0f;
            return false;
        }

        return OrderArrowhead.TryUnit(sources![nearest].DirX, sources[nearest].DirY, out x, out y);
    }

    /// <summary>
    /// A marker's frame at the ground point, turned so the arrowhead's local forward is the facing, and grown by the scale on the ground axes
    /// only (<see cref="OrderMarkerSize"/>), so the arrowhead's lift above the ground stays as it is.
    /// </summary>
    internal static MatrixFrame Frame(in Vec3 at, float facingX, float facingY, float scale = 1f)
    {
        OrderArrowhead.Basis(facingX, facingY, out var sideX, out var sideY);
        var rotation = new Mat3(sideX * scale, sideY * scale, 0f, facingX * scale, facingY * scale, 0f, 0f, 0f, 1f);
        return new MatrixFrame(rotation, at);
    }

    private static void SetOne(float x, float y)
    {
        _sources?.Clear();
        _hasOne = true;
        _x = x;
        _y = y;
    }
}
