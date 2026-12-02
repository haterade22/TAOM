using System.Collections.Generic;
using System.Linq;
using TAOM.Features.MeshProbe;

namespace TAOM.Tests.Features.SeatOfSeeing;

// The metameshes of the stand-in (#1676): the game has the names in MeshProbeCatalogue, each with a mesh count and a face count. The two lists come from the same text rules the arm file uses
// (MeshProbeTrialRules.TryNames), so the stand-in refuses what the game refuses. Each knob breaks one fact: a name the game lacks (leave it out of the catalogue), a metamesh with no mesh
// (a count of 0), entity creation refused (MeshProbeEntityLimit), the picture refused (MeshProbeRefusesPicture), an absent name the game has (put it in the catalogue).
internal sealed partial class CommandTrialWorld
{
    internal readonly Dictionary<string, (int Meshes, int Faces)> MeshProbeCatalogue = new() { ["a_mesh"] = (2, 40), ["b_mesh"] = (1, 12) };

    internal string? MeshProbePresentText = "a_mesh,b_mesh";
    internal string? MeshProbeAbsentText = "gone_mesh";

    /// <summary>The most entities the scene makes; 0 is a scene that refuses every entity.</summary>
    internal int MeshProbeEntityLimit = int.MaxValue;

    internal bool MeshProbeRefusesPicture;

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
            MeshProbeTrialRules.TryNames(MeshProbePresentText, MeshProbeAbsentText, out var names);
            return names;
        }
    }

    public string? MeshProbeProblem => MeshProbeTrialRules.TryNames(MeshProbePresentText, MeshProbeAbsentText, out _);

    public MeshProbeReading MeshProbeLook(string name)
    {
        if (!InMissionTick)
            MeshProbeLookOutsideTheMissionTick++;
        MeshProbeLooked.Add(name);
        return MeshProbeCatalogue.TryGetValue(name, out var found) ? new MeshProbeReading(name, true, found.Meshes, found.Faces) : new MeshProbeReading(name, false, 0, 0);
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
