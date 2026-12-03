using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TAOM.Features.MeshProbe;

/// <summary>
/// What the engine said of one metamesh name: whether it exists, how many meshes it holds, and the faces of those meshes (a fact to report; no rule reads it). With levels asked it also holds the levels read from the lod masks and the box;
/// <see cref="Levels"/> is null when they were not read.
/// </summary>
internal readonly record struct MeshProbeReading(string Name, bool Found, int Meshes, int Faces, IReadOnlyList<MeshProbeLevel>? Levels = null, MeshProbeBox Box = default)
{
    internal int LevelCount => Levels?.Count ?? 0;
}

/// <summary>The names of the mesh_probe step: those that must be found, those that must not, and those that may use the engine's default material (<see cref="AllowDefault"/>).</summary>
internal sealed record MeshProbeNames(IReadOnlyList<string> Present, IReadOnlyList<string> Absent, IReadOnlyList<string>? AllowDefault = null);

/// <summary>
/// The name lists, the times, the pass rule and the facts text of the mesh_probe step of the command trial (#1676): it asks the engine for named metameshes,
/// puts each one that exists on an entity of its own in front of the camera, saves one picture and passes only when every named metamesh exists
/// and was put on an entity, and every name that must be absent is. Only the picture shows whether it draws. The absent names are a control, a name no package defines: the run shows that the
/// lookup can miss. A package with no cache file is not one: the engine finds it and counts its faces, and draws nothing (run 20261202-112140).
/// </summary>
internal static class MeshProbeTrialRules
{
    internal const string NoNames = "no-names";
    internal const string BadName = "bad-name";
    internal const string NameInBothLists = "name-in-both-lists";
    internal const string MeshMissing = "mesh-missing";
    internal const string AbsentNameFound = "absent-name-found";
    internal const string BadLevels = "bad-levels";
    internal const string Levels = "levels";
    internal const string Material = "material";
    internal const string Entities = "entities";
    internal const string Picture = "picture";

    /// <summary>The picture of the step. The runner turns every <c>hud_*.bmp</c> of the run folder into a PNG.</summary>
    internal const string PictureFile = "hud_mesh_probe.bmp";

    /// <summary>Real seconds between the entities and the picture, so the engine has time to stream the meshes and their textures in.</summary>
    internal const float StreamSeconds = 4f;

    /// <summary>Real seconds between the picture and the removal of the entities: the engine saves the screen at the end of the frame, not at the call.</summary>
    internal const float SettleSeconds = 1f;

    /// <summary>Metres between two entities of the row.</summary>
    internal const float RowSpacingMetres = 2f;

    /// <summary>Metres from the camera (or from the kept soldier toward the camera) to the middle of the row.</summary>
    internal const float DistanceMetres = 5f;

    /// <summary>
    /// The two lists, or null with the reason that makes the step fail. The names are the text of the arm file: comma lists of ASCII letters, digits, underscores, dots and
    /// hyphens (the arm file's own rule for an id). An empty present list is <see cref="NoNames"/>; an empty absent or allow list is fine. A name in both lists
    /// (the same name in any letter case) is <see cref="NameInBothLists"/>, so the control cannot contradict the check.
    /// </summary>
    internal static string? TryNames(string? present, string? absent, out MeshProbeNames? names, string? allowDefault = null)
    {
        names = null;
        if (string.IsNullOrWhiteSpace(present))
            return NoNames;
        var first = Split(present);
        var second = string.IsNullOrWhiteSpace(absent) ? new List<string>() : Split(absent);
        var third = string.IsNullOrWhiteSpace(allowDefault) ? new List<string>() : Split(allowDefault);
        if (first.Concat(second).Concat(third).Any(name => !IsGoodName(name)))
            return BadName;
        if (first.Any(name => second.Contains(name, StringComparer.OrdinalIgnoreCase)))
            return NameInBothLists;
        names = new MeshProbeNames(first, second, third);
        return null;
    }

    /// <summary>
    /// The reason the step fails, the first that applies, or null when it passes. A metamesh with no mesh needs no rule of its own: the engine's lookup gives null for it, so it is <see cref="MeshMissing"/> (docs/features/kitless-mesh-export.md).
    /// The level rules read only the readings that hold levels: authored levels that are wrong (<see cref="MeshProbeLevelRules.LevelsWrong"/>) are <see cref="Levels"/>, and a mesh with no material or the default one at any level is <see cref="Material"/>
    /// unless the name is in <paramref name="allowDefault"/>. With copies asked, <see cref="Entities"/> wants one entity for each copy.
    /// </summary>
    internal static string? FirstFailure(IReadOnlyList<MeshProbeReading> present, IReadOnlyList<MeshProbeReading> absent, int placed, bool pictureTaken, MeshProbeLevelAsk ask = default, IReadOnlyList<string>? allowDefault = null)
    {
        if (present.Count == 0)
            return NoNames;
        if (present.Concat(absent).Any(reading => string.IsNullOrWhiteSpace(reading.Name)))
            return BadName;
        if (present.Any(reading => !reading.Found))
            return MeshMissing;
        if (absent.Any(reading => reading.Found))
            return AbsentNameFound;
        if (present.Any(reading => MeshProbeLevelRules.LevelsWrong(reading, ask)))
            return Levels;
        if (present.Any(reading => MeshProbeLevelRules.DefaultMaterialUsed(reading, allowDefault)))
            return Material;
        if (placed != MeshProbeLevelRules.ExpectedEntities(present, ask))
            return Entities;
        return pictureTaken ? null : Picture;
    }

    /// <summary>The key=value words of the step's line.</summary>
    internal static string Facts(IReadOnlyList<MeshProbeReading> present, IReadOnlyList<MeshProbeReading> absent, int placed, string? picture)
    {
        var found = present.Where(reading => reading.Found).ToList();
        return "asked=" + Whole(present.Count)
            + " found=" + Whole(found.Count)
            + " missing=" + List(present.Where(reading => !reading.Found).Select(reading => reading.Name))
            + " meshes=" + List(found.Select(reading => reading.Name + ":" + Whole(reading.Meshes)))
            + " faces=" + List(found.Select(reading => reading.Name + ":" + Whole(reading.Faces)))
            + " placed=" + Whole(placed)
            + " picture=" + (string.IsNullOrEmpty(picture) ? "none" : picture)
            + " absent_asked=" + Whole(absent.Count)
            + " absent_found=" + List(absent.Where(reading => reading.Found).Select(reading => reading.Name));
    }

    /// <summary>The facts of a step that ran, with <c>reason=</c> in front when it failed, and the level words at the end when levels were asked.</summary>
    internal static string Line(string? failure, IReadOnlyList<MeshProbeReading> present, IReadOnlyList<MeshProbeReading> absent, int placed, string? picture, MeshProbeLevelAsk ask = default) =>
        (failure == null ? "" : "reason=" + failure + " ") + Facts(present, absent, placed, picture) + MeshProbeLevelRules.LevelWords(ask, present);

    /// <summary>Metres from a kept soldier toward the camera to the middle of the row: <see cref="DistanceMetres"/>, or half the way when the camera is nearer than twice that, so the row is never behind the camera. A distance that is no positive number gives 0.</summary>
    internal static float KeptRowMetres(float soldierToCamera) => soldierToCamera > 0f ? Math.Min(DistanceMetres, soldierToCamera / 2f) : 0f;

    /// <summary>Where each of <paramref name="count"/> entities stands along the row, in metres from its middle, <see cref="RowSpacingMetres"/> apart. A count that is no positive number gives none.</summary>
    internal static IReadOnlyList<float> RowOffsets(int count)
    {
        if (!(count > 0))
            return Array.Empty<float>();
        var middle = (count - 1) / 2f;
        return Enumerable.Range(0, count).Select(i => (i - middle) * RowSpacingMetres).ToList();
    }

    private static List<string> Split(string text) => text.Split(',').Select(name => name.Trim()).ToList();

    private static bool IsGoodName(string name) =>
        name.Length > 0 && name.All(c => c < 128 && (char.IsLetterOrDigit(c) || c == '_' || c == '.' || c == '-'));

    private static string List(IEnumerable<string> items)
    {
        var text = string.Join(",", items);
        return text.Length == 0 ? "none" : text;
    }

    private static string Whole(int value) => value.ToString(CultureInfo.InvariantCulture);
}
