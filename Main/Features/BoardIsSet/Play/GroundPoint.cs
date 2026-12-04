namespace TAOM.Features.BoardIsSet.Play;

/// <summary>A point on the ground plane, in metres. The height is the scene's business.</summary>
internal readonly struct GroundPoint
{
    public GroundPoint(float x, float y)
    {
        X = x;
        Y = y;
    }

    public float X { get; }

    public float Y { get; }

    public float DistanceSquaredTo(GroundPoint other)
    {
        var x = X - other.X;
        var y = Y - other.Y;
        return x * x + y * y;
    }

    public override string ToString() => $"({X:F1},{Y:F1})";
}
