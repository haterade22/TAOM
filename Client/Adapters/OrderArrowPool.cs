using System.Collections.Generic;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Client.Adapters;

/// <summary>
/// A pool of ground arrows, built as <see cref="OrderFlagPool"/> builds its flags: an empty entity in the scene, not affected by the season,
/// holding a copy of the <c>order_arrow_a</c> metamesh that vanilla builds its width arrows from (v1.5.7 OrderFlag.cs:118-126), turned about
/// up as vanilla turns it, tinted by kind, and hidden until it is placed. Each arrow lies on the ground the scene probe finds; the probe runs
/// again only for an arrow that moved more than <see cref="ProbeMoveMetres"/> since its last probe.
/// </summary>
internal sealed class OrderArrowPool
{
    /// <summary>Walk and queued arrows: the order flag green.</summary>
    internal const uint GreenColor = 0xFF39FF14;

    /// <summary>Arrows toward an enemy company.</summary>
    internal const uint RedColor = 0xFFFF3B30;

    /// <summary>Turn added to the leg heading so the mesh points along the leg: set from the first in-game look (check 2).</summary>
    internal const float TurnOffset = 0f;

    /// <summary>Scale of the arrow mesh, set from the first in-game look (check 2).</summary>
    internal const float Scale = 1f;

    private const float ProbeMoveMetres = 0.5f;
    private const float ProbeLift = 1.5f;

    private readonly Mission _mission;
    private readonly List<Slot> _pool = new();
    private int _shown;

    internal OrderArrowPool(Mission mission) => _mission = mission;

    /// <summary>How many arrows are shown now.</summary>
    internal int Shown => _shown;

    /// <summary>Shows one arrow at each mark and hides the rest.</summary>
    internal void Show(IReadOnlyList<ArrowMark> marks)
    {
        for (var i = 0; i < marks.Count; i++)
        {
            var slot = SlotAt(i);
            var mark = marks[i];
            var color = mark.Kind == LegKind.Attack ? RedColor : GreenColor;
            if (slot.Color != color)
            {
                slot.Entity.SetFactorColor(color);
                slot.Color = color;
            }

            var z = GroundAt(slot, mark);
            var rotation = Mat3.Identity;
            rotation.RotateAboutUp(mark.Heading + TurnOffset);
            rotation.ApplyScaleLocal(Scale);
            var frame = new MatrixFrame(rotation, new Vec3(mark.X, mark.Y, z));
            slot.Entity.SetFrame(ref frame);
            slot.Entity.SetVisibilityExcludeParents(visible: true);
        }

        for (var i = marks.Count; i < _shown; i++)
            _pool[i].Entity.SetVisibilityExcludeParents(visible: false);
        _shown = marks.Count;
    }

    internal void Hide() => Show(System.Array.Empty<ArrowMark>());

    /// <summary>Forgets the entities with no native call: the scene goes with the mission.</summary>
    internal void Drop()
    {
        _pool.Clear();
        _shown = 0;
    }

    private float GroundAt(Slot slot, ArrowMark mark)
    {
        var dx = mark.X - slot.ProbedX;
        var dy = mark.Y - slot.ProbedY;
        if (slot.Probed && dx * dx + dy * dy <= ProbeMoveMetres * ProbeMoveMetres)
            return slot.GroundZ;
        slot.GroundZ = Probe(mark);
        slot.ProbedX = mark.X;
        slot.ProbedY = mark.Y;
        slot.Probed = true;
        return slot.GroundZ;
    }

    private float Probe(ArrowMark mark)
    {
        var scene = _mission.Scene;
        if (scene == null)
            return mark.Z;
        var terrain = scene.GetTerrainHeight(new Vec2(mark.X, mark.Y), true);
        var from = MarshalRouteRules.IsFinite(terrain) && terrain > mark.Z ? terrain : mark.Z;
        var probed = scene.GetGroundHeightAtPosition(new Vec3(mark.X, mark.Y, from + ProbeLift, -1f), BodyFlags.CommonCollisionExcludeFlags);
        return MarshalRouteRules.IsFinite(probed) && probed != 0f ? probed : from;
    }

    private Slot SlotAt(int index)
    {
        while (_pool.Count <= index)
        {
            var entity = GameEntity.CreateEmpty(_mission.Scene);
            entity.EntityFlags |= EntityFlags.NotAffectedBySeason;
            entity.AddComponent(MetaMesh.GetCopy("order_arrow_a"));
            entity.SetVisibilityExcludeParents(visible: false);
            _pool.Add(new Slot(entity));
        }

        return _pool[index];
    }

    private sealed class Slot
    {
        internal Slot(GameEntity entity) => Entity = entity;

        internal GameEntity Entity { get; }

        internal uint Color { get; set; }

        internal bool Probed { get; set; }

        internal float ProbedX { get; set; }

        internal float ProbedY { get; set; }

        internal float GroundZ { get; set; }
    }
}
