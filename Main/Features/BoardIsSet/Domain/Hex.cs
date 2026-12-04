using System;

namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>
/// One hex of the board: pointed at the top, in rows, every odd row half a hex to the right. The column runs along the long axis from the West side
/// to the East side. The six directions are numbered from east, counter-clockwise: east, north-east, north-west, west, south-west, south-east.
/// </summary>
internal readonly struct Hex : IEquatable<Hex>
{
    public const int Directions = 6;

    private static readonly (int Q, int R)[] Steps = { (1, 0), (1, -1), (0, -1), (-1, 0), (-1, 1), (0, 1) };

    public Hex(int column, int row)
    {
        Column = column;
        Row = row;
    }

    public int Column { get; }

    public int Row { get; }

    /// <summary>The axial coordinate along the row; distance and lines are plain arithmetic in it and the row.</summary>
    public int Q => Column - (Row - (Row & 1)) / 2;

    public static Hex FromAxial(int q, int r) => new(q + (r - (r & 1)) / 2, r);

    public int DistanceTo(Hex other)
    {
        var q = Q - other.Q;
        var r = Row - other.Row;
        return (Math.Abs(q) + Math.Abs(r) + Math.Abs(q + r)) / 2;
    }

    public bool IsBeside(Hex other) => DistanceTo(other) == 1;

    public Hex Neighbour(int direction)
    {
        var step = Steps[Wrap(direction)];
        return FromAxial(Q + step.Q, Row + step.R);
    }

    /// <summary>The direction from here that comes nearest to <paramref name="other"/>; the lower number when two come as near, and 0 for the hex itself.</summary>
    public int DirectionTo(Hex other)
    {
        if (other == this)
            return 0;

        var best = 0;
        var bestScore = int.MinValue;
        for (var direction = 0; direction < Directions; direction++)
        {
            var (q, r) = Steps[direction];
            var score = 2 * q * (other.Q - Q) + q * (other.Row - Row) + r * (other.Q - Q) + 2 * r * (other.Row - Row);
            if (score <= bestScore)
                continue;

            best = direction;
            bestScore = score;
        }

        return best;
    }

    /// <summary>How many sixths of a turn lie between two directions, 0 to 3.</summary>
    public static int Turn(int from, int to)
    {
        var turn = Wrap(to - from);
        return Math.Min(turn, Directions - turn);
    }

    public bool Equals(Hex other) => Column == other.Column && Row == other.Row;

    public override bool Equals(object? obj) => obj is Hex other && Equals(other);

    public override int GetHashCode() => (Column * 397) ^ Row;

    public override string ToString() => $"({Column},{Row})";

    public static bool operator ==(Hex a, Hex b) => a.Equals(b);

    public static bool operator !=(Hex a, Hex b) => !a.Equals(b);

    private static int Wrap(int direction) => ((direction % Directions) + Directions) % Directions;
}
