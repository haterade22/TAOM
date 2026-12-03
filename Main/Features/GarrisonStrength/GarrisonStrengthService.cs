using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;
using TAOM.Core.Validation;
using TAOM.Features.ArmyTargeting.Ladder;

namespace TAOM.Features.GarrisonStrength;

public sealed class GarrisonStrengthService
{
    private const float MinWageMultiplier = 0.2f;
    private const float ShareEdgeTolerance = 0.001f;
    private const double EngineTakePower = 1.5;
    private static readonly TextObject StandardText = new("{=taom_garrison_rank_standard}Fortress garrison");
    private static readonly TextObject KeyText = new("{=taom_garrison_rank_key}Key fortress");
    private static readonly TextObject CrownText = new("{=taom_garrison_rank_crown}Crown of the realm");
    private static readonly TextObject WageText = new("{=taom_garrison_wage_relief}Garrison quarters");
    private static readonly TextObject LevyText = new("{=taom_garrison_recruits}Local levy");
    private readonly GarrisonStrengthConfig _config;

    public GarrisonStrengthService(IGarrisonStrengthConfigProvider provider) => _config = provider.GetConfig();

    public bool Enabled => _config.Enabled;

    public float LimitBonus(FortTier tier) => tier switch
    {
        FortTier.Crown => _config.LimitBonusCrown,
        FortTier.Key => _config.LimitBonusKey,
        _ => _config.LimitBonusStandard,
    };

    public void ApplyLimit(FortTier tier, ref ExplainedNumber limit) => limit.AddFactor(LimitBonus(tier), TextOf(tier));

    public float WageFactor(float sumOfFactors)
    {
        if (!FiniteFloatValidator.IsFinite(sumOfFactors))
            return 0f;
        float room = 1f + sumOfFactors - MinWageMultiplier;
        return room > 0f ? -Math.Min(_config.WageRelief, room) : 0f;
    }

    public void ApplyWage(ref ExplainedNumber wage) => wage.AddFactor(WageFactor(wage.SumOfFactors), WageText);

    public float MenPerWage => 1f / (1f - _config.WageRelief);

    public int TakeWish(int wish) => wish > 0 ? (int)(wish / Math.Pow(MenPerWage, EngineTakePower)) : wish;

    public bool BelowLevyShare(int men, float sizeLimit)
        => FiniteFloatValidator.IsFinite(sizeLimit) && sizeLimit > 0f && men + ShareEdgeTolerance < _config.RecruitUpToShareOfLimit * sizeLimit;

    public static bool HasFoodSurplus(float foodChange) => FiniteFloatValidator.IsFinite(foodChange) && foodChange > 0f;

    public void AddLevy(bool isTown, ref ExplainedNumber change)
        => change.Add(isTown ? _config.DailyRecruitsTown : _config.DailyRecruitsCastle, LevyText);

    public float RawWeight(FortTier tier, float strategicTerm) => (float)(Math.Pow(strategicTerm, _config.WeightExponent) * RankWeight(tier));

    private double RankWeight(FortTier tier) => tier switch
    {
        FortTier.Crown => _config.WeightCrown,
        FortTier.Key => _config.WeightKey,
        _ => 1.0,
    };

    private static TextObject TextOf(FortTier tier) => tier switch
    {
        FortTier.Crown => CrownText,
        FortTier.Key => KeyText,
        _ => StandardText,
    };
}
