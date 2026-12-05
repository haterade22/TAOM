using System;
using System.Collections.Generic;
using System.Linq;

namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>The end of a turn, of a round and of a match: what effects take, the rally, the stones, and who has won.</summary>
internal sealed partial class BoardMatch
{
    private void EndTurn(ICollection<BoardEvent> events)
    {
        foreach (var piece in On(ActiveSide))
        {
            piece.SkirmishSteps = 0;
            if (piece.BeganStaggered)
            {
                piece.BeganStaggered = false;
                piece.Staggered = false;
            }
        }

        if (ActiveSide == FirstSide)
        {
            BeginTurn(FirstSide.Other(), events);
            return;
        }

        EndRound(events);
        if (!IsOver)
            BeginTurn(FirstSide, events);
    }

    private void BeginTurn(BoardSide side, ICollection<BoardEvent> events)
    {
        ActiveSide = side;
        _calls = Rules.CallsPerTurn;
        foreach (var piece in On(side))
        {
            piece.Done = false;
            piece.MoveSpent = 0;
            piece.TurnStart = piece.Hex;
            piece.Guarding = false;
            piece.Watching = false;
            piece.CallSpent = false;
            piece.SkirmishSteps = 0;
            piece.BeganStaggered = piece.Staggered;
            piece.StrikeBacks = piece.Stats.StrikeBacks;
        }

        events.Add(new TurnBegan(Round, side));
    }

    private void EndRound(ICollection<BoardEvent> events)
    {
        foreach (var piece in _pieces.Where(p => p.OnBoard).ToList())
            if (piece.OnBoard && !IsOver)
                PayEffects(piece, events);
        if (IsOver)
            return;

        Rally(events);
        ScoreStones(events);
        if (!IsOver)
            EndIfAnArmyBroke(events);
        if (IsOver)
            return;

        if (Round >= Rules.RoundLimit)
        {
            End(Leader(), BoardEndReason.RoundLimit, events);
            return;
        }

        foreach (var piece in _pieces)
            piece.Effects.EndRound();
        Round++;
    }

    private void PayEffects(Piece piece, ICollection<BoardEvent> events)
    {
        Hurt(piece, BoardEffect.Poison, Math.Min(piece.Effects[BoardEffect.Poison], piece.Hp - 1), events);
        Hurt(piece, BoardEffect.Bleed, Math.Min(piece.Effects[BoardEffect.Bleed], piece.Hp), events);
        var fear = piece.Effects[BoardEffect.Suppress] + piece.Effects[BoardEffect.Demoralize];
        LoseNerve(piece, Math.Min(fear, piece.Nerve - Rules.NerveFloorOfFear), -1, events);
    }

    private void Hurt(Piece piece, BoardEffect effect, int damage, ICollection<BoardEvent> events)
    {
        if (damage <= 0 || !piece.OnBoard)
            return;

        var before = piece.LivingFigures;
        piece.Hp -= damage;
        events.Add(new EffectHurt(piece.Id, effect, damage, piece.Hp, piece.LivingFigures));
        if (piece.Hp <= 0)
            Fall(piece, -1, events);
        else
            LoseNerve(piece, (before - piece.LivingFigures) * Rules.FigureNerveLoss, -1, events);
    }

    private void Rally(ICollection<BoardEvent> events)
    {
        foreach (var piece in _pieces)
        {
            if (!piece.OnBoard || piece.Nerve >= piece.Stats.MaxNerve
                || !_pieces.Any(p => p.OnBoard && p.Side == piece.Side && p.Stats.RallyRadius > 0 && p.Hex.DistanceTo(piece.Hex) <= p.Stats.RallyRadius))
                continue;

            var gain = Math.Min(Rules.RallyNerve, piece.Stats.MaxNerve - piece.Nerve);
            piece.Nerve += gain;
            events.Add(new NerveChanged(piece.Id, gain, piece.Nerve));
        }
    }

    private void ScoreStones(ICollection<BoardEvent> events)
    {
        if (Round < Rules.FirstScoringRound || Stones.Count == 0)
            return;

        var held = new int[2];
        foreach (var stone in Stones)
            if (HolderOf(stone) is { } holder)
                held[(int)holder]++;
        _points[0] += held[0];
        _points[1] += held[1];
        events.Add(new StonesScored(held[0], held[1], _points[0], _points[1]));

        if (Math.Max(_points[0], _points[1]) >= Rules.PointsToWin && _points[0] != _points[1])
            End(_points[0] > _points[1] ? BoardSide.West : BoardSide.East, BoardEndReason.PointsReached, events);
    }

    private void EndIfNobodyIsLeft(ICollection<BoardEvent> events)
    {
        var west = On(BoardSide.West).Any();
        var east = On(BoardSide.East).Any();
        if (!IsOver && (!west || !east))
            End(west ? BoardSide.West : east ? BoardSide.East : null, BoardEndReason.NoSquadsLeft, events);
    }

    private void EndIfAnArmyBroke(ICollection<BoardEvent> events)
    {
        var west = IsBroken(BoardSide.West);
        var east = IsBroken(BoardSide.East);
        if (west != east)
            End(west ? BoardSide.East : BoardSide.West, BoardEndReason.ArmyBroken, events);
    }

    private bool IsBroken(BoardSide side) => Worth(side) * 100 <= _startWorth[(int)side] * Rules.ArmyBreakPercent;

    /// <summary>The side ahead on points, then on the worth of what it has left; null when both are equal.</summary>
    private BoardSide? Leader()
    {
        var byPoints = _points[0].CompareTo(_points[1]);
        var ahead = byPoints != 0 ? byPoints : Worth(BoardSide.West).CompareTo(Worth(BoardSide.East));
        return ahead == 0 ? null : ahead > 0 ? BoardSide.West : BoardSide.East;
    }

    /// <summary>The cost of a side's squads, each by the share of its hit points that is left.</summary>
    public int Worth(BoardSide side) => Worth(side, p => p.OnBoard, p => p.Hp);

    /// <summary>The worth as a panel shows it: <paramref name="onBoard"/> and <paramref name="hpOf"/> read the squads as the field has shown them.</summary>
    public int Worth(BoardSide side, Func<Piece, bool> onBoard, Func<Piece, int> hpOf)
    {
        var worth = 0;
        for (var i = 0; i < _pieces.Count; i++)
            if (_pieces[i] is var p && p.Side == side && onBoard(p))
                worth += p.Stats.Cost * hpOf(p) / p.Stats.MaxHp;
        return worth;
    }

    private void End(BoardSide? winner, BoardEndReason reason, ICollection<BoardEvent> events)
    {
        Result = new BoardResult(winner, reason);
        events.Add(new MatchEnded(Result));
    }
}
