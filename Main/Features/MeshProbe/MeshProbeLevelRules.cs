using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TAOM.Features.MeshProbe;

/// <summary>What one mesh of a metamesh says: its lod mask as the engine holds it after the load (bit k set: drawn at level k), its faces, and whether its material is missing or the engine's default one.</summary>
internal readonly record struct MeshProbeMeshFact(uint LodMask, long Faces, bool DefaultMaterial);

/// <summary>One authored level of a metamesh: its number, the meshes that were made for it, their faces, and how many of those meshes have no material or the default one.</summary>
internal readonly record struct MeshProbeLevel(int Level, int Meshes, long Faces, int DefaultMaterials);

/// <summary>The box of a metamesh in its own frame, in metres. A default box is no measurement.</summary>
internal readonly record struct MeshProbeBox(float MinX, float MinY, float MinZ, float MaxX, float MaxY, float MaxZ)
{
    internal float Width => MaxX - MinX;

    internal float Depth => MaxY - MinY;

    internal float Height => MaxZ - MinZ;

    internal float Largest => Math.Max(Width, Math.Max(Depth, Height));
}

/// <summary>The view of the camera in radians, across and up.</summary>
internal readonly record struct MeshProbeFov(float Horizontal, float Vertical);

/// <summary>How many authored levels of each metamesh to show, and how many authored levels each must have at least. The default value asks for neither.</summary>
internal readonly record struct MeshProbeLevelAsk(int Levels, int MinLevels)
{
    internal bool Active => Levels > 0 || MinLevels > 0;
}

/// <summary>One copy of a metamesh: which name, the authored level it shows (its lod bias), the scale, its slot in metres to the right of the middle and above it, and the centre of the box in the model's own frame.</summary>
internal readonly record struct MeshProbeCopy(int NameIndex, int Level, float Scale, float Right, float Up, float CentreX, float CentreY, float CentreZ);

/// <summary>Where the copies stand: the copies, and the metres from the camera to the middle of the picture.</summary>
internal sealed record MeshProbeLayout(IReadOnlyList<MeshProbeCopy> Copies, float DistanceMetres);

/// <summary>
/// The level part of the mesh_probe step (#1676). A copy shows one authored level k: it is a metamesh with its lod bias set to k, on an entity whose enforced maximum level is 0. The draw function (RVA 0x29DB40, v1.5.7) adds the bias to the entity's level,
/// which the enforced maximum (RVA 0x328E50 takes the smaller of the two) holds at 0 at any distance and any Environment Detail, limits the sum to the levels the metamesh has, and draws the meshes whose mask holds that bit.
/// The package loader (RVA 0x2AB0C0) gives each mesh one mask bit, its authored level, and then fills holes upward (RVA 0x2A0D60), so the lowest set bit of a mask is the authored level.
/// </summary>
internal static class MeshProbeLevelRules
{
    /// <summary>Levels the engine knows: its own lookup limits a level to 0 to 7.</summary>
    internal const int MaxLevels = 8;

    /// <summary>Metres of the largest side of each copy. Map icon models are 0.5 m to 60 m wide, so each copy is scaled to this.</summary>
    internal const float TargetSideMetres = 2f;

    /// <summary>Metres of free space between two copies of a row, and between two rows.</summary>
    internal const float GapMetres = 0.5f;

    /// <summary>The share of the view that a row may fill: the row's distance is this much more than the least that holds it.</summary>
    internal const float FitMargin = 1.1f;

    internal const float FallbackHorizontalFov = 1.13f;

    internal const float FallbackVerticalFov = 0.7f;

    private const float LeastFov = 0.2f;

    private const float GreatestFov = 3f;

    private const float LeastSideMetres = 0.0001f;

    private const uint AllLevelBits = (1u << MaxLevels) - 1u;

    /// <summary>
    /// The asked counts of the arm file, or null with <see cref="MeshProbeTrialRules.BadLevels"/> when a text is no whole number from 0 to <see cref="MaxLevels"/>.
    /// A missing or empty text is 0, the step as it was.
    /// </summary>
    internal static string? TryLevels(string? levels, string? minLevels, out MeshProbeLevelAsk ask)
    {
        ask = default;
        if (!TryWhole(levels, out var copies) || !TryWhole(minLevels, out var least))
            return MeshProbeTrialRules.BadLevels;
        ask = new MeshProbeLevelAsk(copies, least);
        return null;
    }

    /// <summary>
    /// The authored levels, lowest first: each mesh belongs to the level of the lowest bit of its mask below <see cref="MaxLevels"/> (the bits above it were put there by the fill), and a mesh with no such bit belongs to none.
    /// Faces are summed as long, so a metamesh of any size cannot overflow.
    /// </summary>
    internal static IReadOnlyList<MeshProbeLevel> LevelsOf(IReadOnlyList<MeshProbeMeshFact> meshes)
    {
        var authored = meshes.Where(mesh => (mesh.LodMask & AllLevelBits) != 0).Select(mesh => (Level: LowestLevel(mesh.LodMask), Mesh: mesh)).ToList();
        return authored.Select(pair => pair.Level).Distinct().OrderBy(level => level)
            .Select(level => LevelAt(authored.Where(pair => pair.Level == level).Select(pair => pair.Mesh).ToList(), level)).ToList();
    }

    /// <summary>The scale that makes the largest side <see cref="TargetSideMetres"/>; false when the box is no measurement (a side that is not finite, or no size).</summary>
    internal static bool TryScale(MeshProbeBox box, out float scale)
    {
        scale = 1f;
        var sides = new[] { box.MinX, box.MinY, box.MinZ, box.MaxX, box.MaxY, box.MaxZ, box.Width, box.Depth, box.Height };
        if (sides.Any(side => float.IsNaN(side) || float.IsInfinity(side)) || box.Width < 0f || box.Depth < 0f || box.Height < 0f || !(box.Largest > LeastSideMetres))
            return false;
        scale = TargetSideMetres / box.Largest;
        return true;
    }

    /// <summary>How many copies a name gets: one for each authored level, never more than asked, and one at least.</summary>
    internal static int CopiesFor(MeshProbeReading reading, int asked) => Math.Min(asked, Math.Max(1, reading.LevelCount));

    /// <summary>How many entities a run of the step puts in the scene: a copy for each shown level when levels are asked, otherwise one for each name.</summary>
    internal static int ExpectedEntities(IReadOnlyList<MeshProbeReading> present, MeshProbeLevelAsk ask) =>
        ask.Levels > 0 ? present.Where(reading => reading.Found).Sum(reading => CopiesFor(reading, ask.Levels)) : present.Count;

    /// <summary>
    /// The copies of the found names, in rows one above the other (the first name on top), each row centred and its copies a scaled width plus <see cref="GapMetres"/> apart, in the order of their authored levels. The camera stands far enough away
    /// that the widest row and the tallest stack fit the view, never nearer than <see cref="MeshProbeTrialRules.DistanceMetres"/>, and half the largest scaled depth farther, so the front of a copy stays inside the view.
    /// A view that is no angle in range is the fallback view.
    /// </summary>
    internal static MeshProbeLayout Layout(IReadOnlyList<MeshProbeReading> found, int asked, MeshProbeFov fov)
    {
        var sizes = found.Select(reading => SizeOf(reading.Box)).ToList();
        var counts = found.Select(reading => CopiesFor(reading, asked)).ToList();
        var rowPitch = (sizes.Count == 0 ? 0f : sizes.Max(size => size.Height)) + GapMetres;
        var copies = new List<MeshProbeCopy>();
        for (var name = 0; name < found.Count; name++)
        {
            var pitch = sizes[name].Width + GapMetres;
            var up = ((found.Count - 1) / 2f - name) * rowPitch;
            var centre = Centre(found[name].Box);
            var shown = ShownLevels(found[name], asked);
            for (var copy = 0; copy < counts[name]; copy++)
                copies.Add(new MeshProbeCopy(name, shown[copy], sizes[name].Scale, (copy - (counts[name] - 1) / 2f) * pitch, up, centre.X, centre.Y, centre.Z));
        }

        var rowWidth = found.Count == 0 ? 0f : Enumerable.Range(0, found.Count).Max(name => (counts[name] - 1) * (sizes[name].Width + GapMetres) + sizes[name].Width);
        var stackHeight = found.Count == 0 ? 0f : (found.Count - 1) * rowPitch + sizes.Max(size => size.Height);
        var depth = found.Count == 0 ? 0f : sizes.Max(size => size.Depth);
        var distance = Math.Max(MeshProbeTrialRules.DistanceMetres, Math.Max(Fit(rowWidth, fov.Horizontal, FallbackHorizontalFov), Fit(stackHeight, fov.Vertical, FallbackVerticalFov)));
        return new MeshProbeLayout(copies, distance + depth / 2f);
    }

    /// <summary>
    /// The level words of the step's line, with a space in front of each word, or nothing when the ask is not active: the authored levels of each found name, their meshes, faces and default materials, and with copies asked the scale of each name and the
    /// levels that were left out because fewer were asked than the name has (<c>not_shown</c>).
    /// </summary>
    internal static string LevelWords(MeshProbeLevelAsk ask, IReadOnlyList<MeshProbeReading> present)
    {
        if (!ask.Active)
            return "";
        var found = present.Where(reading => reading.Found).ToList();
        var words = " levels=" + Words(found, reading => Slashes(reading, level => level.Level))
            + " level_meshes=" + Words(found, reading => Slashes(reading, level => level.Meshes))
            + " level_faces=" + Words(found, reading => Slashes(reading, level => Math.Min(level.Faces, int.MaxValue)))
            + " default_materials=" + Words(found, reading => Slashes(reading, level => level.DefaultMaterials));
        if (ask.Levels > 0)
        {
            words += " scale=" + Words(found, reading => TryScale(reading.Box, out var scale) ? scale.ToString("0.####", CultureInfo.InvariantCulture) : "unmeasured");
            words += " not_shown=" + Words(found.Where(reading => reading.LevelCount > ask.Levels).ToList(), reading => string.Join("/", (reading.Levels ?? Array.Empty<MeshProbeLevel>()).Skip(ask.Levels).Select(level => Whole(level.Level))));
        }

        return words;
    }

    /// <summary>
    /// Whether the authored levels are wrong: fewer than the minimum, none at all, no mesh at level 0 (the engine draws nothing near the camera then), or a level whose meshes have no face.
    /// A reading that holds no levels was not asked for them, and passes unless a minimum was asked.
    /// </summary>
    internal static bool LevelsWrong(MeshProbeReading reading, MeshProbeLevelAsk ask) =>
        (ask.MinLevels > 0 && reading.LevelCount < ask.MinLevels)
        || (reading.Levels is { } levels && (levels.Count == 0 || levels[0].Level != 0 || levels.Any(level => level.Faces == 0)));

    /// <summary>Whether a mesh of the reading has no material or the default one, at any level, and the name is not one that is allowed to use it.</summary>
    internal static bool DefaultMaterialUsed(MeshProbeReading reading, IReadOnlyList<string>? allowDefault) =>
        reading.Levels is { } levels && levels.Any(level => level.DefaultMaterials > 0)
        && !(allowDefault ?? Array.Empty<string>()).Contains(reading.Name, StringComparer.OrdinalIgnoreCase);

    private static IReadOnlyList<int> ShownLevels(MeshProbeReading reading, int asked)
    {
        var shown = (reading.Levels ?? Array.Empty<MeshProbeLevel>()).Take(asked).Select(level => level.Level).ToList();
        return shown.Count == 0 ? new[] { 0 } : shown;
    }

    private static int LowestLevel(uint mask)
    {
        var level = 0;
        while ((mask & (1u << level)) == 0)
            level++;
        return level;
    }

    private static MeshProbeLevel LevelAt(IReadOnlyList<MeshProbeMeshFact> meshes, int level) =>
        new(level, meshes.Count, meshes.Sum(mesh => mesh.Faces), meshes.Count(mesh => mesh.DefaultMaterial));

    private static (float Scale, float Width, float Height, float Depth) SizeOf(MeshProbeBox box) =>
        TryScale(box, out var scale) ? (scale, scale * box.Width, scale * box.Height, scale * box.Depth) : (1f, TargetSideMetres, TargetSideMetres, TargetSideMetres);

    private static (float X, float Y, float Z) Centre(MeshProbeBox box) =>
        TryScale(box, out _) ? (box.MinX + box.Width / 2f, box.MinY + box.Depth / 2f, box.MinZ + box.Height / 2f) : (0f, 0f, 0f);

    private static float Fit(float extent, float fov, float fallback)
    {
        var angle = fov > LeastFov && fov < GreatestFov ? fov : fallback;
        return extent / 2f / (float)Math.Tan(angle / 2f) * FitMargin;
    }

    private static bool TryWhole(string? text, out int value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text))
            return true;
        return int.TryParse(text!.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value) && value <= MaxLevels;
    }

    private static string Words(IReadOnlyList<MeshProbeReading> found, Func<MeshProbeReading, string> word)
    {
        var text = string.Join(",", found.Select(reading => reading.Name + ":" + word(reading)));
        return text.Length == 0 ? "none" : text;
    }

    private static string Slashes(MeshProbeReading reading, Func<MeshProbeLevel, long> pick)
    {
        var text = string.Join("/", (reading.Levels ?? Array.Empty<MeshProbeLevel>()).Select(level => pick(level).ToString(CultureInfo.InvariantCulture)));
        return text.Length == 0 ? "none" : text;
    }

    private static string Whole(int value) => value.ToString(CultureInfo.InvariantCulture);
}
