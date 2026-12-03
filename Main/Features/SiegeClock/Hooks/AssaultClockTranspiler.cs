using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Siege;
using TAOM.Core.Diagnostics;
using TAOM.Core.Logging;

namespace TAOM.Features.SiegeClock.Hooks;

internal static class AssaultClockTranspiler
{
    internal const string CheckId = "taom.siege-clock.patch";
    internal const string CoopCheckId = "taom.siege-clock.coop-patch";

    private const int SiteCount = 2;
    private const int CoopSiteCount = 1;
    private const int AssaultFactorWindow = 4;
    private const int DecayRateWindow = 8;
    private const int ElapsedWindow = 3;
    private const float AssaultFactor = 0.8f;
    private const float DecayRate = 0.02f;

    internal static List<CodeInstruction> SwapClockStart(IEnumerable<CodeInstruction> instructions, IModLogger? logger) =>
        Swap(instructions, logger, new Shape(SiegeClockModule.PatchCategory, CheckId, SiteCount, MissingEngineAnchor));

    internal static List<CodeInstruction> SwapCoopClockStart(IEnumerable<CodeInstruction> instructions, IModLogger? logger) =>
        Swap(instructions, logger, new Shape(SiegeClockModule.CoopPatchCategory, CoopCheckId, CoopSiteCount, (_, _) => null));

    private static string? MissingEngineAnchor(List<CodeInstruction> list, List<int> sites)
    {
        if (!HasFloat(list, sites[0] - AssaultFactorWindow, sites[0], AssaultFactor))
            return "no 0.8 assault factor before the first site";
        return HasFloat(list, sites[1] + 1, sites[1] + 1 + DecayRateWindow, DecayRate)
            ? null
            : "no 0.02 decay rate after the second site";
    }

    private static List<CodeInstruction> Swap(IEnumerable<CodeInstruction> instructions, IModLogger? logger, Shape shape)
    {
        var list = new List<CodeInstruction>(instructions);
        var getStart = AccessTools.PropertyGetter(typeof(SiegeEvent), nameof(SiegeEvent.SiegeStartTime));
        var getElapsed = AccessTools.PropertyGetter(typeof(CampaignTime), nameof(CampaignTime.ElapsedHoursUntilNow));
        var getAdvantage = AccessTools.Method(typeof(CombatSimulationModel), nameof(CombatSimulationModel.GetSettlementAdvantage));
        var clockStart = AccessTools.Method(typeof(AssaultClockHook), nameof(AssaultClockHook.ClockStart));
        var stormAdvantage = AccessTools.Method(typeof(AssaultClockHook), nameof(AssaultClockHook.StormAdvantage));

        if (getStart == null || getElapsed == null || getAdvantage == null || clockStart == null || stormAdvantage == null)
            return Bail(list, logger, shape, "reflection lookup failed");

        var sites = CallsTo(list, getStart);
        if (sites.Count != shape.Sites)
            return Bail(list, logger, shape, $"expected {shape.Sites} get_SiegeStartTime sites, found {sites.Count}");

        var advantages = CallsTo(list, getAdvantage);
        if (advantages.Count != 1)
            return Bail(list, logger, shape, $"expected 1 GetSettlementAdvantage call, found {advantages.Count}");

        var missing = shape.MissingAnchor(list, sites);
        if (missing != null)
            return Bail(list, logger, shape, missing);

        foreach (int site in sites)
        {
            if (!HasCall(list, site + 1, site + 1 + ElapsedWindow, getElapsed))
                return Bail(list, logger, shape, "a get_SiegeStartTime site is not followed by get_ElapsedHoursUntilNow");
        }

        foreach (int site in sites)
            SetCall(list[site], clockStart);
        SetCall(list[advantages[0]], stormAdvantage);

        logger?.LogDebug($"[SiegeClock] {shape.Category}: assault clock swapped at instructions {string.Join(", ", sites)}");
        Outcomes.Pass(shape.CheckId, "", $"sites={sites.Count} advantage={advantages.Count}");
        return list;
    }

    private static List<int> CallsTo(List<CodeInstruction> list, MethodInfo target)
    {
        var calls = new List<int>();
        for (int i = 0; i < list.Count; i++)
        {
            if (IsCallTo(list[i], target))
                calls.Add(i);
        }
        return calls;
    }

    private static void SetCall(CodeInstruction ci, MethodInfo target)
    {
        ci.opcode = OpCodes.Call;
        ci.operand = target;
    }

    private static List<CodeInstruction> Bail(List<CodeInstruction> list, IModLogger? logger, Shape shape, string reason)
    {
        logger?.LogWarning($"[SiegeClock] {shape.Category}: assault clock not patched, the original clock stays: {reason}");
        SelfDisables.Report(shape.Category, reason);
        Outcomes.Fail(shape.CheckId, reason, "reason=" + reason);
        return list;
    }

    private sealed class Shape
    {
        internal Shape(string category, string checkId, int sites, Func<List<CodeInstruction>, List<int>, string?> missingAnchor)
        {
            Category = category;
            CheckId = checkId;
            Sites = sites;
            MissingAnchor = missingAnchor;
        }

        internal string Category { get; }
        internal string CheckId { get; }
        internal int Sites { get; }
        internal Func<List<CodeInstruction>, List<int>, string?> MissingAnchor { get; }
    }

    private static bool IsCallTo(CodeInstruction ci, MethodInfo target) =>
        (ci.opcode == OpCodes.Call || ci.opcode == OpCodes.Callvirt)
        && ci.operand is MethodInfo mi
        && mi.Name == target.Name
        && mi.DeclaringType == target.DeclaringType;

    private static bool HasCall(List<CodeInstruction> list, int from, int to, MethodInfo target)
    {
        for (int i = Math.Max(from, 0); i < Math.Min(to, list.Count); i++)
        {
            if (IsCallTo(list[i], target))
                return true;
        }
        return false;
    }

    private static bool HasFloat(List<CodeInstruction> list, int from, int to, float value)
    {
        for (int i = Math.Max(from, 0); i < Math.Min(to, list.Count); i++)
        {
            if (list[i].opcode == OpCodes.Ldc_R4 && list[i].operand is float f && f == value)
                return true;
        }
        return false;
    }
}
