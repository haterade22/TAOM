using System;
using System.IO;
using Newtonsoft.Json;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Core.Validation;

namespace TAOM.Features.FortProduction;

public class FortProductionConfigProvider : IFortProductionConfigProvider
{
    private readonly IPathService _pathService;
    private readonly IModLogger _logger;
    private readonly Lazy<FortProductionConfig> _config;

    public FortProductionConfigProvider(IPathService pathService, IModLogger logger)
    {
        _pathService = pathService;
        _logger = logger;
        _config = new Lazy<FortProductionConfig>(LoadConfig);
    }

    public FortProductionConfig GetConfig() => _config.Value;

    private FortProductionConfig LoadConfig()
    {
        var path = Path.Combine(_pathService.ModuleDataPath, "configs", "fort_production.json");

        if (!File.Exists(path))
        {
            _logger.LogWarning($"FortProductionConfigProvider: fort_production.json not found at {path}, using defaults");
            return new FortProductionConfig();
        }

        FortProductionConfig parsed;
        try
        {
            parsed = JsonConvert.DeserializeObject<FortProductionConfig>(File.ReadAllText(path)) ?? new FortProductionConfig();
        }
        catch (Exception ex)
        {
            _logger.LogError($"FortProductionConfigProvider: Failed to parse fort_production.json: {ex.Message}");
            return new FortProductionConfig();
        }

        return Validate(parsed);
    }

    private FortProductionConfig Validate(FortProductionConfig parsed)
    {
        var defaults = new FortProductionConfig();
        var rejected = false;

        if (!FiniteFloatValidator.IsFiniteInRange(parsed.CastleVillageBonus, 0f, 2f))
        {
            _logger.LogWarning($"FortProductionConfigProvider: castleVillageBonus={parsed.CastleVillageBonus} must be a finite value in [0,2], reverting to default {defaults.CastleVillageBonus}");
            parsed.CastleVillageBonus = defaults.CastleVillageBonus;
            rejected = true;
        }

        if (parsed.CastleMinGarrisonMen < 0 || parsed.CastleMinGarrisonMen > 5000)
        {
            _logger.LogWarning($"FortProductionConfigProvider: castleMinGarrisonMen={parsed.CastleMinGarrisonMen} outside [0,5000], reverting to default {defaults.CastleMinGarrisonMen}");
            parsed.CastleMinGarrisonMen = defaults.CastleMinGarrisonMen;
            rejected = true;
        }

        if (rejected)
            _logger.LogWarning("FortProductionConfigProvider: fort_production.json contained invalid values. See prior warnings for details.");
        else
            _logger.LogInfo("FortProductionConfigProvider: Loaded fort_production.json");

        return parsed;
    }
}
