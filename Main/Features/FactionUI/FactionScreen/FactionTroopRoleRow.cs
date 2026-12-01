namespace TAOM.Features.FactionUI.FactionScreen;

/// <summary>One tier of a kingdom's troop roles on the faction screen (#1671): the tier's name, its roles
/// as one comma-separated line, and the tier's colour as a Gauntlet "#RRGGBBAA" string.</summary>
public sealed class FactionTroopRoleRow
{
    public FactionTroopRoleRow(string tierName, string roles, string color)
    {
        TierName = tierName;
        Roles = roles;
        Color = color;
    }

    public string TierName { get; }

    public string Roles { get; }

    public string Color { get; }
}
