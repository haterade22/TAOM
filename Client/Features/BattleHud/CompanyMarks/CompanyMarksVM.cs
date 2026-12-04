using System.Runtime.CompilerServices;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Features.TroopRoles;

namespace TAOM.Features.BattleHud.UI;

/// <summary>
/// The role picture and the marks of one company (#1722). One object per company, shared by every marker and card of it (<c>TaomCompanyMarksStrip.xml</c>,
/// <c>TaomCompanyMarksColumn.xml</c>), so a count is written once. A place that empties is only hidden and keeps its picture.
/// </summary>
public sealed class CompanyMarksVM : ViewModel
{
    /// <summary>Weak: the marks of a company go with it, and no mission end has to clear them.</summary>
    private static readonly ConditionalWeakTable<Formation, CompanyMarksVM> Companies = new();
    private static readonly ConditionalWeakTable<Formation, CompanyMarksVM>.CreateValueCallback Create = _ => new CompanyMarksVM();

    /// <summary>For a card without a company.</summary>
    private static readonly CompanyMarksVM None = new();

    private readonly string[] _marks = { "", "", "" };
    private readonly bool[] _hasMark = new bool[CompanyMarkCount.MaxMarks];
    private string _roleIcon = "";
    private bool _hasRole;
    private bool _isShown;

    /// <summary>The company's marks, made at the first question. Never null, so a binding always finds its names.</summary>
    internal static CompanyMarksVM Of(Formation? company) => company == null ? None : Companies.GetValue(company, Create);

    /// <summary>The company was counted since it last had men.</summary>
    internal bool IsCounted { get; private set; }

    [DataSourceProperty]
    public bool IsShown => _isShown;

    [DataSourceProperty]
    public bool HasRole => _hasRole;

    [DataSourceProperty]
    public string RoleIcon => _roleIcon;

    [DataSourceProperty]
    public bool HasFirst => _hasMark[0];

    [DataSourceProperty]
    public string First => _marks[0];

    [DataSourceProperty]
    public bool HasSecond => _hasMark[1];

    [DataSourceProperty]
    public string Second => _marks[1];

    [DataSourceProperty]
    public bool HasThird => _hasMark[2];

    [DataSourceProperty]
    public string Third => _marks[2];

    /// <summary>Shows a finished count. A value that did not change tells the widgets nothing.</summary>
    internal void Show(CompanyMarkCount count)
    {
        IsCounted = true;
        Set(ref _roleIcon, ref _hasRole, count.RoleIcon, nameof(RoleIcon), nameof(HasRole));
        Set(ref _marks[0], ref _hasMark[0], Icon(count, 0), nameof(First), nameof(HasFirst));
        Set(ref _marks[1], ref _hasMark[1], Icon(count, 1), nameof(Second), nameof(HasSecond));
        Set(ref _marks[2], ref _hasMark[2], Icon(count, 2), nameof(Third), nameof(HasThird));
        Set(ref _isShown, _hasRole || _hasMark[0], nameof(IsShown));
    }

    /// <summary>The company has no men left: its card shows nothing, and it is counted at once when men join it again.</summary>
    internal void Empty()
    {
        IsCounted = false;
        Set(ref _isShown, false, nameof(IsShown));
    }

    private static string? Icon(CompanyMarkCount count, int place) => place < count.Marks ? TroopMarkLook.IconOf(count.MarkAt(place)) : null;

    private void Set(ref string icon, ref bool has, string? now, string iconName, string hasName)
    {
        if (now != null && icon != now)
        {
            icon = now;
            OnPropertyChangedWithValue(now, iconName);
        }

        Set(ref has, now != null, hasName);
    }

    private void Set(ref bool field, bool now, string name)
    {
        if (field == now)
            return;
        field = now;
        OnPropertyChangedWithValue(now, name);
    }
}
