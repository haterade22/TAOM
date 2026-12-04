using System.Collections.Generic;
using TaleWorlds.Library;
using TAOM.Client.Features.FordsOfWar;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>What a click on the enemy under the pointer would give: how many of the player's fall, how many of the enemy's, and at most three reasons.</summary>
public sealed class BoardOddsVM : FordsViewModel
{
    private const int MostReasons = 3;

    private string _ownFall = "", _theirFall = "", _ownWord = "", _theirWord = "", _chance = "";
    private bool _isVisible;

    [DataSourceProperty]
    public MBBindingList<BoardMarkVM> Reasons { get; } = new();

    [DataSourceProperty]
    public string OwnFall { get => _ownFall; private set => Set(ref _ownFall, value, nameof(OwnFall)); }

    [DataSourceProperty]
    public string TheirFall { get => _theirFall; private set => Set(ref _theirFall, value, nameof(TheirFall)); }

    [DataSourceProperty]
    public string OwnWord { get => _ownWord; private set => Set(ref _ownWord, value, nameof(OwnWord)); }

    [DataSourceProperty]
    public string TheirWord { get => _theirWord; private set => Set(ref _theirWord, value, nameof(TheirWord)); }

    /// <summary>The dice and the chance of each, small.</summary>
    [DataSourceProperty]
    public string Chance { get => _chance; private set => Set(ref _chance, value, nameof(Chance)); }

    [DataSourceProperty]
    public bool IsVisible { get => _isVisible; private set => Set(ref _isVisible, value, nameof(IsVisible)); }

    internal void Read(BoardForecast? forecast)
    {
        IsVisible = forecast != null;
        if (forecast == null)
            return;

        OwnFall = BoardHudText.Loss(forecast.OwnLoss);
        TheirFall = BoardHudText.Loss(forecast.TheirLoss);
        OwnWord = BoardHudText.LossWord(forecast.OwnLoss, own: true);
        TheirWord = BoardHudText.LossWord(forecast.TheirLoss, own: false);
        Chance = BoardHudText.OddsDice(forecast);
        var reasons = new List<BoardMarkVM>();
        foreach (var (text, good) in BoardHudText.Reasons(forecast))
            if (reasons.Count < MostReasons)
                reasons.Add(new BoardMarkVM(text, good ? BoardPalette.PaleGold : BoardPalette.Warning));
        BoardPlateVM.Fill(Reasons, reasons);
    }
}
