using System.Collections.Generic;
using System.Linq;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Features.BoardIsSet.Play;

/// <summary>
/// What the player has in hand: the squad he chose, the hex under his pointer and what a click there would do. It turns clicks into orders. A click on an enemy out of reach walks to the
/// nearest hex it can be struck from and strikes when the squad has arrived; a pointer near a side of that enemy's hex asks for that side.
/// </summary>
internal sealed class BoardSelection
{
    private readonly BoardSession _session;
    private BoardCommand? _next;
    private int? _side;
    private int _countedAt = -1;
    private BoardForecast? _memo;
    private (BoardMatch? Match, int Shown, int Squad, int Enemy, Hex From, int Actions, RoleCall Call) _memoFor;

    public BoardSelection(BoardSession session) => _session = session;

    public Piece? Squad { get; private set; }

    public Hex? Hovered { get; private set; }

    /// <summary>Where the chosen squad can walk; null when it has no move or none is chosen.</summary>
    public MoveMap? Moves { get; private set; }

    /// <summary>The enemies the chosen squad can attack, from where it stands or after a walk, with the hex it would strike from.</summary>
    public IReadOnlyDictionary<int, Hex> Targets { get; private set; } = new Dictionary<int, Hex>();

    /// <summary>The hex a click on the enemy under the pointer would strike from; null without such an enemy.</summary>
    public Hex? Origin { get; private set; }

    /// <summary>The next order of the chosen squad takes a call: it fights as what it is.</summary>
    public bool CallArmed { get; private set; }

    /// <summary>True when the chosen squad has an order of its role and a call is left for it.</summary>
    public bool CanArm => _session.IsPlayersTurn && Squad is { Done: false, CallSpent: false } squad && squad.Stats.Call != RoleCall.None && _session.Match!.CallsOf(BoardSide.West) > 0;

    /// <summary>Where the chosen squad would look if a click set its watch now. A click on a squad of the player's own chooses it, so over one there is no watch.</summary>
    public int? WatchFacing => CallArmed && Squad is { Stats.Call: RoleCall.Watch } squad && Hovered is { } hex && hex != squad.Hex && SquadAt(hex)?.Side != BoardSide.West
        ? squad.Hex.DirectionTo(hex)
        : null;

    /// <summary>The odds of the attack a click would give now.</summary>
    public BoardForecast? Forecast { get; private set; }

    /// <summary>The squad under the pointer, of either side.</summary>
    public Piece? Under => Hovered is { } hex ? SquadAt(hex) : null;

    /// <summary>Call once a frame: it sends the second half of a walk-and-strike, and counts again after the board has changed.</summary>
    public void Tick()
    {
        if (_session.Match is not { } match)
        {
            Squad = null;
            return;
        }

        if (_next is { } next && _session.IsPlayersTurn)
        {
            _next = null;
            if (match.Find(next.PieceId) is { OnBoard: true })
                Send(next);
            _countedAt = -1;
        }

        if (Squad is { } squad && (!squad.OnBoard || (_session.Phase == BoardPhase.Playing && match.ActiveSide == BoardSide.West && !match.CanAct(squad))))
            Let(null);
        if (_countedAt == _session.ShownCount)
            return;

        Count();
    }

    /// <summary>The hex under the pointer, and the side of it the pointer is near. A look has nobody at the board, so its pointer hovers nothing.</summary>
    public void Hover(Hex? hex, int? side = null)
    {
        if (_session.Setup is { Look: true })
            hex = null;
        if (Hovered == hex && _side == side)
            return;

        Hovered = hex;
        _side = side;
        CountForecast();
    }

    public void Click(Hex hex)
    {
        if (_session.Match is not { } match)
            return;

        var there = SquadAt(hex);
        _next = null;
        if (there?.Side == BoardSide.West)
        {
            if (_session.Phase == BoardPhase.Deploying && Squad != null && Squad != there && _session.Redeploy(Squad.Id, hex))
                Let(null);
            else
                Let(Squad == there || (_session.Phase == BoardPhase.Playing && !match.CanAct(there)) ? null : there);
        }
        else if (Squad != null && _session.Phase == BoardPhase.Deploying)
        {
            if (_session.Redeploy(Squad.Id, hex))
                Let(null);
        }
        else if (Squad != null && _session.IsPlayersTurn)
        {
            if (WatchFacing is { } facing)
                Guard(facing);
            else
                Order(Squad, there, hex);
        }

        Count();
    }

    /// <summary>Takes a squad in hand by its number; it may have just been exchanged for another.</summary>
    public void Choose(int pieceId)
    {
        Let(_session.Match?.Find(pieceId));
        _next = null;
        Count();
    }

    public void Drop()
    {
        Let(null);
        _next = null;
        Count();
    }

    /// <summary>Takes a call in hand for the next order of the chosen squad, or puts it back.</summary>
    public void ToggleCall()
    {
        CallArmed = !CallArmed && CanArm;
        CountForecast();
    }

    /// <summary>Guards, looking one way (0 to 5) or with -1 at the nearest enemy. With a call in hand a squad of the line watches too.</summary>
    public void Guard(int facing = -1)
    {
        if (Squad is { } squad && _session.IsPlayersTurn && _session.Match is { } match)
        {
            Send(BoardCommand.Guard(BoardSide.West, squad.Id, facing, CallArmed && match.CanCall(squad, BoardCommandKind.Guard)));
            CallArmed = false;
        }

        Count();
    }

    public void EndTurn()
    {
        if (!_session.IsPlayersTurn)
            return;

        Let(null);
        _next = null;
        Send(BoardCommand.EndTurn(BoardSide.West));
        Count();
    }

    /// <summary>The next of the player's squads that can still act.</summary>
    public void Next()
    {
        if (_session.Match is not { } match || !_session.IsPlayersTurn)
            return;

        var ready = match.On(BoardSide.West).Where(match.CanAct).ToList();
        if (ready.Count == 0)
            return;

        var at = Squad == null ? -1 : ready.IndexOf(Squad);
        Let(ready[(at + 1) % ready.Count]);
        Count();
    }

    private void Let(Piece? squad)
    {
        if (Squad != squad)
            CallArmed = false;
        Squad = squad;
    }

    private void Order(Piece squad, Piece? enemy, Hex hex)
    {
        if (enemy == null)
        {
            Send(BoardCommand.Move(BoardSide.West, squad.Id, hex));
            return;
        }

        if (OriginFor(enemy) is not { } from)
            return;

        var attack = BoardCommand.Attack(BoardSide.West, squad.Id, enemy.Id, CallFits(squad, enemy, from));
        CallArmed = false;
        if (from == squad.Hex)
            Send(attack);
        else if (Send(BoardCommand.Move(BoardSide.West, squad.Id, from)) == BoardRefusal.None)
            _next = attack;
    }

    /// <summary>Sends an order the rules take, and only such: the match check counts each refused order as a fault, and a misclick is none.</summary>
    private BoardRefusal Send(in BoardCommand command)
    {
        var refusal = _session.Match?.Refusal(command) ?? BoardRefusal.MatchOver;
        return refusal == BoardRefusal.None ? _session.Order(command) : refusal;
    }

    private bool CallFits(Piece squad, Piece enemy, Hex from) =>
        CallArmed && _session.Match!.CanCall(squad, BoardCommandKind.Attack, BlowReckoner.WeaponAt(squad.Stats, from.DistanceTo(enemy.Hex)) == squad.Stats.Missile);

    private Piece? SquadAt(Hex hex) => _session.Match?.PieceAt(hex);

    private void Count()
    {
        _countedAt = _session.ShownCount;
        Moves = null;
        Targets = new Dictionary<int, Hex>();
        if (_session.Match is { } match && Squad is { } squad && _session.Phase == BoardPhase.Playing && match.ActiveSide == BoardSide.West)
        {
            Moves = match.MovesOf(squad);
            Targets = TargetsOf(match, squad, Moves);
        }

        CountForecast();
    }

    /// <summary>For each enemy the hex to strike it from: where the squad stands, else the one that costs the fewest steps, and of equals the one behind the enemy.</summary>
    private static IReadOnlyDictionary<int, Hex> TargetsOf(BoardMatch match, Piece squad, MoveMap moves)
    {
        var targets = new Dictionary<int, Hex>();
        foreach (var enemy in match.On(squad.Side.Other()))
            if (OriginsOf(match, squad, moves, enemy).OrderBy(moves.CostTo).ThenBy(h => enemy.Faces(h) ? 1 : 0).Select(h => (Hex?)h).FirstOrDefault() is { } from)
                targets[enemy.Id] = from;
        return targets;
    }

    private static IEnumerable<Hex> OriginsOf(BoardMatch match, Piece squad, MoveMap moves, Piece enemy) =>
        moves.Ends.Where(h => match.CanStrike(squad, enemy, h, match.ActionsAfter(squad, moves.CostTo(h))) == BoardRefusal.None);

    /// <summary>The usual hex, or for a fight hand to hand the one on the side the pointer asks for, or the nearest to that side that can be reached.</summary>
    private Hex? OriginFor(Piece enemy)
    {
        if (!Targets.TryGetValue(enemy.Id, out var usual))
            return null;
        if (_side is not { } side || Hovered != enemy.Hex || !usual.IsBeside(enemy.Hex) || _session.Match is not { } match || Squad is not { } squad || Moves is not { } moves)
            return usual;

        return OriginsOf(match, squad, moves, enemy).Where(enemy.Hex.IsBeside)
            .OrderBy(h => Hex.Turn(enemy.Hex.DirectionTo(h), side)).ThenBy(moves.CostTo).ThenBy(h => enemy.Faces(h) ? 1 : 0).Select(h => (Hex?)h).FirstOrDefault();
    }

    /// <summary>
    /// The odds of what a click would do. A forecast plays its rehearsals anew, so the same attack from the same hex on the same board keeps the last one counted, also after
    /// the pointer has left the enemy and come back.
    /// </summary>
    private void CountForecast()
    {
        Forecast = null;
        var enemy = Under;
        Origin = Squad != null && Moves != null && enemy != null ? OriginFor(enemy) : null;
        if (_session.Match is not { } match || Squad is not { } squad || Moves == null || enemy == null || Origin is not { } from)
            return;

        var actions = match.ActionsAfter(squad, Moves.CostTo(from));
        var call = CallFits(squad, enemy, from) ? squad.Stats.Call : RoleCall.None;
        var key = (match, _session.ShownCount, squad.Id, enemy.Id, from, actions, call);
        if (_memo == null || key != _memoFor)
            (_memo, _memoFor) = (BoardForecast.Of(match, squad, enemy, from, actions, call), key);
        Forecast = _memo;
    }
}
