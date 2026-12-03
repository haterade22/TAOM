using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TAOM.Core.Logging;

namespace TAOM.Features.GarrisonStrength.Hooks;

[HarmonyPatchCategory(GarrisonStrengthModule.PatchCategory)]
public static class GarrisonTroopsCampaignBehavior_CalculateSettlementGarrisonPartySizeLimitWithFoodAndWage_Patch
{
    private static IModLogger? _logger;
    private static float _keepFactor = KeepFactorTranspiler.EngineFactor;

    public static void Initialize(IModLogger? logger, float keepFactor)
    {
        _logger = logger;
        _keepFactor = keepFactor;
    }

    public static MethodBase TargetMethod() =>
        AccessTools.Method(typeof(GarrisonTroopsCampaignBehavior), "CalculateSettlementGarrisonPartySizeLimitWithFoodAndWage");

    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
        KeepFactorTranspiler.Swap(instructions, _keepFactor, _logger);
}
