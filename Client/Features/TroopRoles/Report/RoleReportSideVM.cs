using System;
using System.Collections.Generic;
using System.Globalization;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;

namespace TAOM.Features.TroopRoles.Report;

/// <summary>
/// View model for one battle side (attackers or defenders) of the role report. Keeps row and mark instances alive across periodic
/// updates so numbers change in place and order changes only when the report opens or the battle ends.
/// </summary>
internal sealed class RoleReportSideVM : ViewModel
{
    private readonly RoleReportTexts _texts;
    private const string NoRoleKey = "norole";

    private readonly Dictionary<string, RoleReportRowVM> _roleRowsByKey = new Dictionary<string, RoleReportRowVM>(StringComparer.Ordinal);
    private readonly Dictionary<string, RoleReportRowVM> _weightRowsByKey = new Dictionary<string, RoleReportRowVM>(StringComparer.Ordinal);

    private bool _hasAnySummary;
    private bool _hasBestRole;
    private string _bestRoleIcon = "";
    private string _bestRoleName = "";
    private string _bestRoleScore = "";
    private bool _hasBestWeight;
    private string _bestWeightName = "";
    private string _bestWeightScore = "";
    private bool _hasBestTroop;
    private string _bestTroopName = "";
    private string _bestTroopScore = "";
    private bool _hasMostUsed;
    private string _mostUsedIcon = "";
    private string _mostUsedName = "";
    private string _mostUsedCount = "";
    private bool _showEffects;
    private bool _showCoopNotice;
    private bool _hasWeightRows;

    public RoleReportSideVM(RoleReportTexts texts)
    {
        _texts = texts;
        UsesHint = new BasicTooltipViewModel(() => _texts.UsesHint);
        ScoreHint = new BasicTooltipViewModel(() => _texts.ScoreHint);
        Marks = new MBBindingList<RoleReportMarkVM>();
        for (var m = 0; m < RoleUseTable.Marks; m++)
        {
            var mark = (EffectMark)m;
            Marks.Add(new RoleReportMarkVM(TroopMarkLook.IconOf(mark), texts.MarkNames[m]));
        }
        RoleRows = new MBBindingList<RoleReportRowVM>();
        WeightRows = new MBBindingList<RoleReportRowVM>();
    }

    [DataSourceProperty]
    public string BestRoleLabel => _texts.BestRole;

    [DataSourceProperty]
    public string BestWeightLabel => _texts.BestWeight;

    [DataSourceProperty]
    public string BestTroopLabel => _texts.BestTroop;

    [DataSourceProperty]
    public string MostUsedLabel => _texts.MostUsed;

    [DataSourceProperty]
    public string WeightHeading => _texts.Weight;

    [DataSourceProperty]
    public string UsesHeading => _texts.Uses;

    [DataSourceProperty]
    public string ScoreHeading => _texts.Score;

    [DataSourceProperty]
    public string CoopNoticeText => _texts.CoopNotice;

    [DataSourceProperty]
    public BasicTooltipViewModel UsesHint { get; }

    [DataSourceProperty]
    public BasicTooltipViewModel ScoreHint { get; }

    [DataSourceProperty]
    public bool HasAnySummary => _hasAnySummary;

    [DataSourceProperty]
    public bool HasBestRole => _hasBestRole;

    [DataSourceProperty]
    public string BestRoleIcon => _bestRoleIcon;

    [DataSourceProperty]
    public string BestRoleName => _bestRoleName;

    [DataSourceProperty]
    public string BestRoleScore => _bestRoleScore;

    [DataSourceProperty]
    public bool HasBestWeight => _hasBestWeight;

    [DataSourceProperty]
    public string BestWeightName => _bestWeightName;

    [DataSourceProperty]
    public string BestWeightScore => _bestWeightScore;

    [DataSourceProperty]
    public bool HasBestTroop => _hasBestTroop;

    [DataSourceProperty]
    public string BestTroopName => _bestTroopName;

    [DataSourceProperty]
    public string BestTroopScore => _bestTroopScore;

    [DataSourceProperty]
    public bool HasMostUsed => _hasMostUsed;

    [DataSourceProperty]
    public string MostUsedIcon => _mostUsedIcon;

    [DataSourceProperty]
    public string MostUsedName => _mostUsedName;

    [DataSourceProperty]
    public string MostUsedCount => _mostUsedCount;

    [DataSourceProperty]
    public bool ShowEffects => _showEffects;

    [DataSourceProperty]
    public bool ShowCoopNotice => _showCoopNotice;

    [DataSourceProperty]
    public bool HasWeightRows => _hasWeightRows;

    [DataSourceProperty]
    public MBBindingList<RoleReportMarkVM> Marks { get; }

    [DataSourceProperty]
    public MBBindingList<RoleReportRowVM> RoleRows { get; }

    [DataSourceProperty]
    public MBBindingList<RoleReportRowVM> WeightRows { get; }

    public void Apply(SideReport report, bool reorder, bool isCoopSession)
    {
        var showEffects = report.HasAnyUse;
        SetBool(ref _showEffects, showEffects, nameof(ShowEffects));
        SetBool(ref _showCoopNotice, showEffects && isCoopSession, nameof(ShowCoopNotice));

        if (report.BestRole is { } bestRole)
        {
            SetText(ref _bestRoleIcon, TroopMarkLook.IconOf(bestRole.Function), nameof(BestRoleIcon));
            SetText(ref _bestRoleName, _texts.RoleNameOf(bestRole.Function), nameof(BestRoleName));
            SetText(ref _bestRoleScore, bestRole.Score.ToString(CultureInfo.InvariantCulture), nameof(BestRoleScore));
            SetBool(ref _hasBestRole, true, nameof(HasBestRole));
        }
        else
        {
            SetBool(ref _hasBestRole, false, nameof(HasBestRole));
        }

        if (report.BestWeight is { } bestWeight)
        {
            SetText(ref _bestWeightName, _texts.WeightNameOf(bestWeight.Weight), nameof(BestWeightName));
            SetText(ref _bestWeightScore, bestWeight.Score.ToString(CultureInfo.InvariantCulture), nameof(BestWeightScore));
            SetBool(ref _hasBestWeight, true, nameof(HasBestWeight));
        }
        else
        {
            SetBool(ref _hasBestWeight, false, nameof(HasBestWeight));
        }

        if (report.BestTroop is { } bestTroop)
        {
            SetText(ref _bestTroopName, WithoutFactionTag(bestTroop.Name), nameof(BestTroopName));
            SetText(ref _bestTroopScore, bestTroop.Score.ToString(CultureInfo.InvariantCulture), nameof(BestTroopScore));
            SetBool(ref _hasBestTroop, true, nameof(HasBestTroop));
        }
        else
        {
            SetBool(ref _hasBestTroop, false, nameof(HasBestTroop));
        }

        if (report.MostUsed is { } mostUsed)
        {
            SetText(ref _mostUsedIcon, TroopMarkLook.IconOf(mostUsed.Mark), nameof(MostUsedIcon));
            SetText(ref _mostUsedName, _texts.MarkNameOf(mostUsed.Mark), nameof(MostUsedName));
            SetText(ref _mostUsedCount, mostUsed.Total.ToString(CultureInfo.InvariantCulture), nameof(MostUsedCount));
            SetBool(ref _hasMostUsed, true, nameof(HasMostUsed));
        }
        else
        {
            SetBool(ref _hasMostUsed, false, nameof(HasMostUsed));
        }

        SetBool(ref _hasAnySummary, _hasBestRole || _hasBestWeight || _hasBestTroop || _hasMostUsed, nameof(HasAnySummary));

        for (var m = 0; m < Marks.Count && m < report.Marks.Count; m++)
            Marks[m].Update(report.Marks[m].Total, report.Marks[m].TopRoles, _texts.RoleNames);

        SyncRoleRows(report.Roles, showEffects, reorder);
        SyncWeightRows(report.Weights, reorder);
        SetBool(ref _hasWeightRows, WeightRows.Count > 0, nameof(HasWeightRows));
    }

    /// <summary>"[Mordor] Black Uruk Warrior" without the tag: the board already says whose he is, and the card is 110 wide.</summary>
    private static string WithoutFactionTag(string name)
    {
        var end = name.StartsWith("[", StringComparison.Ordinal) ? name.IndexOf(']') : -1;
        return end > 0 && end + 1 < name.Length ? name.Substring(end + 1).Trim() : name;
    }

    private void SyncRoleRows(IReadOnlyList<RoleReportEntry> entries, bool showEffects, bool reorder)
    {
        var ordered = reorder ? new List<RoleReportRowVM>(entries.Count) : null;
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            var key = entry.HasRole ? "r:" + (int)entry.Function : NoRoleKey;
            if (!_roleRowsByKey.TryGetValue(key, out var row))
            {
                var icon = entry.HasRole ? TroopMarkLook.IconOf(entry.Function) : "";
                var name = entry.HasRole ? _texts.RoleNameOf(entry.Function) : _texts.NoRole;
                row = new RoleReportRowVM(key, entry.HasRole, icon, name);
                _roleRowsByKey[key] = row;
                if (!reorder)
                    RoleRows.Insert(entry.HasRole && _roleRowsByKey.ContainsKey(NoRoleKey) ? RoleRows.Count - 1 : RoleRows.Count, row);
            }
            var usesText = showEffects && entry.HasRole ? entry.Uses.ToString(CultureInfo.InvariantCulture) : "";
            row.Update(entry.Standing, entry.Kills, usesText, entry.Dead, entry.Wounded, entry.Routed, entry.Score);
            ordered?.Add(row);
        }
        if (ordered != null)
            ApplyOrder(RoleRows, ordered);
    }

    private void SyncWeightRows(IReadOnlyList<WeightReportEntry> entries, bool reorder)
    {
        var ordered = reorder ? new List<RoleReportRowVM>(entries.Count) : null;
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            var key = "w:" + (int)entry.Weight;
            if (!_weightRowsByKey.TryGetValue(key, out var row))
            {
                row = new RoleReportRowVM(key, hasIcon: false, "", _texts.WeightNameOf(entry.Weight));
                _weightRowsByKey[key] = row;
                if (!reorder)
                    WeightRows.Insert(i, row);
            }
            row.Update(entry.Standing, entry.Kills, "", entry.Dead, entry.Wounded, entry.Routed, entry.Score);
            ordered?.Add(row);
        }
        if (ordered != null)
            ApplyOrder(WeightRows, ordered);
    }

    private static void ApplyOrder(MBBindingList<RoleReportRowVM> list, List<RoleReportRowVM> desired)
    {
        if (list.Count == desired.Count)
        {
            var same = true;
            for (var i = 0; i < desired.Count; i++)
            {
                if (!ReferenceEquals(list[i], desired[i]))
                {
                    same = false;
                    break;
                }
            }
            if (same)
                return;
        }
        list.Clear();
        for (var i = 0; i < desired.Count; i++)
            list.Add(desired[i]);
    }

    private void SetBool(ref bool field, bool value, string propertyName)
    {
        if (field == value)
            return;
        field = value;
        OnPropertyChangedWithValue(value, propertyName);
    }

    private void SetText(ref string field, string value, string propertyName)
    {
        if (string.Equals(field, value, StringComparison.Ordinal))
            return;
        field = value;
        OnPropertyChangedWithValue(value, propertyName);
    }
}
