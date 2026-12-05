using TaleWorlds.Library;
using TAOM.Client.Features.FordsOfWar;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>One pip of a side's race to the winning score: filled, hatched for this round's gain, or empty, with an outline on the winning cap.</summary>
public sealed class BoardBandRacePipVM : FordsViewModel
{
    private string _frameColor = BoardPalette.Track, _fillColor = BoardPalette.Track, _hatchColor = BoardPalette.None;
    private bool _isHatched;

    [DataSourceProperty]
    public string FrameColor { get => _frameColor; private set => Set(ref _frameColor, value, nameof(FrameColor)); }

    [DataSourceProperty]
    public string FillColor { get => _fillColor; private set => Set(ref _fillColor, value, nameof(FillColor)); }

    [DataSourceProperty]
    public string HatchColor { get => _hatchColor; private set => Set(ref _hatchColor, value, nameof(HatchColor)); }

    [DataSourceProperty]
    public bool IsHatched { get => _isHatched; private set => Set(ref _isHatched, value, nameof(IsHatched)); }

    internal void Read(int index, int points, int gain, int pointsToWin, bool wins, string sideColor)
    {
        var filled = index < points;
        var projected = !filled && index < points + gain;
        var winCap = wins && index == pointsToWin - 1;
        FrameColor = winCap ? BoardPalette.Text : filled || projected ? sideColor : BoardPalette.Track;
        FillColor = filled ? sideColor : BoardPalette.Track;
        HatchColor = sideColor;
        IsHatched = projected;
    }
}

/// <summary>One side's section of the top band: name, race pips, points, projected gain and army worth bar.</summary>
public sealed class BoardBandSideVM : FordsViewModel
{
    /// <summary>The inner track width of the worth bar in the prefab, and its 1 px outer border offset for the break tick.</summary>
    internal const float WorthBarWidth = 130f;
    internal const float WorthBarBorder = 1f;

    private readonly BoardSide _side;
    private readonly string _sideColor;

    private string _pointsText = "", _targetText = "", _gainText = "", _gainTextColor = BoardPalette.Muted, _gainPlateColor = BoardPalette.Well, _worthText = "", _worthPlateColor = BoardPalette.None;
    private float _worthFillWidth, _breakZoneWidth, _breakTickOffset;
    private bool _isNearBreak;

    internal BoardBandSideVM(BoardSide side, string name)
    {
        _side = side;
        _sideColor = BoardPalette.Side(side);
        Name = name;
        NameColor = _sideColor;
    }

    [DataSourceProperty]
    public string Name { get; }

    [DataSourceProperty]
    public string NameColor { get; }

    [DataSourceProperty]
    public string ArmyLabel { get; } = BoardHudText.ArmyWord();

    [DataSourceProperty]
    public string PointsText { get => _pointsText; private set => Set(ref _pointsText, value, nameof(PointsText)); }

    [DataSourceProperty]
    public string TargetText { get => _targetText; private set => Set(ref _targetText, value, nameof(TargetText)); }

    [DataSourceProperty]
    public string GainText { get => _gainText; private set => Set(ref _gainText, value, nameof(GainText)); }

    [DataSourceProperty]
    public string GainTextColor { get => _gainTextColor; private set => Set(ref _gainTextColor, value, nameof(GainTextColor)); }

    [DataSourceProperty]
    public string GainPlateColor { get => _gainPlateColor; private set => Set(ref _gainPlateColor, value, nameof(GainPlateColor)); }

    [DataSourceProperty]
    public string WorthText { get => _worthText; private set => Set(ref _worthText, value, nameof(WorthText)); }

    [DataSourceProperty]
    public string WorthPlateColor { get => _worthPlateColor; private set => Set(ref _worthPlateColor, value, nameof(WorthPlateColor)); }

    [DataSourceProperty]
    public bool IsNearBreak { get => _isNearBreak; private set => Set(ref _isNearBreak, value, nameof(IsNearBreak)); }

    [DataSourceProperty]
    public float WorthFillWidth { get => _worthFillWidth; private set => Set(ref _worthFillWidth, value, nameof(WorthFillWidth)); }

    [DataSourceProperty]
    public float BreakZoneWidth { get => _breakZoneWidth; private set => Set(ref _breakZoneWidth, value, nameof(BreakZoneWidth)); }

    [DataSourceProperty]
    public float BreakTickOffset { get => _breakTickOffset; private set => Set(ref _breakTickOffset, value, nameof(BreakTickOffset)); }

    [DataSourceProperty]
    public MBBindingList<BoardBandRacePipVM> Pips { get; } = new();

    internal void Read(BoardBandSideReading reading, bool scoring, int pointsToWin, int breakPercent)
    {
        PointsText = reading.Points.ToString();
        TargetText = "/" + pointsToWin;
        GainText = !scoring ? "0" : "+" + reading.Gain;
        GainPlateColor = reading.Wins ? _sideColor : BoardPalette.Well;
        GainTextColor = reading.Wins ? BoardPalette.Ink : !scoring || reading.Gain == 0 ? BoardPalette.Muted : _sideColor;
        WorthText = reading.WorthPercent + "%";
        IsNearBreak = reading.NearBreak;
        WorthPlateColor = reading.NearBreak ? BoardPalette.BandPlate(_side) : BoardPalette.None;
        WorthFillWidth = WorthBarWidth * reading.WorthPercent / 100f;
        BreakZoneWidth = WorthBarWidth * breakPercent / 100f;
        BreakTickOffset = WorthBarBorder + BreakZoneWidth;

        FordsCommandVM.Sync(Pips, pointsToWin, _ => new BoardBandRacePipVM());
        for (var i = 0; i < pointsToWin; i++)
            Pips[i].Read(i, reading.Points, reading.Gain, pointsToWin, reading.Wins, _sideColor);
    }
}
