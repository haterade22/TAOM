using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;
using TAOM.Core.Validation;

namespace TAOM.Features.SiegeClock;

public sealed class SiegeClockService
{
    internal const float TooEarlyAdvantage = 1e12f;
    private const float MinFactorScale = 0.01f;
    private const float StarvingMarginPerDay = 0.01f;
    private static readonly TextObject RationsText = new("{=taom_siege_rations}Siege rations");
    private static readonly TextObject ForageText = new("{=taom_siege_forage}Siege foraging");
    private readonly SiegeClockConfig _config;

    public SiegeClockService(ISiegeClockConfigProvider provider) => _config = provider.GetConfig();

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

    public float StormAdvantage(float advantage, float siegeDays, bool castle, bool fortStarving)
    {
        if (castle && !fortStarving && _config.StarveClock && _config.StormEarliestDayCastle > 0 && siegeDays < _config.StormEarliestDayCastle)
            return TooEarlyAdvantage;
        if (!(advantage > 1f))
            return advantage;
        float raised = (float)Math.Pow(advantage, Caution(siegeDays, castle ? _config.StormCautionDaysCastle : _config.StormCautionDaysTown));
        return FiniteFloatValidator.IsFinite(raised) ? raised : advantage;
    }

    private float Caution(float siegeDays, int daysToOne)
    {
        if (daysToOne < 1 || !(siegeDays > 0f))
            return _config.StormCaution;
        return siegeDays >= daysToOne ? 1f : _config.StormCaution - (_config.StormCaution - 1f) * siegeDays / daysToOne;
    }

    public float WallHitChance(float chance, bool aiShotAtWall) => aiShotAtWall ? chance * _config.AiWallHitFactor : chance;

    public float RationRefund(TownRationFacts facts)
    {
        if (!facts.Applies || facts.ProsperityDivisor < 1)
            return 0f;
        float refund = (1f - Ration(facts)) * FullMeal(facts);
        return FiniteFloatValidator.IsFinite(refund) && refund > 0f ? refund : 0f;
    }

    public bool IsStarvingOnRation(float foodChange, TownRationFacts facts)
    {
        float ration = Ration(facts);
        if (!(ration < 1f) || !facts.Applies || facts.ProsperityDivisor < 1 || !FiniteFloatValidator.IsFinite(foodChange))
            return false;
        float rationed = ration * FullMeal(facts);
        return FiniteFloatValidator.IsFinite(rationed) && foodChange < -rationed - StarvingMarginPerDay;
    }

    private float Ration(TownRationFacts facts) => (facts.Castle ? 1f : _config.TownSiegeRation) * (1f - facts.HomelandCut);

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
