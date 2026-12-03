using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem.Siege;
using TAOM.Core.Logging;
using TAOM.Dependencies.Foundation;

namespace TAOM.Features.SiegeClock.Hooks;

[HarmonyPatch]
[HarmonyPatchCategory(SiegeClockModule.CoopPatchCategory)]
public static class CoopSiegeAssaultReadiness_Evaluate_Patch
{
    private const string TargetTypeName = "GameInterface.Services.SiegeEvents.AiSiegeAssaultReadiness";
    private const string TargetMethodName = "Evaluate";
    private static IModLogger? _logger;

    public static void Initialize(IModLogger logger) => _logger = logger;

    [HarmonyPrepare]
    public static bool Prepare()
    {
        if (TargetMethod() != null)
            return true;
        if (CoopPresence.IsActive)
            _logger?.LogWarning($"[SiegeClock] {SiegeClockModule.CoopPatchCategory} not applied: '{TargetTypeName}.{TargetMethodName}' was not found. The siege clock and the storm caution are off in co-op.");
        return false;
    }

    [HarmonyTargetMethod]
    public static MethodBase? TargetMethod() =>
        ReflectionUtils.FindTypeAcrossLoadedAssemblies(TargetTypeName)?.GetMethod(
            TargetMethodName, BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(BesiegerCamp) }, null);

    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
        AssaultClockTranspiler.SwapCoopClockStart(instructions, _logger);
}
