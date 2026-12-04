using System;
using System.Collections.Generic;

namespace TAOM.Features.MarshalsWord.Domain;

/// <summary>
/// One company's missile census, read at a low cadence: its soldiers, those who carry a ranged weapon with something to loose, the median
/// launch speed over those, and the engine's own range for that speed on level ground. The two engine ranges at
/// <see cref="MissileRangeRules.CheckHeightMetres"/> above and below, and the formation's own <c>MaximumMissileRange</c>, are for the in-game
/// check only.
/// </summary>
internal readonly struct RangeCensus
{
    internal RangeCensus(int units, int armed, float speed, float flatRange, float engineRangeHigher, float engineRangeLower, float formationMaximum)
    {
        Units = units;
        Armed = armed;
        Speed = speed;
        FlatRange = flatRange;
        EngineRangeHigher = engineRangeHigher;
        EngineRangeLower = engineRangeLower;
        FormationMaximum = formationMaximum;
    }

    internal int Units { get; }

    internal int Armed { get; }

    internal float Speed { get; }

    internal float FlatRange { get; }

    internal float EngineRangeHigher { get; }

    internal float EngineRangeLower { get; }

    internal float FormationMaximum { get; }
}

/// <summary>Where a company stands and the way it faces (not normalized), read every refresh. A company that cannot be found reads as <see cref="None"/>.</summary>
internal readonly struct RangeFront
{
    internal RangeFront(int company, RoutePoint position, float facingX, float facingY)
    {
        Company = company;
        Position = position;
        FacingX = facingX;
        FacingY = facingY;
    }

    internal int Company { get; }

    internal RoutePoint Position { get; }

    internal float FacingX { get; }

    internal float FacingY { get; }

    internal static RangeFront None(int company) => new(company, new RoutePoint(float.NaN, float.NaN, float.NaN), 0f, 0f);
}

/// <summary>One dash of a range arc, from one probed ground point to another.</summary>
internal readonly struct RangeDash
{
    internal RangeDash(RoutePoint from, RoutePoint to)
    {
        From = from;
        To = to;
    }

    internal RoutePoint From { get; }

    internal RoutePoint To { get; }
}

/// <summary>What an arc was laid for: the centre, the facing angle in radians and the flat range.</summary>
internal readonly struct ArcKey
{
    internal ArcKey(float x, float y, float facing, float flatRange)
    {
        X = x;
        Y = y;
        Facing = facing;
        FlatRange = flatRange;
    }

    internal float X { get; }

    internal float Y { get; }

    internal float Facing { get; }

    internal float FlatRange { get; }
}

/// <summary>
/// The rules of the range arc (docs/features/range-arc.md): which company has one, how far its missiles reach over the ground in front of
/// it, and how the dashed line is laid. The flat range is the engine's (<c>Mission.GetMissileRange(speed, 0f)</c>, the speed squared over
/// 9.806, build-spec 651); the stretch with height is the vacuum arc from that range, <c>sqrt(R0^2 + 2 h R0)</c>, the 45 degree bound of a
/// shot from <c>h</c> metres above the target ground. Pure: the ground comes in as a probe <c>(x, y, zHint) =&gt; z</c>.
/// </summary>
internal static class MissileRangeRules
{
    /// <summary>TAOM's gold, pale: calm beside the green and red of the order arrows.</summary>
    internal const uint GoldColor = 0xFFD6B266;

    /// <summary>The width of the front arc, centred on the company's facing.</summary>
    internal const float ArcDegrees = 120f;

    /// <summary>Range points along the arc, each solved against the ground; 2.5 degrees apart.</summary>
    internal const int ArcPoints = 49;

    /// <summary>Passes of the fixed point "distance = range from the height of the ground at that distance".</summary>
    internal const int HeightPasses = 4;

    internal const float DashMetres = 2f;

    internal const float GapMetres = 2f;

    /// <summary>The most dashes one refresh draws, over all selected companies.</summary>
    internal const int DashBudget = 640;

    /// <summary>A company whose range is shorter than this has no arc.</summary>
    internal const float MinRangeMetres = 5f;

    /// <summary>How often a company's soldiers are counted and their speeds read again.</summary>
    internal const float CensusSeconds = 2f;

    /// <summary>The shortest time between two layings of one company's arc while it moves or turns.</summary>
    internal const float LaySeconds = 0.5f;

    /// <summary>The arc is laid again when the centre moved more than this.</summary>
    internal const float MoveMetres = 1f;

    /// <summary>... or the facing turned more than this (2 degrees) ...</summary>
    internal const float TurnRadians = (float)(Math.PI / 90d);

    /// <summary>... or the flat range changed more than this.</summary>
    internal const float RangeMetres = 0.5f;

    /// <summary>The height difference at which the in-game check reads the engine's own range, above and below.</summary>
    internal const float CheckHeightMetres = 10f;

    /// <summary>A company has an arc when at least half its soldiers carry a ranged weapon with something to loose.</summary>
    internal static bool IsRangedCompany(int units, int armed) => armed > 0 && armed * 2 >= units;

    /// <summary>
    /// The reach of a shot from <paramref name="height"/> metres above the target ground, for a flat range <paramref name="flatRange"/>:
    /// <c>sqrt(R0^2 + 2 h R0)</c>. Zero when the target is too high to reach or a number is not finite.
    /// </summary>
    internal static float HeightRange(float flatRange, float height)
    {
        if (!(flatRange > 0f) || !MarshalRouteRules.IsFinite(flatRange) || !MarshalRouteRules.IsFinite(height))
            return 0f;
        var square = (double)flatRange * flatRange + 2d * height * flatRange;
        return square > 0d ? (float)Math.Sqrt(square) : 0f;
    }

    /// <summary>
    /// The front arc of a company: <see cref="ArcPoints"/> points over <see cref="ArcDegrees"/> centred on its facing, each where the reach
    /// from the ground under the centre meets the ground on that bearing. A bearing with no reach is a break (a point that is not finite).
    /// Empty when the centre, the facing or the range gives no arc.
    /// </summary>
    internal static IReadOnlyList<RoutePoint> FrontArc(RangeFront front, float flatRange, Func<float, float, float, float> ground)
    {
        var arc = new List<RoutePoint>(ArcPoints);
        var centre = front.Position;
        var facing = Math.Sqrt((double)front.FacingX * front.FacingX + (double)front.FacingY * front.FacingY);
        if (!centre.IsFinite || !(facing > 1e-6d) || double.IsInfinity(facing) || !(flatRange >= MinRangeMetres) || !MarshalRouteRules.IsFinite(flatRange))
            return arc;

        var shooterZ = GroundOr(ground(centre.X, centre.Y, centre.Z), centre.Z);
        var middle = Math.Atan2(front.FacingY, front.FacingX);
        var half = ArcDegrees * Math.PI / 360d;
        var step = 2d * half / (ArcPoints - 1);
        for (var i = 0; i < ArcPoints; i++)
        {
            var angle = middle + half - i * step;
            var dx = (float)Math.Cos(angle);
            var dy = (float)Math.Sin(angle);
            var distance = flatRange;
            var z = shooterZ;
            for (var pass = 0; pass < HeightPasses && distance > 0f; pass++)
            {
                z = GroundOr(ground(centre.X + dx * distance, centre.Y + dy * distance, z), shooterZ);
                distance = HeightRange(flatRange, shooterZ - z);
            }

            arc.Add(distance >= MinRangeMetres
                ? new RoutePoint(centre.X + dx * distance, centre.Y + dy * distance, z)
                : new RoutePoint(float.NaN, float.NaN, float.NaN));
        }

        return arc;
    }

    /// <summary>
    /// Cuts a line of points into dashes of <see cref="DashMetres"/> with gaps of <see cref="GapMetres"/>, the rhythm running on across each
    /// corner and starting again after a break. Each dash end lies on the probed ground. Adds at most up to <paramref name="budget"/> dashes
    /// in <paramref name="into"/>, and answers how many it added.
    /// </summary>
    internal static int Dashes(IReadOnlyList<RoutePoint> line, Func<float, float, float, float> ground, int budget, List<RangeDash> into)
        => Dashes(line, ground, budget, into, DashMetres, GapMetres);

    /// <summary>The same with the dash and the gap given, so one arc can be stretched to fit a share of the budget (<see cref="FitScale"/>).</summary>
    internal static int Dashes(IReadOnlyList<RoutePoint> line, Func<float, float, float, float> ground, int budget, List<RangeDash> into, float dashMetres, float gapMetres)
        => Walk(line, ground, budget, into, dashMetres, gapMetres);

    /// <summary>
    /// The factor, at least 1, by which <see cref="DashMetres"/> and <see cref="GapMetres"/> grow so the whole of <paramref name="line"/> takes
    /// no more than <paramref name="share"/> dashes. Counts with no ground probe. A plain cut of the line at the share would drop its end.
    /// </summary>
    internal static float FitScale(IReadOnlyList<RoutePoint> line, int share)
    {
        var scale = 1f;
        var length = 0d;
        for (var i = 1; i < line.Count; i++)
        {
            if (line[i - 1].IsFinite && line[i].IsFinite)
                length += Math.Sqrt((double)(line[i].X - line[i - 1].X) * (line[i].X - line[i - 1].X) + (double)(line[i].Y - line[i - 1].Y) * (line[i].Y - line[i - 1].Y));
        }

        if (share > 0)
            scale = Math.Max(1f, (float)(length / ((DashMetres + GapMetres) * share)));
        for (var pass = 0; pass < 64 && Walk(line, null, int.MaxValue, null, DashMetres * scale, GapMetres * scale) > share; pass++)
            scale *= 1.05f;
        return scale;
    }

    /// <summary>The least a walk advances in one step, so a rounding residue of the rhythm never stalls it at a far point of a long line. A piece this short is no dash.</summary>
    private const float MinStepMetres = 1e-3f;

    private static int Walk(IReadOnlyList<RoutePoint> line, Func<float, float, float, float>? ground, int budget, List<RangeDash>? into, float dashMetres, float gapMetres)
    {
        var added = 0;
        var start = into?.Count ?? 0;
        var period = dashMetres + gapMetres;
        var phase = 0f;
        for (var i = 1; i < line.Count && start + added < budget; i++)
        {
            var a = line[i - 1];
            var b = line[i];
            if (!a.IsFinite || !b.IsFinite)
            {
                phase = 0f;
                continue;
            }

            var length = (float)Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
            var along = 0f;
            while (along < length && start + added < budget)
            {
                var inDash = phase < dashMetres;
                var left = Math.Max((inDash ? dashMetres : period) - phase, MinStepMetres);
                var end = Math.Min(length, along + left);
                if (inDash && end - along > 2f * MinStepMetres)
                {
                    into?.Add(new RangeDash(OnGround(a, b, along / length, ground!), OnGround(a, b, end / length, ground!)));
                    added++;
                }

                phase = (phase + (end - along)) % period;
                along = end;
            }
        }

        return added;
    }

    /// <summary>True when the company moved, turned or changed range enough that its arc is laid again.</summary>
    internal static bool NeedsNewArc(ArcKey before, ArcKey now)
    {
        var dx = now.X - before.X;
        var dy = now.Y - before.Y;
        var turn = Math.Abs(Math.IEEERemainder(now.Facing - before.Facing, 2d * Math.PI));
        return !(dx * dx + dy * dy <= MoveMetres * MoveMetres) || !(turn <= TurnRadians) || !(Math.Abs(now.FlatRange - before.FlatRange) <= RangeMetres);
    }

    /// <summary>The facing angle of a front, for <see cref="ArcKey"/>.</summary>
    internal static float FacingAngle(RangeFront front) => (float)Math.Atan2(front.FacingY, front.FacingX);

    private static RoutePoint OnGround(RoutePoint a, RoutePoint b, float t, Func<float, float, float, float> ground)
    {
        var x = a.X + (b.X - a.X) * t;
        var y = a.Y + (b.Y - a.Y) * t;
        var z = a.Z + (b.Z - a.Z) * t;
        return new RoutePoint(x, y, GroundOr(ground(x, y, z), z));
    }

    private static float GroundOr(float probed, float fallback) => MarshalRouteRules.IsFinite(probed) ? probed : fallback;
}
