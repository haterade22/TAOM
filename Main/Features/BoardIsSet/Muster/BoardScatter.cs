using System.Collections.Generic;
using System.Linq;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Features.BoardIsSet.Muster;

/// <summary>
/// Lays the ground of a match: rocks, which stop the way and the sight, and then single hexes of the five kinds, dealt like cards. The seed says where, so each match has its own ground and two machines have the
/// same. What lies in one half lies turned about in the other, so neither side has the better ground.
/// </summary>
internal static class BoardScatter
{
    private const int HexesInARock = 2;
    private const int ClearColumns = 3;
    private const int MostTries = 400;
    private const uint Salt = 0x5CA77E12;

    /// <summary>The pairs of hexes that are dealt: 10 hexes of each of the first four kinds and 8 of barren ground. With fewer the ground decides less (decision d-20261204155350-447f).</summary>
    private const int Pairs = 24;

    private static readonly HexKind[] Kinds = { HexKind.Wood, HexKind.Stony, HexKind.Grass, HexKind.Marsh, HexKind.Barren };

    /// <summary>The special hexes of the match: what the scene itself blocks, and what is laid on it.</summary>
    public static IReadOnlyDictionary<Hex, HexKind> Lay(BoardRules rules, IReadOnlyList<Hex> stones, uint seed, IReadOnlyDictionary<Hex, HexKind>? ground = null)
    {
        var laid = new Dictionary<Hex, HexKind>();
        if (ground != null)
            foreach (var pair in ground)
            {
                laid[pair.Key] = pair.Value;
                var twin = Opposite(rules, pair.Key);
                if (twin.Column >= 0 && twin.Column < rules.BoardWidth && !ground.ContainsKey(twin) && !stones.Contains(twin))
                    laid[twin] = pair.Value;
            }

        var dice = new BoardDice(seed ^ Salt);
        PutRocks(rules, stones, laid, dice);
        Deal(rules, stones, laid, dice);
        return laid;
    }

    /// <summary>The same place seen from the other end of the board; a hex off the board when the rows have no twin there.</summary>
    internal static Hex Opposite(BoardRules rules, Hex hex) => new(rules.BoardWidth - 1 - hex.Column - (hex.Row & 1), rules.BoardHeight - 1 - hex.Row);

    /// <summary>How many hexes can be walked to from one, itself counted.</summary>
    internal static int Connected(BoardGrid grid, Hex from)
    {
        var seen = new HashSet<Hex> { from };
        var next = new Queue<Hex>();
        next.Enqueue(from);
        while (next.Count > 0)
        {
            var at = next.Dequeue();
            for (var i = 0; i < Hex.Directions; i++)
                if (at.Neighbour(i) is var beside && !grid.IsBlocked(beside) && seen.Add(beside))
                    next.Enqueue(beside);
        }

        return seen.Count;
    }

    private static void Deal(BoardRules rules, IReadOnlyList<Hex> stones, Dictionary<Hex, HexKind> laid, BoardDice dice)
    {
        var free = new List<Hex>();
        for (var row = 0; row < rules.BoardHeight; row++)
            for (var column = ClearColumns; column < rules.BoardWidth - ClearColumns; column++)
            {
                var hex = new Hex(column, row);
                var twin = Opposite(rules, hex);
                if (Place(rules, hex) < Place(rules, twin) && IsFree(rules, stones, laid, hex, 1) && IsFree(rules, stones, laid, twin, 1))
                    free.Add(hex);
            }

        for (var i = 0; i < Pairs && free.Count > 0; i++)
        {
            var drawn = dice.Roll(free.Count) - 1;
            laid[free[drawn]] = laid[Opposite(rules, free[drawn])] = Kinds[i % Kinds.Length];
            free.RemoveAt(drawn);
        }
    }

    private static int Place(BoardRules rules, Hex hex) => hex.Row * rules.BoardWidth + hex.Column;

    private static void PutRocks(BoardRules rules, IReadOnlyList<Hex> stones, Dictionary<Hex, HexKind> laid, BoardDice dice)
    {
        for (var tries = 0; tries < MostTries; tries++)
        {
            var rocks = Rocks(rules, stones, laid, dice);
            if (rocks == null)
                continue;

            foreach (var hex in rocks)
                laid[hex] = HexKind.Blocked;
            if (IsWhole(rules, laid))
                return;

            foreach (var hex in rocks)
                laid.Remove(hex);
        }
    }

    /// <summary>Two hexes that touch each other, and their twins at the other end; null when the dice ran into something.</summary>
    private static HashSet<Hex>? Rocks(BoardRules rules, IReadOnlyList<Hex> stones, Dictionary<Hex, HexKind> laid, BoardDice dice)
    {
        var hex = new Hex(ClearColumns - 1 + dice.Roll(rules.BoardWidth - 2 * ClearColumns), dice.Roll(rules.BoardHeight) - 1);
        var rocks = new HashSet<Hex>();
        for (var i = 0; i < HexesInARock; i++)
        {
            var twin = Opposite(rules, hex);
            if (hex == twin || !IsFree(rules, stones, laid, hex, 2) || !IsFree(rules, stones, laid, twin, 2) || !rocks.Add(hex) || !rocks.Add(twin))
                return null;

            hex = hex.Neighbour(dice.Roll(Hex.Directions) - 1);
        }

        return rocks;
    }

    private static bool IsFree(BoardRules rules, IReadOnlyList<Hex> stones, Dictionary<Hex, HexKind> laid, Hex hex, int fromStones) =>
        hex.Column >= ClearColumns && hex.Column < rules.BoardWidth - ClearColumns && hex.Row >= 0 && hex.Row < rules.BoardHeight && !laid.ContainsKey(hex)
        && stones.All(s => s.DistanceTo(hex) >= fromStones);

    private static bool IsWhole(BoardRules rules, Dictionary<Hex, HexKind> laid)
    {
        var grid = new BoardGrid(rules.BoardWidth, rules.BoardHeight, laid);
        var open = Enumerable.Range(0, grid.Count).Select(grid.HexAt).Where(h => !grid.IsBlocked(h)).ToList();
        return Connected(grid, open[0]) == open.Count;
    }
}
