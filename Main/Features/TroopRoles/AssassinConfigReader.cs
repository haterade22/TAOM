using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// Reads the assassin mark (#1670 slice 2) from troop_roles.json: the top-level <c>assassins</c> block, a <c>traits</c> row, an optional <c>rangedTraits</c> row
/// (review L7-1: the missile part, for a listed troop whose function shoots) and a <c>troops</c> list of troop ids. A JSON null block is no block.
/// The mark is not a function: a listed troop keeps his role and the resolver adds the rows to his traits. The block is all or nothing, so no troop is ever marked
/// without its rows: a block that is not an object, a member it does not know (a typo), a missing or bad row, a bad ranged row, or a <c>troops</c> that is not a
/// list skips the whole block with one count. Each row is read and validated as a function row is, by <c>readTraits</c> (member name, row), which counts its own
/// skip. In the list, an entry that is not a troop id (a blank one included), or an id named twice, skips that entry only. Whether an id is a generated troop and
/// of no race under <c>classifier.raceRoles</c> is the data gates' (TroopRolesDataGateTests, tools/troop_roles.py --check). Keys that start with an underscore are notes.
/// </summary>
internal static class AssassinConfigReader
{
    internal const string Section = "assassins";
    private const string TroopsSection = Section + ".troops";
    private const string TraitsMember = "traits";
    private const string RangedTraitsMember = "rangedTraits";
    private const string TroopsMember = "troops";

    internal static void Read(JObject hand, TroopRolesConfig config, Func<string, JToken, TraitSet?> readTraits, Action<string, string, string> skip)
    {
        var token = hand[Section];
        if (token == null || token.Type == JTokenType.Null)
            return;
        if (!(token is JObject block))
        {
            skip(Section, "", "the block must be an object with a traits row and a troops list");
            return;
        }
        foreach (var member in block.Properties())
        {
            if (!member.Name.StartsWith("_", StringComparison.Ordinal) && member.Name != TraitsMember && member.Name != RangedTraitsMember && member.Name != TroopsMember)
            {
                skip(Section, member.Name, "not a member of the block (traits, rangedTraits, troops)");
                return;
            }
        }
        var traits = block[TraitsMember];
        if (traits == null || traits.Type == JTokenType.Null)
        {
            skip(Section, TraitsMember, "the block names no traits row, and no troop is marked without its row");
            return;
        }
        if (!(block[TroopsMember] is JArray troops))
        {
            skip(Section, TroopsMember, "troops must be a list of troop ids");
            return;
        }
        if (readTraits(TraitsMember, traits) is not { } row)
            return;
        TraitSet? rangedRow = null;
        var ranged = block[RangedTraitsMember];
        if (ranged != null && ranged.Type != JTokenType.Null && (rangedRow = readTraits(RangedTraitsMember, ranged)) == null)
            return;
        config.AssassinTraits = row;
        config.AssassinRangedTraits = rangedRow;
        ReadTroops(troops, config.Assassins, skip);
    }

    private static void ReadTroops(JArray troops, HashSet<string> into, Action<string, string, string> skip)
    {
        for (var i = 0; i < troops.Count; i++)
        {
            var id = troops[i].Type == JTokenType.String ? troops[i].Value<string>() : null;
            if (string.IsNullOrWhiteSpace(id))
                skip(TroopsSection, "[" + i + "]", "'" + troops[i] + "' is not a troop id");
            else if (!into.Add(id!))
                skip(TroopsSection, id!, "the troop is named twice");
        }
    }
}
