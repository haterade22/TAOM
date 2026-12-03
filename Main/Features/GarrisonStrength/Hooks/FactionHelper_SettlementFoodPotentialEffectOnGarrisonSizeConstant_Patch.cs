using System;
using HarmonyLib;
using Helpers;
using TaleWorlds.CampaignSystem.Settlements;
using TAOM.Core.Logging;

namespace TAOM.Features.GarrisonStrength.Hooks;

[HarmonyPatch(typeof(FactionHelper), nameof(FactionHelper.SettlementFoodPotentialEffectOnGarrisonSizeConstant))]
[HarmonyPatchCategory(GarrisonStrengthModule.PatchCategory)]
public static class FactionHelper_SettlementFoodPotentialEffectOnGarrisonSizeConstant_Patch
{
    internal const string AppliedId = "taom.garrison-strength.weight-applied";
    private static readonly OutcomeCounter Applied = Outcomes.Counter(AppliedId);
    private static GarrisonWeights? _weights;

    internal static void Initialize(GarrisonWeights? weights) => _weights = weights;

    [HarmonyPostfix]
    public static void Postfix(Settlement settlement, ref float __result)
    {
        var weights = _weights;
        if (weights == null)
            return;
        try
        {
            __result = weights.Scale(settlement, __result);
            Applied.Pass();
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("GarrisonStrength", "FactionHelper_SettlementFoodPotentialEffectOnGarrisonSizeConstant_Patch.Postfix", ex);
        }
    }
}
