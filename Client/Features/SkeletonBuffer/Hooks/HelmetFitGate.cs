using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Core.Diagnostics;
using TAOM.Core.Logging;

namespace TAOM.Features.SkeletonBuffer.Hooks;

/// <summary>
/// Static replacement for <c>MetaMesh.UseHeadBoneFaceGenScaling</c> inside
/// <c>MissionScreen.IMissionListener.OnEquipItemsFromSpawnEquipment</c> (#1728). Asks <see cref="HelmetFitBudget"/>
/// whether this soldier's helmet stays within the 2,100-mesh cap; any exception falls back to the engine call.
/// </summary>
public static class HelmetFitGate
{
    private static class EngineCounter
    {
        internal static readonly Func<MetaMesh, int> CountNearestLod = CountNearestLodMeshes;
    }

    public static void ApplyHelmetScaling(
        MetaMesh multiMesh,
        Skeleton skeleton,
        sbyte headLookDirectionBoneIndex,
        MatrixFrame frame,
        Agent agent)
    {
        var fit = true;
        var budget = SkeletonBufferPatchContext.Budget;
        if (budget != null && budget.Enabled && agent != null)
        {
            try
            {
                fit = ShouldFit(
                    budget,
                    agent.Index,
                    agent.Character != null && agent.IsHero,
                    agent.IsMainAgent,
                    agent.IsPlayerControlled,
                    HeadItemId(agent),
                    multiMesh,
                    EngineCounter.CountNearestLod);
            }
            catch (Exception ex)
            {
                Outcomes.Swallowed("SkeletonBuffer", "HelmetFitGate", ex);
                fit = true;
            }
        }

        if (fit)
            multiMesh.UseHeadBoneFaceGenScaling(skeleton, headLookDirectionBoneIndex, frame);
    }

    internal static bool ShouldFit<TState>(
        HelmetFitBudget? budget,
        int agentIndex,
        bool isHero,
        bool isMainAgent,
        bool isPlayerControlled,
        string? itemId,
        TState state,
        Func<TState, int> countMeshes)
    {
        if (budget == null || !budget.Enabled)
            return true;

        try
        {
            var alwaysFit = isHero || isMainAgent || isPlayerControlled;
            return budget.TryFit(agentIndex, alwaysFit, itemId, state, countMeshes);
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("SkeletonBuffer", "HelmetFitGate", ex);
            return true;
        }
    }

    private static string? HeadItemId(Agent agent)
    {
        var equipment = agent.SpawnEquipment;
        if (equipment == null)
            return null;
        var head = equipment[EquipmentIndex.Head];
        return head.IsEmpty ? null : head.Item?.StringId;
    }

    internal static int CountNearestLodMeshes(MetaMesh multiMesh)
    {
        var total = multiMesh.MeshCount;
        var lod0 = 0;
        for (var i = 0; i < total; i++)
        {
            if ((multiMesh.GetLodMaskForMeshAtIndex(i) & 1) != 0)
                lod0++;
        }
        return lod0 > 0 ? lod0 : 1;
    }
}

/// <summary>
/// IL rewrite for <see cref="Patch191_HelmetFitBudget"/>: replaces the single call to
/// <c>MetaMesh.UseHeadBoneFaceGenScaling</c> with <c>ldarg.1</c> (the <c>Agent</c>) followed by
/// <see cref="HelmetFitGate.ApplyHelmetScaling"/>, or leaves the stream untouched and logs once.
/// </summary>
public static class HelmetFitTranspiler
{
    private static readonly MethodInfo? TargetCall = AccessTools.Method(
        typeof(MetaMesh),
        nameof(MetaMesh.UseHeadBoneFaceGenScaling),
        new[] { typeof(Skeleton), typeof(sbyte), typeof(MatrixFrame) });

    private static readonly MethodInfo? ReplacementCall = AccessTools.Method(
        typeof(HelmetFitGate),
        nameof(HelmetFitGate.ApplyHelmetScaling),
        new[] { typeof(MetaMesh), typeof(Skeleton), typeof(sbyte), typeof(MatrixFrame), typeof(Agent) });

    public static IEnumerable<CodeInstruction> GateHelmetScaling(IEnumerable<CodeInstruction> instructions, IModLogger? logger)
    {
        var list = instructions.ToList();
        var sites = TargetCall == null || ReplacementCall == null
            ? new List<int>()
            : Enumerable.Range(0, list.Count).Where(i => IsScalingCall(list[i])).ToList();
        if (sites.Count != 1)
        {
            logger?.LogWarning($"[SkeletonBuffer] expected exactly one MetaMesh.UseHeadBoneFaceGenScaling call in MissionScreen.OnEquipItemsFromSpawnEquipment, found {sites.Count}; helmet fit budget is off");
            SelfDisables.Report(SkeletonBufferModule.PatchCategory, $"found {sites.Count} MetaMesh.UseHeadBoneFaceGenScaling calls in MissionScreen.OnEquipItemsFromSpawnEquipment, expected 1");
            return list;
        }

        var siteIndex = sites[0];
        var site = list[siteIndex];
        var loadAgent = new CodeInstruction(OpCodes.Ldarg_1);
        loadAgent.labels.AddRange(site.labels);
        site.labels.Clear();
        loadAgent.blocks.AddRange(site.blocks);
        site.blocks.Clear();
        site.opcode = OpCodes.Call;
        site.operand = ReplacementCall;
        list.Insert(siteIndex, loadAgent);
        return list;
    }

    private static bool IsScalingCall(CodeInstruction ci) =>
        (ci.opcode == OpCodes.Call || ci.opcode == OpCodes.Callvirt) && ci.operand is MethodInfo mi && mi == TargetCall;
}
