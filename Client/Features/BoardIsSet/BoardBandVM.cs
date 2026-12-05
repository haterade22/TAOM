using System.Collections.Generic;
using TaleWorlds.Library;
using TAOM.Client.Features.FordsOfWar;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>One pip of the round track: shorter before scoring begins, muted when done, bright and taller for the current round, with a gate mark before the first scoring round.</summary>
public sealed class BoardBandRoundPipVM : FordsViewModel
{
    internal const float PreScoringHeight = 5f;
    internal const float ScoringHeight = 8f;
    internal const float CurrentHeight = 10f;

    private string _color = BoardPalette.Track;
    private float _height = ScoringHeight;
    private bool _hasGate;

    [DataSourceProperty]
    public string Color { get => _color; private set => Set(ref _color, value, nameof(Color)); }

    [DataSourceProperty]
    public float Height { get => _height; private set => Set(ref _height, value, nameof(Height)); }

    [DataSourceProperty]
    public bool HasGate { get => _hasGate; private set => Set(ref _hasGate, value, nameof(HasGate)); }

    internal void Read(int roundNumber, int currentRound, int firstScoringRound)
    {
        HasGate = roundNumber == firstScoringRound;
        if (roundNumber == currentRound)
        {
            Height = CurrentHeight;
            Color = BoardPalette.Text;
            return;
        }

        var preScoring = roundNumber < firstScoringRound;
        Height = preScoring ? PreScoringHeight : ScoringHeight;
        Color = roundNumber < currentRound ? BoardPalette.MutedDone : preScoring ? BoardPalette.Well : BoardPalette.Track;
    }
}

/// <summary>One standing stone in the middle keystone: a whole tinted stone or two split halves when contested.</summary>
public sealed class BoardBandStoneVM : FordsViewModel
{
    private string _color = BoardPalette.Faint;
    private bool _isContested;

    [DataSourceProperty]
    public string Color { get => _color; private set => Set(ref _color, value, nameof(Color)); }

    [DataSourceProperty]
    public bool IsContested { get => _isContested; private set => Set(ref _isContested, value, nameof(IsContested)); }

    internal void Read(StoneHold hold)
    {
        IsContested = hold == StoneHold.Contested;
        Color = hold switch
        {
            StoneHold.West => BoardPalette.Own,
            StoneHold.East => BoardPalette.Enemy,
            _ => BoardPalette.Faint,
        };
    }
}

/// <summary>The top band of The Board Is Set: round clock, both sides' worth and score race, active turn and standing stones.</summary>
public sealed class BoardBandVM : FordsViewModel
{
    private string _roundText = "", _ruleText = "", _ruleColor = BoardPalette.Muted, _turnText = "", _turnColor = BoardPalette.Own, _preScoringText = "";
    private bool _isPreScoringVisible;

    internal BoardBandVM(string westName, string eastName)
    {
        West = new BoardBandSideVM(BoardSide.West, westName);
        East = new BoardBandSideVM(BoardSide.East, eastName);
    }

    [DataSourceProperty]
    public BoardBandSideVM West { get; }

    [DataSourceProperty]
    public BoardBandSideVM East { get; }

    [DataSourceProperty]
    public MBBindingList<BoardBandRoundPipVM> RoundPips { get; } = new();

    [DataSourceProperty]
    public MBBindingList<BoardBandStoneVM> Stones { get; } = new();

    [DataSourceProperty]
    public string RoundText { get => _roundText; private set => Set(ref _roundText, value, nameof(RoundText)); }

    [DataSourceProperty]
    public string RuleText { get => _ruleText; private set => Set(ref _ruleText, value, nameof(RuleText)); }

    [DataSourceProperty]
    public string RuleColor { get => _ruleColor; private set => Set(ref _ruleColor, value, nameof(RuleColor)); }

    [DataSourceProperty]
    public string TurnText { get => _turnText; private set => Set(ref _turnText, value, nameof(TurnText)); }

    [DataSourceProperty]
    public string TurnColor { get => _turnColor; private set => Set(ref _turnColor, value, nameof(TurnColor)); }

    [DataSourceProperty]
    public string StonesLabel { get; } = BoardHudText.StonesWord();

    [DataSourceProperty]
    public string PreScoringText { get => _preScoringText; private set => Set(ref _preScoringText, value, nameof(PreScoringText)); }

    [DataSourceProperty]
    public bool IsPreScoringVisible { get => _isPreScoringVisible; private set => Set(ref _isPreScoringVisible, value, nameof(IsPreScoringVisible)); }

    internal void Read(BoardMatch match, BoardShown shown, bool deploying)
    {
        var own = deploying || match.ActiveSide == BoardSide.West;
        Read(
            BoardBandReading.Of(match, shown),
            deploying ? BoardHudText.Deploying() : own ? BoardHudText.YourTurn() : BoardHudText.EnemyTurn(),
            own ? BoardPalette.Own : BoardPalette.Enemy);
    }

    internal void Read(BoardBandReading reading, string turnText, string turnColor)
    {
        RoundText = BoardHudText.Round(reading.Round, reading.RoundLimit);
        RuleText = !reading.Scoring
            ? BoardHudText.ScoresFrom(reading.FirstScoringRound)
            : reading.FinalRound ? BoardHudText.FinalRound() : BoardHudText.FirstTo(reading.PointsToWin);
        RuleColor = reading.IsLate ? BoardPalette.Text : BoardPalette.Muted;
        TurnText = turnText;
        TurnColor = turnColor;
        PreScoringText = BoardHudText.RoundShort(reading.FirstScoringRound);
        IsPreScoringVisible = !reading.Scoring;

        West.Read(reading.West, reading.Scoring, reading.PointsToWin, reading.ArmyBreakPercent);
        East.Read(reading.East, reading.Scoring, reading.PointsToWin, reading.ArmyBreakPercent);
        SyncRoundPips(reading.Round, reading.RoundLimit, reading.FirstScoringRound);
        SyncStones(reading.Stones);
    }

    private void SyncRoundPips(int round, int roundLimit, int firstScoringRound)
    {
        FordsCommandVM.Sync(RoundPips, roundLimit, _ => new BoardBandRoundPipVM());
        for (var i = 0; i < roundLimit; i++)
            RoundPips[i].Read(i + 1, round, firstScoringRound);
    }

    private void SyncStones(IReadOnlyList<StoneHold> stones)
    {
        FordsCommandVM.Sync(Stones, stones.Count, _ => new BoardBandStoneVM());
        for (var i = 0; i < stones.Count; i++)
            Stones[i].Read(stones[i]);
    }
}
