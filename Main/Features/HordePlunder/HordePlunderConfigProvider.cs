using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Core.Validation;

namespace TAOM.Features.HordePlunder;

/// <summary>
/// Loads and validates <c>configs/horde_plunder.json</c>. A missing or unparsable file gives the inert compiled defaults;
/// a bad value reverts to no bonus (1, or 0 grain) with a warning, and a bad kingdom factor drops its row. Singleton:
/// an edit needs a game restart.
/// </summary>
public sealed class HordePlunderConfigProvider : IHordePlunderConfigProvider
{
    private readonly IPathService _pathService;
    private readonly IModLogger _logger;
    private readonly Lazy<HordePlunderConfig> _config;

    public HordePlunderConfigProvider(IPathService pathService, IModLogger logger)
    {
        _pathService = pathService;
        _logger = logger;
        _config = new Lazy<HordePlunderConfig>(Load);
    }

    public HordePlunderConfig GetConfig() => _config.Value;

    private HordePlunderConfig Load()
    {
        var path = Path.Combine(_pathService.ModuleDataPath, "configs", "horde_plunder.json");
        if (!File.Exists(path))
        {
            _logger.LogWarning($"HordePlunderConfigProvider: horde_plunder.json not found at {path}, no realm gets a raid bonus");
            return new HordePlunderConfig();
        }

        HordePlunderConfig? parsed;
        try
        {
            parsed = JsonConvert.DeserializeObject<HordePlunderConfig>(File.ReadAllText(path));
        }
        catch (Exception ex)
        {
            _logger.LogError($"HordePlunderConfigProvider: failed to parse horde_plunder.json, no realm gets a raid bonus: {ex.Message}");
            return new HordePlunderConfig();
        }

        return Validate(parsed ?? new HordePlunderConfig());
    }

    private HordePlunderConfig Validate(HordePlunderConfig parsed)
    {
        var rejected = false;
        var result = new HordePlunderConfig
        {
            Enabled = parsed.Enabled,
            ApplyToPlayer = parsed.ApplyToPlayer,
            ApplyToAi = parsed.ApplyToAi,
        };

        foreach (var pair in parsed.Cultures ?? new Dictionary<string, HordePlunderCultureEntry>())
        {
            if (string.IsNullOrWhiteSpace(pair.Key) || pair.Value == null)
            {
                _logger.LogWarning($"HordePlunderConfigProvider: Cultures['{pair.Key}'] is empty, dropping it");
                rejected = true;
                continue;
            }

            var entry = pair.Value;
            var clean = new HordePlunderCultureEntry();

            if (FiniteFloatValidator.IsFiniteInRange(entry.LootMultiplier, HordePlunderConfig.MinLootMultiplier, HordePlunderConfig.MaxLootMultiplier))
                clean.LootMultiplier = entry.LootMultiplier;
            else
                rejected |= Reverted(pair.Key, "LootMultiplier", entry.LootMultiplier, $"[{HordePlunderConfig.MinLootMultiplier}, {HordePlunderConfig.MaxLootMultiplier}]", "1");

            if (entry.FoodPerRaid >= 0 && entry.FoodPerRaid <= HordePlunderConfig.MaxFoodPerRaid)
                clean.FoodPerRaid = entry.FoodPerRaid;
            else
                rejected |= Reverted(pair.Key, "FoodPerRaid", entry.FoodPerRaid, $"[0, {HordePlunderConfig.MaxFoodPerRaid}]", "0");

            if (FiniteFloatValidator.IsFiniteInRange(entry.ResourceRaidMultiplier, HordePlunderConfig.MinResourceRaidMultiplier, HordePlunderConfig.MaxResourceRaidMultiplier))
                clean.ResourceRaidMultiplier = entry.ResourceRaidMultiplier;
            else
                rejected |= Reverted(pair.Key, "ResourceRaidMultiplier", entry.ResourceRaidMultiplier, $"[{HordePlunderConfig.MinResourceRaidMultiplier}, {HordePlunderConfig.MaxResourceRaidMultiplier}]", "1");

            result.Cultures[pair.Key] = clean;
        }

        foreach (var pair in parsed.KingdomRaidScoreMultipliers ?? new Dictionary<string, float>())
        {
            if (!string.IsNullOrWhiteSpace(pair.Key)
                && FiniteFloatValidator.IsFiniteInRange(pair.Value, HordePlunderConfig.MinRaidScoreMultiplier, HordePlunderConfig.MaxRaidScoreMultiplier))
            {
                result.KingdomRaidScoreMultipliers[pair.Key] = pair.Value;
                continue;
            }

            _logger.LogWarning($"HordePlunderConfigProvider: KingdomRaidScoreMultipliers['{pair.Key}']={pair.Value} must be finite in [{HordePlunderConfig.MinRaidScoreMultiplier}, {HordePlunderConfig.MaxRaidScoreMultiplier}], dropping it");
            rejected = true;
        }

        if (rejected)
            _logger.LogWarning("HordePlunderConfigProvider: horde_plunder.json contained invalid values. See prior warnings for details.");
        else
            _logger.LogInfo($"HordePlunderConfigProvider: loaded {result.Cultures.Count} cultures, {result.KingdomRaidScoreMultipliers.Count} kingdom raid factors");

        return result;
    }

    private bool Reverted(string culture, string field, object value, string range, string fallback)
    {
        _logger.LogWarning($"HordePlunderConfigProvider: Cultures['{culture}'].{field}={value} must be in {range}, reverting to {fallback}");
        return true;
    }
}
