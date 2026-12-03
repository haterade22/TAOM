using System;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TAOM.Adapters;
using TAOM.Core.Logging;

namespace TAOM.Features.StuckSaveGuard.Hooks;

/// <summary>
/// Patch186 (#1695): finalizer on the internal <c>SaveHandler.SaveTick()</c>, which <c>MapState.OnTick</c> calls only
/// while a save is pending. It acts with and without an exception, because <c>MBSaveLoad.SaveGame</c> swallows one.
/// Void and first, so it sees the exception before PatchShield's finalizer, which swallows the missing-API types.
/// </summary>
[HarmonyPatch(typeof(SaveHandler), "SaveTick")]
[HarmonyPatchCategory(Category)]
public static class Patch186_StuckSave
{
    internal const string Category = "Patch186_StuckSave";

    private static StuckSaveService? _service;
    private static IModLogger? _logger;

    internal static void Initialize(StuckSaveService? service, IModLogger? logger)
    {
        _service = service;
        _logger = logger;
    }

    [HarmonyFinalizer]
    [HarmonyPriority(Priority.First)]
    public static void Finalizer(SaveHandler __instance, Exception? __exception)
    {
        if (_service == null)
            return;

        try
        {
            _service.EndIfStuck(new PendingSaveAdapter(__instance), __exception);
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[StuckSave] ending the failed save threw: {ex}");
        }
    }
}
