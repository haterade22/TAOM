using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.SaveSystem.Load;
using TAOM.Core.Logging;
using TAOM.Features.SaveLoadDiagnostics.Domain;

namespace TAOM.Features.SaveLoadDiagnostics.Hooks;

// The money hook for CONTAINER data — dictionaries and lists, which is where TAOM's
// growing SyncData surfaces live (_taom_heroRaceMap, _taom_specialResources, the career
// dicts). LoadContext.Load fills containers inline under TWParallel (NOT via
// CreateLoadData), so the object-side hook never sees these faults. InitializeReaders is
// included: it runs per container BEFORE the fill methods and its raw dictionary-indexer
// entry lookups are the FIRST throw site for a truncated/corrupted container chunk
// (review 2026-07-07 HIGH). ContainerLoadData is an INTERNAL type → TargetMethods() +
// reflection; the header property is cached once. Own category so drift here can't kill
// any other hook (Harmony aborts a category on the first failing class).
public static class ContainerLoadData_Fill_Patch
{
    private static ISaveLoadDiagnosticsService? _service;
    private static IModLogger? _logger;
    private static PropertyInfo? _headerProperty;
    private static bool _typeMissingLogged;
    private static bool _headerChecked;

    public static void Initialize(ISaveLoadDiagnosticsService service, IModLogger logger)
    {
        _service = service;
        _logger = logger;
    }

    // Exposed internal for SaveLoadDiagnosticsBindingTests.
    internal static Type? ResolveContainerLoadDataType() =>
        AccessTools.TypeByName("TaleWorlds.SaveSystem.Load.ContainerLoadData");

    internal static readonly string[] PatchedMethodNames = { "InitializeReaders", "FillCreatedObject", "Read", "FillObject" };

    internal static IEnumerable<MethodBase> TargetFor(string name)
    {
        var type = ResolveContainerLoadDataType();
        if (type == null)
        {
            // Patch57 precedent: name the missing binding before Harmony's generic error.
            if (!_typeMissingLogged)
            {
                _typeMissingLogged = true;
                _logger?.LogWarning("[SaveLoad] ContainerLoadData type not found — container GraphFault hooks not applied (engine drift?)");
            }
            yield break;
        }
        if (!_headerChecked)
        {
            _headerChecked = true;
            _headerProperty = AccessTools.Property(type, "ContainerHeaderLoadData");
            if (_headerProperty == null)
                _logger?.LogWarning("[SaveLoad] ContainerLoadData.ContainerHeaderLoadData property not found — container GraphFault stamps will lack saveId/type attribution");
        }
        yield return AccessTools.Method(type, name);
    }

    // Harmony throws on a class with no target and the category stops there: a class whose one method is gone steps aside, so the others still apply.
    internal static bool HasTarget(string name)
    {
        var type = ResolveContainerLoadDataType();
        if (type == null || AccessTools.Method(type, name) != null) return true;
        _logger?.LogWarning($"[SaveLoad] ContainerLoadData.{name} not found — that container fault site is uninstrumented (engine drift?)");
        return false;
    }

    // Void + Priority.First: observe before any swallowing finalizer; true rethrow.
    internal static void LogContainerFault(Exception exception, object instance, string step)
    {
        var svc = _service;
        if (svc == null) return;
        try
        {
            var header = _headerProperty?.GetValue(instance) as ContainerHeaderLoadData;
            svc.LogFault(SaveLoadPhase.GraphFault,
                $"kind=container step={step} saveId='{header?.SaveId?.GetStringId() ?? "<null>"}' " +
                $"type='{header?.TypeDefinition?.Type?.FullName ?? "<unresolved>"}' elements={header?.ElementCount ?? -1}",
                exception);
        }
        catch { /* diagnostic only */ }
    }
}

[HarmonyPatchCategory("Patch61_SaveLoadDiagnostics_ContainerFill")]
internal static class ContainerLoadData_InitializeReaders_Patch
{
    [HarmonyPrepare]
    public static bool Prepare() => ContainerLoadData_Fill_Patch.HasTarget("InitializeReaders");

    [HarmonyTargetMethods]
    public static IEnumerable<MethodBase> TargetMethods() => ContainerLoadData_Fill_Patch.TargetFor("InitializeReaders");

    [HarmonyFinalizer]
    [HarmonyPriority(Priority.First)]
    public static void Finalizer(Exception? __exception, object __instance)
    {
        if (__exception == null) return;
        ContainerLoadData_Fill_Patch.LogContainerFault(__exception, __instance, "InitializeReaders");
    }
}

[HarmonyPatchCategory("Patch61_SaveLoadDiagnostics_ContainerFill")]
internal static class ContainerLoadData_FillCreatedObject_Patch
{
    [HarmonyPrepare]
    public static bool Prepare() => ContainerLoadData_Fill_Patch.HasTarget("FillCreatedObject");

    [HarmonyTargetMethods]
    public static IEnumerable<MethodBase> TargetMethods() => ContainerLoadData_Fill_Patch.TargetFor("FillCreatedObject");

    [HarmonyFinalizer]
    [HarmonyPriority(Priority.First)]
    public static void Finalizer(Exception? __exception, object __instance)
    {
        if (__exception == null) return;
        ContainerLoadData_Fill_Patch.LogContainerFault(__exception, __instance, "FillCreatedObject");
    }
}

[HarmonyPatchCategory("Patch61_SaveLoadDiagnostics_ContainerFill")]
internal static class ContainerLoadData_Read_Patch
{
    [HarmonyPrepare]
    public static bool Prepare() => ContainerLoadData_Fill_Patch.HasTarget("Read");

    [HarmonyTargetMethods]
    public static IEnumerable<MethodBase> TargetMethods() => ContainerLoadData_Fill_Patch.TargetFor("Read");

    [HarmonyFinalizer]
    [HarmonyPriority(Priority.First)]
    public static void Finalizer(Exception? __exception, object __instance)
    {
        if (__exception == null) return;
        ContainerLoadData_Fill_Patch.LogContainerFault(__exception, __instance, "Read");
    }
}

[HarmonyPatchCategory("Patch61_SaveLoadDiagnostics_ContainerFill")]
internal static class ContainerLoadData_FillObject_Patch
{
    [HarmonyPrepare]
    public static bool Prepare() => ContainerLoadData_Fill_Patch.HasTarget("FillObject");

    [HarmonyTargetMethods]
    public static IEnumerable<MethodBase> TargetMethods() => ContainerLoadData_Fill_Patch.TargetFor("FillObject");

    [HarmonyFinalizer]
    [HarmonyPriority(Priority.First)]
    public static void Finalizer(Exception? __exception, object __instance)
    {
        if (__exception == null) return;
        ContainerLoadData_Fill_Patch.LogContainerFault(__exception, __instance, "FillObject");
    }
}
