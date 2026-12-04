using System;
using System.Collections.Generic;

namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>The ground of a match: its size, the kind of each hex and the line of sight over it. Never changes during a match.</summary>
internal sealed class BoardGrid
{
    private readonly HexKind[] _kinds;

    public BoardGrid(int width, int height, IReadOnlyDictionary<Hex, HexKind>? special = null)
    {
        if (width < 2)
            throw new ArgumentOutOfRangeException(nameof(width), $"a board {width} wide has no room for two sides");
        if (height < 1)
            throw new ArgumentOutOfRangeException(nameof(height), $"a board {height} high has no hexes");

        Width = width;
        Height = height;
        _kinds = new HexKind[width * height];
        if (special == null)
            return;

        foreach (var pair in special)
            if (Contains(pair.Key))
                _kinds[IndexOf(pair.Key)] = pair.Value;
    }

    public int Width { get; }

    public int Height { get; }

    public int Count => _kinds.Length;

    public bool Contains(Hex hex) => hex.Column >= 0 && hex.Row >= 0 && hex.Column < Width && hex.Row < Height;

    /// <summary>The kind of a hex; one off the board is blocked.</summary>
    public HexKind KindAt(Hex hex) => Contains(hex) ? _kinds[IndexOf(hex)] : HexKind.Blocked;

    public bool IsBlocked(Hex hex) => KindAt(hex) == HexKind.Blocked;

    /// <summary>The same board with nothing on it but what stops the way.</summary>
    public BoardGrid Bare()
    {
        var blocked = new Dictionary<Hex, HexKind>();
        for (var i = 0; i < _kinds.Length; i++)
            if (_kinds[i] == HexKind.Blocked)
                blocked[HexAt(i)] = HexKind.Blocked;
        return new BoardGrid(Width, Height, blocked);
    }

    public int IndexOf(Hex hex) => hex.Row * Width + hex.Column;

    public Hex HexAt(int index) => new(index % Width, index / Width);

    /// <summary>
    /// True when no blocked hex lies between the two. A line that runs along an edge between two hexes is tried on both of its sides and one clear side
    /// is enough, so the answer is the same from both ends: a squad that sees an enemy is always seen by it.
    /// </summary>
    public bool HasLineOfSight(Hex from, Hex to) => IsLineClear(from, to, 1) || IsLineClear(from, to, -1);

    private bool IsLineClear(Hex from, Hex to, int side)
    {
        var steps = from.DistanceTo(to);
        for (var i = 1; i < steps; i++)
            if (IsBlocked(OnLine(from, to, i, steps, side)))
                return false;
        return true;
    }

    private static Hex OnLine(Hex from, Hex to, int i, int steps, int side)
    {
        const int Scale = 1000;
        var divisor = steps * Scale;
        var q = (from.Q * (steps - i) + to.Q * i) * Scale + side;
        var r = (from.Row * (steps - i) + to.Row * i) * Scale + 2 * side;
        var s = -q - r;
        var roundQ = Round(q, divisor);
        var roundR = Round(r, divisor);
        var roundS = Round(s, divisor);
        var offQ = Math.Abs(roundQ * divisor - q);
        var offR = Math.Abs(roundR * divisor - r);
        var offS = Math.Abs(roundS * divisor - s);
        if (offQ > offR && offQ > offS)
            roundQ = -roundR - roundS;
        else if (offR > offS)
            roundR = -roundQ - roundS;
        return Hex.FromAxial(roundQ, roundR);
    }

    private static int Round(int value, int divisor)
    {
        var doubled = 2 * value + divisor;
        var floor = doubled / (2 * divisor);
        return doubled < 0 && doubled % (2 * divisor) != 0 ? floor - 1 : floor;
    }
}
