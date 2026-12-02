using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem.Siege;
using TAOM.Core.Logging;

namespace TAOM.Features.SiegeClock.Hooks;

[HarmonyPatchCategory(SiegeClockModule.PatchCategory)]
public static class BesiegerCamp_StartingAssaultOnBesiegedSettlementIsLogical_Patch
{
    private static IModLogger? _logger;

    public static void Initialize(IModLogger logger) => _logger = logger;

    public static MethodBase TargetMethod() =>
        AccessTools.Method(typeof(BesiegerCamp), "StartingAssaultOnBesiegedSettlementIsLogical");

    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
        AssaultClockTranspiler.SwapClockStart(instructions, _logger);
}
