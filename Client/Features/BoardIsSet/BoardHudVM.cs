using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Library;
using TAOM.Client.Features.FordsOfWar;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;
using TAOM.Features.FordsOfWar.Domain;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>One line of the log.</summary>
public sealed class BoardLineVM : ViewModel
{
    public BoardLineVM(string text) => Text = text;

    [DataSourceProperty]
    public string Text { get; }
}

/// <summary>
/// The whole panel of a board match: the score band, the plates over the squads, the strip at the bottom, the log and the result. The strip holds one fight: the player's squad on the left, the enemy's on the
/// right, and between them the orders, the odds or the dice. The muster is its own view model. It reads the session and the selection and changes neither but by the buttons.
/// </summary>
public sealed class BoardHudVM : FordsViewModel
{
    private const int LogLines = 7;

    private readonly BoardSession _session;
    private readonly BoardSelection _selection;
    private readonly Action _leave, _again;
    private readonly IModLogger? _logger;
    private readonly BoardShown _shown = new();
    private int _read;
    private bool _hasBegun;
    private bool _wantsDetails;

    private string _roundText = "", _turnText = "", _turnColor = BoardPalette.Own, _hintText = "", _resultTitle = "", _resultText = "", _resultLosses = "", _speedText = BoardHudText.Speed(1), _westPoints = "", _eastPoints = "", _callText = "", _callsText = "", _callColor = BoardPalette.Cream;
    private bool _isBeginVisible, _areOrdersVisible, _canOrder, _canGuard, _isResultVisible, _isLogVisible, _isStripVisible, _isSquadIdle, _isTurnDue, _areDetailsVisible, _canCall, _hasCall, _isEnemyTurn, _isChooseHintVisible;

    internal BoardHudVM(BoardSession session, BoardSelection selection, string westName, string eastName, Action leave, Action again, IModLogger? logger)
    {
        _session = session;
        _selection = selection;
        _leave = leave;
        _again = again;
        _logger = logger;
        WestName = westName;
        EastName = eastName;
        Muster = new BoardMusterVM(session, selection, logger);
    }

    [DataSourceProperty]
    public MBBindingList<BoardPlateVM> Plates { get; } = new();

    /// <summary>The three standing stones in the colour of the side that holds each.</summary>
    [DataSourceProperty]
    public MBBindingList<BoardMarkVM> Stones { get; } = new();

    [DataSourceProperty]
    public MBBindingList<BoardLineVM> Log { get; } = new();

    [DataSourceProperty]
    public BoardCardVM Squad { get; } = new();

    [DataSourceProperty]
    public BoardCardVM Other { get; } = new();

    [DataSourceProperty]
    public BoardOddsVM Odds { get; } = new();

    [DataSourceProperty]
    public BoardDiceVM Tray { get; } = new();

    [DataSourceProperty]
    public BoardMusterVM Muster { get; }

    [DataSourceProperty]
    public string WestName { get; }

    [DataSourceProperty]
    public string EastName { get; }

    [DataSourceProperty]
    public string BeginText { get; } = BoardHudText.Begin();

    [DataSourceProperty]
    public string GuardText { get; } = BoardHudText.Guard();

    [DataSourceProperty]
    public string NextText { get; } = BoardHudText.NextSquad();

    [DataSourceProperty]
    public string EndTurnText { get; } = BoardHudText.EndTurn();

    /// <summary>One horn for each call of a turn; a spent one is faint.</summary>
    [DataSourceProperty]
    public MBBindingList<BoardMarkVM> Calls { get; } = new();

    [DataSourceProperty]
    public string CallKey { get; } = BoardKeys.Call.ToString();

    /// <summary>The order of the chosen squad's role.</summary>
    [DataSourceProperty]
    public string CallText { get => _callText; private set => Set(ref _callText, value, nameof(CallText)); }

    [DataSourceProperty]
    public string CallColor { get => _callColor; private set => Set(ref _callColor, value, nameof(CallColor)); }

    [DataSourceProperty]
    public string CallsText { get => _callsText; private set => Set(ref _callsText, value, nameof(CallsText)); }

    [DataSourceProperty]
    public bool CanCall { get => _canCall; private set => Set(ref _canCall, value, nameof(CanCall)); }

    [DataSourceProperty]
    public bool HasCall { get => _hasCall; private set => Set(ref _hasCall, value, nameof(HasCall)); }

    [DataSourceProperty]
    public string GuardKey { get; } = BoardKeys.Guard.ToString();

    [DataSourceProperty]
    public string NextKey { get; } = BoardKeys.Next.ToString();

    [DataSourceProperty]
    public string EndTurnKey { get; } = BoardKeys.EndTurn.ToString();

    [DataSourceProperty]
    public string LeaveText { get; } = BoardHudText.Leave();

    [DataSourceProperty]
    public string AgainText { get; } = BoardHudText.Again();

    [DataSourceProperty]
    public string FasterText { get; } = BoardHudText.Faster();

    [DataSourceProperty]
    public string FasterKey { get; } = BoardKeys.Faster.ToString();

    [DataSourceProperty]
    public bool IsEnemyTurn { get => _isEnemyTurn; private set => Set(ref _isEnemyTurn, value, nameof(IsEnemyTurn)); }

    [DataSourceProperty]
    public string LogText { get; } = BoardHudText.LogButton();

    [DataSourceProperty]
    public string DetailsText { get; } = BoardHudText.DetailsButton();

    [DataSourceProperty]
    public string WestPoints { get => _westPoints; private set => Set(ref _westPoints, value, nameof(WestPoints)); }

    [DataSourceProperty]
    public string EastPoints { get => _eastPoints; private set => Set(ref _eastPoints, value, nameof(EastPoints)); }

    [DataSourceProperty]
    public string RoundText { get => _roundText; private set => Set(ref _roundText, value, nameof(RoundText)); }

    [DataSourceProperty]
    public string TurnText { get => _turnText; private set => Set(ref _turnText, value, nameof(TurnText)); }

    [DataSourceProperty]
    public string TurnColor { get => _turnColor; private set => Set(ref _turnColor, value, nameof(TurnColor)); }

    [DataSourceProperty]
    public string HintText { get => _hintText; private set => Set(ref _hintText, value, nameof(HintText)); }

    [DataSourceProperty]
    public string SpeedText { get => _speedText; private set => Set(ref _speedText, value, nameof(SpeedText)); }

    [DataSourceProperty]
    public string ResultTitle { get => _resultTitle; private set => Set(ref _resultTitle, value, nameof(ResultTitle)); }

    [DataSourceProperty]
    public string ResultText { get => _resultText; private set => Set(ref _resultText, value, nameof(ResultText)); }

    [DataSourceProperty]
    public string ResultLosses { get => _resultLosses; private set => Set(ref _resultLosses, value, nameof(ResultLosses)); }

    [DataSourceProperty]
    public bool IsBeginVisible { get => _isBeginVisible; private set => Set(ref _isBeginVisible, value, nameof(IsBeginVisible)); }

    [DataSourceProperty]
    public bool AreOrdersVisible { get => _areOrdersVisible; private set => Set(ref _areOrdersVisible, value, nameof(AreOrdersVisible)); }

    /// <summary>False while an order plays: the buttons stay where they are and wait.</summary>
    [DataSourceProperty]
    public bool CanOrder { get => _canOrder; private set => Set(ref _canOrder, value, nameof(CanOrder)); }

    [DataSourceProperty]
    public bool CanGuard { get => _canGuard; private set => Set(ref _canGuard, value, nameof(CanGuard)); }

    [DataSourceProperty]
    public bool IsStripVisible { get => _isStripVisible; private set => Set(ref _isStripVisible, value, nameof(IsStripVisible)); }

    [DataSourceProperty]
    public bool IsChooseHintVisible { get => _isChooseHintVisible; private set => Set(ref _isChooseHintVisible, value, nameof(IsChooseHintVisible)); }

    /// <summary>The player's squad is chosen and nothing else is to be shown: the middle of the strip has its orders.</summary>
    [DataSourceProperty]
    public bool IsSquadIdle { get => _isSquadIdle; private set => Set(ref _isSquadIdle, value, nameof(IsSquadIdle)); }

    /// <summary>Every squad of the player is done: the way on is the end of the turn.</summary>
    [DataSourceProperty]
    public bool IsTurnDue { get => _isTurnDue; private set => Set(ref _isTurnDue, value, nameof(IsTurnDue)); }

    [DataSourceProperty]
    public bool AreDetailsVisible { get => _areDetailsVisible; private set => Set(ref _areDetailsVisible, value, nameof(AreDetailsVisible)); }

    [DataSourceProperty]
    public bool IsLogVisible { get => _isLogVisible; private set => Set(ref _isLogVisible, value, nameof(IsLogVisible)); }

    [DataSourceProperty]
    public bool IsResultVisible { get => _isResultVisible; private set => Set(ref _isResultVisible, value, nameof(IsResultVisible)); }

    /// <summary>The mission's clock, the one Fords of War runs on: 1, 2, 4 or 10 times.</summary>
    internal FordsGameSpeed Speed { get; } = new();

    public void ExecuteSpeed()
    {
        Speed.Cycle();
        SpeedText = BoardHudText.Speed(Speed.Current);
    }

    public void ExecuteLog() => IsLogVisible = !IsLogVisible;

    public void ExecuteDetails() => AreDetailsVisible = (_wantsDetails = !_wantsDetails) && _session.Phase == BoardPhase.Playing;

    public void ExecuteBegin() => BoardClick.Safely(_logger, "the begin button", _session.Begin);

    public void ExecuteGuard() => BoardClick.Safely(_logger, "the guard button", () => _selection.Guard());

    public void ExecuteCall() => BoardClick.Safely(_logger, "the call button", _selection.ToggleCall);

    public void ExecuteNext() => BoardClick.Safely(_logger, "the next button", _selection.Next);

    public void ExecuteEndTurn() => BoardClick.Safely(_logger, "the end-turn button", _selection.EndTurn);

    public void ExecuteLeave() => BoardClick.Safely(_logger, "the leave button", _leave);

    public void ExecuteAgain() => BoardClick.Safely(_logger, "the again button", _again);

    internal void SetSpeed(int level)
    {
        Speed.Set(level);
        SpeedText = BoardHudText.Speed(Speed.Current);
    }

    /// <summary>Every frame: the plates follow their squads. <paramref name="screen"/> gives the pixel of a point in the field, or null behind the camera.</summary>
    internal void Place(Func<(float X, float Y, float Z), (float X, float Y)?> screen, float scale, float missionDt)
    {
        Tray.Tick(missionDt);
        _shown.Tick(missionDt);
        foreach (var plate in Plates)
        {
            var at = _session.WhereIs(plate.PieceId) is { } p ? screen(p) : null;
            plate.PlaceAt((at?.X ?? 0f) - BoardPlateVM.Width / 2f * scale, (at?.Y ?? 0f) - BoardPlateVM.Height * scale, at != null && _session.Match?.Find(plate.PieceId) is { } piece && _shown.IsOnBoard(piece));
        }
    }

    /// <summary>Ten times a second: everything else.</summary>
    internal void Refresh()
    {
        if (_session.Match is not { } match)
            return;

        var deploying = _session.Phase == BoardPhase.Deploying;
        var own = deploying || match.ActiveSide == BoardSide.West;
        RoundText = BoardHudText.Round(match.Round, match.Rules.RoundLimit);
        TurnText = deploying ? BoardHudText.Deploying() : own ? BoardHudText.YourTurn() : BoardHudText.EnemyTurn();
        TurnColor = own ? BoardPalette.Own : BoardPalette.Enemy;
        WestPoints = match.PointsOf(BoardSide.West).ToString();
        EastPoints = match.PointsOf(BoardSide.East).ToString();
        BoardPlateVM.Fill(Stones, match.Stones.Select(s => new BoardMarkVM("", BoardPalette.None, "", match.HolderOf(s) is { } side ? BoardPalette.Side(side) : BoardPalette.Faint)).ToList());

        IsBeginVisible = deploying;
        AreOrdersVisible = _session.Phase == BoardPhase.Playing && own && _session.Setup is { WestAi: false };
        CanOrder = _session.IsPlayersTurn;
        IsEnemyTurn = _session.Phase == BoardPhase.Playing && !own;
        CanGuard = _session.IsPlayersTurn && _selection.Squad is { Done: false };
        AreDetailsVisible = _wantsDetails && _session.Phase == BoardPhase.Playing;
        HintText = deploying || _session.IsPlayersTurn ? BoardHudText.Hint(_selection, deploying, _selection.Hovered is { } hex ? match.Grid.KindAt(hex) : HexKind.Open) : "";

        if (deploying || !_hasBegun)
            _shown.Begin(match);
        _hasBegun = true;
        ReadEvents(match);
        ReadStrip(match, deploying);
        IsChooseHintVisible = AreOrdersVisible && !IsStripVisible && !IsTurnDue;
        ReadCalls(match);
        Muster.Refresh(match);
        ReadPlates(match);
        ReadResult(match);
    }

    /// <summary>While soldiers fight the strip shows their fight; else the chosen squad and the one under the pointer.</summary>
    private void ReadStrip(BoardMatch match, bool deploying)
    {
        Piece? Of(BoardSide side) => Tray.Strike is { } strike
            ? match.Pieces.FirstOrDefault(p => p.Side == side && (p.Id == strike.AttackerId || p.Id == strike.TargetId))
            : _selection.Under is { } under && under.Side == side ? under : null;

        var own = Tray.Strike == null && _selection.Squad != null ? _selection.Squad : Of(BoardSide.West);
        var enemy = Of(BoardSide.East);
        Squad.Read(match, own, _shown, withActions: _session.IsPlayersTurn);
        Other.Read(match, enemy, _shown, withActions: false);
        Odds.Read(_session.IsPlayersTurn && Tray.Strike == null ? _selection.Forecast : null);
        IsStripVisible = !deploying && _session.Phase != BoardPhase.Over && (own != null || enemy != null);
        IsSquadIdle = AreOrdersVisible && _selection.Squad != null && !Tray.IsVisible && !Odds.IsVisible;
        IsTurnDue = _session.IsPlayersTurn && !match.On(BoardSide.West).Any(match.CanAct);
    }

    private void ReadCalls(BoardMatch match)
    {
        var left = match.CallsOf(BoardSide.West);
        var call = _selection.Squad is { CallSpent: false } squad ? squad.Stats.Call : RoleCall.None;
        HasCall = AreOrdersVisible && call != RoleCall.None;
        CallText = BoardHudText.CallName(call);
        CallColor = _selection.CallArmed ? BoardPalette.PaleGold : BoardPalette.None;
        CanCall = _selection.CanArm;
        CallsText = BoardHudText.Calls(left, match.Rules.CallsPerTurn);
        BoardPlateVM.Fill(Calls, Enumerable.Range(0, match.Rules.CallsPerTurn).Select(i => new BoardMarkVM("", BoardPalette.None, "", i < left ? BoardPalette.PaleGold : BoardPalette.Faint)).ToList());
    }

    private void ReadPlates(BoardMatch match)
    {
        if (Plates.Count == 0)
            foreach (var piece in match.Pieces)
                Plates.Add(new BoardPlateVM(piece.Id));
        foreach (var plate in Plates)
            if (match.Find(plate.PieceId) is { } piece)
                plate.Read(match, piece, _shown, _session.IsPlayersTurn, piece == _selection.Squad);
    }

    private void ReadEvents(BoardMatch match)
    {
        for (var i = _session.Unread(ref _read); i < _session.Shown.Count; i++)
        {
            _shown.Show(_session.Shown[i]);
            if (_session.Shown[i] is StrikeRolled strike)
                Tray.Show(match, strike);
            if (BoardHudText.Log(match, _session.Shown[i]) is { } line)
                Log.Add(new BoardLineVM(line));
        }

        while (Log.Count > LogLines)
            Log.RemoveAt(0);
    }

    private void ReadResult(BoardMatch match)
    {
        IsResultVisible = _session.Phase == BoardPhase.Over && match.Result != null;
        if (!IsResultVisible)
            return;

        ResultTitle = BoardHudText.ResultTitle(match.Result!);
        ResultText = BoardHudText.ResultReason(match.Result!);
        ResultLosses = BoardHudText.Losses(Lost(match, BoardSide.West), Lost(match, BoardSide.East));
    }

    private static int Lost(BoardMatch match, BoardSide side) => match.Pieces.Where(p => p.Side == side).Sum(p => p.Stats.Figures - p.LivingFigures);
}
