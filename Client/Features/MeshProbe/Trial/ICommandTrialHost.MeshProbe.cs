using System.Collections.Generic;
using TAOM.Features.MeshProbe;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

internal partial interface ICommandTrialHost
{
    /// <summary>The metamesh names the arm file gives the mesh_probe step (#1676), or null when they are not armed or not good: <see cref="MeshProbeProblem"/> says why.</summary>
    MeshProbeNames? MeshProbeList { get; }

    /// <summary>Why <see cref="MeshProbeList"/> is null (a reason of <c>MeshProbeTrialRules</c>); null when the names are armed.</summary>
    string? MeshProbeProblem { get; }

    /// <summary>Asks the engine for the metamesh by name, with no error popup when it is absent: whether it exists, its mesh count and its face count. It draws nothing and writes nothing.</summary>
    MeshProbeReading MeshProbeLook(string name);

    /// <summary>
    /// Puts each named metamesh that exists on an entity of its own, in a row 2 m apart, 5 m in front of the kept soldier (toward the camera) or of the camera, facing the camera. Returns how many entities it made.
    /// A scene write: call it after the in-mission-tick marker. Entities of an earlier call are removed first.
    /// </summary>
    int MeshProbePlace(IReadOnlyList<string> names);

    /// <summary>Removes every entity <see cref="MeshProbePlace"/> made and returns how many it removed. A scene write: call it after the in-mission-tick marker.</summary>
    int MeshProbeRemove();

    /// <summary>Saves a picture of the screen into the run folder; false when the folder refused it. The engine writes the file at the end of the frame, so a step takes it from the screen tick and waits before it removes anything.</summary>
    bool MeshProbePicture(string fileName);
}
