using System.Collections.Generic;

namespace TAOM.Features.FactionUI.FactionScreen;

/// <summary>The troop-role rows of a culture for the faction screen (#1671): one for each tier it names,
/// Unique first (its row also names the culture's unique troops, #1716), then Legendary. Empty for an unknown culture, a culture with none, and Enable Troop Roles off.</summary>
public interface IFactionTroopRoles
{
    IReadOnlyList<FactionTroopRoleRow> RowsFor(string cultureId);
}
