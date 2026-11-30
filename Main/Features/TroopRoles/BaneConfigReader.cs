using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TAOM.Core.Validation;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// Reads the <c>banes</c> block of troop_roles.json (#1652 slice 8): an array of <see cref="BaneRuleRow"/>. A rule with no item selector, a weapon class that
/// is not one, a percent that is not a number from <see cref="MinPercent"/> to <see cref="MaxPercent"/>, no race, a blank id or name, or a member it does not
/// know is skipped with one report to the loader's <c>skip</c>, which counts it and logs the warning; the other rules load. A block that is not an array is
/// skipped whole. A race name is not resolved here: the race registry is empty when the file loads, so <see cref="BaneBook"/> resolves it on first use.
/// </summary>
internal static class BaneConfigReader
{
    internal const float MinPercent = 1f;

    internal const float MaxPercent = 300f;

    private const string Section = "banes";

    private static readonly JsonSerializer Strict = JsonSerializer.Create(new JsonSerializerSettings
    {
        MissingMemberHandling = MissingMemberHandling.Error,
    });

    internal static void Read(JObject hand, List<BaneRuleRow> into, Action<string, string, string> skip)
    {
        var token = hand[Section];
        if (token == null || token.Type == JTokenType.Null)
            return;
        if (!(token is JArray entries))
        {
            skip(Section, "", "banes must be an array of rules");
            return;
        }
        for (var i = 0; i < entries.Count; i++)
        {
            var name = "[" + i + "]";
            var row = ReadRule(entries[i], out var problem);
            if (row == null)
                skip(Section, name, problem);
            else
                into.Add(row);
        }
    }

    private static BaneRuleRow? ReadRule(JToken token, out string problem)
    {
        problem = "";
        BaneRuleRow? row;
        try
        {
            row = token.Type == JTokenType.Object ? token.ToObject<BaneRuleRow>(Strict) : null;
        }
        catch (Exception ex)
        {
            problem = ex.Message;
            return null;
        }
        if (row == null)
        {
            problem = "a bane rule must be an object";
            return null;
        }
        problem = Problem(row) ?? "";
        return problem.Length == 0 ? row : null;
    }

    /// <summary>What is wrong with one rule, or null.</summary>
    internal static string? Problem(BaneRuleRow row)
    {
        var selectors = (row.Items?.Count ?? 0) + (row.ItemCultures?.Count ?? 0);
        if (selectors == 0)
            return "a rule needs items or itemCultures";
        if (HasBlank(row.Items))
            return "items has an empty item id";
        if (HasBlank(row.ItemCultures))
            return "itemCultures has an empty culture id";
        if (HasBlank(row.WielderCultures))
            return "wielderCultures has an empty culture id";
        if (row.WeaponClasses is { Count: > 0 } && !WeakToRule.TryParseMask(row.WeaponClasses, out _, out var badName))
            return "weaponClasses names " + (badName ?? "an empty name") + ", which is not a weapon class";
        if (row.Races == null || row.Races.Count == 0)
            return "races needs at least one race";
        foreach (var pair in row.Races)
        {
            if (string.IsNullOrWhiteSpace(pair.Key))
                return "races has an empty race name";
            if (!FiniteFloatValidator.IsFiniteInRange(pair.Value, MinPercent, MaxPercent))
                return "races." + pair.Key + " must be a number from 1 to 300";
        }
        return null;
    }

    private static bool HasBlank(List<string>? list)
    {
        if (list == null)
            return false;
        foreach (var entry in list)
            if (string.IsNullOrWhiteSpace(entry))
                return true;
        return false;
    }
}
