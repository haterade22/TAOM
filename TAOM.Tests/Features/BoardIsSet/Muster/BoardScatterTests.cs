using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;

namespace TAOM.Tests.Features.BoardIsSet.Muster;

/// <summary>The ground of a board: the same for both sides, never in the way of the first places or the stones, no hex cut off, and each tile a draw of its own.</summary>
[TestClass]
public class BoardScatterTests
{
    private static readonly BoardRules Rules = BoardRules.Default;
    private static readonly IReadOnlyList<Hex> Stones = BoardSetup.Stones(Rules);

    [TestMethod]
    public void Lay_TheSameSeed_GivesTheSameGround()
    {
        CollectionAssert.AreEquivalent(Lay(7).ToList(), Lay(7).ToList());
        CollectionAssert.AreNotEquivalent(Lay(7).ToList(), Lay(8).ToList());
    }

    [TestMethod]
    public void Lay_AnySeed_GivesEachKindItsShare()
    {
        foreach (var seed in Seeds())
        {
            var laid = Lay(seed);
            int Count(HexKind kind) => laid.Values.Count(k => k == kind);
            Assert.AreEqual("10 10 10 10 8 4", $"{Count(HexKind.Wood)} {Count(HexKind.Stony)} {Count(HexKind.Grass)} {Count(HexKind.Marsh)} {Count(HexKind.Barren)} {Count(HexKind.Blocked)}", $"seed {seed}");
        }
    }

    /// <summary>The maintainer's word: random for each tile. Over many matches each free hex of the middle has each kind, and most special hexes have another kind beside them.</summary>
    [TestMethod]
    public void Lay_ManySeeds_GivesEveryFreeHexEveryKind()
    {
        var seen = Enumerable.Range(1, 2000).SelectMany(i => Lay((uint)i)).GroupBy(p => p.Key).ToDictionary(g => g.Key, g => g.Select(p => p.Value).Distinct().Count(k => k != HexKind.Blocked));

        var free = Enumerable.Range(3, Rules.BoardWidth - 6).SelectMany(c => Enumerable.Range(0, Rules.BoardHeight).Select(r => new Hex(c, r)))
            .Where(h => !Stones.Contains(h) && !Stones.Contains(BoardScatter.Opposite(Rules, h)) && BoardScatter.Opposite(Rules, h) is var t && t != h && t.Column >= 3 && t.Column < Rules.BoardWidth - 3).ToList();

        Assert.IsTrue(free.Count > 70, $"{free.Count} free hexes");
        foreach (var hex in free)
            Assert.AreEqual(5, seen.TryGetValue(hex, out var kinds) ? kinds : 0, $"kinds that {hex} ever has");
    }

    [TestMethod]
    public void Lay_AnySeed_IsTheSameFromBothEnds()
    {
        foreach (var seed in Seeds())
        {
            var laid = Lay(seed);
            foreach (var pair in laid)
                Assert.IsTrue(laid.TryGetValue(BoardScatter.Opposite(Rules, pair.Key), out var kind) && kind == pair.Value, $"seed {seed}: {pair.Key} has no twin");
        }
    }

    [TestMethod]
    public void Lay_AnySeed_KeepsTheRowsOfTheSidesAndTheStonesClear()
    {
        foreach (var seed in Seeds())
            foreach (var pair in Lay(seed))
            {
                Assert.IsTrue(pair.Key.Column >= 3 && pair.Key.Column < Rules.BoardWidth - 3, $"seed {seed}: {pair.Key} stands in the way of the first places");
                Assert.IsTrue(Stones.All(s => s.DistanceTo(pair.Key) >= (pair.Value == HexKind.Blocked ? 2 : 1)), $"seed {seed}: {pair.Key} is too near a stone");
            }
    }

    [TestMethod]
    public void Lay_AnySeed_CutsNoHexOff()
    {
        foreach (var seed in Seeds())
        {
            var grid = new BoardGrid(Rules.BoardWidth, Rules.BoardHeight, Lay(seed));
            var open = Enumerable.Range(0, grid.Count).Select(grid.HexAt).Where(h => !grid.IsBlocked(h)).ToList();
            Assert.AreEqual(open.Count, BoardScatter.Connected(grid, open[0]), $"seed {seed}");
        }
    }

    [TestMethod]
    public void Lay_OverGroundNobodyCanStandOn_KeepsIt()
    {
        var pond = new Dictionary<Hex, HexKind> { [new Hex(5, 4)] = HexKind.Blocked, [new Hex(5, 5)] = HexKind.Blocked };
        foreach (var seed in Seeds())
        {
            var laid = BoardScatter.Lay(Rules, Stones, seed, pond);
            Assert.AreEqual(HexKind.Blocked, laid[new Hex(5, 4)]);
            Assert.AreEqual(HexKind.Blocked, laid[new Hex(5, 5)]);
            Assert.IsTrue(laid.All(p => laid.TryGetValue(BoardScatter.Opposite(Rules, p.Key), out var there) && there == p.Value), $"seed {seed}: the pond lies before one side alone");
        }
    }

    private static IEnumerable<uint> Seeds() => Enumerable.Range(1, 300).Select(i => (uint)i);

    private static IReadOnlyDictionary<Hex, HexKind> Lay(uint seed) => BoardScatter.Lay(Rules, Stones, seed);
}
