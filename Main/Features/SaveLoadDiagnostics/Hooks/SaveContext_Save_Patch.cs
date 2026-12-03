using System;
using System.Diagnostics;
using HarmonyLib;
using TaleWorlds.SaveSystem;
using TaleWorlds.SaveSystem.Save;
using TAOM.Core.Logging;
using TAOM.Features.BattleLoadDiagnostics;
using TAOM.Features.SaveLoadDiagnostics.Domain;

namespace TAOM.Features.SaveLoadDiagnostics.Hooks;

/// <summary>
/// The line <c>SaveSerialized</c> (#1713): how long the engine needed to turn the campaign into bytes, and how many. This part of a save
/// stops the game. The target is <c>SaveContext.Save</c> and not <c>SaveManager.Save</c>, because at its end the file writer has not
/// started, so no other thread uses the metadata.
/// </summary>
[HarmonyPatch(typeof(SaveContext), nameof(SaveContext.Save))]
[HarmonyPatchCategory(Category)]
public static class SaveContext_Save_Patch
{
    internal const string Category = "Patch61_SaveLoadDiagnostics_Serialized";

    private static ISaveLoadDiagnosticsService? _service;

    internal static void Initialize(ISaveLoadDiagnosticsService? service) => _service = service;

    [HarmonyPrefix]
    public static void Prefix(out long __state) => __state = Stopwatch.GetTimestamp();

    [HarmonyPostfix]
    public static void Postfix(SaveContext __instance, MetaData metaData, ref string errorMessage, bool __result, long __state)
    {
        if (_service == null)
            return;

        try
        {
            double ms = (Stopwatch.GetTimestamp() - __state) * 1000.0 / Stopwatch.Frequency;
            _service.LogSaveSerialized(Read(__instance.SaveData, metaData, ms, __result, errorMessage), ProcessMemoryTokens.Format());
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("SaveLoadDiagnostics", "SaveSerialized", ex);
        }
    }

    internal static SaveSerializedFacts Read(GameData? data, MetaData? metaData, double ms, bool ok, string? error)
    {
        SumBlocks(data?.ObjectData, out var objectBytes, out var nullObjects);
        SumBlocks(data?.ContainerData, out var containerBytes, out var nullContainers);
        return new SaveSerializedFacts(
            ok,
            ms,
            data?.Header?.Length ?? 0,
            objectBytes,
            containerBytes,
            data?.Strings?.Length ?? 0,
            data?.ObjectData?.Length ?? 0,
            data?.ContainerData?.Length ?? 0,
            metaData?["SavePredictedSizes"] ?? string.Empty,
            error ?? string.Empty,
            nullObjects + nullContainers);
    }

    private static void SumBlocks(byte[][]? blocks, out long bytes, out int nullBlocks)
    {
        bytes = 0;
        nullBlocks = 0;
        if (blocks == null)
            return;

        foreach (var block in blocks)
        {
            if (block == null)
                nullBlocks++;
            else
                bytes += block.Length;
        }
    }
}
