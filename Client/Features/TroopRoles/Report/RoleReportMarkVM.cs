using System;
using System.Collections.Generic;
using System.Globalization;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;

namespace TAOM.Features.TroopRoles.Report;

/// <summary>
/// One of the ten effect marks in a side's effect row. Created once per side with a fixed <see cref="IconId"/>; refreshes update
/// the count and the lazy hover breakdown in place.
/// </summary>
internal sealed class RoleReportMarkVM : ViewModel
{
    private readonly string _effectName;
    private readonly List<(string RoleName, long Count)> _topRoles = new List<(string, long)>(5);
    private string _countText = "0";
    private float _iconAlpha = 0.35f;

    public RoleReportMarkVM(string iconId, string effectName)
    {
        IconId = iconId;
        _effectName = effectName;
        Hint = new BasicTooltipViewModel(BuildTooltip);
    }

    [DataSourceProperty]
    public string IconId { get; }

    [DataSourceProperty]
    public string CountText => _countText;

    [DataSourceProperty]
    public float IconAlpha => _iconAlpha;

    [DataSourceProperty]
    public BasicTooltipViewModel Hint { get; }

    public void Update(long total, IReadOnlyList<RoleUseCount> topRoles, string[] roleNames)
    {
        var text = total.ToString(CultureInfo.InvariantCulture);
        if (!string.Equals(_countText, text, StringComparison.Ordinal))
        {
            _countText = text;
            OnPropertyChangedWithValue(text, nameof(CountText));
        }
        var alpha = total > 0 ? 1f : 0.35f;
        if (_iconAlpha != alpha)
        {
            _iconAlpha = alpha;
            OnPropertyChangedWithValue(alpha, nameof(IconAlpha));
        }
        _topRoles.Clear();
        for (var i = 0; i < topRoles.Count; i++)
        {
            var roleIndex = (int)topRoles[i].Function;
            var roleName = (uint)roleIndex < (uint)roleNames.Length ? roleNames[roleIndex] : string.Empty;
            _topRoles.Add((roleName, topRoles[i].Count));
        }
    }

    private List<TooltipProperty> BuildTooltip()
    {
        var list = new List<TooltipProperty>(1 + _topRoles.Count);
        list.Add(new TooltipProperty(_effectName, "", 0, onlyShowWhenExtended: false, TooltipProperty.TooltipPropertyFlags.Title));
        for (var i = 0; i < _topRoles.Count; i++)
            list.Add(new TooltipProperty(_topRoles[i].RoleName, _topRoles[i].Count.ToString(CultureInfo.InvariantCulture), 0, onlyShowWhenExtended: false));
        return list;
    }
}
