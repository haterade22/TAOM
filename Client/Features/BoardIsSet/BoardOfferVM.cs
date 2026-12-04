using System;
using TaleWorlds.Library;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>One troop of the muster list: what it is, what it costs, and the click that takes it into the place of the chosen squad.</summary>
public sealed class BoardOfferVM : ViewModel
{
    private readonly PieceStats _stats;
    private readonly Action<PieceStats> _take;

    internal BoardOfferVM(PieceStats stats, bool canTake, Action<PieceStats> take)
    {
        _stats = stats;
        _take = take;
        CanTake = canTake;
        NameText = stats.Name;
        RoleText = BoardHudText.OfferRole(stats);
        GroundText = BoardGroundText.Likes(stats);
        RoleSprite = BoardPalette.RoleSprite(stats);
        CostText = stats.Cost.ToString();
    }

    [DataSourceProperty]
    public string NameText { get; }

    [DataSourceProperty]
    public string RoleText { get; }

    /// <summary>The ground it fights well on: the player sees the field before he chooses.</summary>
    [DataSourceProperty]
    public string GroundText { get; }

    [DataSourceProperty]
    public string RoleSprite { get; }

    [DataSourceProperty]
    public string CostText { get; }

    [DataSourceProperty]
    public bool CanTake { get; }

    public void ExecuteTake() => _take(_stats);
}
