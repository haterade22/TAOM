using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Client.Features.SeatOfSeeing;

/// <summary>The glide of the view to a point a company card asked for: a smoothstep from the pose it started at to the goal pose.</summary>
internal static class SeatFlyTo
{
    /// <summary>The glide takes this long; the entry blend takes <see cref="SeatCameraMath.EntryBlendSeconds"/>.</summary>
    internal const float Seconds = 0.5f;

    /// <summary>The pose <paramref name="elapsed"/> seconds into the glide.</summary>
    internal static SeatPose Step(SeatPose from, SeatPose goal, float elapsed) =>
        SeatCameraMath.Blend(from, goal, Seconds > 0f ? elapsed / Seconds : 1f);
}
