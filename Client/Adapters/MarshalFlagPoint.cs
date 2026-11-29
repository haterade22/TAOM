namespace TAOM.Client.Adapters;

/// <summary>One flag on the ground: where a queued order goes, and the unit heading its arrowhead points along (zero for none).</summary>
internal readonly struct MarshalFlagPoint
{
    internal MarshalFlagPoint(float x, float y, float z, float dirX = 0f, float dirY = 0f)
    {
        X = x;
        Y = y;
        Z = z;
        DirX = dirX;
        DirY = dirY;
    }

    internal float X { get; }

    internal float Y { get; }

    internal float Z { get; }

    internal float DirX { get; }

    internal float DirY { get; }
}
