using System;
using HarmonyLib;
using TaleWorlds.SaveSystem;
using TaleWorlds.SaveSystem.Save;
using TAOM.Core.Logging;

namespace TAOM.Features.SaveSlimming.Hooks;

/// <summary>
/// Patch190 (#1713): brackets <c>SaveManager.Save</c>, which serializes the campaign on the game thread. The prefix runs last, so nothing
/// but the engine's own code runs while the filtered links are in place. The finalizer runs first, also when the save throws; it is void,
/// so an exception goes on as before.
/// </summary>
[HarmonyPatch(typeof(SaveManager), nameof(SaveManager.Save))]
[HarmonyPatchCategory(Category)]
public static class Patch190_SaveSlimming
{
    internal const string Category = "Patch190_SaveSlimming";

    private static SaveSlimmingService? _service;
    private static IModLogger? _logger;

    internal static void Initialize(SaveSlimmingService? service, IModLogger? logger)
    {
        _service = service;
        _logger = logger;
    }

    [HarmonyPrefix]
    [HarmonyPriority(Priority.Last)]
    public static void Prefix(MetaData? metaData, string? saveName, out SlimmedSave? __state)
    {
        __state = null;
        if (_service == null)
            return;

        var name = saveName ?? string.Empty;
        var warState = _service.WarStateForSave(name);
        __state = _service.Begin(name);
        if (metaData != null)
        {
            if (_service.IsProbeSave(name))
                metaData[SaveSlimmingService.ProbeKey] = "yes";
            if (warState != null)
                metaData[SaveSlimmingService.WarStateKey] = warState;
            if (warState != null || __state != null)
                metaData[SaveSlimmingService.FilteredKey] = __state != null ? "yes" : "no";
        }
    }

    [HarmonyFinalizer]
    [HarmonyPriority(Priority.First)]
    public static void Finalizer(SlimmedSave? __state, SaveOutput? __result, Exception? __exception)
    {
        if (__state == null)
            return;

        try
        {
            _service?.End(__state, __exception == null && __result != null && __result.Errors == null);
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[SaveSlimming] the links of the campaign could not be put back; load an older save: {ex}");
        }
    }
}
