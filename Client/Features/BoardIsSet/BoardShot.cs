using System;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>One near picture: where the camera stands, what it looks at, and its vertical angle in degrees. World metres.</summary>
internal readonly record struct BoardShot(float X, float Y, float Z, float LookX, float LookY, float LookZ, float Angle)
{
    /// <summary>The engine's bearing: 0 along +Y, a positive turn to the left.</summary>
    public float Yaw => (float)Math.Atan2(X - LookX, LookY - Y);

    /// <summary>Radians below the horizon.</summary>
    public float Pitch => (float)Math.Atan2(Z - LookZ, Math.Sqrt((LookX - X) * (LookX - X) + (LookY - Y) * (LookY - Y)));
}
