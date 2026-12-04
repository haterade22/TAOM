using System;
using System.Collections.Generic;
using TAOM.Adapters;

namespace TAOM.Features.BoardIsSet.Play;

/// <summary>A place for the board and how good it is: the hexes nobody can stand on and the spread of the heights.</summary>
internal sealed record BoardPlace(BoardGeometry Geometry, int BadHexes, float Roughness);

/// <summary>
/// Looks for the most level place in a scene that holds the whole board: a grid of middles around a point, with a few turns of the axis at each. It runs once while the mission
/// loads. A place is judged by the hexes nobody can stand on first, then by how far the ground leaves a level plane.
/// </summary>
internal sealed class BoardGroundFinder
{
    private const int Turns = 6;

    private readonly int _width;
    private readonly int _height;
    private readonly float _hexWidth;

    public BoardGroundFinder(int width, int height, float hexWidth)
    {
        _width = width;
        _height = height;
        _hexWidth = hexWidth;
    }

    /// <summary>The best place within <paramref name="reach"/> metres of a point; null when no place has ground under at least half its hexes.</summary>
    public BoardPlace? Find(IBoardGroundAdapter ground, GroundPoint around, float reach, float step, bool turned = false)
    {
        var first = turned ? Math.PI : 0.0;
        BoardPlace? best = null;
        foreach (var centre in Centres(around, reach, step))
            for (var turn = 0; turn < Turns; turn++)
            {
                var place = Judge(ground, new BoardGeometry(_width, _height, centre, (float)(first + turn * Math.PI / Turns), _hexWidth), best);
                if (place != null && (best == null || IsBetter(place, best)))
                    best = place;
                if (best is { BadHexes: 0, Roughness: < 0.25f })
                    return best;
            }

        return best;
    }

    /// <summary>The hexes of a board nobody can stand on, which the rules then block.</summary>
    public static IReadOnlyDictionary<Domain.Hex, Domain.HexKind> BlockedHexes(IBoardGroundAdapter ground, BoardGeometry geometry)
    {
        var blocked = new Dictionary<Domain.Hex, Domain.HexKind>();
        for (var row = 0; row < geometry.Height; row++)
            for (var column = 0; column < geometry.Width; column++)
            {
                var hex = new Domain.Hex(column, row);
                if (!CanStand(ground.StandingHeightAt(geometry.CentreOf(hex))))
                    blocked[hex] = Domain.HexKind.Blocked;
            }

        return blocked;
    }

    private static IEnumerable<GroundPoint> Centres(GroundPoint around, float reach, float step)
    {
        yield return around;
        var rings = step > 0f ? (int)(reach / step) : 0;
        for (var ring = 1; ring <= rings; ring++)
            for (var dx = -ring; dx <= ring; dx++)
                for (var dy = -ring; dy <= ring; dy++)
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == ring && (dx * dx + dy * dy) * step * step <= reach * reach)
                        yield return new GroundPoint(around.X + dx * step, around.Y + dy * step);
    }

    private BoardPlace? Judge(IBoardGroundAdapter ground, BoardGeometry geometry, BoardPlace? best)
    {
        var allowed = best == null ? _width * _height / 2 : best.BadHexes;
        var bad = 0;
        double sum = 0, squares = 0;
        var count = 0;
        for (var row = 0; row < _height; row++)
            for (var column = 0; column < _width; column++)
            {
                if (ground.StandingHeightAt(geometry.CentreOf(new Domain.Hex(column, row))) is { } height && CanStand(height))
                {
                    sum += height;
                    squares += (double)height * height;
                    count++;
                }
                else if (++bad > allowed)
                {
                    return null;
                }
            }

        var mean = sum / count;
        return new BoardPlace(geometry, bad, (float)Math.Sqrt(Math.Max(0.0, squares / count - mean * mean)));
    }

    /// <summary>A height a soldier can stand at: the ground was found, and the number is a number.</summary>
    private static bool CanStand(float? height) => height is { } value && !float.IsNaN(value) && !float.IsInfinity(value);

    private static bool IsBetter(BoardPlace a, BoardPlace b) => a.BadHexes != b.BadHexes ? a.BadHexes < b.BadHexes : a.Roughness < b.Roughness;
}
