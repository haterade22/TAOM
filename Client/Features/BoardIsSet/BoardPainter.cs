using System.Collections.Generic;
using System.Linq;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>
/// Says which colour each hex has now: the ground, the stones, the squads, where the chosen one can go, and what a click would do. It runs every frame, so it loops by
/// index and keeps the way and the enemy's reach until what they are counted from changes.
/// </summary>
internal sealed class BoardPainter
{
    private readonly BoardSession _session;
    private readonly BoardTiles _tiles;
    private MoveMap? _wayMoves;
    private Hex _wayEnd;
    private IReadOnlyList<Hex> _way = new List<Hex>();
    private Piece? _threatOf;
    private int _threatAt = -1;
    private MoveMap? _threat;

    public BoardPainter(BoardSession session, BoardTiles tiles)
    {
        _session = session;
        _tiles = tiles;
    }

    public void Paint(BoardMatch match, BoardSelection selection, bool hidden = false)
    {
        _tiles.Clear();
        _tiles.ShowLines(!hidden);
        if (hidden)
        {
            _tiles.Show();
            return;
        }

        for (var i = 0; i < match.Stones.Count; i++)
            _tiles.Fill(match.Stones[i], match.HolderOf(match.Stones[i]) switch { BoardSide.West => TileLook.StoneOwn, BoardSide.East => TileLook.StoneEnemy, _ => TileLook.Stone });
        for (var i = 0; i < match.Grid.Count; i++)
            if (LookOf(match.Grid.KindAt(match.Grid.HexAt(i))) is { } look)
                _tiles.Fill(match.Grid.HexAt(i), look);
        if (_session.Phase == BoardPhase.Deploying)
            for (var i = 0; i < match.Grid.Count; i++)
                if (BoardSetup.IsDeployHex(match.Rules, BoardSide.West, match.Grid.HexAt(i)) && !match.Grid.IsBlocked(match.Grid.HexAt(i)))
                    _tiles.Fill(match.Grid.HexAt(i), TileLook.Deploy);

        for (var i = 0; i < match.Pieces.Count; i++)
            if (match.Pieces[i] is { OnBoard: true } piece)
                _tiles.Fill(piece.Hex, piece == selection.Squad ? TileLook.Selected : selection.Targets.ContainsKey(piece.Id) ? TileLook.Target
                    : piece.Side == BoardSide.East ? TileLook.Enemy : _session.IsPlayersTurn && !match.CanAct(piece) ? TileLook.FriendDone : TileLook.Friend);
        if (selection is { Squad: { } squad, Moves: { } moves } && _session.IsPlayersTurn)
            for (var i = 0; i < moves.Ends.Count; i++)
                if (moves.Ends[i] is var hex && hex != squad.Hex)
                    _tiles.Fill(hex, (match.ActionsAfter(squad, moves.CostTo(hex)) >= 2, LookOf(match.Grid.KindAt(hex)) == null) switch
                    {
                        (true, true) => TileLook.Move,
                        (true, false) => TileLook.MoveRing,
                        (false, true) => TileLook.FarMove,
                        _ => TileLook.FarMoveRing,
                    });
        PaintIntent(match, selection);
        _tiles.Show();
    }

    private static TileLook? LookOf(HexKind kind) => kind switch
    {
        HexKind.Wood => TileLook.Wood,
        HexKind.Stony => TileLook.Stony,
        HexKind.Grass => TileLook.Grass,
        HexKind.Marsh => TileLook.Marsh,
        HexKind.Barren => TileLook.Barren,
        _ => null,
    };

    /// <summary>What a click would do: the way a squad would walk, or with none chosen how far the enemy under the pointer can come.</summary>
    private void PaintIntent(BoardMatch match, BoardSelection selection)
    {
        if (!_session.IsPlayersTurn)
            return;

        for (var i = 0; i < match.Pieces.Count; i++)
            if (match.Pieces[i] is { OnBoard: true, Side: BoardSide.East, Watching: true } watcher)
                PaintFront(match, watcher.Hex, watcher.Facing);
        if (selection is { Squad: { } watching, WatchFacing: { } facing })
        {
            PaintFront(match, watching.Hex, facing);
        }
        else if (selection is { Squad: { } squad, Moves: { } moves })
        {
            var end = selection.Origin ?? selection.Hovered;
            if (end is { } hex && hex != squad.Hex && moves.CanEndAt(hex))
            {
                if (!ReferenceEquals(moves, _wayMoves) || hex != _wayEnd)
                {
                    _wayMoves = moves;
                    _wayEnd = hex;
                    _way = moves.PathTo(hex);
                }

                for (var i = 1; i < _way.Count; i++)
                    _tiles.Fill(_way[i], TileLook.Way);
            }
        }
        else if (selection.Under is { Side: BoardSide.East } enemy)
        {
            if (!ReferenceEquals(enemy, _threatOf) || _threatAt != _session.ShownCount || _threat == null)
            {
                _threatOf = enemy;
                _threatAt = _session.ShownCount;
                _threat = match.ThreatOf(enemy);
            }

            for (var i = 0; i < _threat.Ends.Count; i++)
                if (_threat.Ends[i] != enemy.Hex)
                    _tiles.Fill(_threat.Ends[i], TileLook.Threat);
        }
    }

    private void PaintFront(BoardMatch match, Hex hex, int facing)
    {
        for (var turn = -1; turn <= 1; turn++)
            if (hex.Neighbour(facing + turn) is var front && !match.Grid.IsBlocked(front))
                _tiles.Fill(front, TileLook.Watched);
    }
}
