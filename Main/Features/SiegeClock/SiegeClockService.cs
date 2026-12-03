using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;
using TAOM.Core.Validation;

namespace TAOM.Features.SiegeClock;

public sealed class SiegeClockService
{
    private const float MinFactorScale = 0.01f;
    private const float StarvingMarginPerDay = 0.01f;
    private static readonly TextObject RationsText = new("{=taom_siege_rations}Siege rations");
    private static readonly TextObject ForageText = new("{=taom_siege_forage}Siege foraging");
    private readonly SiegeClockConfig _config;

    public SiegeClockService(ISiegeClockConfigProvider provider) => _config = provider.GetConfig();

    public bool RationActive => _config.TownSiegeRation < 1f;

    public float ClockHours(float siegeHours, bool fortStarving, float starvingHours)
    {
        if (!_config.StarveClock || !FiniteFloatValidator.IsFinite(siegeHours))
            return siegeHours;
        if (!fortStarving)
            return 0f;
        if (!FiniteFloatValidator.IsFinite(starvingHours) || starvingHours < 0f)
            return siegeHours;
        return Math.Min(siegeHours, starvingHours);
    }

    public float RationRefund(TownRationFacts facts)
    {
        if (!RationActive || !facts.Applies || facts.ProsperityDivisor < 1)
            return 0f;
        float refund = (1f - _config.TownSiegeRation) * FullMeal(facts);
        return FiniteFloatValidator.IsFinite(refund) && refund > 0f ? refund : 0f;
    }

    public bool IsStarvingOnRation(float foodChange, TownRationFacts facts)
    {
        if (!RationActive || !facts.Applies || facts.ProsperityDivisor < 1 || !FiniteFloatValidator.IsFinite(foodChange))
            return false;
        float rationed = _config.TownSiegeRation * FullMeal(facts);
        return FiniteFloatValidator.IsFinite(rationed) && foodChange < -rationed - StarvingMarginPerDay;
    }

    private static float FullMeal(TownRationFacts facts) =>
        facts.Prosperity / facts.ProsperityDivisor * facts.PopulationFactor * facts.ConsumptionFactor;

    public int TownStoreBase(int storeBase) => storeBase + _config.TownFoodStockBonus;

    public int CastleStoreBonus(int castleBonus) => castleBonus - _config.TownFoodStockBonus;

    public float ForageFactor(bool forages, float sumOfFactors)
    {
        float scale = 1f + sumOfFactors;
        return _config.BesiegerSiegeForage > 0f && forages
            && FiniteFloatValidator.IsFinite(scale) && scale > MinFactorScale
            ? -_config.BesiegerSiegeForage * scale
            : 0f;
    }

    public void ApplyRation(TownRationFacts facts, ref ExplainedNumber result)
    {
        float refund = RationRefund(facts);
        if (refund > 0f)
            result.Add(refund, RationsText);
    }

    public void ApplyForage(bool forages, ref ExplainedNumber result)
    {
        float forage = ForageFactor(forages, result.SumOfFactors);
        if (forage < 0f)
            result.AddFactor(forage, ForageText);
    }
}
