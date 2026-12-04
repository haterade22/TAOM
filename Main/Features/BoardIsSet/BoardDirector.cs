using System.Collections.Generic;
using System.Linq;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;
using TAOM.Features.BoardIsSet.Play;
using TAOM.Adapters;

namespace TAOM.Features.BoardIsSet;

/// <summary>
/// Runs one match: it takes an order, gives it to the rules, lets the field play what came of it and only then takes the next. The rules and the field therefore always
/// show the same board when a player or the AI looks at it.
/// </summary>
internal sealed class BoardDirector
{
    private const float ThinkSeconds = 0.35f;

    private readonly BoardMatchSetup _setup;
    private readonly BoardMatch _match;
    private readonly BoardGeometry _geometry;
    private readonly IBoardStageAdapter _stage;
    private readonly BoardSession _session;
    private readonly BoardPlayback _playback;
    private readonly BoardAi?[] _minds;
    private readonly Queue<BoardCommand> _plan = new();

    /// <summary>What the player's clicks at the muster ask of the soldiers. A click comes from the panel or the field view, and spawns, fades and moves belong in OnMissionTick.</summary>
    private readonly Queue<System.Action> _staging = new();
    private float _think;

    public BoardDirector(BoardMatchSetup setup, BoardMatch match, BoardGeometry geometry, IBoardStageAdapter stage, BoardSession session)
    {
        _setup = setup;
        _match = match;
        _geometry = geometry;
        _stage = stage;
        _session = session;
        _playback = new BoardPlayback(stage, session.Show, () => session.StrikeLinger);
        _minds = new[] { setup.WestAi ? new BoardAi(setup.Level, setup.Seed + 1) : null, new BoardAi(setup.Level, setup.Seed + 2) };
    }

    /// <summary>Lets the player exchange squads for others of his kingdom until the match begins.</summary>
    public void OpenMuster(IReadOnlyList<PieceStats> roster, ArmyDraft draft) =>
        _session.OpenMuster(roster.OrderBy(s => s.Cost).ThenBy(s => s.TroopId, System.StringComparer.Ordinal).ToList(), draft.Budget, (id, next, really) =>
        {
            var army = _match.On(BoardSide.West).Select(p => p.Stats).ToList();
            if (_match.Find(id) is not { Side: BoardSide.West } piece || !draft.CanExchange(army, piece.Stats, next))
                return false;

            if (really && _match.Exchange(id, next) is { } fresh)
                _staging.Enqueue(() => _stage.Exchange(fresh));
            return true;
        });

    public int Orders { get; private set; }

    /// <summary>The orders the rules refused; the AI gives none, so a number above 0 is a fault.</summary>
    public int Refused { get; private set; }

    public int LateSquads => _playback.Placed;

    public bool IsOver => _match.IsOver && _playback.IsIdle;

    public void Open(System.Func<int, (float X, float Y, float Z)?> whereIs)
    {
        _session.Open(_setup, _match, _geometry, Give, Redeploy, Begin, whereIs);
        _session.Phase = BoardPhase.Deploying;
        if (_setup.WestAi)
            Begin();
    }

    /// <summary>Call from OnMissionTick.</summary>
    public void Tick(float dt)
    {
        while (_staging.Count > 0)
            _staging.Dequeue()();
        if (_session.Phase == BoardPhase.Deploying || !(dt > 0f))
            return;

        _playback.Tick(dt);
        _session.IsBusy = !_playback.IsIdle;
        if (!_playback.IsIdle)
        {
            _think = 0f;
            return;
        }

        if (_match.IsOver)
        {
            _session.Phase = BoardPhase.Over;
            return;
        }

        if (_minds[(int)_match.ActiveSide] is not { } mind)
            return;

        _think += dt;
        if (_think < ThinkSeconds)
            return;

        _think = 0f;
        if (_plan.Count == 0)
            foreach (var command in mind.Next(_match))
                _plan.Enqueue(command);
        if (_plan.Count == 0)
            return;

        var order = _plan.Dequeue();
        if (Give(order) != BoardRefusal.None || _match.IsOver || _match.Find(order.PieceId) is { OnBoard: false })
            _plan.Clear();
    }

    private void Begin()
    {
        _session.Phase = BoardPhase.Playing;
        _playback.Add(new BoardEvent[] { new TurnBegan(_match.Round, _match.ActiveSide) });
        _session.IsBusy = true;
    }

    private BoardRefusal Give(BoardCommand command)
    {
        var events = new List<BoardEvent>();
        var refusal = _match.Apply(command, events);
        if (refusal != BoardRefusal.None)
        {
            Refused++;
            return refusal;
        }

        Orders++;
        _playback.Add(events);
        _session.IsBusy = true;
        return refusal;
    }

    private bool Redeploy(int pieceId, Hex to)
    {
        if (_match.Find(pieceId)?.Side != BoardSide.West || !_match.Redeploy(pieceId, to, hex => BoardSetup.IsDeployHex(_match.Rules, BoardSide.West, hex), out var moved))
            return false;

        foreach (var piece in moved)
        {
            var (id, hex, facing) = (piece.Id, piece.Hex, piece.Facing);
            _staging.Enqueue(() => _stage.Place(id, hex, facing));
        }
        return true;
    }
}
