using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.SkeletonBuffer;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

internal partial interface ICommandTrialHost
{
    /// <summary>Reads the live human soldiers of both sides and summarizes front-row and whole-field geometry. Call after the in-mission-tick marker.</summary>
    HelmetsField ReadHelmetsField();

    /// <summary>Whether the mission's helmet fit budget is actually enabled.</summary>
    bool HelmetFitBudgetEnabled { get; }

    /// <summary>Whether the Battle Freeze Sampler (<c>EnableMissionTickStallSampler</c>) is enabled.</summary>
    bool StallSamplerEnabled { get; }

    /// <summary>Moves and holds the seated Seat camera at <paramref name="pose"/> on the next frame; false while not seated or when invalid.</summary>
    bool PlaceCamera(SeatPose pose);

    /// <summary>Pauses the battle as the Escape menu does (engine pause and an active-state disable request held in a field).</summary>
    void HelmetsPauseBattle();

    /// <summary>Idempotently undoes <see cref="HelmetsPauseBattle"/> when held.</summary>
    void HelmetsUnpauseBattle();
}
