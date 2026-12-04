using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Core.Validation;
using TAOM.Features.CultureDoctrine.Domain;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// Validating loader for troop_roles.json (the hand file) and troop_roles_generated.json (written by
/// tools/troop_roles.py). A row with an unknown weight, function, trait or weapon class, or a number that is negative
/// or not finite, is skipped with one warning and counted in SkippedRows; the rest still load. Keys that start with an
/// underscore are notes. A conditional entry (#1652) that is malformed is skipped the same way and the row it sits on still
/// loads; the "conditions" and "grounds" blocks fall back to their defaults per value. Nothing is logged after the load, so a hot path may read the result freely. Loaded once per
/// process (Reuse.Singleton): an edit needs a restart.
/// </summary>
public class TroopRolesConfigProvider : ITroopRolesConfigProvider
{
    private const string Folder = "troop_roles";
    private const string HandFile = "troop_roles.json";
    private const string GeneratedFile = "troop_roles_generated.json";

    /// <summary>The section of the race rows: the one place the validator refuses the resistances a race owns in other files (#1652 slice 4).</summary>
    private const string RacesSection = "races";

    private static readonly JsonSerializer Strict = JsonSerializer.Create(new JsonSerializerSettings
    {
        MissingMemberHandling = MissingMemberHandling.Error,
    });

    private readonly IPathService _pathService;
    private readonly IModLogger _logger;
    private readonly Lazy<TroopRolesConfig> _config;

    public TroopRolesConfigProvider(IPathService pathService, IModLogger logger)
    {
        _pathService = pathService;
        _logger = logger;
        _config = new Lazy<TroopRolesConfig>(Load);
    }

    public TroopRolesConfig GetConfig() => _config.Value;

    private TroopRolesConfig Load()
    {
        var config = new TroopRolesConfig();
        var folder = Path.Combine(_pathService.ModuleDataPath, Folder);
        var hand = ReadObject(Path.Combine(folder, HandFile));
        if (hand != null)
            LoadHand(hand, config);
        var generated = ReadObject(Path.Combine(folder, GeneratedFile));
        if (generated != null)
            LoadGenerated(generated, config);
        if (config.SkippedRows > 0)
            _logger.LogWarning($"TroopRolesConfigProvider: {config.SkippedRows} row(s) were skipped as invalid (see the warnings above)");
        return config;
    }

    private JObject? ReadObject(string path)
    {
        if (!File.Exists(path))
        {
            _logger.LogWarning($"TroopRolesConfigProvider: {Path.GetFileName(path)} not found at {path}, so it gives no rows");
            return null;
        }
        try
        {
            return JObject.Parse(File.ReadAllText(path));
        }
        catch (Exception ex)
        {
            _logger.LogError($"TroopRolesConfigProvider: Failed to parse {Path.GetFileName(path)}: {ex.Message}");
            return null;
        }
    }

    private void LoadHand(JObject hand, TroopRolesConfig config)
    {
        foreach (var row in Rows(hand, "weights", config))
        {
            if (!TroopRoleNames.TryWeight(row.Name, out var weight))
                Skip(config, "weights", row.Name, "not a weight (light, medium, heavy, extra_heavy or colossal)");
            else if (ReadRow(row.Name, row.Value, "weights", config, out var conditionals) is { } set)
            {
                config.Weights[weight] = set;
                Keep(config.WeightConditionals, weight, conditionals);
            }
        }
        foreach (var row in Rows(hand, "functions", config))
        {
            if (!TroopRoleNames.TryFunction(row.Name, out var function))
                Skip(config, "functions", row.Name, "not a function");
            else if (ReadRow(row.Name, WithoutMember(row.Value, "variants", out var variants), "functions", config, out var conditionals) is { } set)
            {
                config.Functions[function] = set;
                Keep(config.FunctionConditionals, function, conditionals);
                LoadVariants(row.Name, function, variants, config);
            }
        }
        LoadEveryFunction(hand, config);
        SpecialtyConfigReader.ReadTiers(hand, config.SpecialtyTiers, (section, name, problem) => Skip(config, section, name, problem));
        foreach (var row in Rows(hand, "cultures", config))
            LoadCulture(row, config);
        foreach (var row in Rows(hand, RacesSection, config))
        {
            if (ReadRow(row.Name, row.Value, RacesSection, config, out var conditionals) is { } set)
            {
                config.Races[row.Name] = set;
                Keep(config.RaceConditionals, row.Name, conditionals);
            }
        }
        foreach (var row in Rows(hand, "overrides", config))
        {
            if (!(row.Value is JObject body))
                Skip(config, "overrides", row.Name, "must be an object");
            else if (body["conditional"] != null)
                Skip(config, "overrides", row.Name, "an override replaces a trait by name and is never conditional");
            else if (body["traits"] is { } traits && traits.Type != JTokenType.Null
                     && ReadTraits(row.Name, traits, "overrides", config) is { } set)
                config.TraitOverrides[row.Name] = set;
        }
        LoadPlayerFormations(hand, config);
        ConditionsConfigReader.Read(hand, config.Conditions, (section, name, problem) => Skip(config, section, name, problem));
        BoardConfigReader.Read(hand, config.Board, (section, name, problem) => Skip(config, section, name, problem));
        BaneConfigReader.Read(hand, config.Banes, (section, name, problem) => Skip(config, section, name, problem));
        AssassinConfigReader.Read(hand, config, (member, traits) => ReadTraits(member, traits, AssassinConfigReader.Section, config),
            (section, name, problem) => Skip(config, section, name, problem));
        UniqueTroopsConfigReader.Read(hand, config, (section, name, problem) => Skip(config, section, name, problem));
        CareerConfigReader.Read(hand, config.Careers, (member, traits) => ReadTraits(member, traits, CareerConfigReader.Section, config),
            (section, name, problem) => Skip(config, section, name, problem));
        WarMachineMountReader.Read(hand, config.WarMachineMounts, (section, name, problem) => Skip(config, section, name, problem));
    }

    private void LoadCulture(JProperty row, TroopRolesConfig config)
    {
        var withoutBanner = WithoutMember(WithoutConditional(row.Value, out var conditionalToken), "bannerAura", out var bannerToken);
        var withoutSway = WithoutMember(withoutBanner, "sway", out var swayToken);
        var body = WithoutMember(withoutSway, "specialties", out var specialtiesToken);
        if (ReadCulture(body, out var problem) is { } culture)
        {
            config.Cultures[row.Name] = culture;
            Keep(config.CultureConditionals, row.Name, ReadConditionals(conditionalToken, row.Name, "cultures", config, allowFunctions: true));
            LoadSway(row.Name, swayToken, config);
            LoadBannerAura(row.Name, bannerToken, config);
            LoadSpecialties(row.Name, specialtiesToken, culture, config);
        }
        else
        {
            Skip(config, "cultures", row.Name, problem);
        }
    }

    /// <summary>
    /// The playerFormations block. A member the block does not know (a typo) or a block that is not an object skips the
    /// whole block; an entry with an unknown or hero function, or a formation that is not one of the eight names the
    /// doctrine file reads, skips that entry only. A missing "enabled" is off.
    /// </summary>
    private void LoadPlayerFormations(JObject hand, TroopRolesConfig config)
    {
        var token = hand["playerFormations"];
        if (token == null || token.Type == JTokenType.Null)
            return;
        RawPlayerFormations? raw;
        try
        {
            raw = token.ToObject<RawPlayerFormations>(Strict);
        }
        catch (Exception ex)
        {
            Skip(config, "playerFormations", "", ex.Message);
            return;
        }
        if (raw == null)
        {
            Skip(config, "playerFormations", "", "the block is null");
            return;
        }
        config.PlayerFormations.Enabled = raw.Enabled ?? false;
        ReadSlots(raw.Field, config.PlayerFormations.Field, "playerFormations.field", config);
        ReadSlots(raw.Siege, config.PlayerFormations.Siege, "playerFormations.siege", config);
    }

    private void ReadSlots(Dictionary<string, string>? rows, Dictionary<TroopRoleFunction, FormationClass> into, string section, TroopRolesConfig config)
    {
        foreach (var pair in rows ?? new Dictionary<string, string>())
        {
            if (!TroopRoleNames.TryFunction(pair.Key, out var function))
                Skip(config, section, pair.Key, "'" + pair.Key + "' is not a troop function");
            else if (function == TroopRoleFunction.Commander || function == TroopRoleFunction.Captain)
                Skip(config, section, pair.Key, "a hero function takes no formation slot");
            else if (!FormationRouting.TryParseClass(pair.Value, out var formation))
                Skip(config, section, pair.Key, "'" + pair.Value + "' is not a formation (" + string.Join(", ", FormationRouting.RoutableNames) + ")");
            else
                into[function] = formation;
        }
    }

    private void LoadGenerated(JObject generated, TroopRolesConfig config)
    {
        foreach (var row in Rows(generated, "troops", config))
        {
            var body = row.Value as JObject;
            var weightName = body?["weight"]?.Type == JTokenType.String ? (string?)body["weight"] : null;
            var functionName = body?["function"]?.Type == JTokenType.String ? (string?)body["function"] : null;
            if (!TroopRoleNames.TryWeight(weightName, out var weight))
                Skip(config, "troops", row.Name, "weight '" + weightName + "' is not a weight");
            else if (!TroopRoleNames.TryFunction(functionName, out var function))
                Skip(config, "troops", row.Name, "function '" + functionName + "' is not a function");
            else
                config.Troops[row.Name] = new TroopRoleRow(weight, function, ReadVariantNames(body!["variants"], row.Name, function, config));
        }
    }

    /// <summary>
    /// A function's variants (#1691): each member that is not a note is a trait row, read as any trait row is. A bad one is skipped, warned and counted by
    /// <see cref="ReadTraits"/> and the function row stays; a table that is not an object is skipped once.
    /// </summary>
    private void LoadVariants(string functionName, TroopRoleFunction function, JToken? token, TroopRolesConfig config)
    {
        if (token == null || token.Type == JTokenType.Null)
            return;
        if (!(token is JObject table))
        {
            Skip(config, "functions", functionName + ".variants", "variants must be an object of trait rows");
            return;
        }
        foreach (var variant in table.Properties())
        {
            if (variant.Name.StartsWith("_", StringComparison.Ordinal) || !(ReadTraits(functionName + "." + variant.Name, variant.Value, "functions", config) is { } set))
                continue;
            if (!config.FunctionVariants.TryGetValue(function, out var byName))
                config.FunctionVariants[function] = byName = new Dictionary<string, TraitSet>(StringComparer.Ordinal);
            byName[variant.Name] = set;
        }
    }

    /// <summary>
    /// Variants shared by every function except <see cref="TroopRoleFunction.Beast"/>: the top-level <c>everyFunction.variants</c> table. A name that a function's table has too is
    /// skipped, as <c>tools/troop_roles.py</c> refuses it: a generated row gives names alone, so the troop would get both rows.
    /// </summary>
    private void LoadEveryFunction(JObject hand, TroopRolesConfig config)
    {
        var block = hand["everyFunction"];
        if (block == null || block.Type == JTokenType.Null)
            return;
        if (!(block is JObject obj))
        {
            Skip(config, "everyFunction", "", "everyFunction must be an object");
            return;
        }
        var variants = obj["variants"];
        if (variants == null || variants.Type == JTokenType.Null)
            return;
        if (!(variants is JObject table))
        {
            Skip(config, "everyFunction", "variants", "variants must be an object of trait rows");
            return;
        }
        foreach (var variant in table.Properties())
        {
            if (variant.Name.StartsWith("_", StringComparison.Ordinal))
                continue;
            if (config.FunctionVariants.Values.Any(names => names.ContainsKey(variant.Name)))
                Skip(config, "everyFunction", variant.Name, "a function has a variant of the same name");
            else if (ReadTraits(variant.Name, variant.Value, "everyFunction", config) is { } set)
                config.SharedVariants[variant.Name] = set;
        }
    }

    /// <summary>
    /// The variant names of one generated row. A name the function's table does not hold, a name that stands twice (its traits would add twice), and a value that is no string, is skipped
    /// with one warning and left out; the troop keeps his role, so a stale file strips nothing else. The hand file is read first, so the table is there.
    /// </summary>
    private List<string> ReadVariantNames(JToken? token, string troopId, TroopRoleFunction function, TroopRolesConfig config)
    {
        var names = new List<string>();
        if (token == null || token.Type == JTokenType.Null)
            return names;
        if (!(token is JArray items))
        {
            Skip(config, "troops", troopId, "variants must be an array of names");
            return names;
        }
        config.FunctionVariants.TryGetValue(function, out var known);
        foreach (var item in items)
        {
            var name = item.Type == JTokenType.String ? (string?)item : null;
            var isShared = name != null && function != TroopRoleFunction.Beast && config.SharedVariants.ContainsKey(name);
            if (name == null)
                Skip(config, "troops", troopId, "a variant name must be a string");
            else if ((known == null || !known.ContainsKey(name)) && !isShared)
                Skip(config, "troops", troopId, "variant '" + name + "' is not one of the function's variants");
            else if (names.Contains(name))
                Skip(config, "troops", troopId, "variant '" + name + "' is named twice");
            else
                names.Add(name);
        }
        return names;
    }

    /// <summary>
    /// A weight, function or race row: its traits, and its conditional entries when it has any. The entries are read only when the row
    /// itself is valid, so a skipped row takes its entries with it and is counted once.
    /// </summary>
    private TraitSet? ReadRow(string name, JToken value, string section, TroopRolesConfig config, out List<ConditionalRow>? conditionals)
    {
        var set = ReadTraits(name, WithoutConditional(value, out var conditionalToken), section, config);
        conditionals = set == null ? null : ReadConditionals(conditionalToken, name, section, config, allowFunctions: false);
        return set;
    }

    /// <summary>The row without its "conditional" member, and that member. A row that is not an object is returned as it is.</summary>
    private static JToken WithoutConditional(JToken value, out JToken? conditional) => WithoutMember(value, "conditional", out conditional);

    /// <summary>The row without the named member, and that member (null when the row has none). A row that is not an object is returned as it is.</summary>
    private static JToken WithoutMember(JToken value, string name, out JToken? member)
    {
        member = null;
        if (!(value is JObject obj) || obj[name] == null)
            return value;
        var copy = (JObject)obj.DeepClone();
        member = copy[name];
        copy.Remove(name);
        return copy;
    }

    /// <summary>A culture's sway block (#1652 slices 5 and 6): a bad one is skipped whole with one warning and the culture row stays.</summary>
    private void LoadSway(string culture, JToken? token, TroopRolesConfig config)
    {
        if (token == null || token.Type == JTokenType.Null)
            return;
        if (SwayConfigReader.Read(token, out var problem) is { } sway)
            config.Sways[culture] = sway;
        else
            Skip(config, "cultures", culture + ".sway", problem);
    }

    /// <summary>A culture's specialties (#1670): a bad member is skipped whole with one warning and the culture row stays, as a bad sway block is.</summary>
    private void LoadSpecialties(string cultureId, JToken? token, CultureRow culture, TroopRolesConfig config)
    {
        if (token == null || token.Type == JTokenType.Null)
            return;
        if (SpecialtyConfigReader.Read(token, config.SpecialtyTiers, culture, out var problem) is { } specialties)
            culture.Specialties = specialties;
        else
            Skip(config, "cultures", cultureId + ".specialties", problem);
    }

    /// <summary>
    /// A culture's banner aura (#1652 slice 7): the aura rows its banner bearer gives while he carries the banner. A bad list is skipped whole with one warning
    /// and one count, and the culture row stays, as a bad sway block does; an empty list, an attack speed row or a row out of range are bad.
    /// </summary>
    private void LoadBannerAura(string culture, JToken? token, TroopRolesConfig config)
    {
        if (token == null || token.Type == JTokenType.Null)
            return;
        List<AuraRow>? rows;
        try
        {
            rows = token.ToObject<List<AuraRow>>(Strict);
        }
        catch (Exception ex)
        {
            Skip(config, "cultures", culture + ".bannerAura", ex.Message);
            return;
        }
        var problem = rows == null ? "bannerAura must be a list of aura rows" : AuraValidator.Problem(rows, "bannerAura");
        if (problem != null)
            Skip(config, "cultures", culture + ".bannerAura", problem);
        else
            config.BannerAuras[culture] = AuraBuilder.Build(rows);
    }

    private List<ConditionalRow>? ReadConditionals(JToken? token, string name, string section, TroopRolesConfig config, bool allowFunctions)
    {
        if (token == null)
            return null;
        if (!(token is JArray entries))
        {
            Skip(config, section, name + ".conditional", "conditional must be an array of entries");
            return null;
        }
        var rows = new List<ConditionalRow>();
        for (var i = 0; i < entries.Count; i++)
        {
            if (ConditionalRowsReader.ReadEntry(entries[i], allowFunctions, section == RacesSection, out var problem) is { } row)
                rows.Add(row);
            else
                Skip(config, section, name + ".conditional[" + i + "]", problem);
        }
        return rows;
    }

    private static void Keep<TKey>(Dictionary<TKey, List<ConditionalRow>> into, TKey key, List<ConditionalRow>? rows)
        where TKey : notnull
    {
        if (rows != null && rows.Count > 0)
            into[key] = rows;
    }

    private TraitSet? ReadTraits(string name, JToken value, string section, TroopRolesConfig config)
    {
        TraitSet? set;
        try
        {
            set = value.ToObject<TraitSet>(Strict);
        }
        catch (Exception ex)
        {
            Skip(config, section, name, ex.Message);
            return null;
        }
        if (set == null)
        {
            Skip(config, section, name, "the row is null");
            return null;
        }
        var problem = TraitValidator.Problem(set, raceRow: section == RacesSection);
        if (problem != null)
        {
            Skip(config, section, name, problem);
            return null;
        }
        return set;
    }

    private static CultureRow? ReadCulture(JToken value, out string problem)
    {
        problem = "";
        RawCulture? raw;
        try
        {
            raw = value.ToObject<RawCulture>(Strict);
        }
        catch (Exception ex)
        {
            problem = ex.Message;
            return null;
        }
        if (raw == null)
        {
            problem = "the row is null";
            return null;
        }
        var culture = new CultureRow();
        if (raw.Scale.HasValue)
        {
            if (!FiniteFloatValidator.IsFiniteAtLeast(raw.Scale.Value, 0f))
            {
                problem = "scale must be a number of 0 or more";
                return null;
            }
            culture.Scale = raw.Scale.Value;
        }
        foreach (var pair in raw.Functions ?? new Dictionary<string, float>())
        {
            if (!TroopRoleNames.TryFunction(pair.Key, out var function))
                problem = "functions." + pair.Key + " is not a function";
            else if (TraitValidator.Single(pair.Value, "functions." + pair.Key) is { } bad)
                problem = bad;
            else
                culture.Functions[function] = pair.Value;
            if (problem.Length > 0)
                return null;
        }
        foreach (var pair in raw.Weights ?? new Dictionary<string, float>())
        {
            if (!TroopRoleNames.TryWeight(pair.Key, out var weight))
                problem = "weights." + pair.Key + " is not a weight";
            else if (TraitValidator.Single(pair.Value, "weights." + pair.Key) is { } bad)
                problem = bad;
            else
                culture.Weights[weight] = pair.Value;
            if (problem.Length > 0)
                return null;
        }
        return culture;
    }

    private IEnumerable<JProperty> Rows(JObject root, string section, TroopRolesConfig config)
    {
        var token = root[section];
        if (token == null)
            yield break;
        if (!(token is JObject rows))
        {
            Skip(config, section, "", "the section must be an object");
            yield break;
        }
        foreach (var row in rows.Properties())
            if (!row.Name.StartsWith("_", StringComparison.Ordinal))
                yield return row;
    }

    private void Skip(TroopRolesConfig config, string section, string name, string problem)
    {
        config.SkippedRows++;
        _logger.LogWarning($"TroopRolesConfigProvider: {section} '{name}' skipped: {problem}");
    }

    private sealed class RawPlayerFormations
    {
        public bool? Enabled { get; set; }

        public Dictionary<string, string>? Field { get; set; }

        public Dictionary<string, string>? Siege { get; set; }
    }

    private sealed class RawCulture
    {
        public float? Scale { get; set; }

        public Dictionary<string, float>? Functions { get; set; }

        public Dictionary<string, float>? Weights { get; set; }
    }
}
