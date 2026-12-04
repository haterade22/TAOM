using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// Reads one conditional entry of a row, <c>{ "when": {...}, "traits": {...} }</c> (#1652 slice 1), for the loader. An entry that is
/// wrong in any way is refused whole, with the first problem as its reason: half a condition would fire on blows it was not meant for.
/// The <c>when</c> keys are the static ones (light, weather, ground, siege) and, since slice 3, the dynamic ones (outnumbered, winning,
/// leaderDead, still, shieldWall, inBody, healthBelow). <c>braced</c> is one of them since 2026-11-29. An entry with a dynamic key may carry only might, holdNerve, holdBlock and the four damage percents of resist (the five resistances of #1652 slice 4 are baked, so a dynamic entry that names one is refused). A culture's
/// entry may carry <c>functions</c> and, since #1720, <c>troops</c>; a <c>when</c> may be one <c>any</c> list of static conditions, which stands alone.
/// </summary>
internal static class ConditionalRowsReader
{
    private static readonly JsonSerializer Strict = JsonSerializer.Create(new JsonSerializerSettings
    {
        MissingMemberHandling = MissingMemberHandling.Error,
    });

    /// <summary>The entry, or null with the reason in <paramref name="problem"/>. <paramref name="raceRow"/> is true for the entries of a races row, which may not carry the resistances a race owns elsewhere.</summary>
    internal static ConditionalRow? ReadEntry(JToken token, bool allowFunctions, bool raceRow, out string problem)
    {
        problem = "";
        if (!(token is JObject entry))
        {
            problem = "an entry must be an object with a when and traits";
            return null;
        }
        foreach (var member in entry.Properties())
        {
            if (member.Name == "when" || member.Name == "traits" || (allowFunctions && (member.Name == "functions" || member.Name == "troops")))
                continue;
            problem = member.Name == "functions" || member.Name == "troops"
                ? member.Name + " is allowed on the entries of a culture only"
                : "unknown member '" + member.Name + "' (an entry has when, traits and, on a culture, functions or troops)";
            return null;
        }
        var when = entry["when"] is JObject whenToken ? ReadWhen(whenToken, out problem) : Fail<ConditionWhen>("an entry needs a when object", out problem);
        if (when == null)
            return null;
        var traits = entry["traits"] is JObject traitsToken ? ReadTraits(traitsToken, raceRow, out problem) : Fail<TraitSet>("an entry needs a traits object", out problem);
        if (traits == null)
            return null;
        if (when.HasDynamic)
        {
            problem = TraitValidator.DynamicProblem(traits) ?? "";
            if (problem.Length > 0)
                return null;
        }
        IReadOnlyList<TroopRoleFunction>? functions = null;
        if (allowFunctions && entry["functions"] != null)
        {
            functions = ReadFunctions(entry["functions"]!, out problem);
            if (functions == null)
                return null;
        }
        IReadOnlyList<string>? troops = null;
        if (allowFunctions && entry["troops"] != null)
        {
            troops = ReadTroops(entry["troops"]!, out problem);
            if (troops == null)
                return null;
        }
        return new ConditionalRow(when, traits, functions, troops);
    }

    private static ConditionWhen? ReadWhen(JObject token, out string problem, bool allowAny = true)
    {
        problem = "";
        if (token.Count == 0)
        {
            problem = "when is empty: it would match every battle";
            return null;
        }
        if (token["any"] != null)
        {
            if (!allowAny)
            {
                problem = "when.any cannot be nested";
                return null;
            }
            if (token.Count > 1)
            {
                problem = "when.any cannot stand beside other when keys";
                return null;
            }
            if (!(token["any"] is JArray array) || array.Count < 2)
            {
                problem = "when.any must be a list of at least two when objects";
                return null;
            }
            var branches = new List<ConditionWhen>(array.Count);
            for (var i = 0; i < array.Count; i++)
            {
                if (!(array[i] is JObject branchToken))
                {
                    problem = "when.any[" + i + "] must be a when object";
                    return null;
                }
                var branch = ReadWhen(branchToken, out problem, allowAny: false);
                if (branch == null)
                    return null;
                if (branch.HasDynamic)
                {
                    problem = "when.any cannot hold a dynamic condition";
                    return null;
                }
                branches.Add(branch);
            }
            return new ConditionWhen { Any = branches };
        }
        var when = new ConditionWhen();
        var parts = new DynamicParts();
        foreach (var member in token.Properties())
        {
            problem = ReadKey(when, parts, member);
            if (problem.Length > 0)
                return null;
        }
        when.Dynamic = parts.ToCondition();
        return when;
    }

    /// <summary>Sets one key of a when; returns the problem, or an empty string.</summary>
    private static string ReadKey(ConditionWhen when, DynamicParts parts, JProperty member)
    {
        var value = member.Value;
        switch (member.Name)
        {
            case "light":
                if (value.Type == JTokenType.String && ConditionNames.TryLight((string?)value, out var light))
                    when.Light = light;
                else
                    return "when.light must be \"day\" or \"night\"";
                return "";
            case "weather":
                if (value.Type == JTokenType.String && ConditionNames.TryWeather((string?)value, out var weather))
                    when.Weather = weather;
                else
                    return "when.weather must be \"clear\", \"rain\", \"snow\" or \"fog\"";
                return "";
            case "siege":
                if (value.Type == JTokenType.Boolean)
                    when.Siege = (bool)value;
                else
                    return "when.siege must be true or false";
                return "";
            case "ground":
                when.Grounds = ReadGrounds(value);
                return when.Grounds == null ? "when.ground must be a ground name or a list of them (plain, steppe, desert, forest, snow, swamp, mountain)" : "";
            default:
                if (parts.TryRead(member, out var dynamicProblem))
                    return dynamicProblem;
                return "unknown when key '" + member.Name + "'";
        }
    }

    private static List<GroundCondition>? ReadGrounds(JToken value)
    {
        var names = value is JArray array ? new List<JToken>(array) : new List<JToken> { value };
        if (names.Count == 0)
            return null;
        var grounds = new List<GroundCondition>();
        foreach (var name in names)
        {
            if (name.Type != JTokenType.String || !ConditionNames.TryGround((string?)name, out var ground))
                return null;
            grounds.Add(ground);
        }
        return grounds;
    }

    private static TraitSet? ReadTraits(JObject token, bool raceRow, out string problem)
    {
        problem = "";
        if (token.Count == 0)
        {
            problem = "traits is empty: the entry would add nothing";
            return null;
        }
        TraitSet? set;
        try
        {
            set = token.ToObject<TraitSet>(Strict);
        }
        catch (Exception ex)
        {
            problem = ex.Message;
            return null;
        }
        if (set == null)
        {
            problem = "traits is null";
            return null;
        }
        problem = TraitValidator.Problem(set, raceRow) ?? "";
        return problem.Length > 0 ? null : set;
    }

    private static IReadOnlyList<TroopRoleFunction>? ReadFunctions(JToken token, out string problem)
    {
        problem = "functions must be a list of one or more function names";
        if (!(token is JArray array) || array.Count == 0)
            return null;
        var functions = new List<TroopRoleFunction>();
        foreach (var name in array)
        {
            if (name.Type != JTokenType.String || !TroopRoleNames.TryFunction((string?)name, out var function))
            {
                problem = "functions names '" + name + "', which is not a function";
                return null;
            }
            functions.Add(function);
        }
        problem = "";
        return functions;
    }

    private static IReadOnlyList<string>? ReadTroops(JToken token, out string problem)
    {
        problem = "troops must be a list of one or more troop ids";
        if (!(token is JArray array) || array.Count == 0)
            return null;
        var troops = new List<string>();
        foreach (var item in array)
        {
            if (item.Type != JTokenType.String || string.IsNullOrWhiteSpace((string?)item))
            {
                problem = "troops names '" + item + "', which is not a troop id";
                return null;
            }
            troops.Add((string)item!);
        }
        problem = "";
        return troops;
    }

    private static T? Fail<T>(string reason, out string problem)
        where T : class
    {
        problem = reason;
        return null;
    }
}
