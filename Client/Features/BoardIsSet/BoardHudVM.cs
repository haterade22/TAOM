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
/// The whole panel of a board match: the score band, the plates over the squads, the flank folios and turn anchor at the bottom, the details cards, the log and the result.
/// The muster is its own view model. It reads the session and the selection and changes neither but by the buttons.
/// </summary>
public sealed class BoardHudVM : FordsViewModel
{
    /// <summary>Highest top edge a squad plate may reach, in reference pixels: the band's deepest point (72) plus 12 px clearance.</summary>
    internal const float PlateMinTop = 84f;
    internal const float CompactFullWidth = 452f;
    internal const float CompactNarrowWidth = 300f;

    private const int LogLines = 7;
    private const float CompactHornsWithNext = 114f;
    private const float CompactHornsAlone = 178f;

    private readonly BoardSession _session;
    private readonly BoardSelection _selection;
    private readonly Action _leave, _again;
    private readonly IModLogger? _logger;
    private readonly BoardShown _shown = new();
    private int _read;
    private bool _hasBegun;
    private bool _wantsDetails;

    private string _hintText = "", _hintRibbonBackColor = BoardPalette.Panel, _hintRibbonTextColor = BoardPalette.Text,
        _resultTitle = "", _resultText = "", _resultLosses = "", _speedText = BoardHudText.Speed(1),
        _callText = "", _callStatusText = "", _callBorderColor = BoardPalette.ChipBorder, _callsCountText = "",
        _middleTopColor = BoardPalette.Own, _turnStatusText = "", _turnStatusColor = BoardPalette.Own;
    private float _ownFolioHeight = BoardFolioVM.FullHeight, _compactCallsWidth = CompactFullWidth, _compactHornsLeft = CompactHornsWithNext;
    private bool _isBeginVisible, _areOrdersVisible, _canOrder, _canGuard, _canNext, _isResultVisible, _isLogVisible,
        _isTurnDue, _isTurnPanelVisible, _isTurnDueVisible, _isOwnTurnNormalVisible, _areDetailsVisible, _canCall,
        _isCallButtonVisible, _isCallStatusVisible, _isCallSpentIconVisible, _isCallArmed, _isZeroCallsLeftVisible,
        _isEnemyTurn, _isOwnFolioVisible, _isDrawerVisible, _isCompactCallsVisible, _isCompactNextVisible,
        _isEnemyFolioVisible, _isHintRibbonVisible, _isMiddleSlotVisible;

    internal BoardHudVM(BoardSession session, BoardSelection selection, string westName, string eastName, Action leave, Action again, IModLogger? logger)
    {
        _session = session;
        _selection = selection;
        _leave = leave;
        _again = again;
        _logger = logger;
        Band = new BoardBandVM(westName, eastName);
        Muster = new BoardMusterVM(session, selection, logger);
    }

    [DataSourceProperty]
    public BoardBandVM Band { get; }

    [DataSourceProperty]
    public MBBindingList<BoardPlateVM> Plates { get; } = new();

    [DataSourceProperty]
    public MBBindingList<BoardLineVM> Log { get; } = new();

    [DataSourceProperty]
    public BoardCardVM Squad { get; } = new();

    [DataSourceProperty]
    public BoardCardVM Other { get; } = new();

    [DataSourceProperty]
    public BoardFolioVM OwnFolio { get; } = new();

    [DataSourceProperty]
    public BoardFolioVM EnemyFolio { get; } = new();

    [DataSourceProperty]
    public BoardOddsVM Odds { get; } = new();

    [DataSourceProperty]
    public BoardDiceVM Tray { get; } = new();

    [DataSourceProperty]
    public BoardMusterVM Muster { get; }

    [DataSourceProperty]
    public string BeginText { get; } = BoardHudText.Begin();

    [DataSourceProperty]
    public string GuardText { get; } = BoardHudText.Guard();

    [DataSourceProperty]
    public string NextText { get; } = BoardHudText.NextSquad();

    [DataSourceProperty]
    public string EndTurnText { get; } = BoardHudText.EndTurn();

    /// <summary>One horn for each call of a turn; remaining horns are cream and spent ones are muted.</summary>
    [DataSourceProperty]
    public MBBindingList<BoardMarkVM> Calls { get; } = new();

    [DataSourceProperty]
    public string CallKey { get; } = BoardKeys.Call.ToString();

    /// <summary>The order of the chosen squad's role.</summary>
    [DataSourceProperty]
    public string CallText { get => _callText; private set => Set(ref _callText, value, nameof(CallText)); }

    [DataSourceProperty]
    public string CallStatusText { get => _callStatusText; private set => Set(ref _callStatusText, value, nameof(CallStatusText)); }

    [DataSourceProperty]
    public string CallBorderColor { get => _callBorderColor; private set => Set(ref _callBorderColor, value, nameof(CallBorderColor)); }

    [DataSourceProperty]
    public string CallsCountText { get => _callsCountText; private set => Set(ref _callsCountText, value, nameof(CallsCountText)); }

    [DataSourceProperty]
    public string CallsLabel { get; } = BoardHudText.CallsLabel();

    [DataSourceProperty]
    public string ArmedText { get; } = BoardHudText.Armed();

    [DataSourceProperty]
    public string ZeroCallsLeftText { get; } = BoardHudText.ZeroCallsLeft();

    [DataSourceProperty]
    public bool CanCall { get => _canCall; private set => Set(ref _canCall, value, nameof(CanCall)); }

    [DataSourceProperty]
    public bool IsCallButtonVisible { get => _isCallButtonVisible; private set => Set(ref _isCallButtonVisible, value, nameof(IsCallButtonVisible)); }

    [DataSourceProperty]
    public bool IsCallStatusVisible { get => _isCallStatusVisible; private set => Set(ref _isCallStatusVisible, value, nameof(IsCallStatusVisible)); }

    [DataSourceProperty]
    public bool IsCallSpentIconVisible { get => _isCallSpentIconVisible; private set => Set(ref _isCallSpentIconVisible, value, nameof(IsCallSpentIconVisible)); }

    [DataSourceProperty]
    public bool IsCallArmed { get => _isCallArmed; private set => Set(ref _isCallArmed, value, nameof(IsCallArmed)); }

    [DataSourceProperty]
    public bool IsZeroCallsLeftVisible { get => _isZeroCallsLeftVisible; private set => Set(ref _isZeroCallsLeftVisible, value, nameof(IsZeroCallsLeftVisible)); }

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
    public string EnemyTurnShortText { get; } = BoardHudText.EnemyTurnShort();

    [DataSourceProperty]
    public string AllActedText { get; } = BoardHudText.AllActed();

    [DataSourceProperty]
    public bool IsEnemyTurn { get => _isEnemyTurn; private set => Set(ref _isEnemyTurn, value, nameof(IsEnemyTurn)); }

    [DataSourceProperty]
    public string LogText { get; } = BoardHudText.LogButton();

    [DataSourceProperty]
    public string DetailsText { get; } = BoardHudText.DetailsButton();

    [DataSourceProperty]
    public string HintText { get => _hintText; private set => Set(ref _hintText, value, nameof(HintText)); }

    [DataSourceProperty]
    public string HintRibbonBackColor { get => _hintRibbonBackColor; private set => Set(ref _hintRibbonBackColor, value, nameof(HintRibbonBackColor)); }

    [DataSourceProperty]
    public string HintRibbonTextColor { get => _hintRibbonTextColor; private set => Set(ref _hintRibbonTextColor, value, nameof(HintRibbonTextColor)); }

    [DataSourceProperty]
    public string MiddleTopColor { get => _middleTopColor; private set => Set(ref _middleTopColor, value, nameof(MiddleTopColor)); }

    [DataSourceProperty]
    public string TurnStatusText { get => _turnStatusText; private set => Set(ref _turnStatusText, value, nameof(TurnStatusText)); }

    [DataSourceProperty]
    public string TurnStatusColor { get => _turnStatusColor; private set => Set(ref _turnStatusColor, value, nameof(TurnStatusColor)); }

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
    public bool CanNext { get => _canNext; private set => Set(ref _canNext, value, nameof(CanNext)); }

    [DataSourceProperty]
    public bool IsOwnFolioVisible { get => _isOwnFolioVisible; private set => Set(ref _isOwnFolioVisible, value, nameof(IsOwnFolioVisible)); }

    [DataSourceProperty]
    public float OwnFolioHeight { get => _ownFolioHeight; private set => Set(ref _ownFolioHeight, value, nameof(OwnFolioHeight)); }

    [DataSourceProperty]
    public bool IsDrawerVisible { get => _isDrawerVisible; private set => Set(ref _isDrawerVisible, value, nameof(IsDrawerVisible)); }

    [DataSourceProperty]
    public bool IsCompactCallsVisible { get => _isCompactCallsVisible; private set => Set(ref _isCompactCallsVisible, value, nameof(IsCompactCallsVisible)); }

    [DataSourceProperty]
    public bool IsCompactNextVisible { get => _isCompactNextVisible; private set => Set(ref _isCompactNextVisible, value, nameof(IsCompactNextVisible)); }

    [DataSourceProperty]
    public float CompactCallsWidth { get => _compactCallsWidth; private set => Set(ref _compactCallsWidth, value, nameof(CompactCallsWidth)); }

    [DataSourceProperty]
    public float CompactHornsLeft { get => _compactHornsLeft; private set => Set(ref _compactHornsLeft, value, nameof(CompactHornsLeft)); }

    [DataSourceProperty]
    public bool IsEnemyFolioVisible { get => _isEnemyFolioVisible; private set => Set(ref _isEnemyFolioVisible, value, nameof(IsEnemyFolioVisible)); }

    [DataSourceProperty]
    public bool IsHintRibbonVisible { get => _isHintRibbonVisible; private set => Set(ref _isHintRibbonVisible, value, nameof(IsHintRibbonVisible)); }

    [DataSourceProperty]
    public bool IsMiddleSlotVisible { get => _isMiddleSlotVisible; private set => Set(ref _isMiddleSlotVisible, value, nameof(IsMiddleSlotVisible)); }

    [DataSourceProperty]
    public bool IsTurnPanelVisible { get => _isTurnPanelVisible; private set => Set(ref _isTurnPanelVisible, value, nameof(IsTurnPanelVisible)); }

    [DataSourceProperty]
    public bool IsTurnDueVisible { get => _isTurnDueVisible; private set => Set(ref _isTurnDueVisible, value, nameof(IsTurnDueVisible)); }

    [DataSourceProperty]
    public bool IsOwnTurnNormalVisible { get => _isOwnTurnNormalVisible; private set => Set(ref _isOwnTurnNormalVisible, value, nameof(IsOwnTurnNormalVisible)); }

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
        var minY = PlateMinTop * scale;
        foreach (var plate in Plates)
        {
            var at = _session.WhereIs(plate.PieceId) is { } p ? screen(p) : null;
            var rawY = (at?.Y ?? 0f) - BoardPlateVM.Height * scale;
            var y = rawY > minY ? rawY : minY;
            plate.PlaceAt((at?.X ?? 0f) - BoardPlateVM.Width / 2f * scale, y, at != null && _session.Match?.Find(plate.PieceId) is { } piece && _shown.IsOnBoard(piece));
        }
    }

    /// <summary>Ten times a second: everything else.</summary>
    internal void Refresh()
    {
        if (_session.Match is not { } match)
            return;

        var deploying = _session.Phase == BoardPhase.Deploying;
        var playing = _session.Phase == BoardPhase.Playing;

        if (deploying || !_hasBegun)
            _shown.Begin(match);
        _hasBegun = true;
        ReadEvents(match);
        if (!_session.IsBusy)
            _shown.Settle(match);

        var own = deploying || (_shown.ActiveSide == BoardSide.West && !_shown.IsOver);

        IsBeginVisible = deploying;
        AreOrdersVisible = playing && own && _session.Setup is { WestAi: false };
        CanOrder = _session.IsPlayersTurn;
        IsEnemyTurn = playing && !_shown.IsOver && _shown.ActiveSide == BoardSide.East;
        CanGuard = _session.IsPlayersTurn && _selection.Squad is { Done: false };
        AreDetailsVisible = _wantsDetails && playing;
        var hovered = _selection.Hovered is { } hex ? match.Grid.KindAt(hex) : HexKind.Open;
        HintText = deploying
            ? BoardHudText.Hint(_selection, true, hovered)
            : AreOrdersVisible ? (_session.IsBusy ? BoardHudText.OrderPlayingOut() : BoardHudText.Hint(_selection, false, hovered)) : "";

        Band.Read(match, _shown, deploying);
        var ownPiece = ReadStrip(match, playing);
        ReadCalls(match, ownPiece);
        Muster.Refresh(match);
        ReadPlates(match);
        ReadResult(match);
    }

    /// <summary>While soldiers fight the folios show their fight; else the chosen squad and the one under the pointer.</summary>
    private Piece? ReadStrip(BoardMatch match, bool playing)
    {
        Piece? Of(BoardSide side) => Tray.Strike is { } strike
            ? match.Pieces.FirstOrDefault(p => p.Side == side && (p.Id == strike.AttackerId || p.Id == strike.TargetId))
            : _selection.Under is { } under && under.Side == side ? under : null;

        var own = playing ? (Tray.Strike == null && _selection.Squad != null ? _selection.Squad : Of(BoardSide.West)) : null;
        var enemy = playing ? Of(BoardSide.East) : null;

        Squad.Read(match, own, _shown, withActions: _session.IsPlayersTurn);
        Other.Read(match, enemy, _shown, withActions: false);
        OwnFolio.Read(match.Rules, own, _shown, playing);
        EnemyFolio.Read(match.Rules, enemy, _shown, playing);
        Odds.Read(_session.IsPlayersTurn && Tray.Strike == null ? _selection.Forecast : null);

        var hasActable = match.Pieces.Any(p => p.Side == BoardSide.West && _shown.IsOnBoard(p) && _shown.HasActionsLeftOf(p));
        IsTurnDue = _session.IsPlayersTurn && !hasActable;
        CanNext = _session.IsPlayersTurn && hasActable;

        IsOwnFolioVisible = playing && own != null;
        IsDrawerVisible = IsOwnFolioVisible && AreOrdersVisible;
        OwnFolioHeight = IsDrawerVisible ? BoardFolioVM.FullHeight : BoardFolioVM.CardOnlyHeight;
        IsCompactCallsVisible = AreOrdersVisible && !IsOwnFolioVisible;
        IsCompactNextVisible = hasActable && !IsTurnDue;
        CompactCallsWidth = IsCompactNextVisible ? CompactFullWidth : CompactNarrowWidth;
        CompactHornsLeft = IsCompactNextVisible ? CompactHornsWithNext : CompactHornsAlone;
        IsEnemyFolioVisible = playing && enemy != null;
        IsMiddleSlotVisible = playing && (Odds.IsVisible || Tray.IsVisible);
        MiddleTopColor = BoardPalette.Side(_shown.ActiveSide);
        IsHintRibbonVisible = AreOrdersVisible && !IsMiddleSlotVisible && !IsTurnDue;
        IsTurnPanelVisible = playing && (AreOrdersVisible || IsEnemyTurn);
        IsTurnDueVisible = AreOrdersVisible && IsTurnDue;
        IsOwnTurnNormalVisible = AreOrdersVisible && !IsTurnDueVisible;
        TurnStatusText = _session.IsBusy ? BoardHudText.OrderPlaying() : BoardHudText.YourTurn();
        TurnStatusColor = _session.IsBusy ? BoardPalette.Muted : BoardPalette.Own;
        return own;
    }

    private void ReadCalls(BoardMatch match, Piece? ownPiece)
    {
        var left = _shown.CallsOf(BoardSide.West);
        var total = match.Rules.CallsPerTurn;
        CallsCountText = $"{left}/{total}";
        BoardPlateVM.Fill(Calls, Enumerable.Range(0, total).Select(i => new BoardMarkVM("", BoardPalette.None, "", i < left ? BoardPalette.Text : BoardPalette.MutedDone)).ToList());

        if (!AreOrdersVisible || ownPiece == null)
        {
            IsCallButtonVisible = false;
            IsCallStatusVisible = false;
            IsCallSpentIconVisible = false;
            IsCallArmed = false;
            IsZeroCallsLeftVisible = false;
            CanCall = false;
            CallBorderColor = BoardPalette.ChipBorder;
            HintRibbonBackColor = BoardPalette.Panel;
            HintRibbonTextColor = _session.IsBusy ? BoardPalette.Muted : BoardPalette.Text;
            return;
        }

        var call = ownPiece.Stats.Call;
        var spent = _shown.CallSpentOf(ownPiece);
        IsCallButtonVisible = call != RoleCall.None && !spent;
        IsCallStatusVisible = !IsCallButtonVisible;
        IsCallSpentIconVisible = call != RoleCall.None && spent;
        CallText = IsCallButtonVisible ? BoardHudText.CallName(call) : "";
        CallStatusText = call == RoleCall.None ? BoardHudText.NoRoleCall() : BoardHudText.CallSpentStatus(call);
        CanCall = IsCallButtonVisible && _selection.CanArm;
        IsCallArmed = IsCallButtonVisible && _selection.CallArmed && !_session.IsBusy;
        IsZeroCallsLeftVisible = IsCallButtonVisible && !IsCallArmed && left == 0;
        CallBorderColor = IsCallArmed ? BoardPalette.Text : BoardPalette.ChipBorder;
        HintRibbonBackColor = IsCallArmed ? BoardPalette.OwnPlate : BoardPalette.Panel;
        HintRibbonTextColor = _session.IsBusy ? BoardPalette.Muted : BoardPalette.Text;
    }

    private void ReadPlates(BoardMatch match)
    {
        if (Plates.Count == 0)
            foreach (var piece in match.Pieces)
                Plates.Add(new BoardPlateVM(piece.Id));
        var playing = _session.Phase == BoardPhase.Playing;
        foreach (var plate in Plates)
            if (match.Find(plate.PieceId) is { } piece)
                plate.Read(piece, _shown, playing, piece == _selection.Squad);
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
