using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Domain;

/// <summary>Board bounds, terrain kinds, step costs and symmetric line of sight including edge grazing.</summary>
[TestClass]
public class BoardGridTests
{
    [TestMethod]
    public void Constructor_WidthUnderTwo_ThrowsArgumentOutOfRangeException()
    {
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => new BoardGrid(1, 5));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => new BoardGrid(0, 5));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => new BoardGrid(-2, 5));
    }

    [TestMethod]
    public void Constructor_HeightUnderOne_ThrowsArgumentOutOfRangeException()
    {
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => new BoardGrid(4, 0));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => new BoardGrid(4, -1));
    }

    [TestMethod]
    public void KindAt_OffBoardHex_ReturnsBlocked()
    {
        var grid = new BoardGrid(6, 4);
        var offBoard = new[]
        {
            new Hex(-1, 0),
            new Hex(0, -1),
            new Hex(6, 0),
            new Hex(0, 4),
        };

        foreach (var hex in offBoard)
        {
            Assert.IsFalse(grid.Contains(hex));
            Assert.AreEqual(HexKind.Blocked, grid.KindAt(hex));
            Assert.IsTrue(grid.IsBlocked(hex));
        }
    }

    [TestMethod]
    public void HasLineOfSight_OpenAndRoughGroundBetween_ReturnsTrue()
    {
        var grid = new BoardGrid(8, 5, new Dictionary<Hex, HexKind>
        {
            [new Hex(3, 2)] = HexKind.Wood,
            [new Hex(4, 2)] = HexKind.Wood,
        });

        var clear = grid.HasLineOfSight(new Hex(1, 2), new Hex(6, 2));

        Assert.IsTrue(clear);
    }

    [TestMethod]
    public void HasLineOfSight_BlockedHexBetween_ReturnsFalse()
    {
        var grid = new BoardGrid(8, 5, new Dictionary<Hex, HexKind>
        {
            [new Hex(3, 2)] = HexKind.Blocked,
        });

        var clear = grid.HasLineOfSight(new Hex(1, 2), new Hex(6, 2));

        Assert.IsFalse(clear);
    }

    [TestMethod]
    public void HasLineOfSight_AlongEdgeWithOneSideBlocked_ReturnsTrue()
    {
        var from = new Hex(2, 2);
        var to = new Hex(3, 3);
        var blockEast = new BoardGrid(6, 6, new Dictionary<Hex, HexKind> { [new Hex(3, 2)] = HexKind.Blocked });
        var blockSouth = new BoardGrid(6, 6, new Dictionary<Hex, HexKind> { [new Hex(2, 3)] = HexKind.Blocked });

        Assert.IsTrue(blockEast.HasLineOfSight(from, to));
        Assert.IsTrue(blockEast.HasLineOfSight(to, from));
        Assert.IsTrue(blockSouth.HasLineOfSight(from, to));
        Assert.IsTrue(blockSouth.HasLineOfSight(to, from));
    }

    [TestMethod]
    public void HasLineOfSight_AlongEdgeWithBothSidesBlocked_ReturnsFalse()
    {
        var from = new Hex(2, 2);
        var to = new Hex(3, 3);
        var grid = new BoardGrid(6, 6, new Dictionary<Hex, HexKind>
        {
            [new Hex(3, 2)] = HexKind.Blocked,
            [new Hex(2, 3)] = HexKind.Blocked,
        });

        Assert.IsFalse(grid.HasLineOfSight(from, to));
        Assert.IsFalse(grid.HasLineOfSight(to, from));
    }

    [TestMethod]
    public void HasLineOfSight_RandomRocks_MatchesFromBothEndsForEveryPair()
    {
        var dice = new BoardDice(42);
        var rocks = new Dictionary<Hex, HexKind>();
        const int width = 16;
        const int height = 9;
        for (var row = 0; row < height; row++)
            for (var col = 0; col < width; col++)
                if (dice.Chance(25))
                    rocks[new Hex(col, row)] = HexKind.Blocked;
        var grid = new BoardGrid(width, height, rocks);

        for (var i = 0; i < grid.Count; i++)
        {
            var a = grid.HexAt(i);
            for (var j = i + 1; j < grid.Count; j++)
            {
                var b = grid.HexAt(j);
                Assert.AreEqual(
                    grid.HasLineOfSight(a, b),
                    grid.HasLineOfSight(b, a),
                    $"Line of sight disagreed between {a} and {b}.");
            }
        }
    }
}
