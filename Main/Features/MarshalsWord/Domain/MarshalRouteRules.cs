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
    internal RouteRead(int company, RoutePoint position, bool walking, RoutePoint orderPoint, bool hasTarget, RoutePoint targetPoint)
    {
        Company = company;
        Position = position;
        Walking = walking;
        OrderPoint = orderPoint;
        HasTarget = hasTarget;
        TargetPoint = targetPoint;
    }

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

/// <summary>One arrow on the ground: where, which way (radians from the scene's x axis) and which colour.</summary>
internal readonly struct ArrowMark
{
    internal ArrowMark(float x, float y, float z, float heading, LegKind kind)
    {
        X = x;
        Y = y;
        Z = z;
        Heading = heading;
        Kind = kind;
    }

    internal float X { get; }

    internal float Y { get; }

    internal float Z { get; }

    internal float Heading { get; }

    internal LegKind Kind { get; }
}

/// <summary>The rules of the order arrows (docs/features/order-arrows.md): which legs a road has and where the arrows sit along them.</summary>
internal static class MarshalRouteRules
{
    /// <summary>A queued point closer than this to the point before it adds no leg.</summary>
    internal const float MinLegMetres = 2f;

    internal const float DashSpacingMetres = 3f;

    /// <summary>The most arrows one refresh draws, over all selected companies.</summary>
    internal const int ArrowBudget = 160;

    /// <summary>
    /// The legs of one company's road: a walk to the order point when it walks, a queued leg to each queued point in turn, and an attack leg to
    /// the company it aims at. A point that is not finite drops its leg and is not the start of the next.
    /// </summary>
    internal static IReadOnlyList<RouteLeg> Legs(RouteRead route, IReadOnlyList<RoutePoint> queuedPoints)
    {
        var legs = new List<RouteLeg>();
        if (!route.Position.IsFinite)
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

    /// <summary>A number the ground can use: neither NaN nor infinite.</summary>
    internal static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    /// <summary>The angle of a leg, in radians; 0 for a leg with no length or no number.</summary>
    internal static float Heading(float dx, float dy)
    {
        if (!IsFinite(dx) || !IsFinite(dy) || (dx == 0f && dy == 0f))
            return 0f;
        return (float)Math.Atan2(dy, dx);
    }

    /// <summary>
    /// Arrows along the legs: half a spacing in, then every spacing, with the leg's heading. A leg shorter than the spacing gets one arrow at its
    /// middle. When the legs want more than the budget, every leg keeps its first arrow while any is left and the rest are shared in turn, and a
    /// cut leg spreads its arrows evenly along its whole length.
    /// </summary>
    internal static IReadOnlyList<ArrowMark> Dashes(IReadOnlyList<RouteLeg> legs, float spacing, int budget)
    {
        var marks = new List<ArrowMark>();
        if (legs.Count == 0 || budget <= 0 || !(spacing > 0f))
            return marks;
        var wanted = new int[legs.Count];
        var total = 0;
        for (var i = 0; i < legs.Count; i++)
        {
            var length = legs[i].Length;
            wanted[i] = length < spacing ? 1 : (int)Math.Floor((length - spacing / 2f) / spacing) + 1;
            total += wanted[i];
        }

        var given = total <= budget ? wanted : Share(wanted, budget);
        for (var i = 0; i < legs.Count; i++)
        {
            if (given[i] == 0)
                continue;
            var length = legs[i].Length;
            var cut = given[i] < wanted[i];
            var step = cut || length < spacing ? length / given[i] : spacing;
            for (var k = 0; k < given[i]; k++)
                marks.Add(MarkOn(legs[i], step / 2f + k * step));
        }

        return marks;
    }

    private static int[] Share(int[] wanted, int budget)
    {
        var given = new int[wanted.Length];
        var left = budget;
        for (var i = 0; i < wanted.Length && left > 0; i++, left--)
            given[i] = 1;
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

    private static ArrowMark MarkOn(RouteLeg leg, float along)
    {
        var length = leg.Length;
        var t = length <= 0f ? 0f : along / length;
        return new ArrowMark(leg.FromX + (leg.ToX - leg.FromX) * t, leg.FromY + (leg.ToY - leg.FromY) * t, leg.FromZ + (leg.ToZ - leg.FromZ) * t,
            Heading(leg.ToX - leg.FromX, leg.ToY - leg.FromY), leg.Kind);
    }
}
