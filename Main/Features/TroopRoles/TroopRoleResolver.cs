using System;
using System.Collections.Generic;
using TAOM.Core.Domain;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// A troop's role and traits: its weight row plus its function row, scaled by its culture's row, plus its race's
/// row, with its own override last (docs/features/troop-roles.md). Pure: it reads the config and the race registry
/// and logs nothing, so it may run on any thread. Race names are turned into ids on first use, because the engine's
/// race registry is empty when the config loads and never validated by name (see RaceAbilityProfileResolver); a name
/// that is not a race simply gives no row. The maps are built once and then only read: a concurrent first build at
/// worst builds them twice. A troop with no row, no race row and no override gets <see cref="TroopRoleProfile.None"/>.
/// A hero is resolved by <see cref="ResolveHero"/>: his function row only, no weight row and no generated row. After the race row
/// and before the override, every conditional entry (#1652) whose <c>when</c> matches the mission's conditions is added, from the
/// weight row, the function row, the culture row and the race row in that order, by the same merge rule and without the culture's
/// scale. The conditions are an input, so the answer is pure; with <see cref="MissionConditions.Neutral"/> (outside a mission) no
/// conditional entry matches, and the answer is the role a troop has unconditionally.
/// </summary>
public class TroopRoleResolver
{
    private readonly ITroopRolesConfigProvider _configProvider;
    private readonly IRaceManager _raceManager;
    private volatile Maps? _maps;
    private volatile BaneBook? _banes;

    public TroopRoleResolver(ITroopRolesConfigProvider configProvider, IRaceManager raceManager)
    {
        _configProvider = configProvider;
        _raceManager = raceManager;
    }

    public bool HasAnyRows => _configProvider.GetConfig().HasAnyRows;

    /// <summary>The bands and scene table the mission's conditions are read with.</summary>
    public ConditionsConfig Conditions => _configProvider.GetConfig().Conditions;

    /// <summary>How far below the enemy's removed share a side's own must be for it to be winning (the board's setting).</summary>
    public float BoardMargin => _configProvider.GetConfig().Board.WinningMargin;

    /// <summary>The top of the morale drift, 50 to 100 (the data's <c>board.driftCeiling</c>, 100 by default): the sway runner raises a soldier's morale no higher than this.</summary>
    public float DriftCeiling => _configProvider.GetConfig().Board.DriftCeiling;

    /// <summary>True when some culture has a sway row (#1652 slices 5 and 6): the sway runner does nothing at all without one.</summary>
    public bool HasAnySway => _configProvider.GetConfig().HasAnySway;

    /// <summary>True when some culture's sway names a leader loss, so a general's fall is worth one pass over his team.</summary>
    public bool HasAnyLeaderLoss => _configProvider.GetConfig().HasAnyLeaderLoss;

    /// <summary>
    /// The data's bane rules (#1652 slice 8) with their race names resolved through the same lookup as every other race name here. Built once, on first use, which
    /// must be after the engine's race registry is filled (the runtime asks when a mission's gate opens). A rule that cannot resolve is left out and counted in
    /// the config's <c>SkippedRows</c>; the book's <c>Problems</c> say why, for the caller to log.
    /// </summary>
    public BaneBook BaneBook => _banes ?? BuildBaneBook();

    /// <summary>How many rows the data files gave: troops, races and trait overrides. For the armed check line.</summary>
    public int RowCount
    {
        get
        {
            var config = _configProvider.GetConfig();
            return config.Troops.Count + config.Races.Count + config.TraitOverrides.Count;
        }
    }

    public TroopRoleProfile Resolve(string? troopId, string? cultureId, int? raceId, in MissionConditions conditions = default)
    {
        var config = _configProvider.GetConfig();
        var maps = _maps ?? Build(config);
        TroopRoleRow? role = null;
        TraitSet? overrides = null;
        if (troopId != null)
        {
            config.Troops.TryGetValue(troopId, out role);
            config.TraitOverrides.TryGetValue(troopId, out overrides);
        }
        TraitSet? race = null;
        if (raceId.HasValue)
            maps.RaceTraits.TryGetValue(raceId.Value, out race);
        var sway = SwayOf(config, cultureId);
        var banner = BannerAurasOf(config, cultureId);
        if (role == null && overrides == null && race == null && sway == null && banner == null)
            return TroopRoleProfile.None;

        var roleTraits = role == null ? new TraitSet() : RoleTraits(config, role.Weight, role.Function, cultureId);
        var scope = new Scope(role?.Weight, role?.Function, cultureId, raceId);
        var traits = Compose(config, maps, roleTraits, race, scope, overrides, in conditions);
        return role == null
            ? new TroopRoleProfile(false, TroopRoleWeight.Medium, TroopRoleFunction.Line, traits, sway, banner)
            : new TroopRoleProfile(true, role.Weight, role.Function, traits, sway, banner);
    }

    /// <summary>
    /// A hero's role and traits: the commander row for the general of a side, the captain row for every other hero,
    /// scaled by his culture's row for that function, plus his race's row. A hero has no weight, so no weight row and no
    /// culture weight factor apply, and his id's generated row, if any, is not read. The profile's weight is the neutral
    /// Medium. The data gates reject a trait override that is not a generated troop, so a hero has none to read.
    /// </summary>
    public TroopRoleProfile ResolveHero(string? heroId, string? cultureId, int? raceId, bool isCommander, in MissionConditions conditions = default)
    {
        var config = _configProvider.GetConfig();
        var maps = _maps ?? Build(config);
        var function = isCommander ? TroopRoleFunction.Commander : TroopRoleFunction.Captain;
        TraitSet? race = null;
        if (raceId.HasValue)
            maps.RaceTraits.TryGetValue(raceId.Value, out race);

        var traits = Compose(config, maps, RoleTraits(config, null, function, cultureId), race, new Scope(null, function, cultureId, raceId), null, in conditions);
        return new TroopRoleProfile(true, TroopRoleWeight.Medium, function, traits, SwayOf(config, cultureId), BannerAurasOf(config, cultureId));
    }

    /// <summary>The culture's banner aura (#1652 slice 7); null for a culture with none and for a troop with no culture.</summary>
    private static AuraTrait[]? BannerAurasOf(TroopRolesConfig config, string? cultureId) =>
        cultureId != null && config.BannerAuras.TryGetValue(cultureId, out var auras) ? auras : null;

    /// <summary>The culture's sway row (#1652 slices 5 and 6); null for a culture with none and for a troop with no culture.</summary>
    private static SwayTrait? SwayOf(TroopRolesConfig config, string? cultureId) =>
        cultureId != null && config.Sways.TryGetValue(cultureId, out var sway) ? sway : null;

    /// <summary>The layer order both paths share: the role's traits, plus the race row, plus the matching conditional entries, then the override last.</summary>
    private static TroopTraits Compose(TroopRolesConfig config, Maps maps, TraitSet roleTraits, TraitSet? race, in Scope scope, TraitSet? overrides,
        in MissionConditions conditions)
    {
        List<DynamicRule>? rules = null;
        var merged = AddConditionals(config, maps, TraitMerge.Combine(roleTraits, 1f, race, 1f), in scope, in conditions, ref rules);
        return TroopTraitsBuilder.Build(TraitMerge.Replace(merged, overrides), maps.RaceIds, rules);
    }

    /// <summary>Neutral conditions are no mission: nothing is looked up. Otherwise the weight, function, culture and race entries, in that order.</summary>
    private static TraitSet AddConditionals(TroopRolesConfig config, Maps maps, TraitSet merged, in Scope scope, in MissionConditions conditions,
        ref List<DynamicRule>? rules)
    {
        if (!conditions.InMission)
            return merged;
        if (scope.Weight is { } weight && config.WeightConditionals.TryGetValue(weight, out var byWeight))
            merged = AddMatching(merged, byWeight, scope.Function, in conditions, ref rules);
        if (scope.Function is { } function && config.FunctionConditionals.TryGetValue(function, out var byFunction))
            merged = AddMatching(merged, byFunction, scope.Function, in conditions, ref rules);
        if (scope.CultureId != null && config.CultureConditionals.TryGetValue(scope.CultureId, out var byCulture))
            merged = AddMatching(merged, byCulture, scope.Function, in conditions, ref rules);
        if (scope.RaceId is { } raceId && maps.RaceConditionals.TryGetValue(raceId, out var byRace))
            merged = AddMatching(merged, byRace, scope.Function, in conditions, ref rules);
        return merged;
    }

    /// <summary>
    /// An entry whose static keys hold is baked into the row, or, when it has a dynamic key, kept as a <see cref="DynamicRule"/> whose
    /// condition is asked at each use. An entry whose static keys miss is dropped here, once.
    /// </summary>
    private static TraitSet AddMatching(TraitSet merged, List<ConditionalRow> entries, TroopRoleFunction? function, in MissionConditions conditions,
        ref List<DynamicRule>? rules)
    {
        foreach (var row in entries)
        {
            if (!row.When.Matches(in conditions) || !row.AppliesTo(function))
                continue;
            if (row.When.Dynamic is { } dynamic)
                (rules ??= new List<DynamicRule>()).Add(new DynamicRule(dynamic, TroopTraitsBuilder.BuildMight(row.Traits.Might),
                    TroopTraitsBuilder.BuildResist(row.Traits.Resist), row.Traits.HoldNerve == true));
            else
                merged = TraitMerge.Combine(merged, 1f, row.Traits, 1f);
        }
        return merged;
    }

    private static TraitSet RoleTraits(TroopRolesConfig config, TroopRoleWeight? weight, TroopRoleFunction function, string? cultureId)
    {
        var scale = 1f;
        var weightFactor = 1f;
        var functionFactor = 1f;
        if (cultureId != null && config.Cultures.TryGetValue(cultureId, out var culture))
        {
            scale = culture.Scale;
            weightFactor = weight.HasValue && culture.Weights.TryGetValue(weight.Value, out var byWeight) ? byWeight : 1f;
            functionFactor = culture.Functions.TryGetValue(function, out var byFunction) ? byFunction : 1f;
        }
        TraitSet? weightRow = null;
        if (weight.HasValue)
            config.Weights.TryGetValue(weight.Value, out weightRow);
        config.Functions.TryGetValue(function, out var functionRow);
        return TraitMerge.Combine(weightRow, scale * weightFactor, functionRow, scale * functionFactor);
    }

    private BaneBook BuildBaneBook()
    {
        var config = _configProvider.GetConfig();
        var book = BaneBook.Build(config.Banes, RaceIdOf);
        config.SkippedRows += book.SkippedRules;
        _banes = book;
        return book;
    }

    private Maps Build(TroopRolesConfig config)
    {
        var maps = new Maps();
        foreach (var pair in config.Races)
            if (RaceIdOf(pair.Key) is { } id)
                maps.RaceTraits[id] = pair.Value;
        foreach (var pair in config.RaceConditionals)
            if (RaceIdOf(pair.Key) is { } id)
                maps.RaceConditionals[id] = pair.Value;
        foreach (var name in RaceNames(config))
            if (RaceIdOf(name) is { } id)
                maps.RaceIds[name] = id;
        _maps = maps;
        return maps;
    }

    private int? RaceIdOf(string name) =>
        _raceManager.IsValidRaceName(name) ? _raceManager.GetRaceIdFromName(name) : (int?)null;

    private static IEnumerable<string> RaceNames(TroopRolesConfig config)
    {
        foreach (var set in AllSets(config))
            if (set.BonusVs?.Races != null)
                foreach (var name in set.BonusVs.Races.Keys)
                    yield return name;
    }

    private static IEnumerable<TraitSet> AllSets(TroopRolesConfig config)
    {
        foreach (var set in config.Weights.Values)
            yield return set;
        foreach (var set in config.Functions.Values)
            yield return set;
        foreach (var set in config.Races.Values)
            yield return set;
        foreach (var set in config.TraitOverrides.Values)
            yield return set;
        foreach (var set in ConditionalSets(config))
            yield return set;
    }

    /// <summary>The trait rows of every conditional entry, so a race named only inside one still gets its id.</summary>
    private static IEnumerable<TraitSet> ConditionalSets(TroopRolesConfig config)
    {
        foreach (var rows in config.WeightConditionals.Values)
            foreach (var row in rows)
                yield return row.Traits;
        foreach (var rows in config.FunctionConditionals.Values)
            foreach (var row in rows)
                yield return row.Traits;
        foreach (var rows in config.CultureConditionals.Values)
            foreach (var row in rows)
                yield return row.Traits;
        foreach (var rows in config.RaceConditionals.Values)
            foreach (var row in rows)
                yield return row.Traits;
    }

    /// <summary>What a troop's conditional entries are looked up by: its weight and function when it has a role, its culture and its race.</summary>
    private readonly struct Scope
    {
        public Scope(TroopRoleWeight? weight, TroopRoleFunction? function, string? cultureId, int? raceId)
        {
            Weight = weight;
            Function = function;
            CultureId = cultureId;
            RaceId = raceId;
        }

        public TroopRoleWeight? Weight { get; }

        public TroopRoleFunction? Function { get; }

        public string? CultureId { get; }

        public int? RaceId { get; }
    }

    private sealed class Maps
    {
        public Dictionary<int, TraitSet> RaceTraits { get; } = new Dictionary<int, TraitSet>();

        public Dictionary<int, List<ConditionalRow>> RaceConditionals { get; } = new Dictionary<int, List<ConditionalRow>>();

        public Dictionary<string, int> RaceIds { get; } = new Dictionary<string, int>(StringComparer.Ordinal);
    }
}
