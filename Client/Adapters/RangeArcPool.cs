using System.Collections.Generic;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Client.Adapters;

/// <summary>
/// A pool of short gold dashes on the ground, the range arcs of the selected ranged companies (docs/features/range-arc.md). Each dash is an empty
/// scene entity, not affected by the season, holding a unit quad in <see cref="MissileRangeRules.GoldColor"/> built as the order arrows build
/// theirs (<see cref="OrderArrowPool.BuildPieceMesh"/>, on the same vertex-colour material). The dash ends come already probed by the rules, so
/// the pool only lays them. Entities are made once and reused; the scene takes them with the mission.
/// </summary>
internal sealed class RangeArcPool
{
    /// <summary>A thin line, narrower than the arrows' 1.2 m shaft.</summary>
    internal const float DashWidth = 0.35f;

    private readonly Mission _mission;
    private readonly List<GameEntity> _slots = new();
    private Material? _material;
    private bool _materialTried;
    private int _shown;

    internal RangeArcPool(Mission mission) => _mission = mission;

    /// <summary>Lays each dash and hides the rest.</summary>
    internal void Show(IReadOnlyList<RangeDash> dashes)
    {
        var used = 0;
        var material = dashes.Count > 0 ? GroundMaterial() : null;
        var scene = _mission.Scene;
        if (material != null && scene != null)
        {
            foreach (var dash in dashes)
            {
                var entity = SlotAt(used++, scene, material);
                OrderArrowPool.Lay(entity, DashWidth, dash.From.X, dash.From.Y, dash.From.Z, dash.To.X, dash.To.Y, dash.To.Z);
            }
        }

        for (var i = used; i < _shown; i++)
            _slots[i].SetVisibilityExcludeParents(visible: false);
        _shown = used;
    }

    internal void Hide() => Show(System.Array.Empty<RangeDash>());

    /// <summary>Forgets the entities with no native call: the scene goes with the mission.</summary>
    internal void Drop()
    {
        _slots.Clear();
        _material = null;
        _materialTried = false;
        _shown = 0;
    }

    /// <summary>The ground under a point, by the arrows' own probe.</summary>
    internal float GroundZ(float x, float y, float z) => OrderArrowPool.ProbeGround(_mission.Scene, x, y, z);

    private GameEntity SlotAt(int index, Scene scene, Material material)
    {
        while (_slots.Count <= index)
        {
            var entity = GameEntity.CreateEmpty(scene);
            entity.EntityFlags |= EntityFlags.NotAffectedBySeason;
            entity.AddMesh(OrderArrowPool.BuildPieceMesh(material, MissileRangeRules.GoldColor, head: false));
            entity.SetVisibilityExcludeParents(visible: false);
            _slots.Add(entity);
        }

        return _slots[index];
    }

    private Material? GroundMaterial()
    {
        if (_materialTried)
            return _material;
        _materialTried = true;
        _material = OrderArrowPool.CreateGroundMaterial();
        return _material;
    }
}
