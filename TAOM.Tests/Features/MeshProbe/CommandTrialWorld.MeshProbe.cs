using System.Collections.Generic;
using System.Linq;
using TAOM.Features.MeshProbe;

namespace TAOM.Tests.Features.SeatOfSeeing;

// The metameshes of the stand-in (#1676): the game has the names in MeshProbeCatalogue, each with a mesh count and a face count. The two lists come from the same text rules the arm file uses
// (MeshProbeTrialRules.TryNames), so the stand-in refuses what the game refuses. Each knob breaks one fact: a name the game lacks (leave it out of the catalogue), a metamesh with no mesh
// (a count of 0), entity creation refused (MeshProbeEntityLimit), the picture refused (MeshProbeRefusesPicture), an absent name the game has (put it in the catalogue).
// The level part: MeshProbeLevelCatalogue gives the authored levels of each name (read only when the step asks), MeshProbeBox the box of every metamesh, MeshProbeFov the camera's view, and MeshProbeAllowDefaultText the names that may use the default material.
internal sealed partial class CommandTrialWorld
{
    internal readonly Dictionary<string, (int Meshes, int Faces)> MeshProbeCatalogue = new() { ["a_mesh"] = (2, 40), ["b_mesh"] = (1, 12) };

    internal string? MeshProbePresentText = "a_mesh,b_mesh";
    internal string? MeshProbeAbsentText = "gone_mesh";

    /// <summary>The most entities the scene makes; 0 is a scene that refuses every entity.</summary>
    internal int MeshProbeEntityLimit = int.MaxValue;

    internal bool MeshProbeRefusesPicture;

    internal string? MeshProbeLevelsText;
    internal string? MeshProbeMinLevelsText;
    internal string? MeshProbeAllowDefaultText;

    internal readonly Dictionary<string, MeshProbeLevel[]> MeshProbeLevelCatalogue = new()
    {
        ["a_mesh"] = new[] { new MeshProbeLevel(0, 2, 40, 0), new MeshProbeLevel(1, 2, 20, 0), new MeshProbeLevel(2, 1, 8, 0) },
        ["b_mesh"] = new[] { new MeshProbeLevel(0, 1, 12, 0), new MeshProbeLevel(1, 1, 6, 0) },
    };

    internal MeshProbeBox MeshProbeBox = new(-1f, -1f, 0f, 1f, 1f, 2f);
    internal MeshProbeFov MeshProbeFov = new(1.2f, 0.7f);
    internal readonly List<bool> MeshProbeLooksWithLevels = new();
    internal readonly List<(string Name, int Level, float Scale)> MeshProbePlacedCopies = new();
    internal MeshProbeLayout? MeshProbePlacedLayout;

    internal readonly List<string> MeshProbeLooked = new();
    internal readonly List<string> MeshProbePlacedNames = new();
    internal int MeshProbeLookOutsideTheMissionTick;
    internal int MeshProbeLive;
    internal int MeshProbeRemovals;
    internal int MeshProbeRemovedCount;
    internal float? MeshProbePlacedAt;
    internal float? MeshProbePictureAt;
    internal float? MeshProbeRemovedAt;
    internal int MeshProbeLiveAtPicture = -1;
    internal bool MeshProbePictureInMissionTick;

    public MeshProbeNames? MeshProbeList
    {
        get
        {
            MeshProbeTrialRules.TryNames(MeshProbePresentText, MeshProbeAbsentText, out var names, MeshProbeAllowDefaultText);
            return MeshProbeProblem == null ? names : null;
        }
    }

    public string? MeshProbeProblem => MeshProbeTrialRules.TryNames(MeshProbePresentText, MeshProbeAbsentText, out _, MeshProbeAllowDefaultText) ?? MeshProbeLevelRules.TryLevels(MeshProbeLevelsText, MeshProbeMinLevelsText, out _);

    public MeshProbeLevelAsk MeshProbeLevels
    {
        get
        {
            MeshProbeLevelRules.TryLevels(MeshProbeLevelsText, MeshProbeMinLevelsText, out var ask);
            return ask;
        }
    }

    public MeshProbeFov MeshProbeFieldOfView => MeshProbeFov;

    public MeshProbeReading MeshProbeLook(string name, bool withLevels)
    {
        if (!InMissionTick)
            MeshProbeLookOutsideTheMissionTick++;
        MeshProbeLooked.Add(name);
        MeshProbeLooksWithLevels.Add(withLevels);
        if (!MeshProbeCatalogue.TryGetValue(name, out var found))
            return new MeshProbeReading(name, false, 0, 0);
        if (!withLevels)
            return new MeshProbeReading(name, true, found.Meshes, found.Faces);
        return new MeshProbeReading(name, true, found.Meshes, found.Faces, MeshProbeLevelCatalogue.TryGetValue(name, out var levels) ? levels : System.Array.Empty<MeshProbeLevel>(), MeshProbeBox);
    }

    public int MeshProbePlace(IReadOnlyList<string> names)
    {
        Note("mesh-probe-place");
        MeshProbePlacedAt ??= Time;
        MeshProbePlacedNames.AddRange(names);
        MeshProbeLive = names.Count(MeshProbeCatalogue.ContainsKey);
        MeshProbeLive = System.Math.Min(MeshProbeLive, MeshProbeEntityLimit);
        return MeshProbeLive;
    }

    public int MeshProbePlaceLevels(IReadOnlyList<string> names, MeshProbeLayout layout)
    {
        Note("mesh-probe-place-levels");
        MeshProbePlacedAt ??= Time;
        MeshProbePlacedLayout = layout;
        MeshProbePlacedCopies.AddRange(layout.Copies.Select(copy => (names[copy.NameIndex], copy.Level, copy.Scale)));
        MeshProbeLive = System.Math.Min(layout.Copies.Count, MeshProbeEntityLimit);
        return MeshProbeLive;
    }

    public int MeshProbeRemove()
    {
        Note("mesh-probe-remove");
        MeshProbeRemovals++;
        MeshProbeRemovedAt ??= Time;
        MeshProbeRemovedCount += MeshProbeLive;
        var removed = MeshProbeLive;
        MeshProbeLive = 0;
        return removed;
    }

    public bool MeshProbePicture(string fileName)
    {
        if (MeshProbeRefusesPicture)
            return false;
        MeshProbePictureAt ??= Time;
        MeshProbeLiveAtPicture = MeshProbeLive;
        MeshProbePictureInMissionTick = InMissionTick;
        Screenshot(fileName);
        return true;
    }
}
