using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Localization;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// One row of a kingdom page's "Specialist roles" section (#1670): the roles a culture holds at one tier, as "Legendary: Melee Infantry, Shieldbearer",
/// with the colour the row is drawn in. Built by <see cref="TroopRoleDescriber.SpecialtyLines"/>.
/// </summary>
public sealed class TroopRoleSpecialtyLine
{
    public TroopRoleSpecialtyLine(TroopRoleTier tier, TextObject text, TextObject roles, string color)
    {
        Tier = tier;
        Text = text;
        Roles = roles;
        Color = color;
    }

    public TroopRoleTier Tier { get; }

    public TextObject Text { get; }

    /// <summary>The roles alone, without the tier's name, for a page that draws the name in its own widget (#1671).</summary>
    public TextObject Roles { get; }

    /// <summary>A Gauntlet colour string, "#RRGGBBAA".</summary>
    public string Color { get; }
}
