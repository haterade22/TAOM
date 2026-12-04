using System;
using System.Collections.Generic;

namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>
/// The hexes one squad can end its move on, with the path to each. Enemies stop the way, friends do not, and a hex beside an enemy that holds its ground
/// can be entered but not passed in the same move. The start hex is always the first end, at cost 0.
/// </summary>
internal sealed class MoveMap
{
    private const int Unreached = int.MaxValue;

    private readonly BoardGrid _grid;
    private readonly PieceStats _mover;
    private readonly int[] _cost;
    private readonly int[] _from;
    private readonly bool[] _isEnd;
    private readonly List<Hex> _ends = new();

    private MoveMap(BoardGrid grid, PieceStats mover)
    {
        _grid = grid;
        _mover = mover;
        _cost = new int[grid.Count];
        _from = new int[grid.Count];
        _isEnd = new bool[grid.Count];
        for (var i = 0; i < _cost.Length; i++)
        {
            _cost[i] = Unreached;
            _from[i] = -1;
        }
    }

    public IReadOnlyList<Hex> Ends => _ends;

    public bool CanEndAt(Hex hex) => _grid.Contains(hex) && _isEnd[_grid.IndexOf(hex)];

    /// <summary>The steps to an end; only for a hex <see cref="CanEndAt"/> allows.</summary>
    public int CostTo(Hex end) => _cost[_grid.IndexOf(end)];

    /// <summary>The map of a squad with <paramref name="steps"/> left to walk.</summary>
    public static MoveMap For(BoardGrid grid, IReadOnlyList<Piece> pieces, Piece mover, int steps)
    {
        var map = new MoveMap(grid, mover.Stats);
        var enemies = new bool[grid.Count];
        var friends = new bool[grid.Count];
        var held = new bool[grid.Count];
        foreach (var piece in pieces)
        {
            if (!piece.OnBoard || piece.Id == mover.Id)
                continue;

            (piece.Side == mover.Side ? friends : enemies)[grid.IndexOf(piece.Hex)] = true;
            if (piece.Side == mover.Side || !HoldsGround(piece))
                continue;

            for (var direction = 0; direction < Hex.Directions; direction++)
            {
                var near = piece.Hex.Neighbour(direction);
                if (grid.Contains(near))
                    held[grid.IndexOf(near)] = true;
            }
        }

        map.Search(mover.Hex, Math.Max(0, steps), enemies, held);
        map.AddEnd(mover.Hex);
        for (var i = 0; i < map._cost.Length; i++)
            if (map._cost[i] != Unreached && !friends[i] && grid.HexAt(i) != mover.Hex)
                map.AddEnd(grid.HexAt(i));
        return map;
    }

    /// <summary>A squad on its feet that fights hand to hand stops an enemy that comes beside it; shooters do not.</summary>
    public static bool HoldsGround(Piece piece) => piece.OnBoard && !piece.Staggered && piece.Stats.Missile == null;

    /// <summary>Every hex from the start to <paramref name="end"/>, both included.</summary>
    public IReadOnlyList<Hex> PathTo(Hex end)
    {
        var path = new List<Hex>();
        for (var i = _grid.IndexOf(end); i >= 0; i = _from[i])
            path.Add(_grid.HexAt(i));
        path.Reverse();
        return path;
    }

    private void AddEnd(Hex hex)
    {
        _ends.Add(hex);
        _isEnd[_grid.IndexOf(hex)] = true;
    }

    private void Search(Hex from, int steps, bool[] enemies, bool[] held)
    {
        var start = _grid.IndexOf(from);
        var buckets = new List<int>[steps + 1];
        for (var c = 0; c < buckets.Length; c++)
            buckets[c] = new List<int>();

        _cost[start] = 0;
        buckets[0].Add(start);
        for (var cost = 0; cost < buckets.Length; cost++)
            for (var n = 0; n < buckets[cost].Count; n++)
            {
                var index = buckets[cost][n];
                if (_cost[index] == cost && (index == start || !held[index]))
                    Spread(index, cost, steps, enemies, buckets);
            }
    }

    private void Spread(int index, int cost, int steps, bool[] enemies, List<int>[] buckets)
    {
        var hex = _grid.HexAt(index);
        for (var direction = 0; direction < Hex.Directions; direction++)
        {
            var next = hex.Neighbour(direction);
            if (_grid.IsBlocked(next))
                continue;

            var nextIndex = _grid.IndexOf(next);
            var total = cost + _mover.On(_grid.KindAt(next)).Steps;
            if (enemies[nextIndex] || total > steps || total >= _cost[nextIndex])
                continue;

            _cost[nextIndex] = total;
            _from[nextIndex] = index;
            buckets[total].Add(nextIndex);
        }
    }
}
