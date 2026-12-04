using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;
using TAOM.Tests.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Muster;

/// <summary>Match layout: standing stones on the centre line and starting places in each side's deployment rows.</summary>
[TestClass]
public class BoardSetupTests
{
    [TestMethod]
    public void Stones_DefaultBoard_AreOnBoardDistinctAndBalancedBetweenSides()
    {
        var rules = BoardRules.Default;
        var grid = new BoardGrid(rules.BoardWidth, rules.BoardHeight);
        var stones = BoardSetup.Stones(rules);

        Assert.AreEqual(3, stones.Count);
        Assert.AreEqual(3, stones.Distinct().Count());
        foreach (var stone in stones)
        {
            Assert.IsTrue(grid.Contains(stone), $"Stone {stone} is off the board.");
            var westFront = new Hex(rules.DeployColumns - 1, stone.Row);
            var eastFront = new Hex(rules.BoardWidth - rules.DeployColumns, stone.Row);
            var diff = Math.Abs(stone.DistanceTo(westFront) - stone.DistanceTo(eastFront));
            Assert.IsTrue(diff <= 1, $"Stone {stone} is not balanced between sides (diff={diff}).");
        }

        Assert.AreEqual(rules.BoardHeight / 2, stones[1].Row);
        Assert.AreEqual(stones[1].Row - stones[0].Row, stones[2].Row - stones[1].Row);
    }

    [TestMethod]
    public void Stones_OddWidthBoard_AreStrictlyEquidistantFromBothSides()
    {
        var rules = BoardRules.Default with { BoardWidth = 15, BoardHeight = 9 };
        var grid = new BoardGrid(rules.BoardWidth, rules.BoardHeight);
        var stones = BoardSetup.Stones(rules);

        Assert.AreEqual(3, stones.Count);
        foreach (var stone in stones)
        {
            Assert.IsTrue(grid.Contains(stone));
            var westFront = new Hex(rules.DeployColumns - 1, stone.Row);
            var eastFront = new Hex(rules.BoardWidth - rules.DeployColumns, stone.Row);
            Assert.AreEqual(stone.DistanceTo(westFront), stone.DistanceTo(eastFront), $"Stone {stone} was not equidistant.");
        }
    }

    [TestMethod]
    public void Places_MixedArmiesOnBothSides_AreFreeInOwnRowsWithShootersBehind()
    {
        var rules = BoardRules.Default;
        var grid = new BoardGrid(rules.BoardWidth, rules.BoardHeight);
        var army = new[]
        {
            BoardTestData.Stats() with { TroopId = "line_1" },
            BoardTestData.Stats() with { TroopId = "line_2" },
            BoardTestData.Stats() with { TroopId = "cav_1", Mounted = true },
            BoardTestData.Stats() with { TroopId = "cav_2", Mounted = true },
            BoardTestData.ArcherStats() with { TroopId = "archer_1" },
            BoardTestData.ArcherStats() with { TroopId = "archer_2" },
        };

        foreach (var side in new[] { BoardSide.West, BoardSide.East })
        {
            var places = BoardSetup.Places(rules, side, army, grid);

            Assert.AreEqual(army.Length, places.Count);
            Assert.AreEqual(army.Length, places.Distinct().Count());
            foreach (var hex in places)
            {
                Assert.IsTrue(grid.Contains(hex));
                Assert.IsFalse(grid.IsBlocked(hex));
                Assert.IsTrue(BoardSetup.IsDeployHex(rules, side, hex), $"Hex {hex} is outside {side} deploy rows.");
            }

            var meleeColumns = Enumerable.Range(0, army.Length).Where(i => army[i].Missile == null).Select(i => places[i].Column).ToList();
            var shooterColumns = Enumerable.Range(0, army.Length).Where(i => army[i].Missile != null).Select(i => places[i].Column).ToList();
            if (side == BoardSide.West)
                Assert.IsTrue(shooterColumns.Max() < meleeColumns.Min(), "West shooters should stand behind melee squads.");
            else
                Assert.IsTrue(shooterColumns.Min() > meleeColumns.Max(), "East shooters should stand behind melee squads.");
        }
    }

    [TestMethod]
    public void Places_BlockedHexesInDeployZone_SkipsBlockedHexes()
    {
        var rules = BoardRules.Default;
        var blocked = new Dictionary<Hex, HexKind>
        {
            [new Hex(1, 1)] = HexKind.Blocked,
            [new Hex(1, 4)] = HexKind.Blocked,
            [new Hex(0, 4)] = HexKind.Blocked,
            [new Hex(14, 1)] = HexKind.Blocked,
            [new Hex(14, 4)] = HexKind.Blocked,
            [new Hex(15, 4)] = HexKind.Blocked,
        };
        var grid = new BoardGrid(rules.BoardWidth, rules.BoardHeight, blocked);
        var army = new[]
        {
            BoardTestData.Stats(),
            BoardTestData.Stats(),
            BoardTestData.Stats(),
            BoardTestData.ArcherStats(),
            BoardTestData.ArcherStats(),
        };

        foreach (var side in new[] { BoardSide.West, BoardSide.East })
        {
            var places = BoardSetup.Places(rules, side, army, grid);

            Assert.AreEqual(army.Length, places.Distinct().Count());
            foreach (var hex in places)
            {
                Assert.IsTrue(BoardSetup.IsDeployHex(rules, side, hex));
                Assert.IsFalse(grid.IsBlocked(hex), $"Placed a squad on blocked hex {hex}.");
            }
        }
    }

    [TestMethod]
    public void FreeDeployHexes_OpenGrid_CountsAllDeployHexesForEachSide()
    {
        var rules = BoardRules.Default;
        var grid = new BoardGrid(rules.BoardWidth, rules.BoardHeight);

        Assert.AreEqual(rules.DeployColumns * rules.BoardHeight, BoardSetup.FreeDeployHexes(rules, BoardSide.West, grid));
        Assert.AreEqual(rules.DeployColumns * rules.BoardHeight, BoardSetup.FreeDeployHexes(rules, BoardSide.East, grid));
    }

    [TestMethod]
    public void FreeDeployHexes_BlockedDeployAndOtherHexes_CountsOnlyUnblockedDeployHexes()
    {
        var rules = BoardRules.Default;
        var special = new Dictionary<Hex, HexKind>
        {
            [new Hex(0, 0)] = HexKind.Blocked,
            [new Hex(1, 4)] = HexKind.Blocked,
            [new Hex(1, 5)] = HexKind.Wood,
            [new Hex(5, 4)] = HexKind.Blocked,
            [new Hex(15, 2)] = HexKind.Blocked,
        };
        var grid = new BoardGrid(rules.BoardWidth, rules.BoardHeight, special);
        var full = rules.DeployColumns * rules.BoardHeight;

        Assert.AreEqual(full - 2, BoardSetup.FreeDeployHexes(rules, BoardSide.West, grid));
        Assert.AreEqual(full - 1, BoardSetup.FreeDeployHexes(rules, BoardSide.East, grid));
    }
}
