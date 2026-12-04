using System.Linq;
using TaleWorlds.Library;
using TAOM.Client.Features.FordsOfWar;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>The muster in the deployment: the troops of the kingdom that can take the chosen squad's place, by arm, with what the army costs and may cost.</summary>
public sealed class BoardMusterVM : FordsViewModel
{
    private readonly BoardSession _session;
    private readonly BoardSelection _selection;
    private readonly IModLogger? _logger;
    private int _arm;
    private string _offersFor = "", _title = "", _points = "";
    private bool _isVisible;

    internal BoardMusterVM(BoardSession session, BoardSelection selection, IModLogger? logger)
    {
        _session = session;
        _selection = selection;
        _logger = logger;
    }

    [DataSourceProperty]
    public MBBindingList<BoardOfferVM> Offers { get; } = new();

    [DataSourceProperty]
    public string Title { get => _title; private set => Set(ref _title, value, nameof(Title)); }

    [DataSourceProperty]
    public string Points { get => _points; private set => Set(ref _points, value, nameof(Points)); }

    [DataSourceProperty]
    public bool IsVisible { get => _isVisible; private set => Set(ref _isVisible, value, nameof(IsVisible)); }

    [DataSourceProperty]
    public bool IsFoot => _arm == 0;

    [DataSourceProperty]
    public bool IsShooters => _arm == 1;

    [DataSourceProperty]
    public bool IsRiders => _arm == 2;

    [DataSourceProperty]
    public string FootText { get; } = BoardHudText.Foot();

    [DataSourceProperty]
    public string ShootersText { get; } = BoardHudText.Shooters();

    [DataSourceProperty]
    public string RidersText { get; } = BoardHudText.Riders();

    public void ExecuteFoot() => ShowArm(0);

    public void ExecuteShooters() => ShowArm(1);

    public void ExecuteRiders() => ShowArm(2);

    /// <summary>The list is filled again only when the squad, the arm or the army is another one.</summary>
    internal void Refresh(BoardMatch match)
    {
        var squad = _session.Phase == BoardPhase.Deploying ? _selection.Squad : null;
        IsVisible = squad != null && _session.Roster.Count > 0;
        if (squad == null || !IsVisible)
            return;

        var spent = match.On(BoardSide.West).Sum(p => p.Stats.Cost);
        var key = $"{squad.Id} {squad.Stats.TroopId} {_arm} {spent}";
        if (key == _offersFor)
            return;

        _offersFor = key;
        Points = BoardHudText.MusterPoints(spent, _session.Budget);
        Title = BoardHudText.MusterTitle(squad.Stats.Name);
        Offers.Clear();
        foreach (var stats in _session.Roster.Where(s => ArmOf(s) == _arm))
            Offers.Add(new BoardOfferVM(stats, _session.CanExchange(squad.Id, stats), next => Take(squad.Id, next)));
    }

    private void ShowArm(int arm)
    {
        _arm = arm;
        OnPropertyChanged(nameof(IsFoot));
        OnPropertyChanged(nameof(IsShooters));
        OnPropertyChanged(nameof(IsRiders));
    }

    private void Take(int pieceId, PieceStats next) => BoardClick.Safely(_logger, "the muster's exchange", () =>
    {
        if (_session.Exchange(pieceId, next))
            _selection.Choose(pieceId);
    });

    private static int ArmOf(PieceStats stats) => stats.Mounted || stats.Beast ? 2 : stats.Missile != null ? 1 : 0;
}
