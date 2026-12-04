using System;
using TaleWorlds.Engine;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade.View.Screens;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>
/// The pointer on the board: the hex a player's pointer is over, and for a watched run the move of the real pointer onto a hex and a check of where it came to rest.
/// </summary>
internal sealed class BoardPointer
{
    private const float RayMetres = 500f;
    private const float ChestHeight = 0.9f;

    private readonly MissionScreen _screen;
    private readonly Scene _scene;
    private readonly IInputContext _input;
    private readonly BoardGeometry _board;

    public BoardPointer(MissionScreen screen, Scene scene, IInputContext input, BoardGeometry board)
    {
        _screen = screen;
        _scene = scene;
        _input = input;
        _board = board;
    }

    /// <summary>
    /// The hex under the pointer and its side. A pointer on a soldier's chest meets the ground a step behind him, often in the next hex, so the place where the ray passes his chest counts first when a squad is there.
    /// </summary>
    public (Hex Hex, int? Side)? Under(BoardMatch match)
    {
        if (Ray() is not { } ray)
            return null;

        var (hit, direction) = ray;
        if (direction.z < -0.05f)
        {
            var chest = hit + direction * (ChestHeight / direction.z);
            var there = new GroundPoint(chest.x, chest.y);
            if (_board.HexAt(there) is { } held && match.PieceAt(held) != null)
                return (held, _board.SideAt(held, there));
        }

        var ground = new GroundPoint(hit.x, hit.y);
        return _board.HexAt(ground) is { } hex ? (hex, _board.SideAt(hex, ground)) : null;
    }

    /// <summary>
    /// True when the centre of a hex shows inside the middle of the screen, clear of its edges and of the panel at the bottom. <c>WorldToScreen</c> gives real screen pixels:
    /// the engine's <c>WorldToScreenInsideUsableArea</c> corrects its result by <c>Screen.RealScreenResolutionWidth</c> and <c>Height</c>.
    /// </summary>
    public bool OnScreen(Hex hex) =>
        ScreenOf(hex) is { } at && at.X > Screen.RealScreenResolutionWidth * 0.1f && at.X < Screen.RealScreenResolutionWidth * 0.9f
        && at.Y > Screen.RealScreenResolutionHeight * 0.1f && at.Y < Screen.RealScreenResolutionHeight * 0.75f;

    /// <summary>Puts the real pointer on the centre of a hex, for a watched run: the engine opens its popup at the pointer, so a picture then shows it over that hex.</summary>
    public void PointAt(Hex hex)
    {
        if (ScreenOf(hex) is { } at)
            TaleWorlds.InputSystem.Input.SetMousePosition((int)at.X, (int)at.Y);
    }

    /// <summary>
    /// For a watched run: where the ray of a player's pointer crosses the height of the aimed hex's centre, against the hex the pointer was put on. A pass says the
    /// pixels of <see cref="PointAt"/> and those of the ray agree; the pixels in the line say how far a miss is off. The ray is not cast at the scene, because a tree
    /// or a stone on the hex would stop it metres short of the ground.
    /// </summary>
    public string Check(Hex aimed)
    {
        var at = ScreenOf(aimed);
        var pointer = _input.GetMousePositionPixel();
        var said = $"aimed at {aimed} at {(at is { } a ? $"{a.X:F0},{a.Y:F0}" : "no point on the screen")} px, the pointer at {pointer.x:F0},{pointer.y:F0} px";
        _screen.ScreenPointToWorldRay(_input.GetMousePositionRanged(), out var from, out var to);
        var direction = (to - from).NormalizedCopy();
        if (direction.z > -0.01f)
            return said + " points above the ground: FAIL";

        var centre = _board.CentreOf(aimed);
        var height = _scene.GetTerrainHeight(new Vec2(centre.X, centre.Y));
        var crossing = from + direction * ((height - from.z) / direction.z);
        var ground = new GroundPoint(crossing.x, crossing.y);
        var under = _board.HexAt(ground);
        var off = Math.Sqrt(centre.DistanceSquaredTo(ground));
        return $"{said} meets the ground in {(under is { } hex ? hex.ToString() : "no hex")}, {off:F1} m from the aimed centre: {(under == aimed ? "pass" : "FAIL")}";
    }

    private (float X, float Y)? ScreenOf(Hex hex)
    {
        var centre = _board.CentreOf(hex);
        float x = 0f, y = 0f, w = 0f;
        var ground = new Vec3(centre.X, centre.Y, _scene.GetTerrainHeight(new Vec2(centre.X, centre.Y)));
        TaleWorlds.MountAndBlade.MBWindowManager.WorldToScreen(_screen.CombatCamera, ground, ref x, ref y, ref w);
        return w > 0f ? (x, y) : null;
    }

    private (Vec3 Hit, Vec3 Direction)? Ray()
    {
        _screen.ScreenPointToWorldRay(_input.GetMousePositionRanged(), out var from, out var to);
        var direction = (to - from).NormalizedCopy();
        return _scene.RayCastForClosestEntityOrTerrain(from, from + direction * RayMetres, out _, out Vec3 hit, 0.01f, BodyFlags.CommonFocusRayCastExcludeFlags) ? (hit, direction) : null;
    }
}
