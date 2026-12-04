using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Core.Validation;
using TAOM.Features.ArmyTargeting.Ladder;
using TAOM.Features.Execution;

namespace TAOM.Features.ArmyTargeting;

public class ArmyTargetingConfigProvider : IArmyTargetingConfigProvider
{
    private readonly IPathService _pathService;
    private readonly IModLogger _logger;
    private readonly Lazy<ArmyTargetingConfig> _config;

    public ArmyTargetingConfigProvider(IPathService pathService, IModLogger logger)
    {
        _pathService = pathService;
        _logger = logger;
        _config = new Lazy<ArmyTargetingConfig>(LoadConfig);
    }

    public ArmyTargetingConfig GetConfig() => _config.Value;

    // Replace, not append-merge: Json.NET's default appends a JSON list onto the constructor's, so "Sides": ["Evil"]
    // would load as Free and Evil. The other collections default empty, so only CapturedFortHold.Sides is affected.
    private static readonly JsonSerializerSettings SerializerSettings = new JsonSerializerSettings
    {
        ObjectCreationHandling = ObjectCreationHandling.Replace,
    };

    private ArmyTargetingConfig LoadConfig()
    {
        var path = Path.Combine(_pathService.ModuleDataPath, "configs", "army_targeting.json");

        if (!File.Exists(path))
        {
            _logger.LogWarning($"ArmyTargetingConfigProvider: army_targeting.json not found at {path}, using defaults");
            return new ArmyTargetingConfig();
        }

        ArmyTargetingConfig parsed;
        try
        {
            var json = File.ReadAllText(path);
            parsed = JsonConvert.DeserializeObject<ArmyTargetingConfig>(json, SerializerSettings) ?? new ArmyTargetingConfig();
        }
        catch (Exception ex)
        {
            _logger.LogError($"ArmyTargetingConfigProvider: Failed to parse army_targeting.json: {ex.Message}");
            return new ArmyTargetingConfig();
        }

        return Validate(parsed);
    }

    /// <summary>
    /// Parse success is not validation success. This file drives AI target selection, so a
    /// sign-flipped weight or a mistyped theater name changes campaign behaviour with no error.
    /// Every rejection reverts to the compiled default and warns; a summary warning fires once so
    /// the earlier lines get looked at.
    /// </summary>
    internal ArmyTargetingConfig Validate(ArmyTargetingConfig parsed)
    {
        var defaults = new ArmyTargetingConfig();
        var rejected = false;

        parsed.Theaters ??= new List<string>();
        parsed.KingdomTheaters ??= new Dictionary<string, List<string>>();
        parsed.FactionPriorityTargets ??= new Dictionary<string, List<string>>();
        parsed.FactionAggressionMultipliers ??= new Dictionary<string, float>();

        // A theater name that is not declared would otherwise become a private theater of one:
        // the owning kingdom would match nobody on it, silently losing a front to a typo.
        var declared = new HashSet<string>(parsed.Theaters, StringComparer.Ordinal);
        foreach (var key in new List<string>(parsed.KingdomTheaters.Keys))
        {
            var names = parsed.KingdomTheaters[key];
            if (names == null)
            {
                parsed.KingdomTheaters[key] = new List<string>();
                continue;
            }

            var kept = new List<string>(names.Count);
            foreach (var name in names)
            {
                if (name != null && declared.Contains(name))
                {
                    kept.Add(name);
                }
                else
                {
                    _logger.LogWarning($"ArmyTargetingConfigProvider: kingdom '{key}' lists undeclared theater '{name}', skipping it. Declared theaters: {string.Join(", ", parsed.Theaters)}");
                    rejected = true;
                }
            }
            parsed.KingdomTheaters[key] = kept;
        }

        // Priority target ids are dictionary KEYS and ordinal indices downstream, so a null id
        // throws while the model is being registered and a duplicate makes the boost curve go
        // negative (the surviving index keeps climbing while the deduped Count does not). The
        // service builds its index defensively too; this is the surface that can warn about it.
        foreach (var faction in new List<string>(parsed.FactionPriorityTargets.Keys))
        {
            var targets = parsed.FactionPriorityTargets[faction];
            if (targets == null)
            {
                parsed.FactionPriorityTargets[faction] = new List<string>();
                continue;
            }

            var kept = new List<string>(targets.Count);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var target in targets)
            {
                if (string.IsNullOrWhiteSpace(target))
                {
                    _logger.LogWarning($"ArmyTargetingConfigProvider: faction '{faction}' has a null or blank priority target, skipping it");
                    rejected = true;
                    continue;
                }
                if (!seen.Add(target))
                {
                    _logger.LogWarning($"ArmyTargetingConfigProvider: faction '{faction}' lists priority target '{target}' more than once, keeping the first position only");
                    rejected = true;
                    continue;
                }
                kept.Add(target);
            }
            parsed.FactionPriorityTargets[faction] = kept;
        }

        // The rescue radius bounds ONE thing: how far Patch22 may reach when overturning vanilla's
        // unreachable verdict. It is deliberately its own value and not shared with anything else,
        // because an earlier version reused a score-side falloff radius and widening that silently
        // widened this gate until it bounded nothing.
        if (!FiniteFloatValidator.IsFiniteInRange(parsed.BorderRescueRadiusInTownGaps, 1.0f, 20.0f))
        {
            _logger.LogWarning($"ArmyTargetingConfigProvider: BorderRescueRadiusInTownGaps={parsed.BorderRescueRadiusInTownGaps} must be finite in [1,20], reverting to {defaults.BorderRescueRadiusInTownGaps}");
            parsed.BorderRescueRadiusInTownGaps = defaults.BorderRescueRadiusInTownGaps;
            rejected = true;
        }

        // Aggression multipliers inflate ourStrength BEFORE vanilla's `ourStrength < defender * 2`
        // siege veto, so an infinity here defeats that veto for every fortress on the map. Json.NET
        // parses 1e39, "Infinity" and a bare Infinity token into float.PositiveInfinity.
        foreach (var faction in new List<string>(parsed.FactionAggressionMultipliers.Keys))
        {
            float value = parsed.FactionAggressionMultipliers[faction];
            if (FiniteFloatValidator.IsFiniteInRange(value, 1.0f, 100.0f)) continue;

            _logger.LogWarning($"ArmyTargetingConfigProvider: FactionAggressionMultipliers['{faction}']={value} must be finite in [1,100], dropping it so the faction falls back to neutral");
            parsed.FactionAggressionMultipliers.Remove(faction);
            rejected = true;
        }

        parsed.PrimaryTheaterWeight   = ValidateWeight("PrimaryTheaterWeight",   parsed.PrimaryTheaterWeight,   defaults.PrimaryTheaterWeight,   ref rejected);
        parsed.SecondaryTheaterWeight = ValidateWeight("SecondaryTheaterWeight", parsed.SecondaryTheaterWeight, defaults.SecondaryTheaterWeight, ref rejected);
        parsed.ForeignTheaterWeight   = ValidateWeight("ForeignTheaterWeight",   parsed.ForeignTheaterWeight,   defaults.ForeignTheaterWeight,   ref rejected);

        // Ordering invariant: a foreign front must never outrank the attacker's own primary one.
        // Sign-flipping these three is the plausible hand edit that would quietly invert the whole
        // feature into "prefer the far war", which is the behaviour it exists to remove.
        if (parsed.ForeignTheaterWeight > parsed.SecondaryTheaterWeight || parsed.SecondaryTheaterWeight > parsed.PrimaryTheaterWeight)
        {
            _logger.LogWarning($"ArmyTargetingConfigProvider: theater weights must be ordered foreign({parsed.ForeignTheaterWeight}) <= secondary({parsed.SecondaryTheaterWeight}) <= primary({parsed.PrimaryTheaterWeight}), reverting all three to defaults");
            parsed.PrimaryTheaterWeight = defaults.PrimaryTheaterWeight;
            parsed.SecondaryTheaterWeight = defaults.SecondaryTheaterWeight;
            parsed.ForeignTheaterWeight = defaults.ForeignTheaterWeight;
            rejected = true;
        }

        // The King's Muster (#874): the floor keeps the discounted cost (vanilla's candidate ranking key) from truncating toward 0,
        // and 1 is the off value. A surcharge or a non-number reverts alone, as its siblings do.
        if (!FiniteFloatValidator.IsFiniteInRange(parsed.RulerCallCostFactor, ArmyTargetingConfig.MinRulerCallCostFactor, 1f))
        {
            _logger.LogWarning($"ArmyTargetingConfigProvider: RulerCallCostFactor={parsed.RulerCallCostFactor} must be finite in [{ArmyTargetingConfig.MinRulerCallCostFactor},1], reverting to {defaults.RulerCallCostFactor}");
            parsed.RulerCallCostFactor = defaults.RulerCallCostFactor;
            rejected = true;
        }

        parsed.ArmyShareOfWarParties = ValidateRange("ArmyShareOfWarParties", parsed.ArmyShareOfWarParties, ArmyTargetingConfig.MinArmyShareOfWarParties, 1f, defaults.ArmyShareOfWarParties, ref rejected);
        parsed.BesiegedFortDefenderMultiplier = ValidateRange("BesiegedFortDefenderMultiplier", parsed.BesiegedFortDefenderMultiplier, 1f, 10f, defaults.BesiegedFortDefenderMultiplier, ref rejected);
        parsed.ReliefThreatRadiusInTownGaps = ValidateRange("ReliefThreatRadiusInTownGaps", parsed.ReliefThreatRadiusInTownGaps, 0.1f, 10f, defaults.ReliefThreatRadiusInTownGaps, ref rejected);
        parsed.ReliefThreatStrengthRatio = ValidateRange("ReliefThreatStrengthRatio", parsed.ReliefThreatStrengthRatio, 0.1f, 5f, defaults.ReliefThreatStrengthRatio, ref rejected);
        parsed.ReliefThreatNearMultiplier = ValidateRange("ReliefThreatNearMultiplier", parsed.ReliefThreatNearMultiplier, 0.05f, 1f, defaults.ReliefThreatNearMultiplier, ref rejected);
        parsed.ReliefThreatEdgeMultiplier = ValidateRange("ReliefThreatEdgeMultiplier", parsed.ReliefThreatEdgeMultiplier, 0.05f, 1f, defaults.ReliefThreatEdgeMultiplier, ref rejected);
        ValidateReliefThreatOrdering(parsed, defaults, ref rejected);

        parsed.CapturedFortHold ??= new CapturedFortHoldConfig();
        ValidateCapturedFortHold(parsed.CapturedFortHold, ref rejected);

        parsed.Ladder ??= new LadderConfig();
        ValidateLadder(parsed.Ladder, ref rejected);

        if (rejected)
            _logger.LogWarning("ArmyTargetingConfigProvider: army_targeting.json contained invalid values. See prior warnings for details.");
        else
            _logger.LogInfo($"ArmyTargetingConfigProvider: Loaded army_targeting.json ({parsed.KingdomTheaters.Count} kingdoms across {parsed.Theaters.Count} theaters)");

        return parsed;
    }

    /// <summary>
    /// Hold the Walls (#871). Every field reverts alone to its compiled default; the two ordered pairs (release below hold
    /// cohesion, shortest below longest hold) revert both fields when violated. The hold length bounds sit inside the
    /// engine's own limits: above the 10 hours it already pauses a capturing army, and at most the 32 hour code cap that
    /// keeps a hold well inside the 48 hour inactivity disband (<see cref="CapturedFortHoldConfig.CodeCapHours"/>).
    /// </summary>
    private void ValidateCapturedFortHold(CapturedFortHoldConfig hold, ref bool rejected)
    {
        var defaults = new CapturedFortHoldConfig();
        hold.Sides = ValidateSides(hold.Sides, defaults.Sides, ref rejected);
        hold.Factions = ValidateFactions(hold.Factions, ref rejected);

        hold.MinCohesionToHold = ValidateHoldField("MinCohesionToHold", hold.MinCohesionToHold, 0f, 100f, defaults.MinCohesionToHold, ref rejected);
        hold.ReleaseCohesion = ValidateHoldField("ReleaseCohesion", hold.ReleaseCohesion, 0f, 100f, defaults.ReleaseCohesion, ref rejected);
        hold.ReleaseFoodDays = ValidateHoldField("ReleaseFoodDays", hold.ReleaseFoodDays, 0f, 30f, defaults.ReleaseFoodDays, ref rejected);
        hold.BaseHours = ValidateHoldField("BaseHours", hold.BaseHours, 1f, 100f, defaults.BaseHours, ref rejected);
        hold.PerTraitPointHours = ValidateHoldField("PerTraitPointHours", hold.PerTraitPointHours, 0f, 24f, defaults.PerTraitPointHours, ref rejected);

        float lowest = CapturedFortHoldConfig.VanillaPauseHours + 1f;
        hold.MinHours = ValidateHoldField("MinHours", hold.MinHours, lowest, CapturedFortHoldConfig.CodeCapHours, defaults.MinHours, ref rejected);
        hold.MaxHours = ValidateHoldField("MaxHours", hold.MaxHours, lowest, CapturedFortHoldConfig.CodeCapHours, defaults.MaxHours, ref rejected);

        // A release floor above the hold floor would end every hold on the hour after it began.
        if (hold.ReleaseCohesion > hold.MinCohesionToHold)
        {
            _logger.LogWarning($"ArmyTargetingConfigProvider: CapturedFortHold ReleaseCohesion({hold.ReleaseCohesion}) must not exceed MinCohesionToHold({hold.MinCohesionToHold}), reverting both to defaults");
            hold.MinCohesionToHold = defaults.MinCohesionToHold;
            hold.ReleaseCohesion = defaults.ReleaseCohesion;
            rejected = true;
        }

        if (hold.MinHours > hold.MaxHours)
        {
            _logger.LogWarning($"ArmyTargetingConfigProvider: CapturedFortHold MinHours({hold.MinHours}) must not exceed MaxHours({hold.MaxHours}), reverting both to defaults");
            hold.MinHours = defaults.MinHours;
            hold.MaxHours = defaults.MaxHours;
            rejected = true;
        }
    }

    private float ValidateHoldField(string name, float value, float min, float max, float fallback, ref bool rejected) =>
        ValidateRange("CapturedFortHold " + name, value, min, max, fallback, ref rejected);

    /// <summary>
    /// The consumer branches on these names, so an unknown one is dropped with a warning and never read as a side. The kept
    /// names are the canonical member names, once each. A list left with nothing reverts to the default: an empty list
    /// would switch the feature off, and the MCM switch is the place for that.
    /// </summary>
    private List<string> ValidateSides(List<string>? sides, List<string> fallback, ref bool rejected)
    {
        if (sides == null)
            return new List<string>(fallback);

        var kept = new List<string>(sides.Count);
        foreach (var name in sides)
        {
            if (!EnumNames.TryParse(name, out FactionSide side))
            {
                _logger.LogWarning($"ArmyTargetingConfigProvider: CapturedFortHold Sides lists '{name}', which is not Free, Neutral or Evil, skipping it");
                rejected = true;
                continue;
            }
            var canonical = side.ToString();
            if (!kept.Contains(canonical))
                kept.Add(canonical);
        }

        if (kept.Count == 0)
        {
            _logger.LogWarning($"ArmyTargetingConfigProvider: CapturedFortHold Sides has no valid side, reverting to {string.Join(", ", fallback)}");
            rejected = true;
            return new List<string>(fallback);
        }
        return kept;
    }

    /// <summary>
    /// Kingdom ids are matched by exact StringId, so a blank entry is dropped with a warning, the rest are trimmed and kept once
    /// each. No kingdom list exists at load; the shipped ids are checked by <c>WarTheaterConfigInvariantsTests</c>.
    /// </summary>
    private List<string> ValidateFactions(List<string>? factions, ref bool rejected)
    {
        var kept = new List<string>();
        if (factions == null)
            return kept;

        foreach (var raw in factions)
        {
            var id = raw?.Trim();
            if (string.IsNullOrEmpty(id))
            {
                _logger.LogWarning("ArmyTargetingConfigProvider: CapturedFortHold Factions lists a blank id, skipping it");
                rejected = true;
                continue;
            }
            if (!kept.Contains(id!))
                kept.Add(id!);
        }
        return kept;
    }

    // Weights are multipliers on a positive score. A negative weight would invert preference
    // (the AI would seek what it should avoid); zero would veto, which this design rejects.
    private float ValidateWeight(string name, float value, float fallback, ref bool rejected) =>
        ValidateRange(name, value, 0.01f, 10f, fallback, ref rejected);

    private float ValidateRange(string name, float value, float min, float max, float fallback, ref bool rejected)
    {
        if (FiniteFloatValidator.IsFiniteInRange(value, min, max)) return value;

        _logger.LogWarning($"ArmyTargetingConfigProvider: {name}={value} must be finite in [{min},{max}], reverting to {fallback}");
        rejected = true;
        return fallback;
    }

    private void ValidateReliefThreatOrdering(ArmyTargetingConfig parsed, ArmyTargetingConfig defaults, ref bool rejected)
    {
        if (parsed.ReliefThreatNearMultiplier <= parsed.ReliefThreatEdgeMultiplier)
            return;

        _logger.LogWarning(
            $"ArmyTargetingConfigProvider: ReliefThreatNearMultiplier({parsed.ReliefThreatNearMultiplier}) must not exceed ReliefThreatEdgeMultiplier({parsed.ReliefThreatEdgeMultiplier}), reverting both to defaults");
        parsed.ReliefThreatNearMultiplier = defaults.ReliefThreatNearMultiplier;
        parsed.ReliefThreatEdgeMultiplier = defaults.ReliefThreatEdgeMultiplier;
        rejected = true;
    }

    private void ValidateLadder(LadderConfig ladder, ref bool rejected)
    {
        var defaults = new LadderConfig();
        ladder.OverallScale = ValidateRange("Ladder OverallScale", ladder.OverallScale, 0.01f, 10f, defaults.OverallScale, ref rejected);
        ladder.ProductionExponent = ValidateRange("Ladder ProductionExponent", ladder.ProductionExponent, 0f, 2f, defaults.ProductionExponent, ref rejected);
        ladder.ExposureWeight = ValidateRange("Ladder ExposureWeight", ladder.ExposureWeight, 0f, 10f, defaults.ExposureWeight, ref rejected);
        ladder.ExposureRangeInTownGaps = ValidateRange("Ladder ExposureRangeInTownGaps", ladder.ExposureRangeInTownGaps, 0.1f, 10f, defaults.ExposureRangeInTownGaps, ref rejected);
        ladder.CrownMultiplier = ValidateRange("Ladder CrownMultiplier", ladder.CrownMultiplier, 1f, 50f, defaults.CrownMultiplier, ref rejected);
        ladder.KeyMultiplier = ValidateRange("Ladder KeyMultiplier", ladder.KeyMultiplier, 1f, 50f, defaults.KeyMultiplier, ref rejected);
        ladder.AttackTown = ValidateRange("Ladder AttackTown", ladder.AttackTown, 0.01f, 50f, defaults.AttackTown, ref rejected);
        ladder.AttackCastle = ValidateRange("Ladder AttackCastle", ladder.AttackCastle, 0.01f, 50f, defaults.AttackCastle, ref rejected);
        ladder.StarveTown = ValidateRange("Ladder StarveTown", ladder.StarveTown, 0.01f, 50f, defaults.StarveTown, ref rejected);
        ladder.WeakCampFactor = ValidateRange("Ladder WeakCampFactor", ladder.WeakCampFactor, 0.1f, 2f, defaults.WeakCampFactor, ref rejected);
        ladder.HomeSiegeWeakScale = ValidateRange("Ladder HomeSiegeWeakScale", ladder.HomeSiegeWeakScale, 0.05f, 1f, defaults.HomeSiegeWeakScale, ref rejected);
        ladder.HomeSiegeWeakFullDays = ValidateRange("Ladder HomeSiegeWeakFullDays", ladder.HomeSiegeWeakFullDays, 0f, 8f, defaults.HomeSiegeWeakFullDays, ref rejected);
        ladder.HomeSiegeWeakFadeDays = ValidateRange("Ladder HomeSiegeWeakFadeDays", ladder.HomeSiegeWeakFadeDays, 0f, 8.02f, defaults.HomeSiegeWeakFadeDays, ref rejected);
        ladder.RetakeTown = ValidateRange("Ladder RetakeTown", ladder.RetakeTown, 0.01f, 50f, defaults.RetakeTown, ref rejected);
        ladder.RetakeCastle = ValidateRange("Ladder RetakeCastle", ladder.RetakeCastle, 0.01f, 50f, defaults.RetakeCastle, ref rejected);
        ladder.DefendTown = ValidateRange("Ladder DefendTown", ladder.DefendTown, 0.01f, 50f, defaults.DefendTown, ref rejected);
        ladder.DefendCastle = ValidateRange("Ladder DefendCastle", ladder.DefendCastle, 0.01f, 50f, defaults.DefendCastle, ref rejected);
        ladder.VillageDefence = ValidateRange("Ladder VillageDefence", ladder.VillageDefence, 0.01f, 10f, defaults.VillageDefence, ref rejected);
        ladder.CoveredReliefMultiplier = ValidateRange("Ladder CoveredReliefMultiplier", ladder.CoveredReliefMultiplier, 0.001f, 1f, defaults.CoveredReliefMultiplier, ref rejected);
        ladder.AttackOdds = ValidateRange("Ladder AttackOdds", ladder.AttackOdds, 1f, 2f, defaults.AttackOdds, ref rejected);
        ladder.RetakeOdds = ValidateRange("Ladder RetakeOdds", ladder.RetakeOdds, 1f, 2f, defaults.RetakeOdds, ref rejected);
        ladder.StarveTownOdds = ValidateRange("Ladder StarveTownOdds", ladder.StarveTownOdds, 0.75f, 2f, defaults.StarveTownOdds, ref rejected);
        ladder.ReliefMinOdds = ValidateRange("Ladder ReliefMinOdds", ladder.ReliefMinOdds, 0f, 1f, defaults.ReliefMinOdds, ref rejected);
        ladder.CastleReliefMinOdds = ValidateRange("Ladder CastleReliefMinOdds", ladder.CastleReliefMinOdds, 0f, 2f, defaults.CastleReliefMinOdds, ref rejected);
        ladder.CoverOdds = ValidateRange("Ladder CoverOdds", ladder.CoverOdds, 1f, 3f, defaults.CoverOdds, ref rejected);
        ladder.CastleJoinOdds = ValidateRange("Ladder CastleJoinOdds", ladder.CastleJoinOdds, 1f, 6f, defaults.CastleJoinOdds, ref rejected);
        ladder.DefenderOddsCap = ValidateRange("Ladder DefenderOddsCap", ladder.DefenderOddsCap, 1f, 10f, defaults.DefenderOddsCap, ref rejected);

        if (ladder.KeyMultiplier > ladder.CrownMultiplier)
        {
            _logger.LogWarning($"ArmyTargetingConfigProvider: Ladder KeyMultiplier({ladder.KeyMultiplier}) must not exceed CrownMultiplier({ladder.CrownMultiplier}), reverting both to defaults");
            ladder.CrownMultiplier = defaults.CrownMultiplier;
            ladder.KeyMultiplier = defaults.KeyMultiplier;
            rejected = true;
        }

        if (!(ladder.HomeSiegeWeakFadeDays > ladder.HomeSiegeWeakFullDays))
        {
            _logger.LogWarning($"ArmyTargetingConfigProvider: Ladder HomeSiegeWeakFadeDays({ladder.HomeSiegeWeakFadeDays}) must exceed HomeSiegeWeakFullDays({ladder.HomeSiegeWeakFullDays}), reverting both to defaults");
            ladder.HomeSiegeWeakFullDays = defaults.HomeSiegeWeakFullDays;
            ladder.HomeSiegeWeakFadeDays = defaults.HomeSiegeWeakFadeDays;
            rejected = true;
        }
    }
}
