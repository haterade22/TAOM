using System;
using System.Collections.Generic;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.BoardIsSet.Hooks;

/// <summary>
/// Which of TAOM's mission behaviors may join a board match: only those that measure or report, and the guard against the engine's dead-target crash. The real-time ones
/// (creatures, stamina, race abilities, role effects, dread, strikes of heroes) act on soldiers by themselves, and on the board only the dice may (run 20261203-131425
/// showed a Bloodlust). <c>SubModule.AddTaomMissionBehaviors</c> asks in <c>AddBuiltTaomBehavior</c>, the one method that adds its own behaviors and the feature modules'.
/// </summary>
internal static class BoardMissionPolicy
{
    private static readonly HashSet<Type> Welcome = new()
    {
        typeof(MissionPerf.Hooks.MissionPerfHeartbeatBehavior),
        typeof(MissionPerf.Hooks.MissionTickProfilerBehavior),
        typeof(MissionPerf.AnimMemory.Hooks.AnimMemoryProbeMissionBehavior),
        typeof(MissionDiagnostic.Hooks.MissionDiagnosticBehavior),
        typeof(CrashReport.DevTriggers.CrashReportDevTriggerMissionBehavior),
        typeof(SkeletonBuffer.Hooks.SkeletonBufferWatchMissionBehavior),
        typeof(DeadTargetReset.Hooks.DeadTargetResetMissionBehavior),
    };

    /// <summary>True for a mission the board's launcher opened; its logic is in the list before any submodule adds to it.</summary>
    internal static bool IsBoard(Mission? mission) => mission?.GetMissionBehavior<BoardMissionLogic>() != null;

    internal static bool ShouldAdd(Type behavior, bool isBoard) => !isBoard || Welcome.Contains(behavior);
}
