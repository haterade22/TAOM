using System;
using HarmonyLib;
using TAOM.Features.MissionPerf.Hooks;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.BattleLoadDiagnostics.Hooks;

// Patch91 (#634): brackets the two ticks a frozen battle can be stuck in, so MissionTickStallWatchdog
// can photograph the stuck thread from its timer. Verified identical on v1.4.8 and v1.5.3:
// `public void Mission.TickAgentsAndTeamsImp(float dt, bool tickPaused)` (called from the [MBCallback]
// TickAgentsAndTeams on the asynchronous agent thread, or inline when the AI tick is synchronous) and
// `private void MissionState.TickMissionAux(float dt, float realDt, bool updateCamera, bool asyncAITick)`
// (main thread: the native Mission.Tick, whose callbacks include OnPreTick's WaitTickCompletion and every
// native-raised agent callback, then Mission.OnTick with every OnMissionTick). A finalizer, not a postfix,
// clears the probe: it runs when the tick throws too, so an exception can never leave a tick in flight.

[HarmonyPatch(typeof(Mission), nameof(Mission.TickAgentsAndTeamsImp), new[] { typeof(float), typeof(bool) })]
[HarmonyPatchCategory("Patch91_MissionTickStall")]
public static class Mission_TickAgentsAndTeamsImp_StallProbe_Patch
{
    // The Patch97 tick profiler reads the same bracket for agentTickMs (a static null check when it is not installed).
    [HarmonyPrefix]
    public static void Prefix() { MissionTickStallProbe.AsyncAgentTick.Enter(); MissionTickProfilerHooks.OnAgentTickEnter(); }

    [HarmonyFinalizer]
    public static void Finalizer() { MissionTickStallProbe.AsyncAgentTick.Exit(); MissionTickProfilerHooks.OnAgentTickExit(); }
}

[HarmonyPatch(typeof(MissionState), "TickMissionAux", new[] { typeof(float), typeof(float), typeof(bool), typeof(bool) })]
[HarmonyPatchCategory("Patch91_MissionTickStall")]
public static class MissionState_TickMissionAux_StallProbe_Patch
{
    private static readonly Func<bool> IsCurrentMissionContinuing = () =>
    {
        var manager = GameStateManager.Current;
        return Mission.Current?.CurrentState == Mission.State.Continuing
               && manager?.ActiveState is MissionState
               && !manager.ActiveStateDisabledByUser;
    };

    // Only a Continuing mission arms the probe. Once EndMission has run, the next frame's Mission.OnTick
    // tears the mission down inside this call (CheckMissionEnd -> EndMissionInternal), and a long exit is
    // not a frozen battle: ExitStallSampler owns that window.
    [HarmonyPrefix]
    public static void Prefix(MissionState __instance, out bool __state)
    {
        __state = __instance.CurrentMission?.CurrentState == Mission.State.Continuing;
        MissionTickStallProbe.MissionFrame.BeginFrame(__state, IsCurrentMissionContinuing);
    }

    [HarmonyFinalizer]
    public static void Finalizer(MissionState __instance, bool __state, Exception? __exception) =>
        MissionTickStallProbe.MissionFrame.EndFrame(
            __state,
            __exception != null,
            __instance.CurrentMission?.CurrentState == Mission.State.Continuing);
}
