using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Core.Validation;

namespace TAOM.Features.ArmyTargeting.Ladder;

public sealed class FortValueProvider : IFortValueProvider
{
    private const int MaxNamedBadForts = 5;

    private readonly IPathService _pathService;
    private readonly IModLogger _logger;
    private readonly Lazy<Dictionary<string, FortValue>> _table;

    public FortValueProvider(IPathService pathService, IModLogger logger)
    {
        _pathService = pathService;
        _logger = logger;
        _table = new Lazy<Dictionary<string, FortValue>>(Load);
    }

    public FortValue Get(string? fortId)
    {
        if (string.IsNullOrEmpty(fortId))
            return FortValue.Unknown;

        return _table.Value.TryGetValue(fortId!, out var value) ? value : FortValue.Unknown;
    }

    private Dictionary<string, FortValue> Load()
    {
        var empty = new Dictionary<string, FortValue>(StringComparer.Ordinal);
        var path = Path.Combine(_pathService.ModuleDataPath, "configs", "fort_values.json");

        if (!File.Exists(path))
        {
            _logger.LogWarning($"FortValueProvider: fort_values.json not found at {path}, using defaults");
            return empty;
        }

        JObject root;
        try
        {
            root = JObject.Parse(File.ReadAllText(path));
        }
        catch (Exception ex)
        {
            _logger.LogWarning($"FortValueProvider: failed to parse fort_values.json: {ex.Message}");
            return empty;
        }

        if (root["forts"] is not JObject forts)
        {
            _logger.LogWarning("FortValueProvider: fort_values.json has no 'forts' object, using defaults");
            return empty;
        }

        var table = new Dictionary<string, FortValue>(forts.Count, StringComparer.Ordinal);
        var badForts = new List<string>();
        foreach (var property in forts.Properties())
        {
            if (string.IsNullOrWhiteSpace(property.Name))
                continue;

            table[property.Name] = ReadRow(property.Value as JObject, out bool isGood);
            if (!isGood)
                badForts.Add(property.Name);
        }

        if (badForts.Count > 0)
            _logger.LogWarning($"FortValueProvider: fort_values.json had {badForts.Count} row(s) with invalid fields (showing {string.Join(", ", badForts.Take(MaxNamedBadForts))}), using defaults for those fields");
        else
            _logger.LogInfo($"FortValueProvider: Loaded fort_values.json ({table.Count} forts)");

        return table;
    }

    private static FortValue ReadRow(JObject? row, out bool isGood)
    {
        isGood = false;
        if (row == null)
            return FortValue.Unknown;

        string? home = (row["home"] as JValue)?.Value as string;
        if (string.IsNullOrWhiteSpace(home))
            home = null;

        bool isTier = EnumNames.TryParse((row["tier"] as JValue)?.Value as string, out FortTier tier);
        float production = (row["production"] as JValue)?.Value switch
        {
            double number => (float)number,
            long number => number,
            _ => float.NaN,
        };
        bool isProduction = FiniteFloatValidator.IsFiniteInRange(production, 0.05f, 20f);

        isGood = home != null && isTier && isProduction;
        return new FortValue(home, isTier ? tier : FortTier.Standard, isProduction ? production : 1f);
    }
}
