using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using TaleWorlds.Library;
using TAOM.Core.Diagnostics;
using TAOM.Core.Logging;

namespace TAOM.Features.GarrisonStrength.Hooks;

internal static class KeepFactorTranspiler
{
    internal const string CheckId = "taom.garrison-strength.keep-patch";
    internal const float EngineFactor = 1.5f;

    internal static List<CodeInstruction> Swap(IEnumerable<CodeInstruction> instructions, float keepFactor, IModLogger? logger)
    {
        var list = new List<CodeInstruction>(instructions);
        int site = -1;
        int count = 0;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].opcode != OpCodes.Ldc_R4 || list[i].operand is not EngineFactor)
                continue;
            site = i;
            count++;
        }

        if (count != 1)
            return Bail(list, logger, $"expected 1 ldc.r4 1.5, found {count}");
        if (!IsRoundedAfter(list, site))
            return Bail(list, logger, "no MathF.Round after the 1.5");

        list[site].operand = keepFactor;
        string facts = FormattableString.Invariant($"site={site} factor={keepFactor:0.###}");
        logger?.LogDebug($"[GarrisonStrength] {GarrisonStrengthModule.PatchCategory}: keep factor swapped, {facts}");
        Outcomes.Pass(CheckId, "", facts);
        return list;
    }

    private static bool IsRoundedAfter(List<CodeInstruction> list, int site)
    {
        for (int i = site + 1; i < list.Count; i++)
        {
            if (list[i].operand is MethodInfo mi && mi.DeclaringType == typeof(MathF) && mi.Name == nameof(MathF.Round))
                return true;
        }
        return false;
    }

    private static List<CodeInstruction> Bail(List<CodeInstruction> list, IModLogger? logger, string reason)
    {
        logger?.LogWarning($"[GarrisonStrength] {GarrisonStrengthModule.PatchCategory}: keep factor not patched, lords keep the engine's garrison level: {reason}");
        SelfDisables.Report(GarrisonStrengthModule.PatchCategory, reason);
        Outcomes.Fail(CheckId, reason, "reason=" + reason);
        return list;
    }
}
