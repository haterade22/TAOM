using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Core.Validation;

namespace TAOM.Features.TrollSkills;

public interface ITrollSkillsConfigProvider
{
    TrollSkillsConfig GetConfig();
}

/// <summary>
/// Validating loader for <c>troll_skills/troll_skills_config.json</c> (the CombatMechanicsConfigProvider pattern): a missing
/// file means the defaults and a warning, a file that does not parse means the defaults and an error, and a value outside its
/// range reverts to its compiled default with a warning. Read once; a change needs a restart.
/// </summary>
public sealed class TrollSkillsConfigProvider : ITrollSkillsConfigProvider
{
    private static readonly Regex ActionName = new Regex("^act_[a-z0-9_]{1,60}$", RegexOptions.Compiled);

    private readonly IPathService _pathService;
    private readonly IModLogger _logger;
    private readonly Lazy<TrollSkillsConfig> _config;

    public TrollSkillsConfigProvider(IPathService pathService, IModLogger logger)
    {
        _pathService = pathService;
        _logger = logger;
        _config = new Lazy<TrollSkillsConfig>(Load);
    }

    public TrollSkillsConfig GetConfig() => _config.Value;

    private TrollSkillsConfig Load()
    {
        var path = Path.Combine(_pathService.ModuleDataPath, "troll_skills", "troll_skills_config.json");
        if (!File.Exists(path))
        {
            _logger.LogWarning($"TrollSkillsConfigProvider: troll_skills_config.json not found at {path}, using defaults");
            return new TrollSkillsConfig();
        }

        TrollSkillsConfig parsed;
        try
        {
            parsed = JsonConvert.DeserializeObject<TrollSkillsConfig>(File.ReadAllText(path)) ?? new TrollSkillsConfig();
        }
        catch (Exception ex)
        {
            _logger.LogError($"TrollSkillsConfigProvider: Failed to parse troll_skills_config.json: {ex.Message}");
            return new TrollSkillsConfig();
        }

        return Validate(parsed);
    }

    private TrollSkillsConfig Validate(TrollSkillsConfig parsed)
    {
        var defaults = new TrollSkillsConfig();
        return new TrollSkillsConfig
        {
            Enabled = parsed.Enabled,
            MonsterIds = CleanIds(parsed.MonsterIds, defaults.MonsterIds, "monsterIds"),
            KnockdownImmuneMonsterIds = CleanIds(parsed.KnockdownImmuneMonsterIds, defaults.KnockdownImmuneMonsterIds, "knockdownImmuneMonsterIds"),
            SharedCooldownSeconds = Float(parsed.SharedCooldownSeconds, 0f, 120f, defaults.SharedCooldownSeconds, "sharedCooldownSeconds"),
            VerticalReachMeters = Float(parsed.VerticalReachMeters, 0.5f, 10f, defaults.VerticalReachMeters, "verticalReachMeters"),
            Stomp = ValidateStomp(parsed.Stomp, defaults.Stomp),
            Roar = ValidateRoar(parsed.Roar, defaults.Roar),
            SlamOverhead = ValidateSlam(parsed.SlamOverhead, defaults.SlamOverhead, "slamOverhead"),
            SlamLeft = ValidateSlam(parsed.SlamLeft, defaults.SlamLeft, "slamLeft"),
            SlamRight = ValidateSlam(parsed.SlamRight, defaults.SlamRight, "slamRight"),
            Ai = ValidateAi(parsed.Ai, defaults.Ai),
        };
    }

    private TrollStompConfig ValidateStomp(TrollStompConfig parsed, TrollStompConfig defaults)
    {
        if (parsed == null)
            return Missing("stomp", defaults);

        return new TrollStompConfig
        {
            Enabled = parsed.Enabled,
            KnockDown = parsed.KnockDown,
            Action = Action(parsed.Action, defaults.Action, "stomp.action"),
            Uninterruptible = parsed.Uninterruptible,
            ImpactProgress = Float(parsed.ImpactProgress, 0.05f, 0.95f, defaults.ImpactProgress, "stomp.impactProgress"),
            Radius = Float(parsed.Radius, 0.5f, 10f, defaults.Radius, "stomp.radius"),
            ForwardOffset = Float(parsed.ForwardOffset, -3f, 5f, defaults.ForwardOffset, "stomp.forwardOffset"),
            Damage = Int(parsed.Damage, 0, 500, defaults.Damage, "stomp.damage"),
            MaxTargets = Int(parsed.MaxTargets, 0, 100, defaults.MaxTargets, "stomp.maxTargets"),
        };
    }

    private TrollRoarConfig ValidateRoar(TrollRoarConfig parsed, TrollRoarConfig defaults)
    {
        if (parsed == null)
            return Missing("roar", defaults);

        return new TrollRoarConfig
        {
            Enabled = parsed.Enabled,
            Action = Action(parsed.Action, defaults.Action, "roar.action"),
            CooldownSeconds = Float(parsed.CooldownSeconds, 5f, 600f, defaults.CooldownSeconds, "roar.cooldownSeconds"),
            ImpactProgress = Float(parsed.ImpactProgress, 0.05f, 0.95f, defaults.ImpactProgress, "roar.impactProgress"),
            Radius = Float(parsed.Radius, 1f, 30f, defaults.Radius, "roar.radius"),
            FearMorale = Float(parsed.FearMorale, 0f, 100f, defaults.FearMorale, "roar.fearMorale"),
            StaggerRadius = Float(parsed.StaggerRadius, 0f, 15f, defaults.StaggerRadius, "roar.staggerRadius"),
            StaggerDamage = Int(parsed.StaggerDamage, 0, 100, defaults.StaggerDamage, "roar.staggerDamage"),
        };
    }

    private TrollSlamConfig ValidateSlam(TrollSlamConfig parsed, TrollSlamConfig defaults, string section)
    {
        if (parsed == null)
            return Missing(section, defaults);

        return new TrollSlamConfig
        {
            Enabled = parsed.Enabled,
            KnockDown = parsed.KnockDown,
            Action = Action(parsed.Action, defaults.Action, section + ".action"),
            CooldownSeconds = Float(parsed.CooldownSeconds, 5f, 600f, defaults.CooldownSeconds, section + ".cooldownSeconds"),
            ImpactProgress = Float(parsed.ImpactProgress, 0.05f, 0.95f, defaults.ImpactProgress, section + ".impactProgress"),
            ForwardOffset = Float(parsed.ForwardOffset, -3f, 5f, defaults.ForwardOffset, section + ".forwardOffset"),
            SideOffset = Float(parsed.SideOffset, -3f, 3f, defaults.SideOffset, section + ".sideOffset"),
            Radius = Float(parsed.Radius, 0.5f, 10f, defaults.Radius, section + ".radius"),
            Damage = Int(parsed.Damage, 0, 500, defaults.Damage, section + ".damage"),
            MaxTargets = Int(parsed.MaxTargets, 0, 100, defaults.MaxTargets, section + ".maxTargets"),
        };
    }

    private TrollSkillAiConfig ValidateAi(TrollSkillAiConfig parsed, TrollSkillAiConfig defaults)
    {
        if (parsed == null)
            return Missing("ai", defaults);

        return new TrollSkillAiConfig
        {
            Enabled = parsed.Enabled,
            DecisionIntervalSeconds = Float(parsed.DecisionIntervalSeconds, 0.1f, 10f, defaults.DecisionIntervalSeconds, "ai.decisionIntervalSeconds"),
            SlamMinEnemies = Int(parsed.SlamMinEnemies, 1, 50, defaults.SlamMinEnemies, "ai.slamMinEnemies"),
            RoarMinEnemies = Int(parsed.RoarMinEnemies, 1, 100, defaults.RoarMinEnemies, "ai.roarMinEnemies"),
            RoarTriggerRadius = Float(parsed.RoarTriggerRadius, 1f, 30f, defaults.RoarTriggerRadius, "ai.roarTriggerRadius"),
        };
    }

    private T Missing<T>(string section, T defaults)
    {
        _logger.LogWarning($"TrollSkillsConfigProvider: {section} section is null, reverting to defaults");
        return defaults;
    }

    /// <summary>An action name reaches the engine's action table, so only the shape the Armory declares passes.</summary>
    private string Action(string value, string fallback, string field)
    {
        if (value != null && ActionName.IsMatch(value))
            return value;

        _logger.LogWarning($"TrollSkillsConfigProvider: {field}='{value}' is not an action name (act_ and lower-case letters, digits, underscores), reverting to default {fallback}");
        return fallback;
    }

    private List<string> CleanIds(List<string> parsed, List<string> fallback, string field)
    {
        if (parsed == null)
        {
            _logger.LogWarning($"TrollSkillsConfigProvider: {field} is null, reverting to default list");
            return fallback;
        }

        var cleaned = new List<string>(parsed.Count);
        foreach (var id in parsed)
        {
            if (string.IsNullOrWhiteSpace(id))
                _logger.LogWarning($"TrollSkillsConfigProvider: {field} has an empty entry, dropped");
            else
                cleaned.Add(id.Trim());
        }

        return cleaned;
    }

    /// <summary>FiniteFloatValidator before the range: NaN passes a naive comparison.</summary>
    private float Float(float value, float min, float max, float fallback, string field)
    {
        if (FiniteFloatValidator.IsFiniteInRange(value, min, max))
            return value;

        _logger.LogWarning($"TrollSkillsConfigProvider: {field}={value} must be a finite value in [{min},{max}], reverting to default {fallback}");
        return fallback;
    }

    private int Int(int value, int min, int max, int fallback, string field)
    {
        if (value >= min && value <= max)
            return value;

        _logger.LogWarning($"TrollSkillsConfigProvider: {field}={value} outside [{min},{max}], reverting to default {fallback}");
        return fallback;
    }
}
