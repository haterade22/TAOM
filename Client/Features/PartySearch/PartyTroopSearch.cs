using System;
using System.Globalization;
using TAOM.Features.CompanionTactics.Roles;

namespace TAOM.Features.PartySearch;

/// <summary>The match rule of the party screen troop search (#1731), and its in-game check id.</summary>
internal static class PartyTroopSearch
{
    /// <summary>The in-game check id (tools/ingame_checks/1731.toml).</summary>
    internal const string FilterCheckId = "taom.party-search.filter";

    private static readonly CompareInfo Compare = CultureInfo.InvariantCulture.CompareInfo;

    /// <summary>
    /// The text the search reads: the row's shown name, without the role code that the companion role option puts
    /// before a player-clan hero's name ("[BOW] Legolas" reads "Legolas"; Mike, 2026-12-04). Only a hero row loses
    /// it, because a troop's culture tag can have the same shape ("[Dale] ").
    /// </summary>
    public static string? SearchedName(string? name, bool isHero) =>
        isHero && name != null ? RoleTooltipDecorator.WithoutRoleCode(name) : name;

    /// <summary>
    /// True when every whitespace-separated word of the query occurs in the name, ignoring case and accents ("rhun"
    /// finds "Rh&#251;n"). An empty query keeps all.
    /// </summary>
    public static bool Matches(string? name, string? query)
    {
        if (query == null || string.IsNullOrWhiteSpace(query))
            return true;
        if (name == null || name.Length == 0)
            return false;

        var tokens = query.Split(Array.Empty<char>(), StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < tokens.Length; i++)
        {
            if (Compare.IndexOf(name, tokens[i], CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) < 0)
                return false;
        }

        return true;
    }
}
