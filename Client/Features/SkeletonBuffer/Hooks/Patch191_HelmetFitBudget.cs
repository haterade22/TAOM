using System.Collections.Generic;
using HarmonyLib;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.Screens;

namespace TAOM.Features.SkeletonBuffer.Hooks;

/// <summary>Patch191 (#1728): transpiler on <c>MissionScreen.IMissionListener.OnEquipItemsFromSpawnEquipment</c> gating helmet facegen scaling through the budget.</summary>
[HarmonyPatch(typeof(MissionScreen), "TaleWorlds.MountAndBlade.IMissionListener.OnEquipItemsFromSpawnEquipment", new[] { typeof(Agent), typeof(Agent.CreationType) })]
[HarmonyPatchCategory(SkeletonBufferModule.PatchCategory)]
public static class Patch191_HelmetFitBudget
{
    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        => HelmetFitTranspiler.GateHelmetScaling(instructions, SkeletonBufferPatchContext.Logger);
}
