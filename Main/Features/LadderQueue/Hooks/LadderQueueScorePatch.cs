using HarmonyLib;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.LadderQueue.Hooks;

/// <summary>
/// Patch185: <c>LadderQueueManager.GetScoreForAddingAgentToQueueIndex</c> calls itself for both empty parents of a slot and
/// keeps no result, so its cost grows exponentially with the empty rows (#1693). Inside an open search the prefix answers a
/// slot that was already scored and the postfix keeps a new score; the engine's own code still computes every score.
/// Outside a search both do nothing.
/// </summary>
[HarmonyPatch(typeof(LadderQueueManager), "GetScoreForAddingAgentToQueueIndex")]
[HarmonyPatchCategory(LadderQueueModule.PatchCategory)]
public static class LadderQueueScorePatch
{
    [HarmonyPrefix]
    public static bool Prefix(int queueIndex, ref int scoreOfQueueIndex, ref float __result, out double __state)
    {
        __state = 0d;
        var search = SlotSearchMemo.Open;
        if (search == null)
            return true;

        if (search.TryGet(queueIndex, out float score, out int scoredSlot))
        {
            __result = score;
            scoreOfQueueIndex = scoredSlot;
            return false;
        }

        __state = search.StartScoring();
        return true;
    }

    /// <summary>A zero state is a call that scored nothing: answered from the memo, or skipped by another mod's prefix.</summary>
    [HarmonyPostfix]
    public static void Postfix(int queueIndex, int scoreOfQueueIndex, float __result, double __state)
    {
        if (__state > 0d)
            SlotSearchMemo.Open?.Store(queueIndex, __result, scoreOfQueueIndex, __state);
    }
}
