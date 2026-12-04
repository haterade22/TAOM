using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TAOM.Adapters;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Client.Features.BoardIsSet;

internal enum TileLook
{
    Move,
    FarMove,
    MoveRing,
    FarMoveRing,
    Target,
    Selected,
    Friend,
    FriendDone,
    Enemy,
    Stone,
    StoneOwn,
    StoneEnemy,
    Deploy,
    Way,
    Threat,
    Watched,
    Wood,
    Stony,
    Grass,
    Marsh,
    Barren,
}

/// <summary>
/// The hexes on the ground: thin outlines of the whole board, drawn once, and filled hexes in a colour that are made the first time they are needed and then only shown and hidden. The
/// colours sit in the vertices. The material draws with the scene and tests the depth, so the soldiers stand on the tiles; Realm Borders' own draws after everything and covered them
/// (run 20261203-124738).
/// </summary>
internal sealed class BoardTiles
{
    private const float Lift = 0.22f;
    private const float FillLift = 0.2f;
    private const float GroundLift = 0.17f;
    private const float FillScale = 0.9f;
    private const float RimOutside = 0.95f;
    private const float RimInside = 0.84f;
    private const float LineInside = 0.985f;
    private const uint LineColour = 0x38D8CCA8;
    private const int HexesPerPart = 8;

    private readonly Scene _scene;
    private readonly BoardGeometry _board;
    private readonly Material _material;
    private readonly bool _bothSides;
    private readonly Dictionary<(Hex, TileLook), GameEntity> _fills = new();
    private readonly HashSet<(Hex, TileLook)> _shown = new();
    private readonly HashSet<(Hex, TileLook)> _wanted = new();
    private readonly List<(Hex, TileLook)> _gone = new();
    private GameEntity? _lines;
    private bool _linesShown = true;

    private BoardTiles(Scene scene, BoardGeometry board, Material material)
    {
        _scene = scene;
        _board = board;
        _material = material;
        _bothSides = BorderRenderAdapter.NeedsSecondWinding(material.Flags);
    }

    /// <summary>Draws the outlines; null when the game has no material for it, and then the match is played without tiles.</summary>
    public static BoardTiles? Create(Scene scene, BoardGeometry board, BoardGrid grid)
    {
        var material = GroundMaterials().Select(m => m.Material).FirstOrDefault();
        if (material == null)
            return null;

        var tiles = new BoardTiles(scene, board, material);
        tiles.DrawLines(grid);
        return tiles;
    }

    /// <summary>
    /// The materials that can draw a flat colour on the ground, the best first. Each is a copy that blends, writes no depth, casts no shadow and draws in the scene's own pass.
    /// </summary>
    internal static IEnumerable<(string Name, Material Material)> GroundMaterials()
    {
        foreach (var name in new[] { "vertex_color_blend_after_postfx_mat", "vertex_color_mat", "vertex_color_lighting" })
        {
            var source = Material.GetFromResource(name);
            if (source == null)
                continue;

            var copy = source.CreateCopy();
            copy.Flags = (copy.Flags | MaterialFlags.NoModifyDepthBuffer | MaterialFlags.DontCastShadow) & ~(MaterialFlags.AlwaysDepthTest | MaterialFlags.NoDepthTest);
            copy.SetAlphaBlendMode(Material.MBAlphaBlendMode.Modulate);
            yield return (name, copy);
        }
    }

    /// <summary>Starts a new picture: every fill not asked for again before <see cref="Show"/> goes away.</summary>
    public void Clear() => _wanted.Clear();

    public void Fill(Hex hex, TileLook look) => _wanted.Add((hex, look));

    public void Show()
    {
        _gone.Clear();
        foreach (var key in _shown)
            if (!_wanted.Contains(key))
                _gone.Add(key);
        foreach (var key in _gone)
        {
            _shown.Remove(key);
            _fills[key].SetVisibilityExcludeParents(false);
        }

        foreach (var key in _wanted)
        {
            if (!_shown.Add(key))
                continue;

            if (!_fills.TryGetValue(key, out var entity))
                _fills[key] = entity = Entity(IsRim(key.Item2) ? RimMesh(key.Item1, ColourOf(key.Item2))
                    : FillMesh(key.Item1, ColourOf(key.Item2), IsGround(key.Item2) ? GroundLift : FillLift));
            entity.SetVisibilityExcludeParents(true);
        }
    }

    public void ShowLines(bool visible)
    {
        if (_linesShown == visible)
            return;

        _linesShown = visible;
        _lines?.SetVisibilityExcludeParents(visible);
    }

    /// <summary>A hex someone stands on or fights for shows a rim, so that nothing lies over the soldiers; a hex to walk to is filled.</summary>
    private static bool IsRim(TileLook look) => look is not (TileLook.Move or TileLook.FarMove or TileLook.Deploy or TileLook.Way or TileLook.Threat or TileLook.Watched) && !IsGround(look);

    private static bool IsGround(TileLook look) => look is TileLook.Wood or TileLook.Stony or TileLook.Grass or TileLook.Marsh or TileLook.Barren;

    private static uint ColourOf(TileLook look) => look switch
    {
        TileLook.Move => 0x3850B0F0,
        TileLook.FarMove => 0x38F0C050,
        TileLook.MoveRing => 0xC050B0F0,
        TileLook.FarMoveRing => 0xC0F0C050,
        TileLook.Target => 0xF0FF4020,
        TileLook.Selected => 0xF0FFE860,
        TileLook.Friend => 0xD03888E0,
        TileLook.FriendDone => 0x603F5F78,
        TileLook.Enemy => 0xD0C83830,
        TileLook.Stone => 0x90F0E8D0,
        TileLook.Way => 0x70FFE890,
        TileLook.Wood => 0x40305C28,
        TileLook.Stony => 0x48A8ACB4,
        TileLook.Grass => 0x40D0C038,
        TileLook.Marsh => 0x50284048,
        TileLook.Barren => 0x48C08848,
        TileLook.Watched => 0x58F09030,
        TileLook.Threat => 0x38E05038,
        TileLook.StoneOwn => 0xA070B4E8,
        TileLook.StoneEnemy => 0xA0E07060,
        _ => 0x2250B070,
    };

    private void DrawLines(BoardGrid grid)
    {
        Mesh? whole = null;
        Mesh? part = null;
        var handle = UIntPtr.Zero;
        var inPart = 0;

        // Small parts joined: the engine closes the whole mesh again after each triangle (#1702).
        void EndPart()
        {
            if (part == null)
                return;

            part.UnlockEditDataWrite(handle);
            if (whole == null)
                whole = part;
            else
                whole.AddMesh(part, MatrixFrame.Identity);
            part = null;
            inPart = 0;
        }

        for (var i = 0; i < grid.Count; i++)
        {
            var hex = grid.HexAt(i);
            if (grid.IsBlocked(hex))
                continue;

            if (part == null)
            {
                part = Mesh.CreateMesh(true);
                part.SetMaterial(_material);
                handle = part.LockEditDataWrite();
            }

            for (var corner = 0; corner < Hex.Directions; corner++)
            {
                var a = At(_board.CornerOf(hex, corner, 1f), Lift);
                var b = At(_board.CornerOf(hex, corner + 1, 1f), Lift);
                var c = At(_board.CornerOf(hex, corner + 1, LineInside), Lift);
                var d = At(_board.CornerOf(hex, corner, LineInside), Lift);
                Triangle(part, a, b, c, LineColour, handle);
                Triangle(part, a, c, d, LineColour, handle);
            }

            if (++inPart >= HexesPerPart)
                EndPart();
        }

        EndPart();
        if (whole == null)
            return;

        whole.ComputeNormals();
        whole.RecomputeBoundingBox();
        _lines = Entity(whole);
        _lines.SetVisibilityExcludeParents(true);
    }

    private Mesh RimMesh(Hex hex, uint colour) => HexMesh((mesh, handle) =>
    {
        for (var corner = 0; corner < Hex.Directions; corner++)
        {
            var a = At(_board.CornerOf(hex, corner, RimOutside), FillLift);
            var b = At(_board.CornerOf(hex, corner + 1, RimOutside), FillLift);
            var c = At(_board.CornerOf(hex, corner + 1, RimInside), FillLift);
            var d = At(_board.CornerOf(hex, corner, RimInside), FillLift);
            Triangle(mesh, a, b, c, colour, handle);
            Triangle(mesh, a, c, d, colour, handle);
        }
    });

    private Mesh FillMesh(Hex hex, uint colour, float lift) => HexMesh((mesh, handle) =>
    {
        var centre = At(_board.CentreOf(hex), lift);
        for (var corner = 0; corner < Hex.Directions; corner++)
        {
            var a = At(_board.CornerOf(hex, corner, FillScale), lift);
            var b = At(_board.CornerOf(hex, corner + 1, FillScale), lift);
            var c = At(_board.CornerOf(hex, corner, FillScale / 2f), lift);
            var d = At(_board.CornerOf(hex, corner + 1, FillScale / 2f), lift);
            Triangle(mesh, c, a, b, colour, handle);
            Triangle(mesh, c, b, d, colour, handle);
            Triangle(mesh, centre, c, d, colour, handle);
        }
    });

    private Mesh HexMesh(Action<Mesh, UIntPtr> draw)
    {
        var mesh = Mesh.CreateMesh(true);
        mesh.SetMaterial(_material);
        var handle = mesh.LockEditDataWrite();
        try
        {
            draw(mesh, handle);
        }
        finally
        {
            mesh.UnlockEditDataWrite(handle);
        }

        mesh.ComputeNormals();
        mesh.RecomputeBoundingBox();
        return mesh;
    }

    private GameEntity Entity(Mesh mesh)
    {
        var entity = GameEntity.CreateEmpty(_scene, false, true, true);
        var frame = MatrixFrame.Identity;
        entity.SetGlobalFrame(in frame);
        entity.AddMesh(mesh);
        return entity;
    }

    private Vec3 At(GroundPoint point, float lift) => new(point.X, point.Y, FordsEngine.GroundAt(_scene, point.X, point.Y) + lift, -1f);

    private void Triangle(Mesh mesh, Vec3 a, Vec3 b, Vec3 c, uint colour, UIntPtr handle)
    {
        var uv = Vec2.Zero;
        mesh.AddTriangleWithVertexColors(a, b, c, uv, uv, uv, colour, colour, colour, handle);
        if (_bothSides)
            mesh.AddTriangleWithVertexColors(c, b, a, uv, uv, uv, colour, colour, colour, handle);
    }
}
