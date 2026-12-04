using System;
using System.Linq;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Core.Validation;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Adapters;

/// <summary>The ground of a mission as the board reads it: where a soldier can stand, and how high.</summary>
internal sealed class BoardGroundAdapter : IBoardGroundAdapter
{
    private const float WaterMargin = 0.2f;

    private readonly Mission _mission;

    public BoardGroundAdapter(Mission mission) => _mission = mission;

    public GroundPoint Middle()
    {
        var corners = _mission.Boundaries.SelectMany(b => b.Value).ToList();
        if (corners.Count > 0)
            return new GroundPoint((corners.Min(c => c.x) + corners.Max(c => c.x)) / 2f, (corners.Min(c => c.y) + corners.Max(c => c.y)) / 2f);

        _mission.Scene.GetBoundingBox(out var min, out var max);
        return new GroundPoint((min.x + max.x) / 2f, (min.y + max.y) / 2f);
    }

    public float? StandingHeightAt(GroundPoint point)
    {
        var flat = new Vec2(point.X, point.Y);
        if (!_mission.IsPositionInsideBoundaries(flat))
            return null;

        var scene = _mission.Scene;
        var height = FordsEngine.GroundAt(scene, point.X, point.Y);
        if (!FiniteFloatValidator.IsFinite(height) || height < scene.GetWaterLevel() + WaterMargin)
            return null;

        var ground = new Vec3(point.X, point.Y, height, -1f);
        return scene.GetNavigationMeshForPosition(in ground) == UIntPtr.Zero ? null : height;
    }
}
