using System;
using System.Collections.Generic;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Adapters;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Client.Adapters;

/// <summary>
/// A pool of ground arrow pieces, one long arrow per leg. Each piece is an empty entity in the scene, not affected by the season, holding its
/// own small mesh built in code: a unit quad for a shaft stretch or a unit triangle for the head, pointing along local +y as vanilla's
/// <c>order_arrow_a</c> does (OrderFlag.cs:150-151 measures its length on y). The colour is in the vertices, on a copy of the material Realm
/// Borders draws its vertex colours with, so it does not hang on a material that reads a factor colour. Each end of a piece lies on the ground
/// the scene probe finds, and is probed again only when it moved more than <see cref="ProbeMoveMetres"/>.
/// </summary>
internal sealed class OrderArrowPool
{
    /// <summary>Walk and queued arrows: the order flag green.</summary>
    internal const uint GreenColor = 0xFF39FF14;

    /// <summary>Arrows toward an enemy company.</summary>
    internal const uint RedColor = 0xFFFF3B30;

    internal const float ShaftWidth = 1.2f;

    internal const float HeadWidth = 3.5f;

    /// <summary>Height above the probed ground, so the arrow does not sink into the terrain.</summary>
    internal const float Lift = 0.15f;

    private const float ProbeMoveMetres = 0.5f;
    private const float ProbeLift = 1.5f;

    private readonly Mission _mission;
    private readonly Shelf[] _shelves = { new(false, GreenColor), new(false, RedColor), new(true, GreenColor), new(true, RedColor) };
    private readonly int[] _used = new int[4];
    private Material? _material;
    private bool _materialTried;
    private int _shown;

    internal OrderArrowPool(Mission mission) => _mission = mission;

    /// <summary>How many pieces are shown now.</summary>
    internal int Shown => _shown;

    /// <summary>Lays each piece on the ground and hides the rest.</summary>
    internal void Show(IReadOnlyList<ArrowPiece> pieces)
    {
        Array.Clear(_used, 0, _used.Length);
        var material = pieces.Count > 0 ? ArrowMaterial() : null;
        if (material != null)
        {
            foreach (var piece in pieces)
            {
                var index = (piece.IsHead ? 2 : 0) + (piece.Kind == LegKind.Attack ? 1 : 0);
                Place(_shelves[index].SlotAt(_used[index]++, _mission.Scene, material), piece);
            }
        }

        _shown = 0;
        for (var s = 0; s < _shelves.Length; s++)
        {
            _shelves[s].HideFrom(_used[s]);
            _shown += _used[s];
        }
    }

    internal void Hide() => Show(Array.Empty<ArrowPiece>());

    /// <summary>Forgets the entities with no native call: the scene goes with the mission.</summary>
    internal void Drop()
    {
        foreach (var shelf in _shelves)
            shelf.Clear();
        _material = null;
        _materialTried = false;
        _shown = 0;
    }

    private void Place(Slot slot, ArrowPiece piece)
    {
        var fromZ = GroundAt(slot.From, piece.FromX, piece.FromY, piece.FromZ);
        var toZ = GroundAt(slot.To, piece.ToX, piece.ToY, piece.ToZ);
        Lay(slot.Entity, slot.Width, piece.FromX, piece.FromY, fromZ, piece.ToX, piece.ToY, toZ);
    }

    /// <summary>
    /// Stretches a unit piece (built along local +y, see <see cref="BuildPieceMesh"/>) from one ground point to another, <see cref="Lift"/> above
    /// them, and shows it. Shared with <see cref="RangeArcPool"/>.
    /// </summary>
    internal static void Lay(GameEntity entity, float width, float fromX, float fromY, float fromZ, float toX, float toY, float toZ)
    {
        var dx = toX - fromX;
        var dy = toY - fromY;
        var rotation = Mat3.Identity;
        rotation.RotateAboutUp(MarshalRouteRules.Yaw(dx, dy));
        rotation.f = new Vec3(dx, dy, toZ - fromZ);
        rotation.u = Vec3.CrossProduct(rotation.s, rotation.f).NormalizedCopy();
        rotation.s *= width;
        var frame = new MatrixFrame(rotation, new Vec3(fromX, fromY, fromZ + Lift));
        entity.SetFrame(ref frame);
        entity.SetVisibilityExcludeParents(visible: true);
    }

    private float GroundAt(End end, float x, float y, float z)
    {
        var dx = x - end.X;
        var dy = y - end.Y;
        if (end.Probed && dx * dx + dy * dy <= ProbeMoveMetres * ProbeMoveMetres)
            return end.GroundZ;
        end.GroundZ = ProbeGround(_mission.Scene, x, y, z);
        end.X = x;
        end.Y = y;
        end.Probed = true;
        return end.GroundZ;
    }

    /// <summary>
    /// The ground under a point: probed from 1.5 m above the higher of <paramref name="z"/> and the terrain, so a ridge cannot hide it; the
    /// higher of the two when the probe finds nothing. Shared with the range arc.
    /// </summary>
    internal static float ProbeGround(Scene? scene, float x, float y, float z)
    {
        if (scene == null)
            return z;
        var terrain = scene.GetTerrainHeight(new Vec2(x, y), true);
        var from = MarshalRouteRules.IsFinite(terrain) && terrain > z ? terrain : z;
        var probed = scene.GetGroundHeightAtPosition(new Vec3(x, y, from + ProbeLift, -1f), BodyFlags.CommonCollisionExcludeFlags);
        return MarshalRouteRules.IsFinite(probed) && probed != 0f ? probed : from;
    }

    private Material? ArrowMaterial()
    {
        if (_materialTried)
            return _material;
        _materialTried = true;
        _material = CreateGroundMaterial();
        return _material;
    }

    /// <summary>A copy of the first of Realm Borders' vertex-colour materials that exists, with its grounded flags; null when none does. Shared with the range arc.</summary>
    internal static Material? CreateGroundMaterial()
    {
        foreach (var name in BorderRenderAdapter.AutomaticMaterials)
        {
            var source = Material.GetFromResource(name);
            if (source == null)
                continue;
            var material = source.CreateCopy();
            material.Flags |= BorderRenderAdapter.BorderFlags(drawThroughTerrain: false);
            return material;
        }

        return null;
    }

    /// <summary>A unit piece, x from -0.5 to 0.5 and y from 0 to 1 on z 0, in one vertex colour: a quad, or a triangle for a head. Shared with the range arc.</summary>
    internal static Mesh BuildPieceMesh(Material material, uint color, bool head)
    {
        var mesh = Mesh.CreateMesh(true);
        mesh.SetMaterial(material);
        var both = BorderRenderAdapter.NeedsSecondWinding(material.Flags);
        var handle = mesh.LockEditDataWrite();
        try
        {
            var left = new Vec3(-0.5f, 0f, 0f);
            var right = new Vec3(0.5f, 0f, 0f);
            if (head)
            {
                Triangle(mesh, left, right, new Vec3(0f, 1f, 0f), color, both, handle);
            }
            else
            {
                var farRight = new Vec3(0.5f, 1f, 0f);
                Triangle(mesh, left, right, farRight, color, both, handle);
                Triangle(mesh, left, farRight, new Vec3(-0.5f, 1f, 0f), color, both, handle);
            }
        }
        finally
        {
            mesh.UnlockEditDataWrite(handle);
        }

        mesh.ComputeNormals();
        mesh.RecomputeBoundingBox();
        return mesh;
    }

    private static void Triangle(Mesh mesh, Vec3 a, Vec3 b, Vec3 c, uint color, bool both, UIntPtr handle)
    {
        var uv = Vec2.Zero;
        mesh.AddTriangleWithVertexColors(a, b, c, uv, uv, uv, color, color, color, handle);
        if (both)
            mesh.AddTriangleWithVertexColors(c, b, a, uv, uv, uv, color, color, color, handle);
    }

    private sealed class Shelf
    {
        private readonly bool _head;
        private readonly uint _color;
        private readonly List<Slot> _slots = new();
        private int _shown;

        internal Shelf(bool head, uint color)
        {
            _head = head;
            _color = color;
        }

        internal Slot SlotAt(int index, Scene scene, Material material)
        {
            while (_slots.Count <= index)
            {
                var entity = GameEntity.CreateEmpty(scene);
                entity.EntityFlags |= EntityFlags.NotAffectedBySeason;
                entity.AddMesh(BuildPieceMesh(material, _color, _head));
                entity.SetVisibilityExcludeParents(visible: false);
                _slots.Add(new Slot(entity, _head ? HeadWidth : ShaftWidth));
            }

            return _slots[index];
        }

        internal void HideFrom(int used)
        {
            for (var i = used; i < _shown; i++)
                _slots[i].Entity.SetVisibilityExcludeParents(visible: false);
            _shown = used;
        }

        internal void Clear()
        {
            _slots.Clear();
            _shown = 0;
        }
    }

    private sealed class Slot
    {
        internal Slot(GameEntity entity, float width)
        {
            Entity = entity;
            Width = width;
        }

        internal GameEntity Entity { get; }

        internal float Width { get; }

        internal End From { get; } = new();

        internal End To { get; } = new();
    }

    private sealed class End
    {
        internal bool Probed { get; set; }

        internal float X { get; set; }

        internal float Y { get; set; }

        internal float GroundZ { get; set; }
    }
}
