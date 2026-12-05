using System;
using System.Collections.Generic;
using TAOM.Core.Validation;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Features.BoardIsSet.Play;

/// <summary>
/// The hit points, the nerve, the life, the hex, the shields, the guard, the stagger and the effects of each squad, and the side to move, as far as the field has shown them.
/// The rules know the end of an attack before the first soldier has swung, so a panel that reads them gives the result away. A wound counts here when the blow lands, and a walk
/// or a shove when the field shows it. Changes that no event carries (a stagger or an effect that runs out) arrive with <see cref="Settle"/>, once the field is idle.
/// </summary>
internal sealed class BoardShown
{
    internal const float MeleeLands = 0.6f;
    internal const float MissileLands = 1.2f;

    private static readonly BoardEffect[] Kinds = (BoardEffect[])Enum.GetValues(typeof(BoardEffect));

    private readonly Dictionary<int, State> _squads = new();
    private readonly List<(float Left, int PieceId, int Hp)> _coming = new();
    private int _actionsPerTurn = BoardRules.Default.Actions;
    private BoardSide _firstSide = BoardSide.West;
    private int _firstTurnMovePercent = BoardRules.Default.FirstTurnMovePercent;
    private int _callsPerTurn = BoardRules.Default.CallsPerTurn;
    private int _callsLeft;

    /// <summary>Whole squads, as they stand before the first order; again after each exchange of the muster.</summary>
    public void Begin(BoardMatch match)
    {
        _coming.Clear();
        _squads.Clear();
        _actionsPerTurn = match.Rules.Actions;
        _firstSide = match.FirstSide;
        _firstTurnMovePercent = match.Rules.FirstTurnMovePercent;
        _callsPerTurn = match.Rules.CallsPerTurn;
        foreach (var piece in match.Pieces)
            _squads[piece.Id] = new State
            {
                Hp = piece.Stats.MaxHp,
                Nerve = piece.Stats.MaxNerve,
                Hex = piece.Hex,
                BaseMove = piece.Stats.Move,
                CanBeSlowed = piece.CanBeSlowed,
                BaseStrikeBacks = piece.Stats.StrikeBacks,
            };
        Settle(match);
    }

    /// <summary>Call while the field is idle: every event is shown then, so the orders and effects stand as the rules have them.</summary>
    public void Settle(BoardMatch match)
    {
        ActiveSide = match.ActiveSide;
        IsOver = match.IsOver;
        _actionsPerTurn = match.Rules.Actions;
        _firstSide = match.FirstSide;
        _firstTurnMovePercent = match.Rules.FirstTurnMovePercent;
        _callsPerTurn = match.Rules.CallsPerTurn;
        _callsLeft = match.CallsOf(match.ActiveSide);
        foreach (var piece in match.Pieces)
        {
            var state = At(piece.Id);
            state.Side = piece.Side;
            state.Staggered = piece.Staggered;
            state.Guarding = piece.Guarding;
            state.Watching = piece.Watching;
            state.ShieldLost = piece.ShieldLost;
            state.HasActionsLeft = match.HasActionsLeft(piece);
            state.ActionsLeft = match.ActionsLeft(piece);
            state.StepsLeft = match.StepsLeft(piece);
            state.MoveLimit = match.StepsOf(piece);
            state.BaseMove = piece.Stats.Move;
            state.CanBeSlowed = piece.CanBeSlowed;
            state.StrikeBacks = piece.StrikeBacks;
            state.BaseStrikeBacks = piece.Stats.StrikeBacks;
            state.CallSpent = piece.CallSpent;
            foreach (var effect in Kinds)
            {
                state.Effects[(int)effect] = piece.Effects[effect];
                state.EffectRounds[(int)effect] = piece.Effects.RoundsLeft(effect);
            }
        }
    }

    /// <summary>The side whose turn the field has shown.</summary>
    public BoardSide ActiveSide { get; private set; }

    /// <summary>True once the field has shown the end of the match.</summary>
    public bool IsOver { get; private set; }

    /// <summary>The role calls the side still has in this turn; only the side to move has any.</summary>
    public int CallsOf(BoardSide side) => side == ActiveSide && !IsOver ? _callsLeft : 0;

    public int HpOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.Hp : piece.Hp;

    public int NerveOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.Nerve : piece.Nerve;

    public bool IsOnBoard(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.OnBoard : piece.OnBoard;

    public Hex HexOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.Hex : piece.Hex;

    public bool ShieldLostOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.ShieldLost : piece.ShieldLost;

    public bool StaggeredOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.Staggered : piece.Staggered;

    /// <summary>Whether the squad had an action left when the field was last idle; an order spends it when its playback ends.</summary>
    public bool HasActionsLeftOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.HasActionsLeft : !piece.Done;

    public int ActionsLeftOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state)
        ? state.ActionsLeft
        : BlowReckoner.ActionsLeft(BoardRules.Default, piece, piece.MoveSpent);

    public int StepsLeftOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state)
        ? state.StepsLeft
        : piece.Done ? piece.SkirmishSteps : Math.Max(0, piece.Move - piece.MoveSpent);

    public int MoveLimitOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.MoveLimit : piece.Move;

    public int StrikeBacksOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.StrikeBacks : piece.StrikeBacks;

    public bool CallSpentOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.CallSpent : piece.CallSpent;

    public bool GuardingOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.Guarding : piece.Guarding;

    public bool WatchingOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.Watching : piece.Watching;

    public int EffectOf(Piece piece, BoardEffect effect) => _squads.TryGetValue(piece.Id, out var state) ? state.Effects[(int)effect] : piece.Effects[effect];

    public int EffectRoundsOf(Piece piece, BoardEffect effect) => _squads.TryGetValue(piece.Id, out var state) ? state.EffectRounds[(int)effect] : piece.Effects.RoundsLeft(effect);

    public int FiguresOf(Piece piece) => HpOf(piece) is var hp and > 0 ? (hp + piece.Stats.HpPerFigure - 1) / piece.Stats.HpPerFigure : 0;

    public void Show(BoardEvent e)
    {
        switch (e)
        {
            case StrikeRolled strike:
                _coming.Add((strike.Missile ? MissileLands : MeleeLands, strike.TargetId, strike.HpAfter));
                if (strike.Kind == StrikeKind.Watch)
                    At(strike.AttackerId).Watching = false;
                if (strike.Kind is StrikeKind.StrikeBack or StrikeKind.SetSpear or StrikeKind.Watch or StrikeKind.Parting)
                {
                    var attacker = At(strike.AttackerId);
                    attacker.StrikeBacks = Math.Max(0, attacker.StrikeBacks - 1);
                }
                break;
            case EffectHurt hurt:
                Land();
                At(hurt.PieceId).Hp = hurt.HpAfter;
                break;
            case SquadMoved moved when moved.Path.Count > 0:
                At(moved.PieceId).Hex = moved.Path[moved.Path.Count - 1];
                break;
            case SquadPushed pushed:
                At(pushed.PieceId).Hex = pushed.To;
                break;
            case NerveChanged changed:
                At(changed.PieceId).Nerve = changed.NerveAfter;
                break;
            case ShieldsBroken broken:
                At(broken.PieceId).ShieldLost = true;
                break;
            case SquadGuarded guarded:
                var guard = At(guarded.PieceId);
                guard.Guarding = true;
                guard.StrikeBacks++;
                break;
            case CallSpent spent:
                var caller = At(spent.PieceId);
                caller.CallSpent = true;
                _callsLeft = Math.Max(0, _callsLeft - 1);
                if (spent.Call == RoleCall.Watch)
                    caller.Watching = true;
                break;
            case SquadStaggered staggered:
                At(staggered.PieceId).Staggered = true;
                Unguard(At(staggered.PieceId));
                break;
            case SquadPinned pinned:
                var target = At(pinned.PieceId);
                Unguard(target);
                target.StrikeBacks = Math.Max(0, target.StrikeBacks - 1);
                break;
            case EffectGained gained:
                var marked = At(gained.PieceId);
                marked.Effects[(int)gained.Effect] = gained.Value;
                marked.EffectRounds[(int)gained.Effect] = gained.Rounds;
                break;
            case TurnBegan turn:
                ActiveSide = turn.Side;
                _callsLeft = _callsPerTurn;
                foreach (var state in _squads.Values)
                    if (state.Side == turn.Side)
                    {
                        Unguard(state);
                        var actions = Math.Max(0, _actionsPerTurn - (state.Staggered ? 1 : 0));
                        var move = Math.Max(1, state.BaseMove - (state.CanBeSlowed ? state.Effects[(int)BoardEffect.Slow] : 0));
                        var limit = turn.Round == 1 && turn.Side == _firstSide ? Percent.Of(move, _firstTurnMovePercent) : move;
                        state.ActionsLeft = actions;
                        state.HasActionsLeft = actions > 0;
                        state.MoveLimit = limit;
                        state.StepsLeft = limit;
                        state.StrikeBacks = state.BaseStrikeBacks;
                        state.CallSpent = false;
                    }
                break;
            case MatchEnded:
                IsOver = true;
                break;
            case SquadFell fell:
                Land();
                At(fell.PieceId).OnBoard = false;
                break;
            case SquadBroke broke:
                Land();
                At(broke.PieceId).OnBoard = false;
                break;
        }
    }

    /// <summary>Call with the mission's time, so a wound keeps step with the soldiers at any speed.</summary>
    public void Tick(float dt)
    {
        if (!(dt > 0f) || !FiniteFloatValidator.IsFinite(dt))
            return;

        for (var i = 0; i < _coming.Count; i++)
            _coming[i] = (_coming[i].Left - dt, _coming[i].PieceId, _coming[i].Hp);
        while (_coming.Count > 0 && _coming[0].Left <= 0f)
            LandFirst();
    }

    private void Land()
    {
        while (_coming.Count > 0)
            LandFirst();
    }

    private void LandFirst()
    {
        At(_coming[0].PieceId).Hp = _coming[0].Hp;
        _coming.RemoveAt(0);
    }

    private static void Unguard(State state)
    {
        state.Guarding = false;
        state.Watching = false;
    }

    private State At(int pieceId) => _squads.TryGetValue(pieceId, out var state) ? state : _squads[pieceId] = new State();

    private sealed class State
    {
        public int Hp { get; set; }

        public int Nerve { get; set; }

        public bool OnBoard { get; set; } = true;

        public Hex Hex { get; set; }

        public bool ShieldLost { get; set; }

        public BoardSide Side { get; set; }

        public bool Staggered { get; set; }

        public bool Guarding { get; set; }

        public bool Watching { get; set; }

        public bool HasActionsLeft { get; set; }

        public int ActionsLeft { get; set; }

        public int StepsLeft { get; set; }

        public int MoveLimit { get; set; }

        public int BaseMove { get; set; } = 1;

        public bool CanBeSlowed { get; set; }

        public int StrikeBacks { get; set; }

        public int BaseStrikeBacks { get; set; }

        public bool CallSpent { get; set; }

        public int[] Effects { get; } = new int[Kinds.Length];

        public int[] EffectRounds { get; } = new int[Kinds.Length];
    }
}
