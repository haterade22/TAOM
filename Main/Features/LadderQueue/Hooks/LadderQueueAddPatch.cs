using HarmonyLib;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.LadderQueue.Hooks;

/// <summary>
/// Patch185: opens a <see cref="SlotSearchMemo"/> for one <c>LadderQueueManager.AddAgentToQueue</c> call, whose loop scores
/// every slot of the last row. The finalizer closes it on a throw as well, so no score outlives its search. Runs on worker
/// threads (<c>OnTickParallel</c>).
/// </summary>
[HarmonyPatch(typeof(LadderQueueManager), "AddAgentToQueue")]
[HarmonyPatchCategory(LadderQueueModule.PatchCategory)]
public static class LadderQueueAddPatch
{
    private static SlotSearchReport? _report;

    internal static void Initialize(SlotSearchReport? report) => _report = report;

    [HarmonyPrefix]
    public static void Prefix(out bool __state)
    {
        SlotSearchMemo.BeginSearch();
        __state = true;
    }

    [HarmonyFinalizer]
    public static void Finalizer(bool __state)
    {
        if (!__state)
            return;

        var search = SlotSearchMemo.EndSearch();
        if (search != null)
            _report?.Note(search.EngineCalls, search.SlotsScored);
    }
}
