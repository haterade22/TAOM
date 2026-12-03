using System;
using System.IO;
using Newtonsoft.Json;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Core.Validation;

namespace TAOM.Features.GarrisonStrength;

public class GarrisonStrengthConfigProvider : IGarrisonStrengthConfigProvider
{
    private const float MaxBonus = 3f;
    private const float MaxWageRelief = 0.8f;
    private const int MaxRecruits = 20;
    private const float MaxExponent = 2f;
    private const float MinWeight = 1f;
    private const float MaxWeight = 5f;

    private readonly IPathService _pathService;
    private readonly IModLogger _logger;
    private readonly Lazy<GarrisonStrengthConfig> _config;

    public GarrisonStrengthConfigProvider(IPathService pathService, IModLogger logger)
    {
        _pathService = pathService;
        _logger = logger;
        _config = new Lazy<GarrisonStrengthConfig>(LoadConfig);
    }

    public GarrisonStrengthConfig GetConfig() => _config.Value;

    private GarrisonStrengthConfig LoadConfig()
    {
        var path = Path.Combine(_pathService.ModuleDataPath, "configs", "garrison_strength.json");

        if (!File.Exists(path))
        {
            _logger.LogWarning($"GarrisonStrengthConfigProvider: garrison_strength.json not found at {path}, the feature stays off");
            return new GarrisonStrengthConfig();
        }

        GarrisonStrengthConfig parsed;
        try
        {
            parsed = JsonConvert.DeserializeObject<GarrisonStrengthConfig>(File.ReadAllText(path)) ?? new GarrisonStrengthConfig();
        }
        catch (Exception ex)
        {
            _logger.LogError($"GarrisonStrengthConfigProvider: Failed to parse garrison_strength.json, the feature stays off: {ex.Message}");
            return new GarrisonStrengthConfig();
        }

        return Validate(parsed);
    }

    private GarrisonStrengthConfig Validate(GarrisonStrengthConfig parsed)
    {
        var defaults = new GarrisonStrengthConfig();
        var rejected = false;

        parsed.LimitBonusStandard = Float("limitBonusStandard", parsed.LimitBonusStandard, 0f, MaxBonus, defaults.LimitBonusStandard, ref rejected);
        parsed.LimitBonusKey = Float("limitBonusKey", parsed.LimitBonusKey, 0f, MaxBonus, defaults.LimitBonusKey, ref rejected);
        parsed.LimitBonusCrown = Float("limitBonusCrown", parsed.LimitBonusCrown, 0f, MaxBonus, defaults.LimitBonusCrown, ref rejected);
        parsed.WageRelief = Float("wageRelief", parsed.WageRelief, 0f, MaxWageRelief, defaults.WageRelief, ref rejected);
        parsed.DailyRecruitsCastle = Whole("dailyRecruitsCastle", parsed.DailyRecruitsCastle, MaxRecruits, defaults.DailyRecruitsCastle, ref rejected);
        parsed.DailyRecruitsTown = Whole("dailyRecruitsTown", parsed.DailyRecruitsTown, MaxRecruits, defaults.DailyRecruitsTown, ref rejected);
        parsed.RecruitUpToShareOfLimit = Float("recruitUpToShareOfLimit", parsed.RecruitUpToShareOfLimit, 0f, 1f, defaults.RecruitUpToShareOfLimit, ref rejected);
        parsed.WeightExponent = Float("weightExponent", parsed.WeightExponent, 0f, MaxExponent, defaults.WeightExponent, ref rejected);
        parsed.WeightKey = Float("weightKey", parsed.WeightKey, MinWeight, MaxWeight, defaults.WeightKey, ref rejected);
        parsed.WeightCrown = Float("weightCrown", parsed.WeightCrown, MinWeight, MaxWeight, defaults.WeightCrown, ref rejected);

        if (parsed.LimitBonusStandard > parsed.LimitBonusKey || parsed.LimitBonusKey > parsed.LimitBonusCrown)
        {
            _logger.LogWarning($"GarrisonStrengthConfigProvider: limitBonusStandard={parsed.LimitBonusStandard}, limitBonusKey={parsed.LimitBonusKey} and limitBonusCrown={parsed.LimitBonusCrown} must not fall with the rank, reverting the three to defaults {defaults.LimitBonusStandard}, {defaults.LimitBonusKey} and {defaults.LimitBonusCrown}");
            parsed.LimitBonusStandard = defaults.LimitBonusStandard;
            parsed.LimitBonusKey = defaults.LimitBonusKey;
            parsed.LimitBonusCrown = defaults.LimitBonusCrown;
            rejected = true;
        }

        if (parsed.WeightKey > parsed.WeightCrown)
        {
            _logger.LogWarning($"GarrisonStrengthConfigProvider: weightKey={parsed.WeightKey} must not exceed weightCrown={parsed.WeightCrown}, reverting both to defaults {defaults.WeightKey} and {defaults.WeightCrown}");
            parsed.WeightKey = defaults.WeightKey;
            parsed.WeightCrown = defaults.WeightCrown;
            rejected = true;
        }

        if (rejected)
            _logger.LogWarning("GarrisonStrengthConfigProvider: garrison_strength.json contained invalid values. See prior warnings for details.");
        else
            _logger.LogInfo("GarrisonStrengthConfigProvider: Loaded garrison_strength.json");

        return parsed;
    }

    private float Float(string key, float value, float min, float max, float fallback, ref bool rejected)
    {
        if (FiniteFloatValidator.IsFiniteInRange(value, min, max))
            return value;

        _logger.LogWarning($"GarrisonStrengthConfigProvider: {key}={value} must be a finite value in [{min},{max}], reverting to default {fallback}");
        rejected = true;
        return fallback;
    }

    private int Whole(string key, int value, int max, int fallback, ref bool rejected)
    {
        if (value >= 0 && value <= max)
            return value;

        _logger.LogWarning($"GarrisonStrengthConfigProvider: {key}={value} must be a whole number in [0,{max}], reverting to default {fallback}");
        rejected = true;
        return fallback;
    }
}
