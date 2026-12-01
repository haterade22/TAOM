using System;
using System.Collections.Generic;
using HarmonyLib;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Core.Logging;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Features.MarshalsWord.Hooks;

/// <summary>
/// Patch141 (docs/features/marshals-word.md, build-spec 6.1): keep the array. A prefix on the private static
/// <c>OrderController.SimulateNewOrderWithPositionAndDirectionAux</c>, the one place both the order preview and the commit
/// (<c>MoveToLineSegment</c>) go through. While Marshal's Word is live and the setting holds, a vertical layout of two or more of the
/// player's companies given a click (Keep the Array), or of one company in a shaped arrangement given a drag (Keep the Shape), is laid out by
/// <see cref="MarshalArrayLayout"/>, and the method returns the same outputs, so vanilla's commit code still runs. A drag of two or more
/// companies is left to vanilla (side by side); the postfix reports it. Any other call returns true at once. A throw latches the takeover off
/// and lets vanilla run.
/// </summary>
[HarmonyPatch(typeof(OrderController), "SimulateNewOrderWithPositionAndDirectionAux")]
[HarmonyPatchCategory(MarshalsWordModule.PatchCategory)]
public static class MarshalArrayPatch
{
    private static readonly OutcomeCounter Preview = Outcomes.Counter(MarshalChecks.PreviewCounterId);

    [HarmonyPrefix]
    public static bool Prefix(ref IEnumerable<Formation> formations, Dictionary<Formation, Formation> simulationFormations,
        WorldPosition formationLineBegin, WorldPosition formationLineEnd, bool isSimulatingAgentFrames,
        out List<WorldPosition> simulationAgentFrames, bool isSimulatingFormationChanges,
        out List<(Formation, int, float, WorldPosition, Vec2)> simulationFormationChanges, out bool isLineShort, bool isFormationLayoutVertical)
    {
        simulationAgentFrames = null!;
        simulationFormationChanges = null!;
        isLineShort = false;
        MarshalArrayLayout.ClearDragState();
        if (!MarshalHooks.IsLive || !isFormationLayoutVertical || (!MarshalHooks.KeepArray && !MarshalHooks.KeepShape))
            return true;

        try
        {
            var took = MarshalArrayLayout.TryTakeOver(formations, simulationFormations, formationLineBegin, formationLineEnd,
                isSimulatingAgentFrames, out var frames, isSimulatingFormationChanges, out var changes, out var lineIsShort);
            if (!took)
            {
                var dragOrder = MarshalArrayLayout.DragOrder;
                MarshalArrayLayout.DragOrder = null;
                if (dragOrder != null)
                    formations = dragOrder;
                return true;
            }

            simulationAgentFrames = frames!;
            simulationFormationChanges = changes!;
            isLineShort = lineIsShort;
            if (isSimulatingFormationChanges)
                MarshalArrayLayout.AfterCommit(changes!, lineIsShort);
            else
                Preview.Pass();
            return false;
        }
        catch (Exception exception)
        {
            MarshalArrayLayout.ClearDragState();
            Outcomes.Swallowed("MarshalsWord", "MarshalArrayPatch.Prefix", exception);
            MarshalHooks.LatchArrayOff(exception);
            return true;
        }
    }

    /// <summary>Runs after vanilla laid out a drag the prefix left to it: reports the commit and asks for the march. Reads the outputs only.</summary>
    [HarmonyPostfix]
    public static void Postfix(bool isSimulatingFormationChanges, List<(Formation, int, float, WorldPosition, Vec2)> simulationFormationChanges)
    {
        try
        {
            MarshalArrayLayout.AfterVanillaDrag(isSimulatingFormationChanges, simulationFormationChanges);
        }
        catch (Exception exception)
        {
            Outcomes.Swallowed("MarshalsWord", "MarshalArrayPatch.Postfix", exception);
            MarshalHooks.LatchArrayOff(exception);
        }
    }
}
