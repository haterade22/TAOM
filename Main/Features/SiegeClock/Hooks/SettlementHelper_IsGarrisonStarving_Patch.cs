using HarmonyLib;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TAOM.Core.Logging;
using TAOM.Features.CulturalFeats;

namespace TAOM.Features.SiegeClock.Hooks;

[HarmonyPatch(typeof(SettlementHelper), nameof(SettlementHelper.IsGarrisonStarving))]
[HarmonyPatchCategory(SiegeClockModule.PatchCategory)]
public static class SettlementHelper_IsGarrisonStarving_Patch
{
    internal const string RationedId = "taom.siege-clock.ration-starving";
    private static readonly OutcomeCounter Rationed = Outcomes.Counter(RationedId);
    private static SiegeClockService? _service;
    private static HomelandStronghold? _stronghold;

    public static void Initialize(SiegeClockService service, HomelandStronghold stronghold)
    {
        _service = service;
        _stronghold = stronghold;
    }

    [HarmonyPostfix]
    public static void Postfix(Settlement settlement, ref bool __result)
    {
        if (__result || _service == null || _stronghold == null)
            return;
        var town = settlement?.Town;
        if (town == null || !town.IsUnderSiege || !settlement!.IsStarving)
            return;
        __result = _service.IsStarvingOnRation(town.FoodChange,
            TownRationFacts.From(town, Campaign.Current.Models.SettlementFoodModel.NumberOfProsperityToEatOneFood, _stronghold));
        if (__result)
            Rationed.Pass();
    }
}
