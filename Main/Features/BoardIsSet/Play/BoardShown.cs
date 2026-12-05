using System.Collections.Generic;
using TAOM.Core.Validation;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Features.BoardIsSet.Play;

/// <summary>
/// The hit points, the nerve, the life and the hex of each squad as far as the field has shown them. The rules know the end of an attack before the first soldier has swung, so a panel that reads them gives the result
/// away. A wound counts here when the blow lands, and a walk or a shove when the field shows it.
/// </summary>
internal sealed class BoardShown
{
    internal const float MeleeLands = 0.6f;
    internal const float MissileLands = 1.2f;

    private readonly Dictionary<int, State> _squads = new();
    private readonly List<(float Left, int PieceId, int Hp)> _coming = new();

    /// <summary>Whole squads, as they stand before the first order; again after each exchange of the muster.</summary>
    public void Begin(BoardMatch match)
    {
        _coming.Clear();
        _squads.Clear();
        foreach (var piece in match.Pieces)
            _squads[piece.Id] = new State { Hp = piece.Stats.MaxHp, Nerve = piece.Stats.MaxNerve, Hex = piece.Hex };
    }

    public int HpOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.Hp : piece.Hp;

    public int NerveOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.Nerve : piece.Nerve;

    public bool IsOnBoard(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.OnBoard : piece.OnBoard;

    public Hex HexOf(Piece piece) => _squads.TryGetValue(piece.Id, out var state) ? state.Hex : piece.Hex;

    public int FiguresOf(Piece piece) => HpOf(piece) is var hp and > 0 ? (hp + piece.Stats.HpPerFigure - 1) / piece.Stats.HpPerFigure : 0;

    public void Show(BoardEvent e)
    {
        switch (e)
        {
            case StrikeRolled strike:
                _coming.Add((strike.Missile ? MissileLands : MeleeLands, strike.TargetId, strike.HpAfter));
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

    private State At(int pieceId) => _squads.TryGetValue(pieceId, out var state) ? state : _squads[pieceId] = new State();

    private sealed class State
    {
        public int Hp { get; set; }

        public int Nerve { get; set; }

        public bool OnBoard { get; set; } = true;

        public Hex Hex { get; set; }
    }
}
