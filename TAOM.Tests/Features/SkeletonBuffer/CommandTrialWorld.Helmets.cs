using System;
using System.Collections.Generic;
using TAOM.Features.FordsOfWar.Domain;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.SkeletonBuffer;

namespace TAOM.Tests.Features.SeatOfSeeing;

internal sealed partial class CommandTrialWorld
{
    internal int HelmetsAllies = 1501;
    internal int HelmetsEnemies = 1500;
    internal bool HelmetsPlaceCameraFails;
    internal bool HelmetsBudgetEnabled = true;
    internal bool HelmetsStallSamplerEnabled = true;
    internal bool HelmetsBattlePaused;
    internal int HelmetsPauseCalls;
    internal int HelmetsUnpauseCalls;
    internal int HelmetsMissionTicksWhilePaused;
    internal int HelmetsScreenshotsAtPause;
    internal int HelmetsChargeOrdersBeforeUnpause;
    internal float? HelmetsPausedAt;
    internal float? HelmetsUnpausedAt;
    internal int HelmetsFieldReadsOutsideTheMissionTick;
    internal readonly List<SeatPose> PlacedCameras = new();

    public HelmetsField ReadHelmetsField()
    {
        if (!InMissionTick)
            HelmetsFieldReadsOutsideTheMissionTick++;
        if (HelmetsAllies <= 0 || HelmetsEnemies <= 0)
            return HelmetsTrialRules.Summarize(Array.Empty<Vec3f>(), Array.Empty<Vec3f>(), HelmetsAllies, HelmetsEnemies);

        var allies = new[]
        {
            new Vec3f(60f, 110f, GroundZ), new Vec3f(140f, 110f, GroundZ),
            new Vec3f(60f, 90f, GroundZ), new Vec3f(140f, 90f, GroundZ),
        };
        var enemies = new[]
        {
            new Vec3f(60f, 250f, GroundZ), new Vec3f(140f, 250f, GroundZ),
            new Vec3f(60f, 270f, GroundZ), new Vec3f(140f, 270f, GroundZ),
        };
        return HelmetsTrialRules.Summarize(allies, enemies, HelmetsAllies, HelmetsEnemies);
    }

    public bool PlaceCamera(SeatPose pose)
    {
        if (State != SeatState.Seated || Faulted || HelmetsPlaceCameraFails)
            return false;
        PlacedCameras.Add(pose);
        View = new Vec3f(pose.X, pose.Y, pose.Z);
        return true;
    }

    public bool HelmetFitBudgetEnabled => HelmetsBudgetEnabled;

    public bool StallSamplerEnabled => HelmetsStallSamplerEnabled;

    internal float? HelmetsChargedAt => float.IsNaN(_crewChargedAt) ? null : _crewChargedAt;

    public void HelmetsPauseBattle()
    {
        HelmetsPauseCalls++;
        if (HelmetsBattlePaused)
            return;
        HelmetsBattlePaused = true;
        HelmetsPausedAt = Time;
        HelmetsScreenshotsAtPause = Screenshots.Count;
    }

    public void HelmetsUnpauseBattle()
    {
        if (!HelmetsBattlePaused)
            return;
        HelmetsBattlePaused = false;
        HelmetsUnpausedAt = Time;
        HelmetsChargeOrdersBeforeUnpause = ChargeOrders;
        HelmetsUnpauseCalls++;
    }
}
