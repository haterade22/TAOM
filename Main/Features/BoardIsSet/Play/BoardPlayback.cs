using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Adapters;

namespace TAOM.Features.BoardIsSet.Play;

/// <summary>
/// Plays the events of a match on the field, one after the other, each with the time it needs. It only tells the stage what to show. Every wait has an end, so a
/// soldier who is stuck never holds up a match: his squad is put where the rules say it stands.
/// </summary>
internal sealed class BoardPlayback
{
    internal const float SecondsPerHex = 1.6f;
    internal const float HaltSeconds = 4f;
    internal const float CloseSeconds = 0.9f;
    internal const float MeleeSeconds = 1.5f;
    internal const float MissileSeconds = 2.2f;
    internal const float NoteSeconds = 0.5f;
    internal const float FleeSeconds = 1.5f;

    private readonly IBoardStageAdapter _stage;
    private readonly Action<BoardEvent> _shown;
    private readonly Func<float> _linger;
    private readonly Queue<BoardEvent> _events = new();
    private readonly Queue<Step> _steps = new();

    private Step? _step;
    private float _elapsed;
    private (int A, int B)? _closed;

    public BoardPlayback(IBoardStageAdapter stage, Action<BoardEvent> shown, Func<float>? linger = null)
    {
        _stage = stage;
        _shown = shown;
        _linger = linger ?? (() => 0f);
    }

    public bool IsIdle => _step == null && _steps.Count == 0 && _events.Count == 0;

    /// <summary>How many squads were late and had to be put on their hex; a measure for the run report.</summary>
    public int Placed { get; private set; }

    public void Add(IEnumerable<BoardEvent> events)
    {
        foreach (var e in events)
            _events.Enqueue(e);
    }

    public void Tick(float dt)
    {
        if (!(dt > 0f) || float.IsInfinity(dt))
            return;

        _elapsed += dt;
        for (var guard = 0; guard < 256; guard++)
        {
            if (_step != null)
            {
                var done = _step.IsDone?.Invoke() ?? false;
                if (!done && _elapsed < _step.Seconds)
                    return;

                _step.End?.Invoke(done);
                _step = null;
            }

            if (_steps.Count == 0 && !TakeNextEvent())
                return;
            if (_steps.Count == 0)
                continue;

            _step = _steps.Dequeue();
            _elapsed = 0f;
            _step.Begin();
        }
    }

    private bool TakeNextEvent()
    {
        if (_events.Count == 0)
        {
            OpenRanks();
            return false;
        }

        var e = _events.Dequeue();
        switch (e)
        {
            case SquadMoved moved:
                OpenRanks();
                Show(e);
                WalkAlong(moved.PieceId, moved.Path, moved.Facing);
                break;
            case StrikeRolled strike:
                Play(strike);
                break;
            case SquadPushed pushed:
                OpenRanks();
                Show(e);
                WalkAlong(pushed.PieceId, new[] { pushed.From, pushed.To }, pushed.Facing);
                break;
            case CallSpent spent:
                Note(e, () => _stage.Brace(spent.PieceId), NoteSeconds);
                break;
            case SquadTurned turned:
                Note(e, () => _stage.Face(turned.PieceId, turned.Facing), 0f);
                break;
            case SquadGuarded guarded:
                OpenRanks();
                Note(e, () =>
                {
                    _stage.Face(guarded.PieceId, guarded.Facing);
                    _stage.Brace(guarded.PieceId);
                }, NoteSeconds);
                break;
            case EffectHurt hurt:
                OpenRanks();
                Note(e, () => _stage.FallTo(hurt.PieceId, hurt.FiguresAfter), NoteSeconds);
                break;
            case SquadStaggered staggered:
                Note(e, () => _stage.Stagger(staggered.PieceId), NoteSeconds);
                break;
            case SquadBroke broke:
                OpenRanks();
                Note(e, () => _stage.Flee(broke.PieceId), FleeSeconds);
                break;
            case TurnBegan or StonesScored:
                OpenRanks();
                Note(e, () => { }, NoteSeconds);
                break;
            case MatchEnded ended:
                OpenRanks();
                Note(e, () =>
                {
                    if (ended.Result.Winner is { } winner)
                        _stage.Cheer(winner);
                }, NoteSeconds);
                break;
            default:
                Show(e);
                break;
        }

        return true;
    }

    private void WalkAlong(int pieceId, IReadOnlyList<Hex> path, int facingAtEnd)
    {
        for (var i = 1; i < path.Count; i++)
        {
            var hex = path[i];
            var halt = i == path.Count - 1;
            var facing = halt ? facingAtEnd : path[i - 1].DirectionTo(hex);
            _steps.Enqueue(new Step(() => _stage.Walk(pieceId, hex, facing, halt), SecondsPerHex + (halt ? HaltSeconds : 0f))
            {
                IsDone = () => _stage.HasArrived(pieceId, halt),
                End = arrived =>
                {
                    if (arrived || !halt)
                        return;

                    Placed++;
                    _stage.Place(pieceId, hex, facing);
                },
            });
        }
    }

    private void Play(StrikeRolled strike)
    {
        if (strike.Missile)
        {
            OpenRanks();
            Note(strike, () => _stage.Strike(strike), MissileSeconds + _linger());
            return;
        }

        if (_closed is not { } pair || !((pair.A == strike.AttackerId && pair.B == strike.TargetId) || (pair.A == strike.TargetId && pair.B == strike.AttackerId)))
        {
            OpenRanks();
            _closed = (strike.AttackerId, strike.TargetId);
            _steps.Enqueue(new Step(() => _stage.Close(strike.AttackerId, strike.TargetId), CloseSeconds));
        }

        Note(strike, () => _stage.Strike(strike), MeleeSeconds + _linger());
    }

    private void OpenRanks()
    {
        if (_closed is not { } pair)
            return;

        _closed = null;
        _stage.Reform(pair.A);
        _stage.Reform(pair.B);
    }

    private void Note(BoardEvent e, Action act, float seconds) => _steps.Enqueue(new Step(() =>
    {
        Show(e);
        act();
    }, seconds));

    private void Show(BoardEvent e) => _shown(e);

    private sealed class Step
    {
        public Step(Action begin, float seconds)
        {
            Begin = begin;
            Seconds = seconds;
        }

        public Action Begin { get; }

        /// <summary>The longest the step may take.</summary>
        public float Seconds { get; }

        /// <summary>Ends the step before its time.</summary>
        public Func<bool>? IsDone { get; init; }

        /// <summary>Runs when the step ends; true when <see cref="IsDone"/> ended it, false when its time ran out.</summary>
        public Action<bool>? End { get; init; }
    }
}
