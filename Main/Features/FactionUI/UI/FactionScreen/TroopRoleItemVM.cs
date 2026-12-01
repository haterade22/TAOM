using TaleWorlds.Library;
using TAOM.Features.FactionUI.FactionScreen;

namespace TAOM.Features.FactionUI.UI.FactionScreen;

/// <summary>One tier row of the Troops section (#1671): the tier name and the roles in the tier's colour.</summary>
public sealed class TroopRoleItemVM : ViewModel
{
    public TroopRoleItemVM(FactionTroopRoleRow row)
    {
        TierName = row.TierName;
        Roles = row.Roles;
        Color = row.Color;
    }

    [DataSourceProperty] public string TierName { get; }

    [DataSourceProperty] public string Roles { get; }

    /// <summary>A Gauntlet colour string, "#RRGGBBAA", bound to the tier name's Brush.FontColor.</summary>
    [DataSourceProperty] public string Color { get; }
}
