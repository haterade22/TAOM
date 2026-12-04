using System;
using System.Collections.Generic;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TAOM.Adapters;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>
/// What stands on the board: the standing stones, rocks on blocked hexes, and on each special hex the plants, stones or bones of its ground, at the corners and lower than a soldier, so that nothing hides him.
/// All are meshes the game has, scaled by their own size. None has a body, so no soldier stumbles over one; the rules keep the squads off the rocks. A mesh the game does not have is left out, and the rules still hold.
/// </summary>
internal sealed class BoardProps
{
    private const float StoneTall = 2.9f;
    private const float StoneCorner = 0.72f;
    private const float RockTall = 1.7f;
    private const float BrushTall = 1.5f;
    private const float LogLong = 2.3f;
    private const float PuddleWide = 2.6f;

    private static readonly string[] Stones = { "taom_arnor_obelisk" };
    private static readonly string[] Rocks = { "rock_001", "nord_small_rock_12", "nord_small_rock_06" };
    private static readonly string[] Brush = { "shrub_d", "shrub_b", "shrub_a" };
    private static readonly string[] Ferns = { "flora_fern_a", "flora_fern_b", "flora_green_h" };
    private static readonly string[] Logs = { "log_pine_j", "log_pine_m", "log_pine_a" };
    private static readonly string[] Pebbles = { "nord_small_rock_06", "nord_small_rock_08", "nord_small_rock_12", "nord_small_rock_07" };
    private static readonly string[] Flowers = { "flora_green_f", "papaver", "flora_green_g", "artemis_a", "valley_plant_b" };
    private static readonly string[] Reeds = { "flora_reed_a", "flora_typha_a", "flora_reed_e", "flora_juncus_a", "flora_reed_f" };
    private static readonly string[] Puddles = { "puddles_a", "puddles_b", "puddles_c" };
    private static readonly string[] Bones = { "desert_bones_a", "desert_cow_skull", "desert_bones_c", "desert_bones_b" };
    private static readonly string[] DryPlants = { "flora_dry_plant_a", "flora_dry_plant_d", "flora_dry_plant_h", "flora_dry_plant_e" };

    private readonly Scene _scene;
    private readonly BoardGeometry _board;
    private readonly HashSet<string> _missing = new();

    private BoardProps(Scene scene, BoardGeometry board)
    {
        _scene = scene;
        _board = board;
    }

    /// <summary>Raises everything once; gives the names of the meshes the game does not have.</summary>
    public static IReadOnlyCollection<string> Raise(Scene scene, BoardGeometry board, BoardMatch match)
    {
        var props = new BoardProps(scene, board);
        foreach (var stone in match.Stones)
            props.Stand(Stones, 0, board.CornerOf(stone, 0, StoneCorner), StoneTall, board.Axis + stone.Row * 0.7f);
        for (var i = 0; i < match.Grid.Count; i++)
            props.Dress(match.Grid.HexAt(i), match.Grid.KindAt(match.Grid.HexAt(i)));
        return props._missing;
    }

    private void Dress(Hex hex, HexKind kind)
    {
        var seed = hex.Column * 7 + hex.Row * 13;
        switch (kind)
        {
            case HexKind.Blocked:
                Stand(Rocks, seed, _board.CentreOf(hex), RockTall, seed * 1.3f);
                for (var n = 0; n < 3; n++)
                    Stand(Rocks, seed + n + 1, _board.CornerOf(hex, (seed + 2 * n) % Hex.Directions, 0.55f), RockTall * (0.45f + 0.12f * n), seed + n * 2.1f);
                break;
            case HexKind.Wood:
                Around(Brush, hex, seed, 6, BrushTall);
                Around(Ferns, hex, seed + 4, 2, 0.7f);
                LayLogs(hex, seed);
                break;
            case HexKind.Stony:
                Around(Pebbles, hex, seed, 5, 0.45f);
                break;
            case HexKind.Grass:
                Around(Flowers, hex, seed, 6, 0.6f);
                break;
            case HexKind.Marsh:
                Stand(Puddles, seed, _board.CentreOf(hex), 0f, seed * 1.1f);
                Around(Reeds, hex, seed, 5, 1.1f);
                break;
            case HexKind.Barren:
                Around(Bones, hex, seed, 2, 0.35f);
                Around(DryPlants, hex, seed + 2, 3, 0.6f);
                break;
        }
    }

    /// <summary>Things at the corners of a hex, one corner after the other; the places of the soldiers stay free.</summary>
    private void Around(IReadOnlyList<string> names, Hex hex, int seed, int count, float tall)
    {
        for (var n = 0; n < count; n++)
            Stand(names, seed + n, _board.CornerOf(hex, (seed + n) % Hex.Directions, 0.78f), tall * (0.8f + 0.1f * (n % 4)), seed + n * 1.7f);
    }

    private void LayLogs(Hex hex, int seed)
    {
        for (var n = 0; n < Hex.Directions; n += 3)
        {
            var side = (seed + n) % Hex.Directions;
            var centre = _board.CentreOf(hex);
            var beside = _board.CentreOf(hex.Neighbour(side));
            Lay(Logs, seed + n, new GroundPoint(centre.X + (beside.X - centre.X) * 0.4f, centre.Y + (beside.Y - centre.Y) * 0.4f), LogLong, _board.AngleOf(side));
        }
    }

    /// <summary>Stands a thing up as tall as asked; one that is asked to be 0 tall is a flat thing and gets the width of a puddle.</summary>
    private void Stand(IReadOnlyList<string> names, int choice, GroundPoint at, float tall, float turn)
    {
        if (Find(names, choice) is not { } found)
            return;

        var rotation = Mat3.Identity;
        rotation.RotateAboutUp(turn);
        var flat = tall <= 0f || found.Box.max.z - found.Box.min.z < 0.01f;
        var scale = flat ? PuddleWide / Math.Max(found.Box.max.x - found.Box.min.x, found.Box.max.y - found.Box.min.y) : tall / (found.Box.max.z - found.Box.min.z);
        rotation.ApplyScaleLocal(scale);
        Put(found.Mesh, rotation, at, -found.Box.min.z * scale + (flat ? 0.04f : -0.1f));
    }

    /// <summary>Lays a long thing down across a direction, whatever axis its mesh is long on.</summary>
    private void Lay(IReadOnlyList<string> names, int choice, GroundPoint at, float length, float across)
    {
        if (Find(names, choice) is not { } found)
            return;

        var size = found.Box.max - found.Box.min;
        var rotation = Mat3.Identity;
        rotation.RotateAboutUp(across + (size.x >= size.y && size.x >= size.z ? (float)Math.PI / 2f : 0f));
        var stands = size.z > size.x && size.z > size.y;
        if (stands)
            rotation.RotateAboutSide((float)Math.PI / 2f);
        var scale = length / Math.Max(size.x, Math.Max(size.y, size.z));
        rotation.ApplyScaleLocal(scale);
        Put(found.Mesh, rotation, at, (stands ? size.y / 2f : -found.Box.min.z) * scale - 0.05f);
    }

    private (MetaMesh Mesh, BoundingBox Box)? Find(IReadOnlyList<string> names, int choice)
    {
        for (var i = 0; i < names.Count; i++)
        {
            var name = names[(Math.Abs(choice) + i) % names.Count];
            if (_missing.Contains(name))
                continue;

            var mesh = MetaMesh.GetCopy(name, false, true);
            var box = mesh?.GetBoundingBox() ?? default;
            if (mesh != null && Math.Max(box.max.x - box.min.x, box.max.z - box.min.z) > 0.01f)
                return (mesh, box);

            _missing.Add(name);
        }

        return null;
    }

    private void Put(MetaMesh mesh, Mat3 rotation, GroundPoint at, float lift)
    {
        var frame = new MatrixFrame(rotation, new Vec3(at.X, at.Y, FordsEngine.GroundAt(_scene, at.X, at.Y) + lift));
        var entity = GameEntity.CreateEmpty(_scene, false, true, true);
        entity.AddMultiMesh(mesh);
        entity.SetGlobalFrame(in frame);
        entity.SetVisibilityExcludeParents(true);
    }
}
