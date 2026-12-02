using System;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Core.Validation;

namespace TAOM.Features.SiegeGateLink;

public sealed class SiegeGateLinkConfigProvider
{
    private const string FileName = "siege_gate_link.json";
    private readonly IPathService _pathService;
    private readonly IModLogger _logger;
    private readonly Lazy<SiegeGateLinkConfig> _config;
    private int _reverted;

    public SiegeGateLinkConfigProvider(IPathService pathService, IModLogger logger)
    {
        _pathService = pathService;
        _logger = logger;
        _config = new Lazy<SiegeGateLinkConfig>(Load);
    }

    public SiegeGateLinkConfig Config => _config.Value;

    private SiegeGateLinkConfig Load()
    {
        try
        {
            var path = Path.Combine(_pathService.ModuleDataPath, "siege", FileName);
            if (!File.Exists(path))
                return Fallback($"{FileName} not found at {path}");

            if (!(JToken.Parse(File.ReadAllText(path)) is JObject json))
                return Fallback($"{FileName} is not a JSON object");

            if (!json.TryGetValue("enabled", out var enabled) || enabled.Type != JTokenType.Boolean)
                return Fallback($"'{FileName}' requires a boolean 'enabled' value");

            if (!json.TryGetValue("scenes", out var sceneToken) || !(sceneToken is JArray scenes))
                return Fallback($"'{FileName}' requires a 'scenes' array");

            var names = new string[scenes.Count];
            for (var index = 0; index < scenes.Count; index++)
            {
                var scene = scenes[index];
                if (scene.Type != JTokenType.String || string.IsNullOrWhiteSpace(scene.Value<string>()))
                    return Fallback($"'scenes[{index}]' in {FileName} must be a nonblank string");

                names[index] = scene.Value<string>()!;
            }

            var config = new SiegeGateLinkConfig { Enabled = enabled.Value<bool>(), Scenes = names };
            config.SquadMax = ReadPositiveInteger(json, "squadMax", config.SquadMax);
            config.SquadShare = ReadPositiveNumber(json, "squadShare", config.SquadShare, 1d);
            config.SmallArmyMax = ReadPositiveInteger(json, "smallArmyMax", config.SmallArmyMax);
            config.GiveUpSeconds = ReadPositiveNumber(json, "giveUpSeconds", config.GiveUpSeconds, double.MaxValue);
            if (config.SmallArmyMax > config.SquadMax)
            {
                WarnInvalidSetting("smallArmyMax", $"squadMax {config.SquadMax}");
                config.SmallArmyMax = config.SquadMax;
            }
            if (_reverted > 0)
                _logger.LogWarning($"[SiegeGateLink] {_reverted} setting(s) in {FileName} reverted; see the warnings above");
            _logger.LogInfo($"[SiegeGateLink] loaded {FileName}: enabled={config.Enabled}, scenes={names.Length}");
            return config;
        }
        catch (Exception ex)
        {
            return Fallback($"{FileName} could not be read ({ex.GetType().Name}: {ex.Message})");
        }
    }

    private int ReadPositiveInteger(JObject json, string key, int fallback)
    {
        if (!json.TryGetValue(key, out var token))
            return fallback;

        if (token.Type == JTokenType.Integer &&
            int.TryParse(token.ToString(Formatting.None), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) &&
            value > 0)
            return value;

        WarnInvalidSetting(key, fallback.ToString(CultureInfo.InvariantCulture));
        return fallback;
    }

    private double ReadPositiveNumber(JObject json, string key, double fallback, double maximum)
    {
        if (!json.TryGetValue(key, out var token))
            return fallback;

        if ((token.Type == JTokenType.Float || token.Type == JTokenType.Integer) &&
            double.TryParse(token.ToString(Formatting.None), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
            FiniteFloatValidator.IsFiniteInRange(value, double.Epsilon, maximum))
            return value;

        WarnInvalidSetting(key, fallback.ToString(CultureInfo.InvariantCulture));
        return fallback;
    }

    private void WarnInvalidSetting(string key, string fallback)
    {
        _reverted++;
        _logger.LogWarning($"[SiegeGateLink] '{key}' in {FileName} is invalid; using {fallback}");
    }

    private SiegeGateLinkConfig Fallback(string reason)
    {
        _logger.LogWarning($"[SiegeGateLink] {reason}; feature disabled");
        return new SiegeGateLinkConfig();
    }
}
