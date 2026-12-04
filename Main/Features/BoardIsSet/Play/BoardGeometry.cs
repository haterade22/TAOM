using System;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Features.BoardIsSet.Play;

/// <summary>
/// Where the board lies in the world: the middle of the board, the direction its long axis runs (radians, 0 along +X, counter-clockwise) and the width of a hex. It turns
/// hexes into ground points and back. Row 0 is the north edge, to the left when one looks from West to East.
/// </summary>
internal sealed class BoardGeometry
{
    private static readonly float RootThree = (float)Math.Sqrt(3.0);

    private const float MiddleShare = 0.2f;

    private readonly float _cos;
    private readonly float _sin;
    private readonly float _midX;
    private readonly float _midY;

    public BoardGeometry(int width, int height, GroundPoint centre, float axis, float hexWidth)
    {
        Width = width;
        Height = height;
        Centre = centre;
        Axis = axis;
        HexWidth = hexWidth;
        _cos = (float)Math.Cos(axis);
        _sin = (float)Math.Sin(axis);
        _midX = (width - 0.5f) * hexWidth / 2f;
        _midY = -(height - 1) * RowStep / 2f;
    }

    public int Width { get; }

    public int Height { get; }

    public GroundPoint Centre { get; }

    public float Axis { get; }

    /// <summary>The distance between two neighbours, side to side.</summary>
    public float HexWidth { get; }

    /// <summary>The distance from the middle of a hex to a corner.</summary>
    public float CornerRadius => HexWidth / RootThree;

    public float RowStep => CornerRadius * 1.5f;

    /// <summary>Half the length and half the breadth of the whole board, the outer hexes included.</summary>
    public float HalfLength => (Width + 0.5f) * HexWidth / 2f;

    public float HalfBreadth => ((Height - 1) * RowStep + 2f * CornerRadius) / 2f;

    public GroundPoint CentreOf(Hex hex) => World((hex.Column + 0.5f * (hex.Row & 1)) * HexWidth - _midX, -hex.Row * RowStep - _midY);

    /// <summary>A corner of a hex, 0 to 5, with <paramref name="scale"/> 1 for the whole hex.</summary>
    public GroundPoint CornerOf(Hex hex, int corner, float scale)
    {
        var angle = Axis + (float)(Math.PI / 6.0 + corner * Math.PI / 3.0);
        var centre = CentreOf(hex);
        return new GroundPoint(centre.X + (float)Math.Cos(angle) * CornerRadius * scale, centre.Y + (float)Math.Sin(angle) * CornerRadius * scale);
    }

    /// <summary>The world direction of one of the six directions, in radians.</summary>
    public float AngleOf(int direction) => Axis + (float)(direction * Math.PI / 3.0);

    /// <summary>A point beside the middle of a hex: so many metres forward and to the right of the way the squad faces.</summary>
    public GroundPoint Beside(Hex hex, int facing, float forward, float right)
    {
        var centre = CentreOf(hex);
        var angle = AngleOf(facing);
        var cos = (float)Math.Cos(angle);
        var sin = (float)Math.Sin(angle);
        return new GroundPoint(centre.X + cos * forward + sin * right, centre.Y + sin * forward - cos * right);
    }

    /// <summary>The hex under a ground point; null off the board.</summary>
    public Hex? HexAt(GroundPoint point)
    {
        var x = point.X - Centre.X;
        var y = point.Y - Centre.Y;
        var localX = x * _cos + y * _sin + _midX;
        var localY = -x * _sin + y * _cos + _midY;
        var row = (int)Math.Round(-localY / RowStep);
        Hex? best = null;
        var bestDistance = float.MaxValue;
        for (var r = row - 1; r <= row + 1; r++)
        {
            var column = (int)Math.Round(localX / HexWidth - 0.5f * (r & 1));
            var hex = new Hex(column, r);
            var distance = CentreOf(hex).DistanceSquaredTo(point);
            if (distance >= bestDistance)
                continue;

            best = hex;
            bestDistance = distance;
        }

        return best is { } found && found.Column >= 0 && found.Column < Width && found.Row >= 0 && found.Row < Height ? found : null;
    }

    /// <summary>The side of a hex, 0 to 5, that a point in it lies towards; null near the middle, where it means no side.</summary>
    public int? SideAt(Hex hex, GroundPoint point)
    {
        var centre = CentreOf(hex);
        var middle = HexWidth * MiddleShare;
        if (centre.DistanceSquaredTo(point) < middle * middle)
            return null;

        var angle = Math.Atan2(point.Y - centre.Y, point.X - centre.X) - Axis;
        return ((int)Math.Round(angle / (Math.PI / 3.0)) % Hex.Directions + Hex.Directions) % Hex.Directions;
    }

    private GroundPoint World(float x, float y) => new(Centre.X + x * _cos - y * _sin, Centre.Y + x * _sin + y * _cos);
}
