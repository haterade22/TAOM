using System;
using System.Globalization;
using TaleWorlds.Library;

namespace TAOM.Features.TroopRoles.Report;

/// <summary>
/// One role or weight row of the battle board role report. Its icon and name are fixed at creation so periodic refreshes update
/// only the numeric strings in place without reloading images from disk.
/// </summary>
internal sealed class RoleReportRowVM : ViewModel
{
    private string _standingText = "";
    private string _killsText = "";
    private string _usesText = "";
    private string _deadText = "";
    private string _woundedText = "";
    private string _routedText = "";
    private string _scoreText = "";

    public RoleReportRowVM(string key, bool hasIcon, string iconId, string name)
    {
        Key = key;
        HasIcon = hasIcon;
        IconId = iconId;
        Name = name;
    }

    internal string Key { get; }

    [DataSourceProperty]
    public bool HasIcon { get; }

    [DataSourceProperty]
    public string IconId { get; }

    [DataSourceProperty]
    public string Name { get; }

    [DataSourceProperty]
    public string StandingText => _standingText;

    [DataSourceProperty]
    public string KillsText => _killsText;

    [DataSourceProperty]
    public string UsesText => _usesText;

    [DataSourceProperty]
    public string DeadText => _deadText;

    [DataSourceProperty]
    public string WoundedText => _woundedText;

    [DataSourceProperty]
    public string RoutedText => _routedText;

    [DataSourceProperty]
    public string ScoreText => _scoreText;

    public void Update(int standing, int kills, string usesText, int dead, int wounded, int routed, int score)
    {
        SetText(ref _standingText, standing.ToString(CultureInfo.InvariantCulture), nameof(StandingText));
        SetText(ref _killsText, kills.ToString(CultureInfo.InvariantCulture), nameof(KillsText));
        SetText(ref _usesText, usesText, nameof(UsesText));
        SetText(ref _deadText, dead.ToString(CultureInfo.InvariantCulture), nameof(DeadText));
        SetText(ref _woundedText, wounded.ToString(CultureInfo.InvariantCulture), nameof(WoundedText));
        SetText(ref _routedText, routed.ToString(CultureInfo.InvariantCulture), nameof(RoutedText));
        SetText(ref _scoreText, score.ToString(CultureInfo.InvariantCulture), nameof(ScoreText));
    }

    private void SetText(ref string field, string value, string propertyName)
    {
        if (string.Equals(field, value, StringComparison.Ordinal))
            return;
        field = value;
        OnPropertyChangedWithValue(value, propertyName);
    }
}
