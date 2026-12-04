using System;
using System.Collections.Generic;
using System.Linq;

namespace TAOM.Features.BoardIsSet.Domain;

internal enum BoardAiLevel
{
    /// <summary>Sees what it can hit and little of what can hit it.</summary>
    Squire,
    Captain,
}

/// <summary>
/// Plays one side. It looks at every order each of its squads can give now (every hex it can reach, and from there every attack or a guard), prices it in the cost
/// points the orders win and lose, and gives the best one. It counts the odds and never looks at the dice of the match.
/// </summary>
internal sealed class BoardAi
{
    private const double KillBonus = 0.35;
    private const double DangerWeight = 0.25;
    private const double StoneValue = 16.0;
    private const double ApproachValue = 5.0;
    private const double CrowdedShooter = 18.0;
    private const double CallPrice = 3.0;
    private const double VolleyFollowUp = 0.12;
    private const double VolleyAlone = 0.04;
    private const double ShoveOffStone = 12.0;
    private const double ShovePlain = 4.0;

    /// <summary>What a point of good ground is worth before anyone strikes; at 2 the AI sits on it and loses (the terrain debate of 2026-12-03).</summary>
    private const double FootingPoint = 0.75;

    private readonly BoardAiLevel _level;
    private readonly BoardDice _whim;
    private readonly bool _calls;
    private readonly bool _seesGround;
    private BoardGrid? _seen;

    public BoardAi(BoardAiLevel level, uint seed, bool calls = true, bool seesGround = true)
    {
        _level = level;
        _whim = new BoardDice(seed);
        _calls = calls;
        _seesGround = seesGround;
    }

    /// <summary>The next orders of the active side: a move and what follows it, or the end of the turn when every squad is done.</summary>
    public IReadOnlyList<BoardCommand> Next(BoardMatch match)
    {
        var side = match.ActiveSide;
        var enemies = match.On(side.Other()).ToList();
        if (match.IsOver || enemies.Count == 0)
            return new[] { BoardCommand.EndTurn(side) };

        _seen ??= _seesGround ? match.Grid : match.Grid.Bare();
        var threats = enemies.Select(e => new Threat(match, _seen, e)).ToList();
        foreach (var piece in match.On(side).Where(p => p.SkirmishSteps > 0))
            if (BestRetreat(match, piece, enemies, threats) is { } retreat)
                return new[] { BoardCommand.Move(side, piece.Id, retreat) };

        var active = match.On(side).Where(p => !p.Done && match.ActionsLeft(p) > 0).ToList();
        var activeMoves = active.ToDictionary(p => p.Id, match.MovesOf);
        var watchWounds = new Dictionary<(int Watcher, int Enemy, int Bonus, int Defence), double>();
        Order? best = null;
        foreach (var piece in active)
            foreach (var order in OrdersOf(match, piece, activeMoves[piece.Id], activeMoves, enemies, threats, watchWounds))
                if (best == null || order.Value > best.Value)
                    best = order;

        return best?.Commands(side) ?? new[] { BoardCommand.EndTurn(side) };
    }

    private IEnumerable<Order> OrdersOf(
        BoardMatch match,
        Piece piece,
        MoveMap moves,
        Dictionary<int, MoveMap> activeMoves,
        List<Piece> enemies,
        List<Threat> threats,
        Dictionary<(int Watcher, int Enemy, int Bonus, int Defence), double> watchWounds)
    {
        var partings = Partings(match, piece, enemies);
        foreach (var hex in moves.Ends)
        {
            var actions = match.ActionsAfter(piece, moves.CostTo(hex));
            var danger = Danger(match, piece, hex, threats);
            var ground = GroundValue(match, piece, hex, enemies) + FootingPoint * piece.Stats.On(_seen.KindAt(hex)).WorthTo(piece.Stats) - danger - PartingCost(piece, hex, moves, partings);
            var splitGuard = piece.CanBeSlowed && piece.BeganStaggered && actions == 1 && hex != piece.Hex;
            if (actions > 0)
            {
                var plain = ground + Whim();
                yield return new Order(piece, hex, null, -1, false, splitGuard, plain);
                if (_calls && match.CanCall(piece, BoardCommandKind.Guard))
                {
                    var watch = WatchValue(match, piece, hex, threats, watchWounds, out var facing);
                    yield return new Order(piece, hex, null, facing, true, splitGuard, plain + watch - CallPrice);
                }
            }

            double? skirmishSaving = null;
            foreach (var enemy in enemies)
            {
                if (match.CanStrike(piece, enemy, hex, actions) != BoardRefusal.None)
                    continue;

                var (attack, odds, weapon) = AttackValue(match, piece, enemy, hex, actions);
                var missile = weapon == piece.Stats.Missile;
                var splitAttack = piece.CanBeSlowed && hex != piece.Hex && (piece.BeganStaggered ? actions == 1 : weapon.MinActions > 1 && actions == weapon.MinActions);
                var plain = ground + attack + Whim();
                yield return new Order(piece, hex, enemy, -1, false, splitAttack, plain);
                if (_calls && match.CanCall(piece, BoardCommandKind.Attack, missile))
                {
                    var bonus = AttackCallValue(match, piece, enemy, hex, danger, odds, threats, activeMoves, ref skirmishSaving);
                    yield return new Order(piece, hex, enemy, -1, true, splitAttack, plain + bonus - CallPrice);
                }
            }
        }
    }

    private (double Value, StrikeOdds Odds, PieceWeapon Weapon) AttackValue(BoardMatch match, Piece piece, Piece enemy, Hex from, int actions)
    {
        var terms = TermsOf(match, piece, enemy, from, StrikeKind.Attack);
        var weapon = BlowReckoner.WeaponAt(piece.Stats, from.DistanceTo(enemy.Hex))!;
        var strikes = weapon.StrikesWith(actions);
        var odds = StrikeOdds.Of(terms, piece.AttackDice * strikes, enemy.Hp);
        var worth = enemy.Stats.Cost;
        var value = worth * odds.AverageWound / enemy.Stats.MaxHp + worth * KillBonus * odds.KillChance;
        if (terms.Missile || terms.Flank || !BoardMatch.WouldAnswer(enemy, from))
            return (value, odds, weapon);

        var spears = enemy.Stats.SetsSpear && (terms.Charged || piece.Stats.Mounted || piece.Stats.Beast);
        if (terms.Charged && !spears)
            return (value, odds, weapon);

        var answer = StrikeOdds.Of(TermsOf(match, enemy, piece.At(from), enemy.Hex, spears ? StrikeKind.SetSpear : StrikeKind.StrikeBack),
            enemy.AttackDice * Math.Min(strikes, enemy.StrikeBacks), piece.Hp);
        return (value - PriceOf(piece, answer.AverageWound), odds, weapon);
    }

    private double AttackCallValue(
        BoardMatch match,
        Piece piece,
        Piece enemy,
        Hex from,
        double dangerAtFrom,
        StrikeOdds odds,
        List<Threat> threats,
        Dictionary<int, MoveMap> activeMoves,
        ref double? skirmishSaving) => piece.Stats.Call switch
    {
        RoleCall.Volley => VolleyValue(match, piece, enemy, odds, activeMoves),
        RoleCall.Shove => ShoveValue(match, piece, enemy, from, odds),
        RoleCall.Skirmish => skirmishSaving ??= SkirmishValue(match, piece, from, dangerAtFrom, threats),
        _ => 0,
    };

    private double WatchValue(
        BoardMatch match,
        Piece piece,
        Hex hex,
        List<Threat> threats,
        Dictionary<(int Watcher, int Enemy, int Bonus, int Defence), double> watchWounds,
        out int bestFacing)
    {
        bestFacing = 0;
        var bestWorth = 0.0;
        Piece? bestEnemy = null;
        for (var facing = 0; facing < Hex.Directions; facing++)
        {
            var worth = 0.0;
            Piece? mostCostly = null;
            foreach (var threat in threats)
            {
                if (!CanReachFront(hex, facing, threat))
                    continue;

                worth += PriceOf(threat.Enemy, threat.Enemy.Hp);
                if (mostCostly == null || threat.Enemy.Stats.Cost > mostCostly.Stats.Cost)
                    mostCostly = threat.Enemy;
            }

            if (worth <= bestWorth)
                continue;

            bestWorth = worth;
            bestFacing = facing;
            bestEnemy = mostCostly;
        }

        if (bestEnemy == null)
            return 0;

        var front = hex.Neighbour(bestFacing);
        var terms = TermsOf(match, piece, bestEnemy.At(front), hex, StrikeKind.Watch);
        var key = (piece.Id, bestEnemy.Id, terms.Bonus, terms.Defence);
        if (!watchWounds.TryGetValue(key, out var wound))
            watchWounds[key] = wound = StrikeOdds.Of(terms, piece.AttackDice, bestEnemy.Hp).AverageWound;

        return 0.5 * PriceOf(bestEnemy, wound);
    }

    private static bool CanReachFront(Hex hex, int facing, Threat threat) =>
        threat.CanWalkTo(hex.Neighbour(facing))
        || threat.CanWalkTo(hex.Neighbour(facing + 1))
        || threat.CanWalkTo(hex.Neighbour(facing + Hex.Directions - 1));

    private static double VolleyValue(BoardMatch match, Piece piece, Piece enemy, StrikeOdds odds, Dictionary<int, MoveMap> activeMoves)
    {
        var followUp = false;
        foreach (var entry in activeMoves)
        {
            if (entry.Key == piece.Id)
                continue;

            var friend = match.Find(entry.Key)!;
            if (friend.Stats.Missile != null)
                continue;

            var moves = entry.Value;
            for (var direction = 0; direction < Hex.Directions; direction++)
            {
                var beside = enemy.Hex.Neighbour(direction);
                if (moves.CanEndAt(beside) && match.CanStrike(friend, enemy, beside, match.ActionsAfter(friend, moves.CostTo(beside))) == BoardRefusal.None)
                {
                    followUp = true;
                    break;
                }
            }

            if (followUp)
                break;
        }

        return ChanceOfAtLeast(odds.HitChance, odds.Dice, match.Rules.VolleyHits) * enemy.Stats.Cost * (followUp ? VolleyFollowUp : VolleyAlone);
    }

    private static double ShoveValue(BoardMatch match, Piece piece, Piece enemy, Hex from, StrikeOdds odds)
    {
        if (enemy.Stats.DicePerFigure > 1 && piece.Stats.DicePerFigure <= 1)
            return 0;

        var to = enemy.Hex.Neighbour(from.DirectionTo(enemy.Hex));
        var blocked = match.Grid.IsBlocked(to) || match.Pieces.Any(p => p.OnBoard && p.Id != piece.Id && p.Hex == to);
        if (blocked && enemy.Staggered)
            return 0;

        var offStone = !blocked && match.Stones.Any(s => enemy.Hex.DistanceTo(s) <= 1) && match.Stones.All(s => to.DistanceTo(s) > 1);
        return ChanceOfAtLeast(odds.HitChance, odds.Dice, 1) * (offStone ? ShoveOffStone : ShovePlain);
    }

    private double SkirmishValue(BoardMatch match, Piece piece, Hex from, double dangerAtFrom, List<Threat> threats)
    {
        if (dangerAtFrom <= 0)
            return 0;

        var steps = Math.Min(match.Rules.SkirmishSteps, (piece.Move + 1) / 2);
        var retreat = MoveMap.For(match.Grid, match.Pieces, piece.At(from), steps);
        var leastDanger = dangerAtFrom;
        foreach (var hex in retreat.Ends)
        {
            if (hex == from)
                continue;

            var danger = Danger(match, piece, hex, threats);
            if (danger < leastDanger)
                leastDanger = danger;
        }

        return dangerAtFrom - leastDanger;
    }

    private Hex? BestRetreat(BoardMatch match, Piece piece, List<Piece> enemies, List<Threat> threats)
    {
        var moves = match.MovesOf(piece);
        var best = GroundValue(match, piece, piece.Hex, enemies) - Danger(match, piece, piece.Hex, threats);
        Hex? destination = null;
        foreach (var hex in moves.Ends)
        {
            if (hex == piece.Hex)
                continue;

            var score = GroundValue(match, piece, hex, enemies) - Danger(match, piece, hex, threats);
            if (score <= best)
                continue;

            best = score;
            destination = hex;
        }

        return destination;
    }

    private static double ChanceOfAtLeast(double hitChance, int dice, int needed)
    {
        if (needed <= 0)
            return 1.0;
        if (dice < needed || hitChance <= 0.0)
            return 0.0;
        if (hitChance >= 1.0)
            return 1.0;

        var miss = 1.0 - hitChance;
        var term = Math.Pow(miss, dice);
        var under = term;
        for (var k = 1; k < needed; k++)
        {
            term *= hitChance / miss * (dice - k + 1) / k;
            under += term;
        }

        return Math.Max(0.0, Math.Min(1.0, 1.0 - under));
    }

    private static double GroundValue(BoardMatch match, Piece piece, Hex hex, List<Piece> enemies)
    {
        var value = 0.0;
        foreach (var stone in match.Stones)
        {
            var mine = hex.DistanceTo(stone) <= 1 || match.On(piece.Side).Any(p => p.Id != piece.Id && p.Hex.DistanceTo(stone) <= 1);
            var theirs = enemies.Any(e => e.Hex.DistanceTo(stone) <= 1);
            value += mine == theirs ? 0 : mine ? StoneValue : -StoneValue;
        }

        var nearestEnemy = enemies.Min(e => e.Hex.DistanceTo(hex));
        var nearestStone = match.Stones.Count == 0 ? nearestEnemy : match.Stones.Min(s => s.DistanceTo(hex));
        if (piece.Stats.Missile == null)
            return value - ApproachValue * Math.Min(nearestEnemy, nearestStone + 1);

        var tooFar = Math.Max(0, nearestEnemy - piece.Stats.Missile.Range);
        return value - ApproachValue * tooFar - (nearestEnemy <= 1 ? CrowdedShooter : 0);
    }

    private double Danger(BoardMatch match, Piece piece, Hex hex, List<Threat> threats)
    {
        if (_level == BoardAiLevel.Squire)
            return 0;

        var wound = 0.0;
        foreach (var threat in threats)
            if (threat.Reaches(hex))
                wound += threat.WoundOn(match, piece, hex);
        return DangerWeight * PriceOf(piece, Math.Min(piece.Hp, wound));
    }

    /// <summary>The wound each enemy that holds its ground gives the piece as it walks away. It does not depend on where the walk ends, so it is counted once a piece, in the order of the enemies.</summary>
    private List<(Hex At, double Wound)> Partings(BoardMatch match, Piece piece, List<Piece> enemies)
    {
        var partings = new List<(Hex At, double Wound)>();
        if (piece.Stats.SlipsAway)
            return partings;

        foreach (var enemy in enemies)
            if (MoveMap.HoldsGround(enemy) && BoardMatch.WouldAnswer(enemy, piece.Hex))
                partings.Add((enemy.Hex, StrikeOdds.Of(TermsOf(match, enemy, piece, enemy.Hex, StrikeKind.Parting), enemy.AttackDice, piece.Hp).AverageWound));
        return partings;
    }

    /// <summary>The price of the parting blows of the enemies the first step leaves; the walk beside an enemy gives it none.</summary>
    internal static double PartingCost(Piece piece, Hex hex, MoveMap moves, List<(Hex At, double Wound)> partings)
    {
        if (hex == piece.Hex || partings.Count == 0)
            return 0;

        var firstStep = moves.PathTo(hex)[1];
        var wound = 0.0;
        foreach (var (at, parting) in partings)
            if (!firstStep.IsBeside(at))
                wound += parting;
        return PriceOf(piece, Math.Min(piece.Hp, wound));
    }

    private BlowTerms TermsOf(BoardMatch match, Piece attacker, Piece target, Hex from, StrikeKind kind) =>
        BlowReckoner.Terms(match.Rules, _seen!, match.Pieces, attacker, target, from, kind);

    private static double PriceOf(Piece piece, double wound) => piece.Stats.Cost * wound / piece.Stats.MaxHp;

    private double Whim() => _level == BoardAiLevel.Squire ? _whim.Roll(20) : 0;

    private sealed class Order
    {
        private readonly Piece _piece;
        private readonly Hex _hex;
        private readonly Piece? _target;
        private readonly int _facing;
        private readonly bool _call;
        private readonly bool _splitMove;

        public Order(Piece piece, Hex hex, Piece? target, int facing, bool call, bool splitMove, double value)
        {
            _piece = piece;
            _hex = hex;
            _target = target;
            _facing = facing;
            _call = call;
            _splitMove = splitMove;
            Value = value;
        }

        public double Value { get; }

        public IReadOnlyList<BoardCommand> Commands(BoardSide side)
        {
            if (_splitMove)
                return new[] { BoardCommand.Move(side, _piece.Id, _hex) };

            var last = _target == null ? BoardCommand.Guard(side, _piece.Id, _facing, _call) : BoardCommand.Attack(side, _piece.Id, _target.Id, _call);
            return _hex == _piece.Hex ? new[] { last } : new[] { BoardCommand.Move(side, _piece.Id, _hex), last };
        }
    }

    /// <summary>Where one enemy squad can strike in its next turn, and what a plain strike of its own takes.</summary>
    private sealed class Threat
    {
        private readonly Piece _enemy;
        private readonly BoardGrid _grid;
        private readonly BoardGrid _seen;
        private readonly MoveMap _moves;
        private readonly HexKind?[] _footing;
        private readonly Dictionary<(int Piece, int Distance, int Bonus, int Defence), double> _wounds = new();

        public Threat(BoardMatch match, BoardGrid seen, Piece enemy)
        {
            _seen = seen;
            _enemy = enemy;
            _grid = match.Grid;
            _footing = new HexKind?[_grid.Count];
            var range = enemy.Stats.Missile?.Range ?? 1;
            _moves = match.ThreatOf(enemy);
            foreach (var end in _moves.Ends)
            {
                var kind = seen.KindAt(end);
                for (var i = 0; i < _footing.Length; i++)
                    if ((_footing[i] is not { } best || AttackFrom(kind) > AttackFrom(best)) && _grid.HexAt(i).DistanceTo(end) <= range)
                        _footing[i] = kind;
            }
        }

        public Piece Enemy => _enemy;

        public bool Reaches(Hex hex) => _footing[_grid.IndexOf(hex)] != null;

        public bool CanWalkTo(Hex hex) => hex != _enemy.Hex && _moves.CanEndAt(hex);

        public double WoundOn(BoardMatch match, Piece piece, Hex hex)
        {
            var distance = _enemy.Stats.Missile is { } missile ? Math.Max(2, Math.Min(missile.Range, _enemy.Hex.DistanceTo(hex))) : 1;
            var terms = BlowReckoner.Terms(match.Rules, _seen, match.Pieces, _enemy, piece.At(hex), new Hex(hex.Column + distance, hex.Row), StrikeKind.Parting, _footing[_grid.IndexOf(hex)] ?? HexKind.Open);
            var key = (piece.Id, distance, terms.Bonus, terms.Defence);
            if (!_wounds.TryGetValue(key, out var wound))
                _wounds[key] = wound = StrikeOdds.Of(terms, _enemy.AttackDice, piece.Hp).AverageWound;
            return wound;
        }

        /// <summary>What a kind of ground gives to a blow from it; the enemy strikes from the best that it can walk to.</summary>
        private int AttackFrom(HexKind kind) => _enemy.Stats.Missile != null ? _enemy.Stats.On(kind).MissileAttack : _enemy.Stats.On(kind).MeleeAttack;
    }
}
