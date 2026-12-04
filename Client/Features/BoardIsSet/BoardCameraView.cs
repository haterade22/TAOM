using System;
using TaleWorlds.Engine;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade.View.MissionViews;
using TAOM.Adapters;
using TAOM.Client.Features.FordsOfWar;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Autorun;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>
/// The camera over the board. It owns the frame by the engine's <see cref="UpdateOverridenCamera"/> as <c>FordsCommanderCameraView</c> does, and finishes it the same way. WASD or the arrows
/// move the point it looks at, Q and E or a drag with the right button turn it, the wheel zooms. A fault hands the camera back and says so once.
/// </summary>
public sealed class BoardCameraView : MissionView
{
    private const float NearPlane = 0.1f, FarPlane = 12500f;
    private const float ScrollNotch = 120f;
    private const float DegreesToRadians = (float)(Math.PI / 180.0);
    private const float ClearOfGround = 2.5f, NearClearOfGround = 0.7f;
    private const float WatchedRunHeight = 7f;

    private BoardSession? _session;
    private BoardCameraRig? _rig;
    private BoardStrikeCamera? _strikes;
    private Vec2 _lastPointer;
    private int _seen;
    private bool _dragging, _failed;

    /// <summary>The picture shows one blow from near, and the board's own marks would only lie in the way.</summary>
    internal bool IsNear => _strikes?.Shot != null;

    public override void OnMissionScreenTick(float dt)
    {
        base.OnMissionScreenTick(dt);
        MissionScreen?.SuppressSpectatorCyclingThisFrame();
    }

    // The escape menu offers Photo Mode, and no view here could turn it off again.
    public override bool IsPhotoModeAllowed() => false;

    public override bool IsOpeningEscapeMenuOnFocusChangeAllowed() => !BoardAutorunPlan.ArmedInThisProcess && base.IsOpeningEscapeMenuOnFocusChangeAllowed();

    public override bool UpdateOverridenCamera(float dt)
    {
        if (_failed)
            return false;

        try
        {
            _session ??= IoC.Resolve<BoardSession>();
            if (_session?.Geometry is not { } board || MissionScreen == null)
                return false;

            MissionScreen.SuppressSpectatorCyclingThisFrame();
            if (_rig == null)
            {
                var plan = BoardAutorunPlan.ArmedInThisProcess ? IoC.Resolve<BoardAutorunPlan>() : null;
                _rig = new BoardCameraRig(board, plan == null ? null : plan.ViewHeight ?? (plan.ByHand ? null : WatchedRunHeight));
                _strikes = plan is { StrikeCamera: true } ? new BoardStrikeCamera() : null;
                _session.StrikeLinger = _strikes == null ? 0f : BoardStrikeCamera.LingerSeconds;
            }

            Follow(_session, board);
            _rig.Step(BoardAutorunPlan.ArmedInThisProcess ? default : ReadInput(), dt);
            _strikes?.Step(_session, dt);
            Apply(_strikes?.Shot);
            return true;
        }
        catch (Exception ex)
        {
            _failed = true;
            IoC.Resolve<IModLogger>()?.LogError($"[BoardIsSet] the camera failed, the engine's own is back: {ex}");
            return false;
        }
    }

    /// <summary>The place of the newest thing the field shows.</summary>
    private void Follow(BoardSession session, BoardGeometry board)
    {
        if (session.ShownCount == _seen)
            return;

        for (var i = session.Unread(ref _seen); i < session.Shown.Count; i++)
        {
            var id = session.Shown[i] switch
            {
                StrikeRolled strike => strike.TargetId,
                SquadMoved moved => moved.PieceId,
                SquadGuarded guarded => guarded.PieceId,
                SquadBroke broke => broke.PieceId,
                _ => -1,
            };
            if (session.Match?.Find(id) is { } piece)
                _rig!.DrawTo(board.CentreOf(piece.Hex));
        }
    }

    private FordsCameraInput ReadInput()
    {
        float dragX = 0f;
        if (Input.IsKeyDown(InputKey.RightMouseButton))
        {
            var pointer = Input.GetMousePositionPixel();
            if (_dragging)
                dragX = pointer.x - _lastPointer.x;
            _lastPointer = pointer;
            _dragging = true;
        }
        else
        {
            _dragging = false;
        }

        return new FordsCameraInput(Axis(InputKey.W, InputKey.Up, InputKey.S, InputKey.Down), Axis(InputKey.D, InputKey.Right, InputKey.A, InputKey.Left),
            (BoardKeys.Down(InputKey.Q, Input) ? 1f : 0f) - (BoardKeys.Down(InputKey.E, Input) ? 1f : 0f), Input.GetDeltaMouseScroll() / ScrollNotch, dragX, 0f, Input.IsShiftDown());
    }

    private float Axis(InputKey plus, InputKey plusAlt, InputKey minus, InputKey minusAlt) =>
        (BoardKeys.Down(plus, Input) || BoardKeys.Down(plusAlt, Input) ? 1f : 0f) - (BoardKeys.Down(minus, Input) || BoardKeys.Down(minusAlt, Input) ? 1f : 0f);

    private void Apply(BoardShot? near)
    {
        var scene = Mission.Scene;
        var stand = near is { } n ? new GroundPoint(n.X, n.Y) : _rig!.Stand;
        var wanted = near?.Z ?? FordsEngine.TerrainAt(scene, _rig!.Focus.X, _rig.Focus.Y) + _rig.Height;
        var height = Math.Max(wanted, FordsEngine.TerrainAt(scene, stand.X, stand.Y) + (near == null ? ClearOfGround : NearClearOfGround));
        var (side, up, back) = FordsCameraMath.Basis(near?.Yaw ?? _rig!.Yaw, near?.Pitch ?? _rig!.Pitch);
        var origin = new Vec3(stand.X, stand.Y, height, -1f);
        var frame = new MatrixFrame(new Mat3(FordsEngine.ToVec3(side), FordsEngine.ToVec3(up), FordsEngine.ToVec3(back)), origin);

        MissionScreen.UpdateFreeCamera(frame);
        var camera = MissionScreen.CombatCamera;
        camera.SetFovVertical((near?.Angle ?? BoardCameraRig.ViewAngle) * DegreesToRadians, Screen.AspectRatio, NearPlane, FarPlane);
        MissionScreen.SceneView.SetCamera(camera);
        Mission.SetCameraFrame(ref frame, 1f, ref origin);
    }
}
