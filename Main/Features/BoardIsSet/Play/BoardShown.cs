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

    /// <summary>Whole squads, as they stand before the first order; again after each exchange of the muster.</summary>
    public void Begin(BoardMatch match)
    {
        _coming.Clear();
        _squads.Clear();
        foreach (var piece in match.Pieces)
            _squads[piece.Id] = new State { Hp = piece.Stats.MaxHp, Nerve = piece.Stats.MaxNerve, Hex = piece.Hex };
        Settle(match);
    }

    /// <summary>Call while the field is idle: every event is shown then, so the orders and effects stand as the rules have them.</summary>
    public void Settle(BoardMatch match)
    {
        ActiveSide = match.ActiveSide;
        IsOver = match.IsOver;
        foreach (var piece in match.Pieces)
        {
            var state = At(piece.Id);
            state.Side = piece.Side;
            state.Staggered = piece.Staggered;
            state.Guarding = piece.Guarding;
            state.Watching = piece.Watching;
            state.HasActionsLeft = match.HasActionsLeft(piece);
            foreach (var effect in Kinds)
                state.Effects[(int)effect] = piece.Effects[effect];
        }
    }

    /// <summary>The side whose turn the field has shown.</summary>
    public BoardSide ActiveSide { get; private set; }

    /// <summary>True once the field has shown the end of the match.</summary>
    public bool IsOver { get; private set; }

    public int HpOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.Hp : piece.Hp;

    public int NerveOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.Nerve : piece.Nerve;

    public bool IsOnBoard(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.OnBoard : piece.OnBoard;

    public Hex HexOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.Hex : piece.Hex;

    public bool ShieldLostOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.ShieldLost : piece.ShieldLost;

    public bool StaggeredOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.Staggered : piece.Staggered;

    /// <summary>Whether the squad had an action left when the field was last idle; an order spends it when its playback ends.</summary>
    public bool HasActionsLeftOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.HasActionsLeft : !piece.Done;

    public bool GuardingOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.Guarding : piece.Guarding;

    public bool WatchingOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.Watching : piece.Watching;

    public int EffectOf(Piece piece, BoardEffect effect) => _squads.TryGetValue(piece.Id, out var state) ? state.Effects[(int)effect] : piece.Effects[effect];

    public int FiguresOf(Piece piece) => HpOf(piece) is var hp and > 0 ? (hp + piece.Stats.HpPerFigure - 1) / piece.Stats.HpPerFigure : 0;

    public void Show(BoardEvent e)
    {
        switch (e)
        {
            case StrikeRolled strike:
                _coming.Add((strike.Missile ? MissileLands : MeleeLands, strike.TargetId, strike.HpAfter));
                if (strike.Kind == StrikeKind.Watch)
                    At(strike.AttackerId).Watching = false;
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
                At(guarded.PieceId).Guarding = true;
                break;
            case SquadStaggered staggered:
                At(staggered.PieceId).Staggered = true;
                Unguard(At(staggered.PieceId));
                break;
            case SquadPinned pinned:
                Unguard(At(pinned.PieceId));
                break;
            case EffectGained gained:
                At(gained.PieceId).Effects[(int)gained.Effect] = gained.Value;
                break;
            case TurnBegan turn:
                ActiveSide = turn.Side;
                foreach (var state in _squads.Values)
                    if (state.Side == turn.Side)
                    {
                        Unguard(state);
                        state.HasActionsLeft = true;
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

        public int[] Effects { get; } = new int[Kinds.Length];
    }
}
