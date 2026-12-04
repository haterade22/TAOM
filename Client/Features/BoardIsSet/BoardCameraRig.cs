using System;
using TAOM.Client.Features.FordsOfWar;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>
/// The arithmetic of the board's camera: it looks at a point on the board from a yaw and a height, steeper from higher up. The player moves the point; a fight outside the picture
/// draws it there gently, unless he has just moved it himself. No engine type, so it runs in a test.
/// </summary>
internal sealed class BoardCameraRig
{
    internal const float MinHeight = 5f;
    internal const float MaxHeight = 45f;

    /// <summary>The vertical angle of the picture in degrees.</summary>
    internal const float ViewAngle = 55f;
    private const float StartHeight = 36f;

    private const float StartBack = 16f;
    private const float Wide = 16f / 9f;
    private const float Deg = (float)(Math.PI / 180.0);
    private const float LowPitch = 24f * Deg;
    private const float HighPitch = 56f * Deg;
    private const float ZoomPerNotch = 0.86f;
    private const float RotateSpeed = 1.6f;
    private const float DragYaw = 0.005f;
    private const float PanPerMetre = 1.1f;
    private const float FollowPerSecond = 2.5f;
    private const float HandsOffSeconds = 4f;

    private const float NearRoom = 0.35f;
    private const float HighRoom = 0.88f;
    private const float HighRoomAt = 30f;

    private readonly BoardGeometry _board;
    private GroundPoint? _drawnTo;
    private float _handsOff = HandsOffSeconds;

    public BoardCameraRig(BoardGeometry board, float? height = null)
    {
        _board = board;
        Focus = new GroundPoint(board.Centre.X - (float)Math.Cos(board.Axis) * StartBack, board.Centre.Y - (float)Math.Sin(board.Axis) * StartBack);
        Yaw = FordsCameraMath.WrapAngle(board.Axis - (float)Math.PI / 2f);
        Height = FordsCameraMath.Clamp(height ?? StartHeight, MinHeight, MaxHeight);
    }

    public GroundPoint Focus { get; private set; }

    /// <summary>Radians, 0 along +Y and a positive turn to the left, the engine's bearing.</summary>
    public float Yaw { get; private set; }

    public float Height { get; private set; }

    public float Pitch => LowPitch + (HighPitch - LowPitch) * (Height - MinHeight) / (MaxHeight - MinHeight);

    /// <summary>The ground point under the camera.</summary>
    public GroundPoint Stand
    {
        get
        {
            var back = Height / (float)Math.Tan(Pitch);
            var forward = FordsCameraMath.Forward(Yaw);
            return new GroundPoint(Focus.X - forward.X * back, Focus.Y - forward.Y * back);
        }
    }

    /// <summary>Something happens there. The camera goes only when the picture does not show it well, and not while the player looks elsewhere.</summary>
    public void DrawTo(GroundPoint point)
    {
        if (_handsOff >= HandsOffSeconds && !Shows(point))
            _drawnTo = point;
    }

    public void Step(in FordsCameraInput input, float dt)
    {
        if (!(dt > 0f) || float.IsInfinity(dt))
            return;

        Yaw = FordsCameraMath.WrapAngle(Yaw + input.Rotate * RotateSpeed * dt - input.DragPixelsX * DragYaw);
        Height = FordsCameraMath.Clamp(Height * (float)Math.Pow(ZoomPerNotch, input.ZoomNotches), MinHeight, MaxHeight);
        _handsOff = input.PanForward != 0f || input.PanRight != 0f ? 0f : _handsOff + dt;
        if (_handsOff == 0f)
        {
            var (x, y) = FordsCameraMath.Pan(Focus.X, Focus.Y, Yaw, input.PanForward, input.PanRight, (6f + Height * PanPerMetre) * (input.Fast ? 2f : 1f) * dt);
            Focus = OnBoard(new GroundPoint(x, y));
            _drawnTo = null;
        }
        else if (_drawnTo is { } there)
        {
            var share = Math.Min(1f, FollowPerSecond * dt);
            Focus = OnBoard(new GroundPoint(Focus.X + (there.X - Focus.X) * share, Focus.Y + (there.Y - Focus.Y) * share));
        }
    }

    /// <summary>True in the part of the picture that a person watches: nearly all of it from high up, less below because the strip lies there, and only the middle from near.</summary>
    private bool Shows(GroundPoint point)
    {
        var stand = Stand;
        var forward = FordsCameraMath.Forward(Yaw);
        var ahead = (point.X - stand.X) * forward.X + (point.Y - stand.Y) * forward.Y;
        var right = (point.X - stand.X) * forward.Y - (point.Y - stand.Y) * forward.X;
        var sin = (float)Math.Sin(Pitch);
        var cos = (float)Math.Cos(Pitch);
        var depth = (ahead * cos + Height * sin) * (float)Math.Tan(ViewAngle * Deg / 2f);
        if (depth <= 0f)
            return false;

        var room = NearRoom + (HighRoom - NearRoom) * FordsCameraMath.Clamp((Height - MinHeight) / (HighRoomAt - MinHeight), 0f, 1f);
        var up = (ahead * sin - Height * cos) / depth;
        return Math.Abs(right / (depth * Wide)) <= room && up <= room && up >= -0.7f * room;
    }

    private GroundPoint OnBoard(GroundPoint point)
    {
        var cos = (float)Math.Cos(_board.Axis);
        var sin = (float)Math.Sin(_board.Axis);
        var x = point.X - _board.Centre.X;
        var y = point.Y - _board.Centre.Y;
        var along = FordsCameraMath.Clamp(x * cos + y * sin, -_board.HalfLength, _board.HalfLength);
        var across = FordsCameraMath.Clamp(-x * sin + y * cos, -_board.HalfBreadth, _board.HalfBreadth);
        return new GroundPoint(_board.Centre.X + along * cos - across * sin, _board.Centre.Y + along * sin + across * cos);
    }
}
