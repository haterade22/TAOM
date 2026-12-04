using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;

namespace TAOM.Tests.Features.BoardIsSet;

/// <summary>One match played to its end by the AI on both sides, with what the pace tests read from it.</summary>
internal sealed class PlayedMatch
{
    private const int MostOrders = 2000;

    public BoardMatch Match { get; private init; } = null!;

    public List<BoardEvent> Events { get; } = new();

    public IReadOnlyList<PieceStats> West { get; private init; } = null!;

    public IReadOnlyList<PieceStats> East { get; private init; } = null!;

    public int FirstShotRound { get; private set; }

    public int FirstFootFightRound { get; private set; }

    public int FirstMountedFightRound { get; private set; }

    public int Orders { get; private set; }

    /// <summary>
    /// The worth each squad won less the worth it lost, by the squad's id. A blow counts the hit points it took. A squad that breaks loses what it had left, and the last squad that struck it wins
    /// that; bleed and poison count for the squad whose blow laid them. Without the breaks a charge that routs a squad won nothing for it, and the role prices undervalued the riders.
    /// </summary>
    public Dictionary<int, double> Worked { get; } = new();

    private readonly Dictionary<int, int> _lastStriker = new();
    private readonly Dictionary<(int Target, BoardEffect Effect), int> _effectSource = new();

    public static PlayedMatch Play(IReadOnlyList<PieceStats> west, IReadOnlyList<PieceStats> east, uint seed, BoardSide first = BoardSide.West,
        BoardAiLevel westLevel = BoardAiLevel.Captain, BoardAiLevel eastLevel = BoardAiLevel.Captain, BoardGrid? grid = null, bool westCalls = true, bool eastCalls = true,
        bool westSees = true, bool eastSees = true)
    {
        var rules = BoardRules.Default;
        var match = BoardSetup.Create(rules, west, east, grid ?? new BoardGrid(rules.BoardWidth, rules.BoardHeight, BoardScatter.Lay(rules, BoardSetup.Stones(rules), seed)), seed, first);
        var played = new PlayedMatch { Match = match, West = west, East = east };
        var minds = new[] { new BoardAi(westLevel, seed + 1, westCalls, westSees), new BoardAi(eastLevel, seed + 2, eastCalls, eastSees) };
        while (!match.IsOver && played.Orders < MostOrders)
            foreach (var command in minds[(int)match.ActiveSide].Next(match))
                played.Give(command);

        Assert.IsTrue(match.IsOver, $"the match with seed {seed} has no end after {played.Orders} orders");
        return played;
    }

    private void Give(in BoardCommand command)
    {
        // A parting strike can fell the squad between its move and its attack, and then the rest of the plan falls away.
        if (Match.IsOver || (command.PieceId >= 0 && !Match.Find(command.PieceId)!.OnBoard))
            return;

        var round = Match.Round;
        var from = Events.Count;
        Assert.AreEqual(BoardRefusal.None, Match.Apply(command, Events), $"the AI gave an order the rules refuse: {command}");
        Orders++;
        foreach (var happened in Events.Skip(from))
            switch (happened)
            {
                case StrikeRolled strike:
                    Note(strike, round);
                    break;
                case EffectGained gained when _lastStriker.TryGetValue(gained.PieceId, out var source):
                    _effectSource[(gained.PieceId, gained.Effect)] = source;
                    break;
                case EffectHurt hurt:
                    Credit(_effectSource.TryGetValue((hurt.PieceId, hurt.Effect), out var layer) ? layer : -1, hurt.PieceId, hurt.Damage);
                    break;
                case SquadBroke broke:
                    Credit(_lastStriker.TryGetValue(broke.PieceId, out var last) ? last : -1, broke.PieceId, Math.Max(0, Match.Find(broke.PieceId)!.Hp));
                    break;
            }
    }

    private void Credit(int winnerId, int loserId, int hp)
    {
        var loser = Match.Find(loserId)!;
        var worth = (double)loser.Stats.Cost * hp / loser.Stats.MaxHp;
        if (winnerId >= 0)
            Worked[winnerId] = (Worked.TryGetValue(winnerId, out var won) ? won : 0) + worth;
        Worked[loserId] = (Worked.TryGetValue(loserId, out var lost) ? lost : 0) - worth;
    }

    private void Note(StrikeRolled strike, int round)
    {
        var attacker = Match.Find(strike.AttackerId)!;
        var target = Match.Find(strike.TargetId)!;
        _lastStriker[target.Id] = attacker.Id;
        Credit(attacker.Id, target.Id, strike.Damage);
        if (strike.Missile)
            FirstShotRound = FirstShotRound == 0 ? round : FirstShotRound;
        else if (attacker.Stats.Mounted || target.Stats.Mounted)
            FirstMountedFightRound = FirstMountedFightRound == 0 ? round : FirstMountedFightRound;
        else
            FirstFootFightRound = FirstFootFightRound == 0 ? round : FirstFootFightRound;
    }
}
