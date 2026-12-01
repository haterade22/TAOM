using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// Reads the war machine mounts (#1670 review L5-1) from troop_roles.json: the item ids of <c>classifier.mountRoles</c> whose function is machinery or charioteer, the same rows
/// tools/troop_roles.py gives the chariot troops their function by, with the Item. prefix dropped as the tool drops it. The ram and the mount weakness ask the
/// mount agent's own item against this set, so the trait follows the chariot and not the man. No classifier, no mountRoles or a null one is an empty set. A
/// classifier or a mountRoles that is not an object skips the block, and a row that is not an object or names a function that is no function skips that row, each with one count;
/// the tool's --check reports the same rows. A row of another function (a war beast) is not a war machine. Keys that start with an underscore are notes.
/// </summary>
internal static class WarMachineMountReader
{
    private const string Section = "classifier.mountRoles";
    private const string ItemPrefix = "Item.";

    internal static void Read(JObject hand, HashSet<string> into, Action<string, string, string> skip)
    {
        var classifier = hand["classifier"];
        if (classifier == null || classifier.Type == JTokenType.Null)
            return;
        if (!(classifier is JObject block))
        {
            skip("classifier", "", "the block must be an object");
            return;
        }
        var token = block["mountRoles"];
        if (token == null || token.Type == JTokenType.Null)
            return;
        if (!(token is JObject rows))
        {
            skip(Section, "", "the block must be an object of mount item ids to roles");
            return;
        }
        foreach (var row in rows.Properties())
        {
            if (row.Name.StartsWith("_", StringComparison.Ordinal))
                continue;
            var function = (row.Value as JObject)?["function"];
            var name = function?.Type == JTokenType.String ? function.Value<string>() : null;
            if (!(row.Value is JObject) || !TroopRoleNames.TryFunction(name, out var parsed))
                skip(Section, row.Name, "a row must be an object whose function is a function name");
            else if (parsed == TroopRoleFunction.Machinery || parsed == TroopRoleFunction.Charioteer)
                into.Add(row.Name.StartsWith(ItemPrefix, StringComparison.Ordinal) ? row.Name.Substring(ItemPrefix.Length) : row.Name);
        }
    }
}
