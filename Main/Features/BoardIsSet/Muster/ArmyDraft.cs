using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Features.BoardIsSet.Muster;

/// <summary>
/// Picks an army for a side that does not pick its own: the AI's, and the player's until he has changed it. It wants a front, some shooters and a fast arm, spends
/// the budget as far as it goes and takes no troop more often than the rules allow.
/// </summary>
internal sealed class ArmyDraft
{
    private const int NearBest = 4;

    private readonly MusterRules _rules;
    private readonly int _squads;

    public ArmyDraft(MusterRules rules, int squads)
    {
        _rules = rules;
        _squads = squads;
    }

    public int CostOf(IEnumerable<PieceStats> army) => army.Sum(s => s.Cost);

    public bool CanAdd(IReadOnlyCollection<PieceStats> army, PieceStats next) =>
        army.Count < _squads && CostOf(army) + next.Cost <= _rules.Budget && army.Count(s => s.TroopId == next.TroopId) < _rules.MaxOfOneTroop;

    /// <summary>Whether a squad of the army may give way to another: the budget holds and no troop comes too often.</summary>
    public bool CanExchange(IReadOnlyCollection<PieceStats> army, PieceStats old, PieceStats next) =>
        next.TroopId != old.TroopId && CostOf(army) - old.Cost + next.Cost <= _rules.Budget && army.Count(s => s.TroopId == next.TroopId) < _rules.MaxOfOneTroop;

    public int Budget => _rules.Budget;

    /// <summary>An army from the roster; fewer squads only when the roster or the budget gives no more.</summary>
    public IReadOnlyList<PieceStats> Draw(IReadOnlyList<PieceStats> roster, BoardDice dice)
    {
        var army = new List<PieceStats>();
        for (var slot = 0; slot < _squads; slot++)
        {
            var left = _squads - slot;
            var share = (_rules.Budget - CostOf(army)) / left;
            var options = roster.Where(s => CanAdd(army, s)).ToList();
            if (options.Count == 0)
                break;

            var roomy = options.Where(s => LeavesRoom(army, s, roster, left - 1)).ToList();
            options = roomy.Count > 0 ? roomy : options;

            var fitting = options.Where(s => ArmOf(s) == WantedArm(slot)).ToList();
            var nearest = (fitting.Count > 0 ? fitting : options).OrderBy(s => Math.Abs(s.Cost - share)).ThenBy(s => s.TroopId, StringComparer.Ordinal).Take(NearBest).ToList();
            army.Add(nearest[dice.Roll(nearest.Count) - 1]);
        }

        return army;
    }

    private bool LeavesRoom(List<PieceStats> army, PieceStats next, IReadOnlyList<PieceStats> roster, int slotsAfter)
    {
        int Taken(PieceStats s) => army.Count(a => a.TroopId == s.TroopId) + (s.TroopId == next.TroopId ? 1 : 0);
        var rest = roster.SelectMany(s => Enumerable.Repeat(s.Cost, Math.Max(0, _rules.MaxOfOneTroop - Taken(s)))).OrderBy(cost => cost).Take(slotsAfter);
        return CostOf(army) + next.Cost + rest.Sum() <= _rules.Budget;
    }

    private static Arm WantedArm(int slot) => slot switch
    {
        0 or 1 => Arm.Front,
        2 => Arm.Shooter,
        3 => Arm.Fast,
        4 => Arm.Striker,
        _ => Arm.Shooter,
    };

    private static Arm ArmOf(PieceStats stats)
    {
        if (stats.Missile != null)
            return Arm.Shooter;
        if (stats.Mounted)
            return Arm.Fast;
        return stats.ChargePercent > 0 || stats.DicePerFigure > 1 ? Arm.Striker : Arm.Front;
    }

    private enum Arm
    {
        Front,
        Shooter,
        Fast,
        Striker,
    }
}
