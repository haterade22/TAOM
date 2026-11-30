using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using TAOM.Adapters;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Core.Validation;
using TAOM.Features.CultureDoctrine.Domain;

namespace TAOM.Features.CultureDoctrine;

/// <summary>
/// Validating boundary loader for <c>culture_doctrine/culture_doctrines.json</c>
/// (SignatureStrikesConfigProvider pattern): a missing file gives the vanilla-equivalent catalog
/// with a warning, a parse failure the same with an error, and a parseable-but-invalid row
/// reverts its bad field or is dropped with a warning (csharp-architecture.md "Config Providers
/// MUST Validate"). A tactic id the roster could never match is dropped rather than kept, because
/// a row the author believes is live must not be silent.
/// </summary>
public sealed class CultureDoctrineConfigProvider : ICultureDoctrineConfigProvider
{
    private static readonly JsonSerializerSettings SerializerSettings = new JsonSerializerSettings
    {
        ObjectCreationHandling = ObjectCreationHandling.Replace,
    };

    // Five times vanilla's weight already pins a tactic; the 1.5x switch hysteresis in
    // TeamAIComponent.MakeDecision makes anything larger indistinguishable from "always".
    private const float MinMultiplier = 0f;
    private const float MaxMultiplier = 5f;
    private const int MinTacticsFloor = 0;
    private const int MaxTacticsFloor = 300;

    private readonly IPathService _pathService;
    private readonly IModLogger _logger;
    private readonly Lazy<DoctrineCatalog> _catalog;

    public CultureDoctrineConfigProvider(IPathService pathService, IModLogger logger)
    {
        _pathService = pathService;
        _logger = logger;
        _catalog = new Lazy<DoctrineCatalog>(Load);
    }

    public DoctrineCatalog GetCatalog() => _catalog.Value;

    private DoctrineCatalog Load()
    {
        var path = Path.Combine(_pathService.ModuleDataPath, "culture_doctrine", "culture_doctrines.json");
        if (!File.Exists(path))
        {
            _logger.LogWarning($"CultureDoctrineConfigProvider: culture_doctrines.json not found at {path}, using the vanilla-equivalent doctrine for every culture");
            return DoctrineCatalog.VanillaEquivalent();
        }

        CultureDoctrineConfig parsed;
        try
        {
            parsed = JsonConvert.DeserializeObject<CultureDoctrineConfig>(File.ReadAllText(path), SerializerSettings)
                ?? new CultureDoctrineConfig();
        }
        catch (Exception ex)
        {
            _logger.LogError($"CultureDoctrineConfigProvider: Failed to parse culture_doctrines.json: {ex.Message}");
            return DoctrineCatalog.VanillaEquivalent();
        }

        return Validate(parsed);
    }

    private DoctrineCatalog Validate(CultureDoctrineConfig parsed)
    {
        var rejected = false;
        if (parsed.Doctrines == null)
        {
            _logger.LogWarning("CultureDoctrineConfigProvider: doctrines is null, using the vanilla-equivalent doctrine for every culture");
            _logger.LogWarning("CultureDoctrineConfigProvider: culture_doctrines.json contained invalid values. See prior warnings for details.");
            return new DoctrineCatalog(parsed.Enabled, DoctrineCatalog.VanillaDefault(), Array.Empty<Doctrine>());
        }

        var engagement = ValidateEngagement(parsed.Engagement, ref rejected);
        var horseStand = ValidateHorseStand(parsed.HorseStand, ref rejected);
        Doctrine? fallback = null;
        var cultures = new List<Doctrine>();
        foreach (var pair in parsed.Doctrines)
        {
            var key = pair.Key?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(key))
            {
                _logger.LogWarning("CultureDoctrineConfigProvider: a doctrine has an empty culture key, dropping it");
                rejected = true;
                continue;
            }
            if (pair.Value?.Tactics == null)
            {
                _logger.LogWarning($"CultureDoctrineConfigProvider: doctrines['{key}'].tactics is null, dropping the doctrine");
                rejected = true;
                continue;
            }

            var isDefault = key == DoctrineCatalog.DefaultKey;
            var doctrine = new Doctrine(key!, ValidateRows(key!, pair.Value.Tactics, ref rejected), isDefault,
                ValidateMorale(key!, pair.Value.Morale, ref rejected),
                ValidateAggression(key!, pair.Value.Aggression, ref rejected),
                ValidateFormations(key!, pair.Value.Formations, pair.Value.RoleFormations, ref rejected),
                pair.Value.HorseStand == null ? null : new HorseStandPolicy(pair.Value.HorseStand.Dismount));
            if (isDefault)
                fallback = doctrine;
            else
                cultures.Add(doctrine);
        }

        if (fallback == null)
        {
            _logger.LogWarning("CultureDoctrineConfigProvider: no 'default' doctrine, cultures without a row get the vanilla-equivalent default");
            rejected = true;
            fallback = DoctrineCatalog.VanillaDefault();
        }

        if (rejected)
            _logger.LogWarning("CultureDoctrineConfigProvider: culture_doctrines.json contained invalid values. See prior warnings for details.");
        else
            _logger.LogInfo($"CultureDoctrineConfigProvider: Loaded culture_doctrines.json ({cultures.Count} culture doctrine(s) plus default)");

        return new DoctrineCatalog(parsed.Enabled, fallback, cultures, engagement, horseStand);
    }

    private EngagementTunables ValidateEngagement(EngagementConfig? engagement, ref bool rejected)
    {
        if (engagement == null)
            return EngagementTunables.Default;
        var d = EngagementTunables.Default;
        return new EngagementTunables(
            Metres("cavalryMattersMetres", engagement.CavalryMattersMetres, d.CavalryMattersMetres, ref rejected),
            Metres("highGroundMaxMetres", engagement.HighGroundMaxMetres, d.HighGroundMaxMetres, ref rejected),
            Metres("holdWhenEnemyWithinMetres", engagement.HoldWhenEnemyWithinMetres, d.HoldWhenEnemyWithinMetres, ref rejected));
    }

    private HorseStandTunables ValidateHorseStand(HorseStandConfig? stand, ref bool rejected)
    {
        if (stand == null)
            return HorseStandTunables.Default;
        var d = HorseStandTunables.Default;
        return new HorseStandTunables(
            StandField("enemyCavalryShare", stand.EnemyCavalryShare, HorseStandTunables.MinCavalryShare, HorseStandTunables.MaxCavalryShare, d.EnemyCavalryShare, ref rejected),
            StandField("outnumberedRatio", stand.OutnumberedRatio, HorseStandTunables.MinOutnumberedRatio, HorseStandTunables.MaxOutnumberedRatio, d.OutnumberedRatio, ref rejected),
            StandField("polearmFavor", stand.PolearmFavor, HorseStandTunables.MinPolearmFavor, HorseStandTunables.MaxPolearmFavor, d.PolearmFavor, ref rejected));
    }

    // FiniteFloatValidator FIRST (inside IsFiniteInRange): a bare range check is false for NaN and would pass it.
    private float StandField(string name, float value, float min, float max, float fallback, ref bool rejected)
    {
        if (FiniteFloatValidator.IsFiniteInRange(value, min, max))
            return value;
        _logger.LogWarning($"CultureDoctrineConfigProvider: horseStand.{name} = {value} is not a finite value in [{min}, {max}], reverting to {fallback}");
        rejected = true;
        return fallback;
    }

    private float Metres(string name, float value, float fallback, ref bool rejected)
    {
        if (FiniteFloatValidator.IsFiniteInRange(value, EngagementTunables.MinMetres, EngagementTunables.MaxMetres))
            return value;
        _logger.LogWarning($"CultureDoctrineConfigProvider: engagement.{name} = {value} is not a finite value in [{EngagementTunables.MinMetres}, {EngagementTunables.MaxMetres}], reverting to {fallback}");
        rejected = true;
        return fallback;
    }

    private IReadOnlyList<TacticEntry> ValidateRows(string culture, List<TacticEntryConfig> rows, ref bool rejected)
    {
        var kept = new List<TacticEntry>(rows.Count);
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var field = $"doctrines['{culture}'].tactics[{i}]";
            if (row == null)
            {
                _logger.LogWarning($"CultureDoctrineConfigProvider: {field} is null, dropping the row");
                rejected = true;
                continue;
            }
            if (!DoctrineTacticIds.TryParse(row.Id, out var tactic))
            {
                _logger.LogWarning($"CultureDoctrineConfigProvider: {field}.id = '{row.Id}' is not a doctrine tactic ({string.Join(", ", DoctrineTacticIds.All)}), dropping the row");
                rejected = true;
                continue;
            }

            // FiniteFloatValidator FIRST: a bare range check is false for NaN and would pass it.
            var multiplier = row.Multiplier;
            if (!FiniteFloatValidator.IsFiniteInRange(multiplier, MinMultiplier, MaxMultiplier))
            {
                _logger.LogWarning($"CultureDoctrineConfigProvider: {field}.multiplier = {multiplier} is not a finite value in [{MinMultiplier}, {MaxMultiplier}], reverting to 1");
                rejected = true;
                multiplier = 1f;
            }

            var minTactics = row.MinTactics;
            if (minTactics < MinTacticsFloor || minTactics > MaxTacticsFloor)
            {
                _logger.LogWarning($"CultureDoctrineConfigProvider: {field}.minTactics = {minTactics} is outside [{MinTacticsFloor}, {MaxTacticsFloor}], reverting to 0");
                rejected = true;
                minTactics = 0;
            }

            if (!DoctrineTacticIds.TryParseSide(row.Side, out var side))
            {
                _logger.LogWarning($"CultureDoctrineConfigProvider: {field}.side = '{row.Side}' is not any, attacker or defender, reverting to any");
                rejected = true;
                side = DoctrineSide.Any;
            }

            kept.Add(new TacticEntry(tactic, multiplier, minTactics, side));
        }
        return kept;
    }

    private CultureMorale ValidateMorale(string culture, MoraleConfig? morale, ref bool rejected)
    {
        if (morale == null)
            return CultureMorale.Vanilla;
        var bravery = morale.Bravery;
        if (!FiniteFloatValidator.IsFiniteInRange(bravery, CultureMorale.MinBravery, CultureMorale.MaxBravery))
        {
            _logger.LogWarning($"CultureDoctrineConfigProvider: doctrines['{culture}'].morale.bravery = {bravery} is not a finite value in [{CultureMorale.MinBravery}, {CultureMorale.MaxBravery}], reverting to 0");
            rejected = true;
            bravery = 0f;
        }
        return new CultureMorale(morale.NeverRout, bravery,
            ValidateNeverRoutFromTier(culture, morale.NeverRoutFromTier, ref rejected),
            ValidateBraveryByTier(culture, morale.BraveryByTier, ref rejected));
    }

    /// <summary>A whole number from 0 to the top tier. Anything else reverts to no floor, so a typo never makes a tier hold by accident.</summary>
    private int? ValidateNeverRoutFromTier(string culture, double? value, ref bool rejected)
    {
        if (!value.HasValue)
            return null;
        var tier = value.Value;
        if (FiniteFloatValidator.IsFiniteInRange(tier, 0.0, TroopTier.Max) && tier == Math.Floor(tier))
            return (int)tier;
        _logger.LogWarning($"CultureDoctrineConfigProvider: doctrines['{culture}'].morale.neverRoutFromTier = {tier} is not a whole tier from 0 to {TroopTier.Max}, reverting to no tier floor");
        rejected = true;
        return null;
    }

    /// <summary>
    /// A key is a tier number written the plain way ("3", not "03" or " 3"); a value is a finite number in the bravery range.
    /// A bad entry is dropped and the good ones stay.
    /// </summary>
    private Dictionary<int, float>? ValidateBraveryByTier(string culture, Dictionary<string, float>? rows, ref bool rejected)
    {
        if (rows == null || rows.Count == 0)
            return null;
        var kept = new Dictionary<int, float>();
        foreach (var pair in rows)
        {
            if (!int.TryParse(pair.Key, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var tier)
                || tier.ToString(System.Globalization.CultureInfo.InvariantCulture) != pair.Key || !CultureMorale.IsTier(tier))
            {
                _logger.LogWarning($"CultureDoctrineConfigProvider: doctrines['{culture}'].morale.braveryByTier has the key '{pair.Key}', which is not a tier from 0 to {TroopTier.Max}, dropping it");
                rejected = true;
                continue;
            }

            if (!FiniteFloatValidator.IsFiniteInRange(pair.Value, CultureMorale.MinBravery, CultureMorale.MaxBravery))
            {
                _logger.LogWarning($"CultureDoctrineConfigProvider: doctrines['{culture}'].morale.braveryByTier['{pair.Key}'] = {pair.Value} is not a finite value in [{CultureMorale.MinBravery}, {CultureMorale.MaxBravery}], dropping it");
                rejected = true;
                continue;
            }

            kept[tier] = pair.Value;
        }
        return kept;
    }

    private CultureAggression ValidateAggression(string culture, AggressionConfig? aggression, ref bool rejected)
    {
        if (aggression == null)
            return CultureAggression.Vanilla;
        return new CultureAggression(
            Multiplier(culture, "attack", aggression.Attack, ref rejected),
            Multiplier(culture, "shield", aggression.Shield, ref rejected),
            Multiplier(culture, "shooterError", aggression.ShooterError, ref rejected),
            Multiplier(culture, "chargeDistance", aggression.ChargeDistance, ref rejected));
    }

    private float Multiplier(string culture, string name, float value, ref bool rejected)
    {
        if (FiniteFloatValidator.IsFiniteInRange(value, CultureAggression.MinMultiplier, CultureAggression.MaxMultiplier))
            return value;
        _logger.LogWarning($"CultureDoctrineConfigProvider: doctrines['{culture}'].aggression.{name} = {value} is not a finite value in [{CultureAggression.MinMultiplier}, {CultureAggression.MaxMultiplier}], reverting to 1");
        rejected = true;
        return 1f;
    }

    private FormationRouting ValidateFormations(string culture, Dictionary<string, string>? formations, Dictionary<string, string>? roleFormations, ref bool rejected)
    {
        var byTroop = ValidateClassRows(culture, "formations", "troop id", formations, ref rejected);
        var byFunction = ValidateClassRows(culture, "roleFormations", "function", roleFormations, ref rejected);
        return byTroop.Count == 0 && byFunction.Count == 0
            ? FormationRouting.None
            : new FormationRouting(byTroop, byFunction);
    }

    /// <summary>Key to formation class rows (a troop id or a role function name): an empty key or a class that is not one of the
    /// eight names drops the row with one warning, and the others stay.</summary>
    private Dictionary<string, TaleWorlds.Core.FormationClass> ValidateClassRows(string culture, string block, string keyKind, Dictionary<string, string>? rows, ref bool rejected)
    {
        var kept = new Dictionary<string, TaleWorlds.Core.FormationClass>(StringComparer.Ordinal);
        if (rows == null)
            return kept;
        foreach (var pair in rows)
        {
            var key = pair.Key?.Trim();
            if (string.IsNullOrEmpty(key))
            {
                _logger.LogWarning($"CultureDoctrineConfigProvider: doctrines['{culture}'].{block} has an empty {keyKind}, dropping the row");
                rejected = true;
                continue;
            }
            if (!FormationRouting.TryParseClass(pair.Value, out var formationClass))
            {
                _logger.LogWarning($"CultureDoctrineConfigProvider: doctrines['{culture}'].{block}['{key}'] = '{pair.Value}' is not a formation class ({string.Join(", ", FormationRouting.RoutableNames)}), dropping the row");
                rejected = true;
                continue;
            }
            kept[key!] = formationClass;
        }
        return kept;
    }
}
