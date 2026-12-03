using TaleWorlds.Library;

namespace TAOM.Features.TroopRoles.UI;

/// <summary>One row of the kingdom page's "Specialist roles" (#1670): its words and the colour of its tier. Built once a refresh and never changed, so it needs no notification.</summary>
internal sealed class TroopRoleSpecialtyRowVM : ViewModel
{
    public TroopRoleSpecialtyRowVM(string text, string color)
    {
        Text = text;
        Color = color;
    }

    [DataSourceProperty]
    public string Text { get; }

    /// <summary>A Gauntlet colour string, "#RRGGBBAA", bound to the row's Brush.FontColor.</summary>
    [DataSourceProperty]
    public string Color { get; }
}
