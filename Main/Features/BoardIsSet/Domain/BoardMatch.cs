using System;
using System.Collections.Generic;
using System.Linq;

namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>
/// One match: the board, the squads, whose turn it is and the dice. <see cref="Apply"/> carries out one command and adds what happened to a list.
/// A refused command changes nothing, not even the dice, so two machines that get the same seed, the same setup and the same commands hold the
/// same match. The rules are docs/features/the-board-is-set/rules.md.
/// </summary>
internal sealed partial class BoardMatch
{
    private readonly List<Piece> _pieces;
    private readonly BoardDice _dice;
    private readonly int[] _points = new int[2];
    private readonly int[] _startWorth = new int[2];
    private bool _begun;
    private int _calls;

    public BoardMatch(BoardGrid grid, IReadOnlyList<Hex> stones, IEnumerable<Piece> pieces, BoardRules rules, uint seed, BoardSide first)
    {
        Grid = grid;
        Stones = stones;
        Rules = rules;
        _pieces = pieces.ToList();
        _dice = new BoardDice(seed);
        FirstSide = first;
        ActiveSide = first;
        Round = 1;
        _calls = rules.CallsPerTurn;
        _startWorth[0] = Worth(BoardSide.West);
        _startWorth[1] = Worth(BoardSide.East);
    }

    private BoardMatch(BoardMatch other, BoardDice dice)
    {
        Grid = other.Grid;
        Stones = other.Stones;
        Rules = other.Rules;
        _pieces = other._pieces.ConvertAll(p => p.Clone());
        _dice = dice;
        _points[0] = other._points[0];
        _points[1] = other._points[1];
        _startWorth[0] = other._startWorth[0];
        _startWorth[1] = other._startWorth[1];
        _begun = other._begun;
        _calls = other._calls;
        FirstSide = other.FirstSide;
        ActiveSide = other.ActiveSide;
        Round = other.Round;
        Result = other.Result;
    }

    public BoardGrid Grid { get; }

    /// <summary>The standing stones the sides score by.</summary>
    public IReadOnlyList<Hex> Stones { get; }

    public BoardRules Rules { get; }

    public int Round { get; private set; }

    /// <summary>The side that has the first turn of every round.</summary>
    public BoardSide FirstSide { get; }

    public BoardSide ActiveSide { get; private set; }

    /// <summary>Null while the match runs.</summary>
    public BoardResult? Result { get; private set; }

    public bool IsOver => Result != null;

    /// <summary>Every squad of the match, the fallen ones too.</summary>
    public IReadOnlyList<Piece> Pieces => _pieces;

    public uint DiceState => _dice.State;

    public BoardMatch Clone() => new(this, _dice.Clone());

    /// <summary>A copy with dice of its own, to try an order many times without a look at the next roll of the match.</summary>
    public BoardMatch Rehearsal(uint seed) => new(this, new BoardDice(seed));

    public int PointsOf(BoardSide side) => _points[(int)side];

    /// <summary>The worth a side began the match with, updated by exchanges before the first order.</summary>
    public int StartWorthOf(BoardSide side) => _startWorth[(int)side];

    /// <summary>The calls a side still has in its turn.</summary>
    public int CallsOf(BoardSide side) => side == ActiveSide ? _calls : 0;

    /// <summary>True when the squad can still do something in this turn, if only the ride away after a skirmish.</summary>
    public bool CanAct(Piece piece) => piece.OnBoard && HasActionsLeft(piece);

    /// <summary>Whether the squad has an action or a skirmish step left, whether or not it is still on the board.</summary>
    public bool HasActionsLeft(Piece piece) => ActionsLeft(piece) > 0 || piece.SkirmishSteps > 0;

    /// <summary>The squad on a hex, of either side; a plain loop, because the painter, the pointer and the popup ask it every frame.</summary>
    public Piece? PieceAt(Hex hex)
    {
        for (var i = 0; i < _pieces.Count; i++)
            if (_pieces[i] is { OnBoard: true } piece && piece.Hex == hex)
                return piece;
        return null;
    }

    /// <summary>A plain loop: the plates ask it for each squad every frame.</summary>
    public Piece? Find(int id)
    {
        for (var i = 0; i < _pieces.Count; i++)
            if (_pieces[i].Id == id)
                return _pieces[i];
        return null;
    }

    public IEnumerable<Piece> On(BoardSide side) => _pieces.Where(p => p.OnBoard && p.Side == side);

    public int ActionsLeft(Piece piece) => BlowReckoner.ActionsLeft(Rules, piece, piece.MoveSpent);

    /// <summary>The action points left after a walk of <paramref name="moreSteps"/> more.</summary>
    public int ActionsAfter(Piece piece, int moreSteps) => BlowReckoner.ActionsLeft(Rules, piece, piece.MoveSpent + moreSteps);

    /// <summary>The hexes the squad can still walk to in this turn; only its own when it may not move. With no action point left there is no step either, or a squad that can do nothing else would still count as ready.</summary>
    public MoveMap MovesOf(Piece piece) => MoveMap.For(Grid, _pieces, piece, StepsLeft(piece));

    public int StepsLeft(Piece piece) => piece.Done ? piece.SkirmishSteps : ActionsLeft(piece) == 0 ? 0 : Math.Max(0, StepsOf(piece) - piece.MoveSpent);

    public int StepsOf(Piece piece) => Round == 1 && piece.Side == FirstSide ? Percent.Of(piece.Move, Rules.FirstTurnMovePercent) : piece.Move;

    /// <summary>The hexes the squad could walk to with a fresh turn; what the AI fears and a player can look at.</summary>
    public MoveMap ThreatOf(Piece piece) => MoveMap.For(Grid, _pieces, piece, piece.Move);

    public BoardRefusal CanStrike(Piece attacker, Piece target, Hex from, int actions) =>
        !target.OnBoard || target.Side == attacker.Side ? BoardRefusal.NoSuchTarget : BlowReckoner.CanStrike(Grid, _pieces, attacker, target, from, actions);

    /// <summary>Whether the squad may put a call on top of such an order now.</summary>
    public bool CanCall(Piece piece, BoardCommandKind kind, bool missile = false) =>
        piece.Side == ActiveSide && _calls > 0 && !piece.CallSpent && FitsCall(piece.Stats.Call, kind, missile);

    private static bool FitsCall(RoleCall call, BoardCommandKind kind, bool missile) => call switch
    {
        RoleCall.Watch => kind == BoardCommandKind.Guard,
        RoleCall.Volley => kind == BoardCommandKind.Attack && missile,
        RoleCall.Shove => kind == BoardCommandKind.Attack && !missile,
        RoleCall.Skirmish => kind == BoardCommandKind.Attack,
        _ => false,
    };

    public BlowTerms TermsOf(Piece attacker, Piece target, Hex from, StrikeKind kind) => BlowReckoner.Terms(Rules, Grid, _pieces, attacker, target, from, kind);

    /// <summary>True when the target would answer a melee attack from that hex, before or after it lands.</summary>
    public static bool WouldAnswer(Piece target, Hex from) =>
        target.StrikeBacks > 0 && !target.Staggered && target.Faces(from) && target.Hex.IsBeside(from);

    /// <summary>
    /// The four-state hold of a stone from the squads on or beside it. <paramref name="onBoard"/> and <paramref name="hexOf"/> say which squads stand and where:
    /// the rules pass the live values, a panel the ones the field has shown.
    /// </summary>
    public StoneHold HoldOf(Hex stone, Func<Piece, bool> onBoard, Func<Piece, Hex> hexOf)
    {
        bool west = false, east = false;
        for (var i = 0; i < _pieces.Count; i++)
            if (_pieces[i] is var piece && onBoard(piece) && hexOf(piece).DistanceTo(stone) <= 1)
            {
                west |= piece.Side == BoardSide.West;
                east |= piece.Side == BoardSide.East;
            }

        return west && east ? StoneHold.Contested : west ? StoneHold.West : east ? StoneHold.East : StoneHold.Free;
    }

    /// <summary>The side that holds a stone: it has a squad on it or beside it and the enemy has none.</summary>
    public BoardSide? HolderOf(Hex stone) => HoldOf(stone, piece => piece.OnBoard, piece => piece.Hex) switch
    {
        StoneHold.West => BoardSide.West,
        StoneHold.East => BoardSide.East,
        _ => null,
    };

    /// <summary>
    /// Puts a squad on another hex of its own rows before the first order; a friend that stands there takes the place it leaves. False when the match has begun, the hex
    /// is not a free one of the side's rows, or there is no such squad.
    /// </summary>
    public bool Redeploy(int pieceId, Hex to, Func<Hex, bool> isOwnRow, out IReadOnlyList<Piece> moved)
    {
        moved = Array.Empty<Piece>();
        var piece = Find(pieceId);
        if (_begun || piece == null || piece.Hex == to || !isOwnRow(to) || Grid.IsBlocked(to))
            return false;

        var other = PieceAt(to);
        if (other != null && other.Side != piece.Side)
            return false;

        if (other != null)
            PutAt(other, piece.Hex);
        PutAt(piece, to);
        moved = other == null ? new[] { piece } : new[] { piece, other };
        return true;
    }

    /// <summary>Puts another squad in the place of one before the first order. Null when the match has begun or there is no such squad.</summary>
    public Piece? Exchange(int pieceId, PieceStats stats)
    {
        var at = _pieces.FindIndex(p => p.Id == pieceId);
        if (_begun || at < 0)
            return null;

        var old = _pieces[at];
        _pieces[at] = new Piece(old.Id, old.Side, stats, old.Hex);
        _startWorth[(int)old.Side] = Worth(old.Side);
        return _pieces[at];
    }

    /// <summary>What <see cref="Apply"/> would say of the command, without carrying it out.</summary>
    public BoardRefusal Refusal(in BoardCommand command) => Check(command, out _, out _);

    /// <summary>Carries out one command and adds what happened to <paramref name="events"/>. Changes nothing when it refuses.</summary>
    public BoardRefusal Apply(in BoardCommand command, ICollection<BoardEvent> events)
    {
        var refusal = Check(command, out var piece, out var target);
        if (refusal != BoardRefusal.None)
            return refusal;

        _begun = true;
        if (command.Call)
        {
            _calls--;
            piece!.CallSpent = true;
            events.Add(new CallSpent(piece.Id, piece.Stats.Call));
        }

        switch (command.Kind)
        {
            case BoardCommandKind.Move:
                Walk(piece!, command.Hex, events);
                break;
            case BoardCommandKind.Attack:
                Fight(piece!, target!, command.Call ? piece!.Stats.Call : RoleCall.None, events);
                break;
            case BoardCommandKind.Guard:
                Guard(piece!, command.Facing, command.Call, events);
                break;
            default:
                EndTurn(events);
                break;
        }

        return BoardRefusal.None;
    }

    private BoardRefusal Check(in BoardCommand command, out Piece? piece, out Piece? target)
    {
        piece = null;
        target = null;
        if (IsOver)
            return BoardRefusal.MatchOver;
        if (command.Side != ActiveSide)
            return BoardRefusal.NotThisSidesTurn;
        if (command.Kind == BoardCommandKind.EndTurn)
            return BoardRefusal.None;

        piece = Find(command.PieceId);
        if (piece == null || !piece.OnBoard || piece.Side != command.Side)
            return BoardRefusal.NoSuchSquad;
        if (command.Kind == BoardCommandKind.Move)
        {
            if (piece.Done && piece.SkirmishSteps <= 0)
                return BoardRefusal.TurnIsOver;
            return command.Hex != piece.Hex && MovesOf(piece).CanEndAt(command.Hex) ? BoardRefusal.None : BoardRefusal.OutOfReach;
        }

        if (piece.Done)
            return BoardRefusal.TurnIsOver;
        if (command.Kind == BoardCommandKind.Guard)
        {
            if (command.Facing < -1 || command.Facing >= Hex.Directions)
                return BoardRefusal.NoSuchFacing;
            if (ActionsLeft(piece) <= 0)
                return BoardRefusal.NotEnoughActions;
            return command.Call && !CanCall(piece, BoardCommandKind.Guard) ? BoardRefusal.NoCall : BoardRefusal.None;
        }

        target = Find(command.TargetId);
        if (target == null)
            return BoardRefusal.NoSuchTarget;
        var strikeRefusal = CanStrike(piece, target, piece.Hex, ActionsLeft(piece));
        if (strikeRefusal != BoardRefusal.None)
            return strikeRefusal;

        var missile = BlowReckoner.WeaponAt(piece.Stats, piece.Hex.DistanceTo(target.Hex)) == piece.Stats.Missile;
        return command.Call && !CanCall(piece, BoardCommandKind.Attack, missile) ? BoardRefusal.NoCall : BoardRefusal.None;
    }

    private void Walk(Piece piece, Hex to, ICollection<BoardEvent> events)
    {
        var moves = MovesOf(piece);
        var path = moves.PathTo(to);
        var skirmish = piece.Done;
        if (!skirmish)
            TakePartingStrikes(piece, path[1], events);
        if (!piece.OnBoard || IsOver)
            return;

        if (skirmish)
            piece.SkirmishSteps = 0;
        else
            piece.MoveSpent += moves.CostTo(to);
        piece.Hex = to;
        piece.Facing = path[path.Count - 2].DirectionTo(to);
        events.Add(new SquadMoved(piece.Id, path, piece.Facing));
        TakeWatchStrikes(piece, events);
    }

    /// <summary>Every watching enemy beside the destination that looks at the mover strikes once; set spears cancel a charge.</summary>
    private void TakeWatchStrikes(Piece piece, ICollection<BoardEvent> events)
    {
        foreach (var enemy in _pieces)
        {
            if (!piece.OnBoard || IsOver)
                return;
            if (enemy.Side == piece.Side || !enemy.OnBoard || !enemy.Watching || !WouldAnswer(enemy, piece.Hex))
                continue;

            enemy.Watching = false;
            enemy.StrikeBacks--;
            Face(enemy, piece.Hex, events);
            var strike = Strike(enemy, piece, StrikeKind.Watch, events);
            if (enemy.Stats.SetsSpear && strike.Hits > 0 && piece.OnBoard)
                piece.TurnStart = piece.Hex;
        }
    }

    /// <summary>Every enemy that looks at the squad, and that its first step leaves behind, strikes once; that spends a strike-back.</summary>
    private void TakePartingStrikes(Piece piece, Hex firstStep, ICollection<BoardEvent> events)
    {
        if (piece.Stats.SlipsAway)
            return;

        foreach (var enemy in _pieces)
        {
            if (!piece.OnBoard || IsOver)
                return;
            if (enemy.Side == piece.Side || !MoveMap.HoldsGround(enemy) || firstStep.IsBeside(enemy.Hex) || !WouldAnswer(enemy, piece.Hex))
                continue;

            enemy.StrikeBacks--;
            Face(enemy, piece.Hex, events);
            Strike(enemy, piece, StrikeKind.Parting, events);
        }
    }

    private static void PutAt(Piece piece, Hex hex)
    {
        piece.Hex = hex;
        piece.TurnStart = hex;
    }

    private void Guard(Piece piece, int facing, bool watch, ICollection<BoardEvent> events)
    {
        piece.Guarding = true;
        piece.Watching = watch;
        piece.Done = true;
        piece.StrikeBacks++;
        if (facing >= 0)
        {
            piece.Facing = facing;
        }
        else
        {
            var nearest = On(piece.Side.Other()).OrderBy(p => p.Hex.DistanceTo(piece.Hex)).ThenBy(p => p.Id).FirstOrDefault();
            if (nearest != null)
                piece.Facing = piece.Hex.DirectionTo(nearest.Hex);
        }

        events.Add(new SquadGuarded(piece.Id, piece.Facing));
    }

    private void Face(Piece piece, Hex other, ICollection<BoardEvent> events)
    {
        var facing = piece.Hex.DirectionTo(other);
        if (facing == piece.Facing)
            return;

        piece.Facing = facing;
        events.Add(new SquadTurned(piece.Id, facing));
    }
}
