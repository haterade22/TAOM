using System.Collections.Generic;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Features.MeshProbe;

/// <summary>
/// The row of the mesh_probe step of the command trial (#1676). It is known by name and is not in the list a run with no step list arms, because it needs the
/// metamesh names of the wrapper's <c>--mesh-probe</c> flag. It runs in the trial's usual battle, so it has no armies of its own.
/// </summary>
internal static class MeshProbeTrialRows
{
    internal const string Probe = "mesh_probe";

    /// <summary>The budget covers the first mission tick, the lookups, the wait for streaming and the settle, in real seconds, with a wide margin.</summary>
    internal static readonly IReadOnlyList<SeatTrialStep> Rows = new[]
    {
        new SeatTrialStep(Probe, new[] { "enter" }, 60f),
    };
}
