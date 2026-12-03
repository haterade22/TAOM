using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// Reads the unique troops (#1716) from troop_roles.json: the top-level <c>uniqueTroops</c> block, an object of culture ids to lists of troop ids. A listed
/// troop takes the Unique tier for its function and for its assassin mark (<see cref="TroopRoleResolver"/>); its weight keeps the culture's tier. The block
/// needs the unique tier in <c>specialtyTiers</c>, because a tier with no factor scales nothing: without one the whole block is skipped with one message. A JSON
/// null block is no block. A culture whose value is not a list is skipped, an entry that is not a troop id (a blank one included) or an id named twice, in any
/// culture, skips that entry only. Whether an id is a troop of its culture with a role is the data gate's (tools/troop_roles.py --check).
/// Keys that start with an underscore are notes.
/// </summary>
internal static class UniqueTroopsConfigReader
{
    internal const string Section = "uniqueTroops";

    internal static void Read(JObject hand, TroopRolesConfig config, Action<string, string, string> skip)
    {
        var token = hand[Section];
        if (token == null || token.Type == JTokenType.Null)
            return;
        if (!(token is JObject block))
        {
            skip(Section, "", "the block must be an object of culture ids to lists of troop ids");
            return;
        }
        if (!config.SpecialtyTiers.ContainsKey(TroopRoleTier.Unique))
        {
            skip(Section, "", "specialtyTiers has no unique tier that loaded, so no troop could be scaled by it");
            return;
        }
        foreach (var culture in block.Properties())
        {
            if (culture.Name.StartsWith("_", StringComparison.Ordinal))
                continue;
            if (!(culture.Value is JArray ids))
            {
                skip(Section, culture.Name, "must be a list of troop ids");
                continue;
            }
            ReadIds(culture.Name, ids, config, skip);
        }
    }

    private static void ReadIds(string culture, JArray ids, TroopRolesConfig config, Action<string, string, string> skip)
    {
        for (var i = 0; i < ids.Count; i++)
        {
            var id = ids[i].Type == JTokenType.String ? ids[i].Value<string>() : null;
            if (string.IsNullOrWhiteSpace(id))
                skip(Section + "." + culture, "[" + i + "]", "'" + ids[i] + "' is not a troop id");
            else if (!config.UniqueTroopIds.Add(id!))
                skip(Section + "." + culture, id!, "the troop is named twice");
            else
            {
                if (!config.UniqueTroops.TryGetValue(culture, out var list))
                    config.UniqueTroops[culture] = list = new List<string>();
                list.Add(id!);
            }
        }
    }
}
