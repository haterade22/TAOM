using HarmonyLib;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TAOM.Core.Logging;

namespace TAOM.Features.SiegeClock.Hooks;

[HarmonyPatch(typeof(SettlementHelper), nameof(SettlementHelper.IsGarrisonStarving))]
[HarmonyPatchCategory(SiegeClockModule.PatchCategory)]
public static class SettlementHelper_IsGarrisonStarving_Patch
{
    internal const string RationedId = "taom.siege-clock.ration-starving";
    private static readonly OutcomeCounter Rationed = Outcomes.Counter(RationedId);
    private static SiegeClockService? _service;

    public static void Initialize(SiegeClockService service) => _service = service;

    [HarmonyPostfix]
    public static void Postfix(Settlement settlement, ref bool __result)
    {
        if (__result || _service == null || !_service.RationActive)
            return;
        var town = settlement?.Town;
        if (town == null || !town.IsTown || !town.IsUnderSiege || !settlement!.IsStarving)
            return;
        __result = _service.IsStarvingOnRation(town.FoodChange,
            TownRationFacts.From(town, Campaign.Current.Models.SettlementFoodModel.NumberOfProsperityToEatOneFood));
        if (__result)
            Rationed.Pass();
    }
}
