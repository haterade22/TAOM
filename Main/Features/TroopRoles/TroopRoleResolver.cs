using System;
using System.Collections.Generic;
using TAOM.Core.Domain;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// A troop's role and traits: its weight row plus its function row, scaled by its culture's row, plus its race's
/// row, with its own override last (docs/features/troop-roles.md). Pure: it reads the config and the race registry
/// and logs nothing, so it may run on any thread. Race names are turned into ids on first use, because the engine's
/// race registry is empty when the config loads and never validated by name; a name
/// that is not a race simply gives no row. The maps are built once and then only read: a concurrent first build at
/// worst builds them twice. A troop with no row, no race row and no override gets <see cref="TroopRoleProfile.None"/>.
/// A hero is resolved by <see cref="ResolveHero"/>: his function row only, no weight row and no generated row. After the race row
/// and before the override, every conditional entry (#1652) whose <c>when</c> matches the mission's conditions is added, from the
/// weight row, the function row, the culture row and the race row in that order, by the same merge rule and without the culture's
/// scale. The conditions are an input, so the answer is pure; with <see cref="MissionConditions.Neutral"/> (outside a mission) no
/// conditional entry matches, and the answer is the role a troop has unconditionally. A troop on the assassins list (#1670 slice 2) has the assassins row
/// added to his role's traits, times the tier factor his culture's specialties give the mark (one when they name none; never the culture's scale), so the
/// override still replaces it; his role does not change. The assassins ranged row is added the same way only when his function shoots (review L7-1). A troop of the <c>uniqueTroops</c> block (#1716) takes the
/// Unique tier for his function and his mark, which is at least the tier his culture gives either; his weight keeps the culture's. The block is one set of ids, asked once
/// for each resolve, and the profile cache resolves a character once, so a battle pays no string work for it for each agent.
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

    /// <summary>The careers block (#1690 slice 5): the theme of a career's hero and of his soldiers.</summary>
    public CareerEffectsConfig Careers => _configProvider.GetConfig().Careers;

    /// <summary>True when any row of the data names a role effect (#1690), or the careers block gives a share. It walks every row, so it is asked once, when a mission's gate opens.</summary>
    public bool HasAnyEffect
    {
        get
        {
            if (_configProvider.GetConfig().Careers.HasRows)
                return true;
            foreach (var set in AllSets(_configProvider.GetConfig()))
                if (set.Bleed != null || set.Puncture != null || set.Sunder != null || set.Stun != null || set.Suppress != null || set.Demoralize != null || set.Slow != null || set.Wheels != null || set.Unsteady != null || set.ChargeDefence != null || set.Fearless == true || set.Reckless != null || set.Poison != null || set.PoisonBlade != null || set.Hearten != null)
                    return true;
            return false;
        }
    }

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
        var assassin = troopId != null && config.AssassinTraits != null && config.Assassins.Contains(troopId);
        if (role == null && overrides == null && race == null && sway == null && banner == null && !assassin)
            return TroopRoleProfile.None;

        var specialties = SpecialtiesOf(config, cultureId);
        var unique = role != null && config.UniqueTroopIds.Contains(troopId!);
        var roleTraits = role == null ? new TraitSet() : RoleTraits(config, role.Weight, role.Function, cultureId, specialties, role.Variants, unique);
        var markTier = !assassin ? TroopRoleTier.None : unique ? TroopRoleTier.Unique : specialties.Assassin;
        if (assassin)
            roleTraits = AddMark(config, roleTraits, role?.Function, TierFactor(config, markTier));
        var scope = new Scope(role?.Weight, role?.Function, cultureId, raceId, troopId);
        var traits = Compose(config, maps, roleTraits, race, scope, overrides, in conditions);
        return role == null
            ? new TroopRoleProfile(false, TroopRoleWeight.Medium, TroopRoleFunction.Line, traits, sway, banner, isAssassin: assassin, assassinTier: markTier)
            : new TroopRoleProfile(true, role.Weight, role.Function, traits, sway, banner, unique ? TroopRoleTier.Unique : TierOf(specialties.Functions, role.Function),
                TierOf(specialties.Weights, role.Weight), assassin, markTier);
    }

    /// <summary>
    /// The roles a culture has made its own and their tiers (#1670): the same lookup <see cref="Resolve"/> scales by, so a page built from it cannot
    /// disagree with the battle. The shared empty row for a null culture, a culture with no row, and a culture that names none.
    /// </summary>
    public SpecialtyRow SpecialtiesOf(string? cultureId) => SpecialtiesOf(_configProvider.GetConfig(), cultureId);

    /// <summary>What the function's own conditional rows give against missiles while its formation is in the shield wall, for the troop page (#1690 slice 4); zero with none.</summary>
    public float ShieldWallMissilePercent(TroopRoleFunction function)
    {
        var percent = 0f;
        if (_configProvider.GetConfig().FunctionConditionals.TryGetValue(function, out var rows))
            foreach (var row in rows)
                if (row.When.Dynamic is { ShieldWall: true })
                    percent += row.Traits.Resist?.MissilePercent ?? 0f;
        return percent;
    }

    /// <summary>
    /// True when a shield-wall-only conditional row gives the troop <c>holdBlock</c> in every battle, for the troop page (#1727).
    /// Matches only rows whose sole condition is <c>shieldWall: true</c> with no static condition, so the page promises nothing
    /// that depends on another battle condition. A hero is asked with a null id.
    /// </summary>
    public bool ShieldWallHoldsBlock(string? troopId, string? cultureId, TroopRoleFunction? function, int? raceId = null, TroopRoleWeight? weight = null)
    {
        var config = _configProvider.GetConfig();
        if (weight is { } w && config.WeightConditionals.TryGetValue(w, out var byWeight) && HasWallHoldBlock(byWeight, function, troopId))
            return true;
        if (function is { } fn && config.FunctionConditionals.TryGetValue(fn, out var byFunction) && HasWallHoldBlock(byFunction, function, troopId))
            return true;
        if (cultureId != null && config.CultureConditionals.TryGetValue(cultureId, out var byCulture) && HasWallHoldBlock(byCulture, function, troopId))
            return true;
        if (raceId is { } rid)
        {
            var maps = _maps ?? Build(config);
            if (maps.RaceConditionals.TryGetValue(rid, out var byRace) && HasWallHoldBlock(byRace, function, troopId))
                return true;
        }
        return false;
    }

    private static bool HasWallHoldBlock(List<ConditionalRow> rows, TroopRoleFunction? function, string? troopId)
    {
        foreach (var row in rows)
            if (row.Traits.HoldBlock == true && IsWallOnly(row.When) && row.AppliesTo(function, troopId))
                return true;
        return false;
    }

    private static bool IsWallOnly(ConditionWhen when) =>
        when.Any == null && when.Light == null && when.Weather == null && when.Grounds == null && when.Siege == null
        && when.Dynamic is { ShieldWall: true, Braced: false, Still: false, InBody: 0, Winning: null, LeaderDead: null } d
        && float.IsNaN(d.OutnumberedFrom) && float.IsNaN(d.HealthBelow);

    /// <summary>
    /// What the troop's culture conditional rows give against missiles in a forest, and in a forest or at night, for the troop page (#1720); zero with none. The two add in a forest, so each has its
    /// own line. Matches only pure forest entries and two-branch forest-or-night <c>any</c> entries, so the page promises nothing that depends on more. A hero is asked with a null id, as the battle does.
    /// </summary>
    public (float Forest, float ForestOrNight) WoodlandMissileResist(string? troopId, string? cultureId, TroopRoleFunction? function)
    {
        if (cultureId == null || !_configProvider.GetConfig().CultureConditionals.TryGetValue(cultureId, out var rows))
            return (0f, 0f);
        var forest = 0f;
        var forestOrNight = 0f;
        foreach (var row in rows)
        {
            var missile = row.Traits.Resist?.MissilePercent ?? 0f;
            if (!(missile > 0f) || row.When.HasDynamic || !row.AppliesTo(function, troopId))
                continue;
            if (IsForestOnly(row.When))
                forest += missile;
            else if (IsForestOrNight(row.When))
                forestOrNight += missile;
        }
        return (forest, forestOrNight);
    }

    private static bool IsForestOnly(ConditionWhen when) =>
        when.Any == null && when.Light == null && when.Weather == null && when.Siege == null && !when.HasDynamic
        && when.Grounds is { Count: 1 } grounds && grounds[0] == GroundCondition.Forest;

    private static bool IsNightOnly(ConditionWhen when) =>
        when.Any == null && when.Light == LightCondition.Night && when.Weather == null && when.Siege == null && !when.HasDynamic
        && when.Grounds == null;

    private static bool IsForestOrNight(ConditionWhen when) =>
        when.Any is { Count: 2 } any && ((IsForestOnly(any[0]) && IsNightOnly(any[1])) || (IsNightOnly(any[0]) && IsForestOnly(any[1])));

    /// <summary>
    /// The troops the <c>uniqueTroops</c> block lists for a culture (#1716), in file order, each with the function its generated row gives it; an id with no row is left out.
    /// Empty for a null culture and a culture with none. The kingdom pages read it beside <see cref="SpecialtiesOf(string?)"/>, so a page lists what the battle scales.
    /// </summary>
    public IReadOnlyList<UniqueTroopRef> UniqueTroopsOf(string? cultureId)
    {
        var config = _configProvider.GetConfig();
        var found = new List<UniqueTroopRef>();
        if (cultureId != null && config.UniqueTroops.TryGetValue(cultureId, out var ids))
            foreach (var id in ids)
                if (config.Troops.TryGetValue(id, out var row))
                    found.Add(new UniqueTroopRef(id, row.Function));
        return found;
    }

    private static SpecialtyRow SpecialtiesOf(TroopRolesConfig config, string? cultureId) =>
        cultureId != null && config.Cultures.TryGetValue(cultureId, out var culture) ? culture.Specialties : SpecialtyRow.Empty;

    private static TroopRoleTier TierOf<TKey>(IReadOnlyDictionary<TKey, TroopRoleTier> tiers, TKey key) =>
        tiers.TryGetValue(key, out var tier) ? tier : TroopRoleTier.None;

    /// <summary>
    /// True when the data marks somebody (#1670 slice 2): the assassins row loaded and its list names a troop. A kingdom page names the mark among a culture's
    /// specialties only then, so it never names a mark the battle does not give (outside review R1-F5).
    /// </summary>
    public bool HasAssassinMark
    {
        get
        {
            var config = _configProvider.GetConfig();
            return config.AssassinTraits != null && config.Assassins.Count > 0;
        }
    }

    /// <summary>True when the item is a war machine's mount (#1670 review L5-1, <see cref="TroopRolesConfig.WarMachineMounts"/>): the ram and the mount weakness need it. False for a null id.</summary>
    public bool IsWarMachineMount(string? itemId) => itemId != null && _configProvider.GetConfig().WarMachineMounts.Contains(itemId);

    /// <summary>The functions that shoot (#1670 review L7-1): only a listed troop of one of these takes the mark's ranged row.</summary>
    private static bool Shoots(TroopRoleFunction? function) =>
        function == TroopRoleFunction.Bowman || function == TroopRoleFunction.Crossbowman || function == TroopRoleFunction.HorseArcher
        || function == TroopRoleFunction.Skirmisher || function == TroopRoleFunction.HybridArcher || function == TroopRoleFunction.Longbowman
        || function == TroopRoleFunction.MountedSkirmisher;

    /// <summary>The mark's row, and its ranged row for a troop whose function shoots, both at the tier factor his culture gives the mark, or the Unique factor for a troop of <c>uniqueTroops</c>.</summary>
    private static TraitSet AddMark(TroopRolesConfig config, TraitSet roleTraits, TroopRoleFunction? function, float factor)
    {
        var marked = TraitMerge.Combine(roleTraits, 1f, config.AssassinTraits, factor);
        return Shoots(function) && config.AssassinRangedTraits != null ? TraitMerge.Combine(marked, 1f, config.AssassinRangedTraits, factor) : marked;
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

        var traits = Compose(config, maps, RoleTraits(config, null, function, cultureId, SpecialtyRow.Empty, Array.Empty<string>(), false), race, new Scope(null, function, cultureId, raceId, null), null, in conditions);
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
            merged = AddMatching(merged, byWeight, scope.Function, scope.TroopId, in conditions, ref rules);
        if (scope.Function is { } function && config.FunctionConditionals.TryGetValue(function, out var byFunction))
            merged = AddMatching(merged, byFunction, scope.Function, scope.TroopId, in conditions, ref rules);
        if (scope.CultureId != null && config.CultureConditionals.TryGetValue(scope.CultureId, out var byCulture))
            merged = AddMatching(merged, byCulture, scope.Function, scope.TroopId, in conditions, ref rules);
        if (scope.RaceId is { } raceId && maps.RaceConditionals.TryGetValue(raceId, out var byRace))
            merged = AddMatching(merged, byRace, scope.Function, scope.TroopId, in conditions, ref rules);
        return merged;
    }

    /// <summary>
    /// An entry whose static keys hold is baked into the row, or, when it has a dynamic key, kept as a <see cref="DynamicRule"/> whose
    /// condition is asked at each use. An entry whose static keys miss is dropped here, once.
    /// </summary>
    private static TraitSet AddMatching(TraitSet merged, List<ConditionalRow> entries, TroopRoleFunction? function, string? troopId, in MissionConditions conditions,
        ref List<DynamicRule>? rules)
    {
        foreach (var row in entries)
        {
            if (!row.When.Matches(in conditions) || !row.AppliesTo(function, troopId))
                continue;
            if (row.When.Dynamic is { } dynamic)
                (rules ??= new List<DynamicRule>()).Add(new DynamicRule(dynamic, TroopTraitsBuilder.BuildMight(row.Traits.Might),
                    TroopTraitsBuilder.BuildResist(row.Traits.Resist), row.Traits.HoldNerve == true, row.Traits.HoldBlock == true));
            else
                merged = TraitMerge.Combine(merged, 1f, row.Traits, 1f);
        }
        return merged;
    }

    /// <summary>
    /// The weight row and the function row, each times the culture's scale and the factor for that row: the tier's factor when the culture names the role
    /// in <paramref name="specialties"/> (#1670), else the culture's own multiplier, else one. A hero passes the empty row and no unique flag, so no tier reaches him. A troop of the <c>uniqueTroops</c> block (#1716) passes <paramref name="unique"/>: the Unique tier's factor replaces the function's, the highest tier whatever the culture names; its weight keeps the culture's. The troop's
    /// <paramref name="variants"/> (#1691) are added to the function row at factor one first, so the culture's factor multiplies the sum.
    /// </summary>
    private static TraitSet RoleTraits(TroopRolesConfig config, TroopRoleWeight? weight, TroopRoleFunction function, string? cultureId, SpecialtyRow specialties,
        IReadOnlyList<string> variants, bool unique)
    {
        var scale = 1f;
        var weightFactor = 1f;
        var functionFactor = 1f;
        if (cultureId != null && config.Cultures.TryGetValue(cultureId, out var culture))
        {
            scale = culture.Scale;
            if (weight.HasValue && specialties.Weights.TryGetValue(weight.Value, out var weightTier))
                weightFactor = TierFactor(config, weightTier);
            else if (weight.HasValue && culture.Weights.TryGetValue(weight.Value, out var byWeight))
                weightFactor = byWeight;
            if (specialties.Functions.TryGetValue(function, out var functionTier))
                functionFactor = TierFactor(config, functionTier);
            else if (culture.Functions.TryGetValue(function, out var byFunction))
                functionFactor = byFunction;
        }
        if (unique)
            functionFactor = TierFactor(config, TroopRoleTier.Unique);
        TraitSet? weightRow = null;
        if (weight.HasValue)
            config.Weights.TryGetValue(weight.Value, out weightRow);
        config.Functions.TryGetValue(function, out var functionRow);
        if (variants.Count > 0 && config.FunctionVariants.TryGetValue(function, out var table))
            foreach (var name in variants)
                if (table.TryGetValue(name, out var variant))
                    functionRow = TraitMerge.Combine(functionRow, 1f, variant, 1f);
        var combined = TraitMerge.Combine(weightRow, scale * weightFactor, functionRow, scale * functionFactor);
        if (function != TroopRoleFunction.Beast && variants.Count > 0 && config.SharedVariants.Count > 0)
            foreach (var name in variants)
                if (config.SharedVariants.TryGetValue(name, out var shared))
                    combined = TraitMerge.Combine(combined, 1f, shared, 1f);
        return combined;
    }

    /// <summary>A tier's factor; one for <see cref="TroopRoleTier.None"/> and for a tier the data gave no factor, which the loader never lets a culture name.</summary>
    private static float TierFactor(TroopRolesConfig config, TroopRoleTier tier) =>
        config.SpecialtyTiers.TryGetValue(tier, out var factor) ? factor : 1f;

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
        foreach (var table in config.FunctionVariants.Values)
            foreach (var set in table.Values)
                yield return set;
        foreach (var set in config.SharedVariants.Values)
            yield return set;
        foreach (var set in config.Races.Values)
            yield return set;
        foreach (var set in config.TraitOverrides.Values)
            yield return set;
        foreach (var set in ConditionalSets(config))
            yield return set;
        if (config.AssassinTraits != null)
            yield return config.AssassinTraits;
        if (config.AssassinRangedTraits != null)
            yield return config.AssassinRangedTraits;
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
        public Scope(TroopRoleWeight? weight, TroopRoleFunction? function, string? cultureId, int? raceId, string? troopId)
        {
            Weight = weight;
            Function = function;
            CultureId = cultureId;
            RaceId = raceId;
            TroopId = troopId;
        }

        public TroopRoleWeight? Weight { get; }

        public TroopRoleFunction? Function { get; }

        public string? CultureId { get; }

        public int? RaceId { get; }

        public string? TroopId { get; }
    }

    private sealed class Maps
    {
        public Dictionary<int, TraitSet> RaceTraits { get; } = new Dictionary<int, TraitSet>();

        public Dictionary<int, List<ConditionalRow>> RaceConditionals { get; } = new Dictionary<int, List<ConditionalRow>>();

        public Dictionary<string, int> RaceIds { get; } = new Dictionary<string, int>(StringComparer.Ordinal);
    }
}
