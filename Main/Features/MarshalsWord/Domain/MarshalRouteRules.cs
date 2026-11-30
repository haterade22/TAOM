using System;
using System.Collections.Generic;

namespace TAOM.Features.MarshalsWord.Domain;

/// <summary>What an arrow line shows: the road to the order point, the queued steps, or the enemy company a charge or mark aims at.</summary>
internal enum LegKind
{
    Walk,
    Queued,
    Attack,
}

/// <summary>A point on the ground in scene coordinates.</summary>
internal readonly struct RoutePoint
{
    internal RoutePoint(float x, float y, float z)
    {
        X = x;
        Y = y;
        Z = z;
    }

    internal float X { get; }

    internal float Y { get; }

    internal float Z { get; }

    internal bool IsFinite => MarshalRouteRules.IsFinite(X) && MarshalRouteRules.IsFinite(Y) && MarshalRouteRules.IsFinite(Z);
}

/// <summary>One company's road as the adapter read it this refresh: where it stands, its walk, and the company it aims at.</summary>
internal readonly struct RouteRead
{
    internal RouteRead(int company, RoutePoint position, bool walking, RoutePoint orderPoint, bool hasTarget, RoutePoint targetPoint, bool playerAlone = false)
    {
        Company = company;
        Position = position;
        Walking = walking;
        OrderPoint = orderPoint;
        HasTarget = hasTarget;
        TargetPoint = targetPoint;
        PlayerAlone = playerAlone;
    }

    /// <summary>The company's one unit is the player's own agent (<see cref="MarshalRouteRules.PlayerAlone"/>): it draws no road.</summary>
    internal bool PlayerAlone { get; }

    internal int Company { get; }

    internal RoutePoint Position { get; }

    /// <summary>The company's order is a Move and it has not arrived.</summary>
    internal bool Walking { get; }

    internal RoutePoint OrderPoint { get; }

    /// <summary>A charge, an advance or a mark aims at an enemy company that still has units.</summary>
    internal bool HasTarget { get; }

    internal RoutePoint TargetPoint { get; }

    /// <summary>A read of a company that cannot be found: no position, so no road.</summary>
    internal static RouteRead None(int company) => new(company, new RoutePoint(float.NaN, float.NaN, float.NaN), false, default, false, default);
}

/// <summary>One straight stretch of a road.</summary>
internal readonly struct RouteLeg
{
    internal RouteLeg(LegKind kind, float fromX, float fromY, float fromZ, float toX, float toY, float toZ)
    {
        Kind = kind;
        FromX = fromX;
        FromY = fromY;
        FromZ = fromZ;
        ToX = toX;
        ToY = toY;
        ToZ = toZ;
    }

    internal LegKind Kind { get; }

    internal float FromX { get; }

    internal float FromY { get; }

    internal float FromZ { get; }

    internal float ToX { get; }

    internal float ToY { get; }

    internal float ToZ { get; }

    internal float Length => (float)Math.Sqrt((ToX - FromX) * (ToX - FromX) + (ToY - FromY) * (ToY - FromY));
}

/// <summary>
/// One straight piece of a leg's arrow on the ground: a stretch of the shaft, or the head that ends on the leg's end. It runs from its From point
/// to its To point, so it points the way the leg goes.
/// </summary>
internal readonly struct ArrowPiece
{
    internal ArrowPiece(LegKind kind, bool isHead, float fromX, float fromY, float fromZ, float toX, float toY, float toZ)
    {
        Kind = kind;
        IsHead = isHead;
        FromX = fromX;
        FromY = fromY;
        FromZ = fromZ;
        ToX = toX;
        ToY = toY;
        ToZ = toZ;
    }

    internal LegKind Kind { get; }

    /// <summary>The arrowhead, one per leg; every other piece is a stretch of the shaft.</summary>
    internal bool IsHead { get; }

    internal float FromX { get; }

    internal float FromY { get; }

    internal float FromZ { get; }

    internal float ToX { get; }

    internal float ToY { get; }

    internal float ToZ { get; }

    internal float Length => (float)Math.Sqrt((ToX - FromX) * (ToX - FromX) + (ToY - FromY) * (ToY - FromY));
}

/// <summary>The rules of the order arrows (docs/features/order-arrows.md): which legs a road has and how each leg's long arrow is laid.</summary>
internal static class MarshalRouteRules
{
    /// <summary>A queued point closer than this to the point before it adds no leg.</summary>
    internal const float MinLegMetres = 2f;

    /// <summary>The longest stretch of shaft; each stretch lies straight between two ground probes, so a shorter one hugs a hill closer.</summary>
    internal const float ShaftSegmentMetres = 5f;

    /// <summary>The length of the arrowhead along the leg; a shorter leg is all head.</summary>
    internal const float HeadMetres = 4f;

    /// <summary>The most pieces one refresh draws, over all selected companies.</summary>
    internal const int ArrowBudget = 160;

    /// <summary>A leg shorter than this draws nothing.</summary>
    private const float MinPieceMetres = 0.01f;

    /// <summary>
    /// The legs of one company's road: a walk to the order point when it walks, a queued leg to each queued point in turn, and an attack leg to
    /// the company it aims at. A point that is not finite drops its leg and is not the start of the next. A company that is only the player's own
    /// lord has no road.
    /// </summary>
    internal static IReadOnlyList<RouteLeg> Legs(RouteRead route, IReadOnlyList<RoutePoint> queuedPoints)
    {
        var legs = new List<RouteLeg>();
        if (route.PlayerAlone || !route.Position.IsFinite)
            return legs;
        var cursor = route.Position;
        if (route.Walking && route.OrderPoint.IsFinite)
        {
            legs.Add(Leg(LegKind.Walk, route.Position, route.OrderPoint));
            cursor = route.OrderPoint;
        }

        foreach (var point in queuedPoints)
        {
            if (!point.IsFinite)
                continue;
            var leg = Leg(LegKind.Queued, cursor, point);
            if (leg.Length < MinLegMetres)
                continue;
            legs.Add(leg);
            cursor = point;
        }

        if (route.HasTarget && route.TargetPoint.IsFinite)
            legs.Add(Leg(LegKind.Attack, route.Position, route.TargetPoint));
        return legs;
    }

    /// <summary>
    /// Whether a company is only the player's own lord: one unit, and that unit is the main agent. The player moves himself, not by the
    /// company's order, so such a company's walk is his own steps and its road would start at his feet. A company with the player and at least
    /// one soldier is a real company and keeps its road.
    /// </summary>
    internal static bool PlayerAlone(int units, bool holdsMainAgent) => units == 1 && holdsMainAgent;

    /// <summary>A number the ground can use: neither NaN nor infinite.</summary>
    internal static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    /// <summary>
    /// The turn about up that points a mesh's forward (local y) axis along (dx, dy): vanilla's <c>Vec2.RotationInRadians</c>, atan2(-x, y)
    /// (v1.5.7 Vec2.cs:31), which OrderFlag hands to <c>RotateAboutUp</c> to point its <c>order_arrow_a</c> (OrderFlag.cs:307-309). 0 for a
    /// leg with no length or no number.
    /// </summary>
    internal static float Yaw(float dx, float dy)
    {
        if (!IsFinite(dx) || !IsFinite(dy) || (dx == 0f && dy == 0f))
            return 0f;
        return (float)Math.Atan2(-dx, dy);
    }

    /// <summary>
    /// One long arrow per leg: a head of <paramref name="head"/> metres (the whole leg when it is shorter) that ends on the leg's end, and a shaft
    /// from the leg's start to the head in stretches of at most <paramref name="segment"/> metres. The stretches step back from the head, so
    /// while a company walks only the stretch at its feet changes. Each leg lists its head first, then its shaft from the head back. When the
    /// legs want more pieces than the budget, every leg keeps its head while any is left, the rest are shared in turn, and a cut shaft is split
    /// evenly over its whole length.
    /// </summary>
    internal static IReadOnlyList<ArrowPiece> Pieces(IReadOnlyList<RouteLeg> legs, float segment, float head, int budget)
    {
        var pieces = new List<ArrowPiece>();
        if (legs.Count == 0 || budget <= 0 || !(segment > 0f) || !(head > 0f))
            return pieces;
        var wanted = new int[legs.Count];
        var total = 0;
        for (var i = 0; i < legs.Count; i++)
        {
            var length = legs[i].Length;
            if (!(length >= MinPieceMetres))
                continue;
            var shaft = length - Math.Min(head, length);
            wanted[i] = 1 + (shaft >= MinPieceMetres ? (int)Math.Ceiling(shaft / segment) : 0);
            total += wanted[i];
        }

        var given = total <= budget ? wanted : Share(wanted, budget);
        for (var i = 0; i < legs.Count; i++)
        {
            if (given[i] == 0)
                continue;
            var leg = legs[i];
            var length = leg.Length;
            var shaft = length - Math.Min(head, length);
            pieces.Add(PieceOn(leg, true, shaft, length));
            var stretches = given[i] - 1;
            if (stretches == 0)
                continue;
            var step = stretches < wanted[i] - 1 ? shaft / stretches : segment;
            for (var k = 0; k < stretches; k++)
            {
                var to = shaft - k * step;
                var from = k == stretches - 1 ? 0f : Math.Max(0f, to - step);
                pieces.Add(PieceOn(leg, false, from, to));
            }
        }

        return pieces;
    }

    private static int[] Share(int[] wanted, int budget)
    {
        var given = new int[wanted.Length];
        var left = budget;
        for (var i = 0; i < wanted.Length && left > 0; i++)
        {
            if (wanted[i] == 0)
                continue;
            given[i] = 1;
            left--;
        }

        var grew = true;
        while (left > 0 && grew)
        {
            grew = false;
            for (var i = 0; i < wanted.Length && left > 0; i++)
            {
                if (given[i] == 0 || given[i] >= wanted[i])
                    continue;
                given[i]++;
                left--;
                grew = true;
            }
        }

        return given;
    }

    private static RouteLeg Leg(LegKind kind, RoutePoint from, RoutePoint to) => new(kind, from.X, from.Y, from.Z, to.X, to.Y, to.Z);

    private static ArrowPiece PieceOn(RouteLeg leg, bool isHead, float from, float to)
    {
        var length = leg.Length;
        var a = from / length;
        var b = to / length;
        var dx = leg.ToX - leg.FromX;
        var dy = leg.ToY - leg.FromY;
        var dz = leg.ToZ - leg.FromZ;
        return new ArrowPiece(leg.Kind, isHead, leg.FromX + dx * a, leg.FromY + dy * a, leg.FromZ + dz * a,
            isHead ? leg.ToX : leg.FromX + dx * b, isHead ? leg.ToY : leg.FromY + dy * b, isHead ? leg.ToZ : leg.FromZ + dz * b);
    }
}
