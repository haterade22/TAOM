using TaleWorlds.Library;

namespace TAOM.Features.BattleHud.UI;

/// <summary>
/// One row of the battle effect bar: built once per effect kind for the mission so no widgets or icon textures are
/// churned as effects start and end. Static fields hold valid Gauntlet colour strings even while hidden.
/// </summary>
internal sealed class EffectBarRowVM : ViewModel
{
    private bool _isVisible;
    private string _strengthText = "";
    private string _secondsText = "";
    private float _barWidth;

    public EffectBarRowVM(string imageId, string name, string nameColor, string barColor)
    {
        ImageId = imageId;
        Name = name;
        NameColor = nameColor;
        BarColor = barColor;
    }

    [DataSourceProperty]
    public string ImageId { get; }

    [DataSourceProperty]
    public string Name { get; }

    /// <summary>Gauntlet colour string (#RRGGBBAA) bound to the name text's Brush.FontColor.</summary>
    [DataSourceProperty]
    public string NameColor { get; }

    /// <summary>Gauntlet colour string (#RRGGBBAA) bound to the time line fill's Color.</summary>
    [DataSourceProperty]
    public string BarColor { get; }

    [DataSourceProperty]
    public bool IsVisible
    {
        get => _isVisible;
        set { if (_isVisible != value) { _isVisible = value; OnPropertyChangedWithValue(value, nameof(IsVisible)); } }
    }

    [DataSourceProperty]
    public string StrengthText
    {
        get => _strengthText;
        set { if (_strengthText != value) { _strengthText = value; OnPropertyChangedWithValue(value, nameof(StrengthText)); } }
    }

    [DataSourceProperty]
    public string SecondsText
    {
        get => _secondsText;
        set { if (_secondsText != value) { _secondsText = value; OnPropertyChangedWithValue(value, nameof(SecondsText)); } }
    }

    /// <summary>Pixels of the time fill, 0 to <see cref="EffectBarModel.TrackWidth"/>; float for Gauntlet SuggestedWidth write-back.</summary>
    [DataSourceProperty]
    public float BarWidth
    {
        get => _barWidth;
        set { if (_barWidth != value) { _barWidth = value; OnPropertyChangedWithValue(value, nameof(BarWidth)); } }
    }
}
