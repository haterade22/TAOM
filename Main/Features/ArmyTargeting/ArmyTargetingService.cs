using System;
using System.Collections.Generic;
using TAOM.Core.Logging;
using TAOM.Core.Validation;
using TAOM.Features.HordePlunder;

namespace TAOM.Features.ArmyTargeting;

public class ArmyTargetingService : IArmyTargetingService
{
    /// <summary>Lowest border-rescue radius an MCM slider may impose, in town gaps.</summary>
    private const float MinRescueRadius = 1.0f;

    /// <summary>Highest border-rescue radius. Past this the gate stops bounding anything, since vanilla's own distance term saturates at 5 gaps.</summary>
    private const float MaxRescueRadius = 20.0f;

    /// <summary>Compiled fallback for the Defender multiplier, matching TaomSettings.ArmyDefenderPriority.</summary>
    private const float DefaultDefenderMultiplier = 1.6f;

    /// <summary>Vanilla defender siege reach cutoff in days (<c>AiMilitaryBehavior.AverageSiegeDurationAsDays</c>).</summary>
    public const float DefenderSiegeReachDays = 8.02f;

    private readonly IArmyTargetingSettingsProvider _settings;
    private readonly IModLogger _logger;
    private readonly ArmyTargetingConfig _config;
    private readonly Dictionary<string, Dictionary<string, int>> _priorityIndex;
    private readonly Dictionary<string, float> _aggressionIndex;
    private readonly Dictionary<string, string[]> _theaterIndex;
    private readonly ArmyTargetFocusRegistry _focus;
    private readonly HordePlunderService? _hordePlunder;

    // One-shot breadcrumbs: each path fires per-army-per-tick, so log the first occurrence
    // (with real values) then stay silent.
    //
    // INSTANCE, not static, and reset per campaign. These were static, which on a
    // process-lifetime singleton meant the second campaign of a session logged nothing at all:
    // a tester loading save B after save A would read the silence as "the feature is not firing".
    private bool _loggedTargetMultiplier;
    private bool _loggedStrengthMultiplier;
    private bool _loggedTheaterWeight;

    public ArmyTargetingService(
        IArmyTargetingSettingsProvider settings, IArmyTargetingConfigProvider configProvider, IModLogger logger,
        ArmyTargetFocusRegistry focus, HordePlunderService? hordePlunder = null)
    {
        _settings = settings;
        _focus = focus;
        _hordePlunder = hordePlunder;
        _logger = logger;
        _config = configProvider.GetConfig() ?? new ArmyTargetingConfig();
        _priorityIndex = BuildPriorityIndex(_config);
        _aggressionIndex = BuildFloatIndex(_config.FactionAggressionMultipliers);
        _theaterIndex = BuildTheaterIndex(_config);
        _logger.LogInfo($"ArmyTargeting: loaded {_priorityIndex.Count} priority factions, {_aggressionIndex.Count} aggression entries, {_theaterIndex.Count} theater assignments");
    }

    /// <summary>
    /// Clears the one-shot diagnostic latches so a second campaign in the same process still
    /// produces provenance breadcrumbs.
    /// </summary>
    public void ResetDiagnostics()
    {
        _loggedTargetMultiplier = false;
        _loggedStrengthMultiplier = false;
        _loggedTheaterWeight = false;
    }

    public float GetTargetMultiplier(string candidateId, string committedTargetId, string factionId)
    {
        if (!_settings.EnableArmyStrategicIntelligence)
            return 1.0f;

        float multiplier = 1.0f;

        if (committedTargetId != null && candidateId == committedTargetId)
            multiplier *= _settings.CommitmentMultiplier;

        if (factionId != null && _priorityIndex.TryGetValue(factionId, out var cultureIndex))
        {
            if (cultureIndex.TryGetValue(candidateId, out int idx))
            {
                int total = cultureIndex.Count;
                float t = total > 1 ? idx / (float)(total - 1) : 0f;
                float maxBoost = _settings.MaxPriorityBoost;
                float boost = maxBoost - t * (maxBoost - 1.0f);
                multiplier *= boost;
            }
        }

        if (multiplier != 1.0f && !_loggedTargetMultiplier)
        {
            _loggedTargetMultiplier = true;
            _logger.LogDebug($"ArmyTargeting: {factionId} -> {candidateId} target x{multiplier:F2} (committed={committedTargetId})");
        }

        return multiplier;
    }

    public float GetStrengthMultiplier(string factionId)
    {
        if (!_settings.EnableArmyStrategicIntelligence) return 1.0f;
        if (factionId == null) return 1.0f;
        if (_aggressionIndex.TryGetValue(factionId, out float m))
        {
            float result = m * _settings.EvilAggressionScale;
            if (!_loggedStrengthMultiplier)
            {
                _loggedStrengthMultiplier = true;
                _logger.LogDebug($"ArmyTargeting: {factionId} strength x{result:F2}");
            }
            return result;
        }
        return 1.0f;
    }

    public bool IsInPriorityList(string factionId, string settlementId)
    {
        if (factionId == null || settlementId == null) return false;
        return _priorityIndex.TryGetValue(factionId, out var targets) && targets.ContainsKey(settlementId);
    }

    public bool IsWithinBorderRescueRange(float normalizedDistance)
    {
        if (!_settings.EnableArmyStrategicIntelligence) return true;

        // An unmeasurable distance REFUSES the rescue. This gate decides whether TAOM may overturn
        // vanilla's "unreachable" verdict, and vanilla has already said no; garbage is not grounds
        // to overrule it. csharp-architecture.md's positive-requirement polarity.
        if (!FiniteFloatValidator.IsFinite(normalizedDistance)) return false;

        return normalizedDistance < ResolvedRescueRadius();
    }

    public float GetTheaterWeight(string attackerFactionId, string targetFactionId)
    {
        if (!_settings.EnableArmyStrategicIntelligence || !_settings.EnableWarTheaters) return 1.0f;
        if (attackerFactionId == null || targetFactionId == null) return 1.0f;
        if (string.Equals(attackerFactionId, targetFactionId, StringComparison.Ordinal)) return 1.0f;

        // Fail open on either side. A kingdom absent from the table is neutral, not foreign:
        // player-founded kingdoms are "new_kingdom", rebels are "<settlementId>_rebel_clan", and
        // neither can appear in a shipped config. An empty list marks a deliberately passive
        // kingdom (bluecraig, lindon) rather than an unknown one.
        if (!_theaterIndex.TryGetValue(attackerFactionId, out var attacker) || attacker.Length == 0) return 1.0f;
        if (!_theaterIndex.TryGetValue(targetFactionId, out var target) || target.Length == 0) return 1.0f;

        float weight = _config.ForeignTheaterWeight;
        if (Contains(target, attacker[0]))
        {
            weight = _config.PrimaryTheaterWeight;
        }
        else
        {
            for (int i = 1; i < attacker.Length; i++)
            {
                if (Contains(target, attacker[i]))
                {
                    weight = _config.SecondaryTheaterWeight;
                    break;
                }
            }
        }

        if (!_loggedTheaterWeight)
        {
            _loggedTheaterWeight = true;
            _logger.LogDebug($"ArmyTargeting: theater x{weight:F2} for {attackerFactionId}(primary={attacker[0]}) -> {targetFactionId}");
        }

        return weight;
    }

    public float GetEffectiveStrength(string factionId, bool isBesieger, float ourStrength)
    {
        if (!isBesieger) return ourStrength;
        return ourStrength * GetStrengthMultiplier(factionId);
    }

    public bool IsWithinDefenderSiegeReach(float travelDays)
    {
        return travelDays >= 0f && travelDays < DefenderSiegeReachDays;
    }

    public bool IsQualifyingReliefThreat(float enemyArmyStrength, float ourRealStrength)
    {
        if (!_settings.EnableArmyStrategicIntelligence) return false;
        if (!FiniteFloatValidator.IsFinite(enemyArmyStrength) || !FiniteFloatValidator.IsFinite(ourRealStrength))
            return false;
        if (!(ourRealStrength > 0f)) return false;

        return enemyArmyStrength > ourRealStrength * _config.ReliefThreatStrengthRatio;
    }

    private float ReliefThreatMultiplier(float nearestThreatInTownGaps)
    {
        float radius = _config.ReliefThreatRadiusInTownGaps;
        if (!(nearestThreatInTownGaps >= 0f && nearestThreatInTownGaps <= radius))
            return 1.0f;

        float near = _config.ReliefThreatNearMultiplier;
        return near + nearestThreatInTownGaps / radius * (_config.ReliefThreatEdgeMultiplier - near);
    }

    public float ApplyTargetScoreModifiers(TargetScoreContext context)
    {
        if (context == null) return 0f;

        // Positive-requirement gate. The previous form was `baseScore <= 0f`, and NaN <= 0f is
        // false, so a NaN base score fell straight into the multiply chain.
        if (!FiniteFloatValidator.IsFinite(context.BaseScore) || context.BaseScore <= 0f)
            return context.BaseScore;

        if (context.Mission == ArmyTargetingMission.Raider)
            return context.BaseScore * (_hordePlunder?.AiRaidScoreMultiplier(context.FactionId) ?? 1f);

        if (!_settings.EnableArmyStrategicIntelligence)
            return context.BaseScore;

        switch (context.Mission)
        {
            // The War Chronicle's focus (#765) multiplies last. The registry stores only finite values
            // above 1 and the base score is positive here, so the focus never lifts vanilla's zero.
            case ArmyTargetingMission.Besieger:
                float targetMultiplier = context.HasReachableHomeSiege
                    ? 1.0f
                    : GetTargetMultiplier(context.TargetSettlementId, context.CommittedTargetId, context.FactionId);
                float theaterWeight = GetTheaterWeight(context.FactionId, context.TargetFactionId);
                if (context.HasReachableHomeSiege)
                    theaterWeight = Math.Min(1.0f, theaterWeight);
                return context.BaseScore
                     * targetMultiplier
                     * theaterWeight
                     * ReliefThreatMultiplier(context.NearestReliefThreatInTownGaps)
                     * _focus.GetMultiplier(context.Mission, context.TargetSettlementId, context.FactionId);

            // Raider returned above, with only the Horde Plunder factor: vanilla already hard-zeroes raiders past 5 town
            // gaps in GetDistanceScoreForRaiding, so TAOM adds no reach term.
            case ArmyTargetingMission.Defender:
                return context.BaseScore * DefenderMultiplier(context)
                     * _focus.GetMultiplier(context.Mission, context.TargetSettlementId, context.FactionId);

            default:
                return context.BaseScore;
        }
    }

    private float DefenderMultiplier(TargetScoreContext context)
    {
        if (context.HasLadderScore)
            return ResolvedDefenderMultiplier() / DefaultDefenderMultiplier;

        return context.IsTargetBesiegedFortification
            ? Math.Max(_config.BesiegedFortDefenderMultiplier, ResolvedDefenderMultiplier())
            : ResolvedDefenderMultiplier();
    }

    private float ResolvedRescueRadius()
    {
        float radius = _settings.BorderRescueRadiusInTownGaps;
        if (!FiniteFloatValidator.IsFiniteInRange(radius, MinRescueRadius, MaxRescueRadius))
            radius = _config.BorderRescueRadiusInTownGaps;
        if (!FiniteFloatValidator.IsFiniteInRange(radius, MinRescueRadius, MaxRescueRadius))
            radius = new ArmyTargetingConfig().BorderRescueRadiusInTownGaps;
        return radius;
    }

    private float ResolvedDefenderMultiplier()
    {
        float m = _settings.DefenderPriorityMultiplier;
        // Falls back to the compiled default, not to 1.0. Reverting to 1.0 would silently disable
        // the home-defence lever on a garbage MCM value instead of restoring its intended strength.
        return FiniteFloatValidator.IsFiniteInRange(m, 1.0f, 5.0f) ? m : DefaultDefenderMultiplier;
    }

    private static bool Contains(string[] haystack, string needle)
    {
        for (int i = 0; i < haystack.Length; i++)
            if (string.Equals(haystack[i], needle, StringComparison.Ordinal))
                return true;
        return false;
    }

    private static Dictionary<string, float> BuildFloatIndex(Dictionary<string, float> source)
    {
        var index = new Dictionary<string, float>();
        if (source == null) return index;
        foreach (var kvp in source)
        {
            // Finite AND inside a sane band, not merely above neutral. An infinity here makes the
            // inflated ourStrength infinite, which defeats vanilla's `ourStrength < defenderStrength
            // * 2` siege veto for every fortress on the map. Json.NET parses 1e39, "Infinity" and a
            // bare Infinity token into float.PositiveInfinity, and a `> 1.0f` test accepts all three.
            if (!FiniteFloatValidator.IsFiniteInRange(kvp.Value, 1.0f, 100.0f)) continue;
            if (kvp.Value > 1.0f) index[kvp.Key] = kvp.Value;
        }
        return index;
    }

    private static Dictionary<string, string[]> BuildTheaterIndex(ArmyTargetingConfig config)
    {
        var index = new Dictionary<string, string[]>();
        if (config.KingdomTheaters == null) return index;

        foreach (var kvp in config.KingdomTheaters)
        {
            if (kvp.Key == null) continue;
            // A null list and an empty list both mean "passive", which the weighting reads as neutral.
            index[kvp.Key] = kvp.Value == null ? new string[0] : kvp.Value.ToArray();
        }

        return index;
    }

    private static Dictionary<string, Dictionary<string, int>> BuildPriorityIndex(ArmyTargetingConfig config)
    {
        var index = new Dictionary<string, Dictionary<string, int>>();
        if (config.FactionPriorityTargets == null) return index;

        foreach (var kvp in config.FactionPriorityTargets)
        {
            if (kvp.Value == null || kvp.Value.Count == 0)
                continue;

            // Indices are assigned from the DEDUPED sequence, not from the raw list position.
            // Writing raw positions into a dictionary lets a duplicate id collapse two entries
            // while the surviving index keeps climbing, so Count-1 no longer equals the maximum
            // index. GetTargetMultiplier then computes t > 1 and the boost goes NEGATIVE:
            // ["A","A","B"] yields {A:1,B:2}, Count 2, so B gets t=2 and boost 3-2*2 = -1, which
            // flips a positive siege score to negative. Null and blank ids are skipped rather than
            // used as dictionary keys, which would throw during model registration.
            var cultureIndex = new Dictionary<string, int>(kvp.Value.Count);
            foreach (var target in kvp.Value)
            {
                if (string.IsNullOrWhiteSpace(target)) continue;
                if (cultureIndex.ContainsKey(target)) continue;
                cultureIndex[target] = cultureIndex.Count;
            }

            if (cultureIndex.Count > 0)
                index[kvp.Key] = cultureIndex;
        }

        return index;
    }
}
