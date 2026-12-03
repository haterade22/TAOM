using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using TAOM.Core.Validation;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// Reads culture specialties (#1670) from troop_roles.json: the top-level <c>specialtyTiers</c> block and the <c>specialties</c> member of a culture row.
/// In <c>specialtyTiers</c> a name that is not a tier, or a factor that is not a finite number from 1 to 3, skips that one entry, and a block that is not an
/// object skips the block. A <c>specialties</c> member maps a function, a weight or the assassin mark (slice 2) to a tier name. Its first bad entry rejects the whole member, so a typo
/// is never half applied: a name that is none of those, a hero function (commander, captain), a tier that is
/// not a key of the tiers that loaded, or a role the culture also names under <c>functions</c> or <c>weights</c>, because the tier replaces that factor.
/// Keys that start with an underscore are notes.
/// </summary>
internal static class SpecialtyConfigReader
{
    internal const string TiersSection = "specialtyTiers";
    internal const float FactorMin = 1f;
    internal const float FactorMax = 3f;

    internal static void ReadTiers(JObject hand, Dictionary<TroopRoleTier, float> into, Action<string, string, string> skip)
    {
        var token = hand[TiersSection];
        if (token == null || token.Type == JTokenType.Null)
            return;
        if (!(token is JObject rows))
        {
            skip(TiersSection, "", "the block must be an object of tier names to factors");
            return;
        }
        foreach (var row in rows.Properties())
        {
            if (row.Name.StartsWith("_", StringComparison.Ordinal))
                continue;
            if (!TroopRoleNames.TryTier(row.Name, out var tier))
                skip(TiersSection, row.Name, "not a tier (uncommon, rare, legendary or unique)");
            else if (!(row.Value.Type == JTokenType.Float || row.Value.Type == JTokenType.Integer)
                     || !FiniteFloatValidator.IsFiniteInRange(row.Value.Value<float>(), FactorMin, FactorMax))
                skip(TiersSection, row.Name, "a tier's factor must be a number from " + FactorMin + " to " + FactorMax);
            else
                into[tier] = row.Value.Value<float>();
        }
    }

    /// <summary>The member's specialties, or null with <paramref name="problem"/> set. <paramref name="culture"/> is the row's own functions and weights.</summary>
    internal static SpecialtyRow? Read(JToken token, IReadOnlyDictionary<TroopRoleTier, float> tiers, CultureRow culture, out string problem)
    {
        problem = "";
        if (!(token is JObject rows))
        {
            problem = "specialties must be an object of role names to tiers";
            return null;
        }
        var functions = new Dictionary<TroopRoleFunction, TroopRoleTier>();
        var weights = new Dictionary<TroopRoleWeight, TroopRoleTier>();
        var assassin = TroopRoleTier.None;
        foreach (var row in rows.Properties())
        {
            if (row.Name.StartsWith("_", StringComparison.Ordinal))
                continue;
            var tierName = row.Value.Type == JTokenType.String ? row.Value.Value<string>() : null;
            if (!TroopRoleNames.TryTier(tierName, out var tier) || !tiers.ContainsKey(tier))
                problem = row.Name + ": '" + row.Value + "' is not a tier of specialtyTiers";
            else if (row.Name == TroopRoleNames.Assassin)
                assassin = tier;
            else if (TroopRoleNames.TryFunction(row.Name, out var function))
                problem = AddFunction(functions, culture, row.Name, function, tier);
            else if (TroopRoleNames.TryWeight(row.Name, out var weight))
                problem = AddWeight(weights, culture, row.Name, weight, tier);
            else
                problem = row.Name + " is not a function, a weight or " + TroopRoleNames.Assassin;
            if (problem.Length > 0)
                return null;
        }
        return new SpecialtyRow(functions, weights, assassin);
    }

    private static string AddFunction(Dictionary<TroopRoleFunction, TroopRoleTier> into, CultureRow culture, string name, TroopRoleFunction function, TroopRoleTier tier)
    {
        if (function == TroopRoleFunction.Commander || function == TroopRoleFunction.Captain)
            return name + " is a hero function, and a hero has no specialty";
        if (culture.Functions.ContainsKey(function))
            return name + " is also under functions; the tier replaces that factor, so name the role once";
        into[function] = tier;
        return "";
    }

    private static string AddWeight(Dictionary<TroopRoleWeight, TroopRoleTier> into, CultureRow culture, string name, TroopRoleWeight weight, TroopRoleTier tier)
    {
        if (culture.Weights.ContainsKey(weight))
            return name + " is also under weights; the tier replaces that factor, so name the role once";
        into[weight] = tier;
        return "";
    }
}
