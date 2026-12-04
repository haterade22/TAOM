using System;
using System.IO;
using Newtonsoft.Json;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Core.Validation;

namespace TAOM.Features.SiegeClock;

public class SiegeClockConfigProvider : ISiegeClockConfigProvider
{
    private readonly IPathService _pathService;
    private readonly IModLogger _logger;
    private readonly Lazy<SiegeClockConfig> _config;

    public SiegeClockConfigProvider(IPathService pathService, IModLogger logger)
    {
        _pathService = pathService;
        _logger = logger;
        _config = new Lazy<SiegeClockConfig>(LoadConfig);
    }

    public SiegeClockConfig GetConfig() => _config.Value;

    private SiegeClockConfig LoadConfig()
    {
        var path = Path.Combine(_pathService.ModuleDataPath, "configs", "siege_clock.json");

        if (!File.Exists(path))
        {
            _logger.LogWarning($"SiegeClockConfigProvider: siege_clock.json not found at {path}, using vanilla defaults");
            return new SiegeClockConfig();
        }

        SiegeClockConfig parsed;
        try
        {
            parsed = JsonConvert.DeserializeObject<SiegeClockConfig>(File.ReadAllText(path)) ?? new SiegeClockConfig();
        }
        catch (Exception ex)
        {
            _logger.LogError($"SiegeClockConfigProvider: Failed to parse siege_clock.json: {ex.Message}");
            return new SiegeClockConfig();
        }

        return Validate(parsed);
    }

    private SiegeClockConfig Validate(SiegeClockConfig parsed)
    {
        var defaults = new SiegeClockConfig();
        var rejected = false;

        if (!FiniteFloatValidator.IsFiniteInRange(parsed.TownSiegeRation, 0f, 1f))
        {
            _logger.LogWarning($"SiegeClockConfigProvider: townSiegeRation={parsed.TownSiegeRation} must be a finite value in [0,1], reverting to default {defaults.TownSiegeRation}");
            parsed.TownSiegeRation = defaults.TownSiegeRation;
            rejected = true;
        }

        if (parsed.TownFoodStockBonus < 0 || parsed.TownFoodStockBonus > 100000)
        {
            _logger.LogWarning($"SiegeClockConfigProvider: townFoodStockBonus={parsed.TownFoodStockBonus} outside [0,100000], reverting to default {defaults.TownFoodStockBonus}");
            parsed.TownFoodStockBonus = defaults.TownFoodStockBonus;
            rejected = true;
        }

        if (!FiniteFloatValidator.IsFiniteInRange(parsed.BesiegerSiegeForage, 0f, 0.95f))
        {
            _logger.LogWarning($"SiegeClockConfigProvider: besiegerSiegeForage={parsed.BesiegerSiegeForage} must be a finite value in [0,0.95], reverting to default {defaults.BesiegerSiegeForage}");
            parsed.BesiegerSiegeForage = defaults.BesiegerSiegeForage;
            rejected = true;
        }

        if (!FiniteFloatValidator.IsFiniteInRange(parsed.StormCaution, 1f, 3f))
        {
            _logger.LogWarning($"SiegeClockConfigProvider: stormCaution={parsed.StormCaution} must be a finite value in [1,3], reverting to default {defaults.StormCaution}");
            parsed.StormCaution = defaults.StormCaution;
            rejected = true;
        }

        if (parsed.StormCautionDaysCastle < 0 || parsed.StormCautionDaysCastle > 365)
        {
            _logger.LogWarning($"SiegeClockConfigProvider: stormCautionDaysCastle={parsed.StormCautionDaysCastle} outside [0,365], reverting to default {defaults.StormCautionDaysCastle}");
            parsed.StormCautionDaysCastle = defaults.StormCautionDaysCastle;
            rejected = true;
        }

        if (parsed.StormCautionDaysTown < 0 || parsed.StormCautionDaysTown > 365)
        {
            _logger.LogWarning($"SiegeClockConfigProvider: stormCautionDaysTown={parsed.StormCautionDaysTown} outside [0,365], reverting to default {defaults.StormCautionDaysTown}");
            parsed.StormCautionDaysTown = defaults.StormCautionDaysTown;
            rejected = true;
        }

        if (parsed.StormEarliestDayCastle < 0 || parsed.StormEarliestDayCastle > 60)
        {
            _logger.LogWarning($"SiegeClockConfigProvider: stormEarliestDayCastle={parsed.StormEarliestDayCastle} outside [0,60], reverting to default {defaults.StormEarliestDayCastle}");
            parsed.StormEarliestDayCastle = defaults.StormEarliestDayCastle;
            rejected = true;
        }

        if (!FiniteFloatValidator.IsFiniteInRange(parsed.AiWallHitFactor, 0f, 1f))
        {
            _logger.LogWarning($"SiegeClockConfigProvider: aiWallHitFactor={parsed.AiWallHitFactor} must be a finite value in [0,1], reverting to default {defaults.AiWallHitFactor}");
            parsed.AiWallHitFactor = defaults.AiWallHitFactor;
            rejected = true;
        }

        if (rejected)
            _logger.LogWarning("SiegeClockConfigProvider: siege_clock.json contained invalid values. See prior warnings for details.");
        else
            _logger.LogInfo("SiegeClockConfigProvider: Loaded siege_clock.json");

        return parsed;
    }
}
