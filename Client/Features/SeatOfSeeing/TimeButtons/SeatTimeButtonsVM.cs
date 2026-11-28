using System;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace TAOM.Client.Features.SeatOfSeeing.TimeButtons;

/// <summary>
/// The view model of <c>SeatTimeButtons.xml</c>: three buttons, the level label and whether they show. Every property is set only on change, so a
/// read each frame costs the widget tree nothing while the level holds. The widget writes none of them back.
/// </summary>
public sealed class SeatTimeButtonsVM : ViewModel
{
    private readonly Action _slower;
    private readonly Action _pause;
    private readonly Action _faster;
    private bool _isShown;
    private bool _slowerEnabled;
    private bool _fasterEnabled;
    private string _levelText = "";
    private string _pauseGlyph = PauseGlyphRunning;
    private HintViewModel? _slowerHint;
    private HintViewModel? _pauseHint;
    private HintViewModel? _fasterHint;

    internal const string PauseGlyphRunning = "II";
    internal const string PauseGlyphPaused = ">";

    public SeatTimeButtonsVM(Action slower, Action pause, Action faster)
    {
        _slower = slower;
        _pause = pause;
        _faster = faster;
    }

    public void ExecuteSlower() => _slower();

    public void ExecutePause() => _pause();

    public void ExecuteFaster() => _faster();

    public void ExecuteBeginSlowerHint() => _slowerHint?.ExecuteBeginHint();

    public void ExecuteEndSlowerHint() => _slowerHint?.ExecuteEndHint();

    public void ExecuteBeginPauseHint() => _pauseHint?.ExecuteBeginHint();

    public void ExecuteEndPauseHint() => _pauseHint?.ExecuteEndHint();

    public void ExecuteBeginFasterHint() => _fasterHint?.ExecuteBeginHint();

    public void ExecuteEndFasterHint() => _fasterHint?.ExecuteEndHint();

    /// <summary>Sets the three hint texts (already resolved, with the key names in), once the buttons show.</summary>
    internal void SetHints(string slower, string pause, string faster)
    {
        _slowerHint = new HintViewModel(new TextObject("{=!}" + slower));
        _pauseHint = new HintViewModel(new TextObject("{=!}" + pause));
        _fasterHint = new HintViewModel(new TextObject("{=!}" + faster));
    }

    [DataSourceProperty]
    public bool IsShown
    {
        get => _isShown;
        set
        {
            if (_isShown == value)
                return;
            _isShown = value;
            OnPropertyChangedWithValue(value, nameof(IsShown));
        }
    }

    [DataSourceProperty]
    public bool SlowerEnabled
    {
        get => _slowerEnabled;
        set
        {
            if (_slowerEnabled == value)
                return;
            _slowerEnabled = value;
            OnPropertyChangedWithValue(value, nameof(SlowerEnabled));
        }
    }

    [DataSourceProperty]
    public bool FasterEnabled
    {
        get => _fasterEnabled;
        set
        {
            if (_fasterEnabled == value)
                return;
            _fasterEnabled = value;
            OnPropertyChangedWithValue(value, nameof(FasterEnabled));
        }
    }

    /// <summary>"1x", "0.25x", or "Paused".</summary>
    [DataSourceProperty]
    public string LevelText
    {
        get => _levelText;
        set
        {
            if (_levelText == value)
                return;
            _levelText = value;
            OnPropertyChangedWithValue(value, nameof(LevelText));
        }
    }

    /// <summary>"II" while time runs, ">" while it is paused: the button's picture of what a click does.</summary>
    [DataSourceProperty]
    public string PauseGlyph
    {
        get => _pauseGlyph;
        set
        {
            if (_pauseGlyph == value)
                return;
            _pauseGlyph = value;
            OnPropertyChangedWithValue(value, nameof(PauseGlyph));
        }
    }
}
