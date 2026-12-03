using System;
using HarmonyLib;
using TaleWorlds.SaveSystem.Load;
using TAOM.Features.SaveLoadDiagnostics.Domain;

namespace TAOM.Features.SaveLoadDiagnostics.Hooks;

// Header-phase attribution (review 2026-07-07 MED). LoadContext.Load's header block parses
// every object/container header under TWParallel (InitialieReaders — the engine's typo) and
// then instantiates each container via raw Activator over the save-file-supplied
// ElementCount (ContainerHeaderLoadData.CreateObject — a corrupt negative count throws).
// None of these sites go through CreateLoadData/ContainerLoadData, so without this hook a
// header-phase fault reached the engine's swallow with zero interior stamps. Public types +
// methods → typeof-based [HarmonyPatch], main category.
public static class HeaderLoadData_Readers_Patch
{
    private static ISaveLoadDiagnosticsService? _service;

    public static void Initialize(ISaveLoadDiagnosticsService service) => _service = service;

    internal static void LogHeaderFault(Exception exception, object? instance, string step)
    {
        var svc = _service;
        if (svc == null) return;
        try
        {
            string detail = instance switch
            {
                ObjectHeaderLoadData o =>
                    $"kind=objectHeader step={step} id={o.Id} saveId='{o.SaveId?.GetStringId() ?? "<null>"}'",
                ContainerHeaderLoadData c =>
                    $"kind=containerHeader step={step} id={c.Id} saveId='{c.SaveId?.GetStringId() ?? "<null>"}' " +
                    $"type='{c.TypeDefinition?.Type?.FullName ?? "<unresolved>"}' containerType={c.ContainerType} elements={c.ElementCount}",
                _ => $"kind=header step={step}",
            };
            svc.LogFault(SaveLoadPhase.GraphFault, detail, exception);
        }
        catch { /* diagnostic only */ }
    }
}

[HarmonyPatch(typeof(ObjectHeaderLoadData), nameof(ObjectHeaderLoadData.InitialieReaders))]
[HarmonyPatchCategory("Patch61_SaveLoadDiagnostics")]
internal static class ObjectHeaderLoadData_InitialieReaders_Patch
{
    [HarmonyFinalizer]
    [HarmonyPriority(Priority.First)]
    public static void Finalizer(Exception? __exception, ObjectHeaderLoadData __instance)
    {
        if (__exception == null) return;
        HeaderLoadData_Readers_Patch.LogHeaderFault(__exception, __instance, nameof(ObjectHeaderLoadData.InitialieReaders));
    }
}

[HarmonyPatch(typeof(ContainerHeaderLoadData), nameof(ContainerHeaderLoadData.InitialieReaders))]
[HarmonyPatchCategory("Patch61_SaveLoadDiagnostics")]
internal static class ContainerHeaderLoadData_InitialieReaders_Patch
{
    [HarmonyFinalizer]
    [HarmonyPriority(Priority.First)]
    public static void Finalizer(Exception? __exception, ContainerHeaderLoadData __instance)
    {
        if (__exception == null) return;
        HeaderLoadData_Readers_Patch.LogHeaderFault(__exception, __instance, nameof(ContainerHeaderLoadData.InitialieReaders));
    }
}

[HarmonyPatch(typeof(ContainerHeaderLoadData), nameof(ContainerHeaderLoadData.CreateObject))]
[HarmonyPatchCategory("Patch61_SaveLoadDiagnostics")]
internal static class ContainerHeaderLoadData_CreateObject_Patch
{
    [HarmonyFinalizer]
    [HarmonyPriority(Priority.First)]
    public static void Finalizer(Exception? __exception, ContainerHeaderLoadData __instance)
    {
        if (__exception == null) return;
        HeaderLoadData_Readers_Patch.LogHeaderFault(__exception, __instance, nameof(ContainerHeaderLoadData.CreateObject));
    }
}
