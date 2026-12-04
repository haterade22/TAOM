using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Features.BoardIsSet.Muster;

/// <summary>Lays out a match: the stones, the ground and the first places of two armies.</summary>
internal static class BoardSetup
{
    /// <summary>The three stones on the line half-way between the sides: one in the middle and one near each long edge.</summary>
    public static IReadOnlyList<Hex> Stones(BoardRules rules)
    {
        var middle = rules.BoardHeight / 2;
        var apart = Math.Max(1, rules.BoardHeight / 3);
        return new[] { middle - apart, middle, middle + apart }.Select(row => new Hex(MiddleColumn(rules, row), row)).ToList();
    }

    /// <summary>The columns a side may deploy in.</summary>
    public static bool IsDeployHex(BoardRules rules, BoardSide side, Hex hex) =>
        hex.Row >= 0 && hex.Row < rules.BoardHeight
        && (side == BoardSide.West ? hex.Column >= 0 && hex.Column < rules.DeployColumns
            : hex.Column < rules.BoardWidth && hex.Column >= rules.BoardWidth - rules.DeployColumns);

    /// <summary>The number of deploy hexes of a side that are not blocked.</summary>
    internal static int FreeDeployHexes(BoardRules rules, BoardSide side, BoardGrid grid) => OpenDeployHexes(rules, side, grid).Count();

    private static IEnumerable<Hex> OpenDeployHexes(BoardRules rules, BoardSide side, BoardGrid grid) =>
        from row in Enumerable.Range(0, rules.BoardHeight)
        from column in Enumerable.Range(0, rules.BoardWidth)
        let hex = new Hex(column, row)
        where IsDeployHex(rules, side, hex) && !grid.IsBlocked(hex)
        select hex;

    /// <summary>The first places of an army: those who fight hand to hand in front, shooters behind, spread evenly over the rows.</summary>
    public static IReadOnlyList<Hex> Places(BoardRules rules, BoardSide side, IReadOnlyList<PieceStats> army, BoardGrid grid)
    {
        var places = new Hex[army.Count];
        var taken = new HashSet<Hex>();
        foreach (var behind in new[] { false, true })
        {
            var line = Enumerable.Range(0, army.Count).Where(i => army[i].Missile != null == behind).ToList();
            var fast = line.Where(i => army[i].Mounted).ToList();
            var wing = (fast.Count + 1) / 2;
            line = fast.Take(wing).Concat(line.Where(i => !army[i].Mounted)).Concat(fast.Skip(wing)).ToList();
            for (var n = 0; n < line.Count; n++)
            {
                var row = (2 * n + 1) * rules.BoardHeight / (2 * line.Count);
                places[line[n]] = FreeNear(rules, side, new Hex(ColumnOf(rules, side, behind), row), grid, taken);
            }
        }

        return places;
    }

    public static BoardMatch Create(BoardRules rules, IReadOnlyList<PieceStats> west, IReadOnlyList<PieceStats> east, BoardGrid grid, uint seed, BoardSide first)
    {
        var pieces = new List<Piece>();
        foreach (var (side, army) in new[] { (BoardSide.West, west), (BoardSide.East, east) })
        {
            var places = Places(rules, side, army, grid);
            for (var i = 0; i < army.Count; i++)
                pieces.Add(new Piece(pieces.Count, side, army[i], places[i]));
        }

        return new BoardMatch(grid, Stones(rules), pieces, rules, seed, first);
    }

    private static int MiddleColumn(BoardRules rules, int row) => (row & 1) == 0 ? rules.BoardWidth / 2 : (rules.BoardWidth - 1) / 2;

    private static int ColumnOf(BoardRules rules, BoardSide side, bool behind)
    {
        var fromEdge = behind ? 0 : rules.DeployColumns - 1;
        return side == BoardSide.West ? fromEdge : rules.BoardWidth - 1 - fromEdge;
    }

    private static Hex FreeNear(BoardRules rules, BoardSide side, Hex wanted, BoardGrid grid, HashSet<Hex> taken)
    {
        var free = from hex in OpenDeployHexes(rules, side, grid)
                   where !taken.Contains(hex)
                   orderby hex.DistanceTo(wanted), Math.Abs(hex.Column - wanted.Column), hex.Row
                   select hex;
        var place = free.First();
        taken.Add(place);
        return place;
    }
}
