using System.Collections.Generic;
using TaleWorlds.Library;
using TAOM.Client.Features.FordsOfWar;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>The dice of the strike the soldiers act out now: one stone for each die. They turn up one after the other, and then comes what they came to.</summary>
public sealed class BoardDiceVM : FordsViewModel
{
    internal const float ShownSeconds = 2.6f;
    internal const float SecondsPerDie = 0.12f;

    private static readonly BoardMarkVM Covered = new("", BoardPalette.None, "", BoardPalette.CoveredDie);

    private readonly List<BoardMarkVM> _rolled = new();
    private string _title = "", _result = "", _titleColor = BoardPalette.Cream, _outcome = "";
    private bool _isVisible;
    private float _since;
    private int _turned = -1;

    [DataSourceProperty]
    public MBBindingList<BoardMarkVM> Dice { get; } = new();

    [DataSourceProperty]
    public string Title { get => _title; private set => Set(ref _title, value, nameof(Title)); }

    [DataSourceProperty]
    public string TitleColor { get => _titleColor; private set => Set(ref _titleColor, value, nameof(TitleColor)); }

    /// <summary>The number a die needs, and after the last die what the strike came to.</summary>
    [DataSourceProperty]
    public string Result { get => _result; private set => Set(ref _result, value, nameof(Result)); }

    [DataSourceProperty]
    public bool IsVisible { get => _isVisible; private set => Set(ref _isVisible, value, nameof(IsVisible)); }

    /// <summary>The strike in the tray; null when it is closed.</summary>
    internal StrikeRolled? Strike { get; private set; }

    internal void Show(BoardMatch match, StrikeRolled strike)
    {
        Strike = strike;
        _rolled.Clear();
        foreach (var die in strike.Dice)
        {
            var (plate, text) = BoardPalette.Die(die.Outcome);
            _rolled.Add(new BoardMarkVM(die.Roll.ToString(), text, "", plate));
        }

        Title = BoardHudText.StrikeTitle(match, strike);
        TitleColor = BoardPalette.Side(match.Find(strike.AttackerId)?.Side ?? BoardSide.West);
        Result = BoardHudText.StrikeNeeds(strike);
        _outcome = BoardHudText.StrikeResult(strike);
        _since = 0f;
        _turned = -1;
        IsVisible = true;
        Turn();
    }

    /// <summary>The tray runs by the mission's clock, so it keeps step with the soldiers at any speed.</summary>
    internal void Tick(float missionDt)
    {
        if (!IsVisible || !(missionDt > 0f))
            return;

        _since += missionDt;
        if (_since >= ShownSeconds)
        {
            IsVisible = false;
            Strike = null;
            return;
        }

        Turn();
    }

    /// <summary>Uncovers the dice one by one; the list is made again only when one more die is up, not each frame.</summary>
    private void Turn()
    {
        var up = (int)(_since / SecondsPerDie);
        if (up == _turned)
            return;

        _turned = up;
        var dice = new List<BoardMarkVM>();
        for (var i = 0; i < _rolled.Count; i++)
            dice.Add(i < up ? _rolled[i] : Covered);
        BoardPlateVM.Fill(Dice, dice);
        if (up >= _rolled.Count)
            Result = _outcome;
    }
}
