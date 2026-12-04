using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Domain;

/// <summary>Movement reachability: terrain costs, obstacles, friends, enemies, held ground and path invariants.</summary>
[TestClass]
public class MoveMapTests
{
    private static BoardGrid CorridorGrid(Hex openSideHex)
    {
        var special = new Dictionary<Hex, HexKind>();
        for (var col = 0; col < 8; col++)
        {
            special[new Hex(col, 1)] = HexKind.Blocked;
            special[new Hex(col, 3)] = HexKind.Blocked;
        }

        special.Remove(openSideHex);
        return new BoardGrid(8, 5, special);
    }

    [TestMethod]
    public void For_RoughGround_CostsTwoStepsToEnter()
    {
        var rough = new Hex(2, 2);
        var grid = new BoardGrid(6, 5, new Dictionary<Hex, HexKind> { [rough] = HexKind.Wood });
        var mover = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 2), BoardTestData.Stats() with { Ground = BoardTestData.SlowWood });

        var oneStep = MoveMap.For(grid, new[] { mover }, mover, 1);
        var twoSteps = MoveMap.For(grid, new[] { mover }, mover, 2);

        Assert.IsFalse(oneStep.CanEndAt(rough));
        Assert.IsTrue(twoSteps.CanEndAt(rough));
        Assert.AreEqual(2, twoSteps.CostTo(rough));
    }

    [TestMethod]
    public void For_BlockedHex_StopsMovement()
    {
        var blocked = new Hex(2, 2);
        var grid = CorridorGrid(new Hex(0, 0));
        var walled = new BoardGrid(8, 5, new Dictionary<Hex, HexKind>
        {
            [new Hex(0, 1)] = HexKind.Blocked,
            [new Hex(1, 1)] = HexKind.Blocked,
            [new Hex(2, 1)] = HexKind.Blocked,
            [new Hex(3, 1)] = HexKind.Blocked,
            [new Hex(0, 3)] = HexKind.Blocked,
            [new Hex(1, 3)] = HexKind.Blocked,
            [new Hex(2, 3)] = HexKind.Blocked,
            [new Hex(3, 3)] = HexKind.Blocked,
            [blocked] = HexKind.Blocked,
        });
        var mover = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 2));

        var map = MoveMap.For(walled, new[] { mover }, mover, 4);

        Assert.IsFalse(map.CanEndAt(blocked));
        Assert.IsFalse(map.CanEndAt(new Hex(3, 2)));
        Assert.IsTrue(grid.IsBlocked(new Hex(2, 1)));
    }

    [TestMethod]
    public void For_EnemyInCorridor_StopsWayAndCannotBePassed()
    {
        var grid = CorridorGrid(new Hex(0, 0));
        var mover = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 2));
        var enemy = BoardTestData.Piece(2, BoardSide.East, new Hex(2, 2), BoardTestData.ArcherStats());

        var map = MoveMap.For(grid, new[] { mover, enemy }, mover, 4);

        Assert.IsFalse(map.CanEndAt(new Hex(2, 2)));
        Assert.IsFalse(map.CanEndAt(new Hex(3, 2)));
    }

    [TestMethod]
    public void For_FriendInWay_CanBePassedThroughButNotEndedOn()
    {
        var grid = CorridorGrid(new Hex(0, 0));
        var mover = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 2));
        var friend = BoardTestData.Piece(2, BoardSide.West, new Hex(2, 2));

        var map = MoveMap.For(grid, new[] { mover, friend }, mover, 3);

        Assert.IsFalse(map.CanEndAt(new Hex(2, 2)));
        Assert.IsTrue(map.CanEndAt(new Hex(3, 2)));
        Assert.AreEqual(2, map.CostTo(new Hex(3, 2)));
    }

    [TestMethod]
    public void For_StandingMeleeEnemyHeldGround_EndsMoveOnEntry()
    {
        var enemyHex = new Hex(2, 1);
        var grid = CorridorGrid(enemyHex);
        var mover = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 2));
        var enemy = BoardTestData.Piece(2, BoardSide.East, enemyHex);

        var map = MoveMap.For(grid, new[] { mover, enemy }, mover, 4);

        Assert.IsTrue(map.CanEndAt(new Hex(2, 2)));
        Assert.IsFalse(map.CanEndAt(new Hex(3, 2)));
    }

    [TestMethod]
    public void For_StartingOnHeldGround_MayStartAnotherMoveFromThere()
    {
        var enemyHex = new Hex(2, 1);
        var grid = CorridorGrid(enemyHex);
        var mover = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 2));
        var enemy = BoardTestData.Piece(2, BoardSide.East, enemyHex);

        var map = MoveMap.For(grid, new[] { mover, enemy }, mover, 3);

        Assert.IsTrue(map.CanEndAt(new Hex(3, 2)));
        Assert.IsTrue(map.CanEndAt(new Hex(1, 2)));
    }

    [TestMethod]
    public void For_ShooterEnemy_DoesNotHoldGround()
    {
        var enemyHex = new Hex(2, 1);
        var grid = CorridorGrid(enemyHex);
        var mover = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 2));
        var shooter = BoardTestData.Piece(2, BoardSide.East, enemyHex, BoardTestData.ArcherStats());

        var map = MoveMap.For(grid, new[] { mover, shooter }, mover, 4);

        Assert.IsFalse(MoveMap.HoldsGround(shooter));
        Assert.IsTrue(map.CanEndAt(new Hex(3, 2)));
        Assert.IsTrue(map.CanEndAt(new Hex(4, 2)));
    }

    [TestMethod]
    public void For_StaggeredEnemy_DoesNotHoldGround()
    {
        var enemyHex = new Hex(2, 1);
        var grid = CorridorGrid(enemyHex);
        var mover = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 2));
        var staggered = BoardTestData.Piece(2, BoardSide.East, enemyHex);
        staggered.Staggered = true;

        var map = MoveMap.For(grid, new[] { mover, staggered }, mover, 4);

        Assert.IsFalse(MoveMap.HoldsGround(staggered));
        Assert.IsTrue(map.CanEndAt(new Hex(3, 2)));
        Assert.IsTrue(map.CanEndAt(new Hex(4, 2)));
    }

    [TestMethod]
    public void PathTo_EveryReachableEnd_IsConnectedAndTotalStepCostEqualsCostTo()
    {
        var grid = new BoardGrid(10, 7, new Dictionary<Hex, HexKind>
        {
            [new Hex(3, 3)] = HexKind.Wood,
            [new Hex(4, 2)] = HexKind.Wood,
            [new Hex(5, 3)] = HexKind.Blocked,
            [new Hex(4, 4)] = HexKind.Blocked,
            [new Hex(2, 4)] = HexKind.Wood,
        });
        var mover = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 2), BoardTestData.Stats() with { Ground = BoardTestData.SlowWood });
        var friend = BoardTestData.Piece(2, BoardSide.West, new Hex(4, 2));
        var enemy = BoardTestData.Piece(3, BoardSide.East, new Hex(6, 2));

        var map = MoveMap.For(grid, new[] { mover, friend, enemy }, mover, 5);

        Assert.AreEqual(mover.Hex, map.Ends[0]);
        Assert.AreEqual(0, map.CostTo(mover.Hex));
        foreach (var end in map.Ends)
        {
            var path = map.PathTo(end);
            Assert.AreEqual(mover.Hex, path[0]);
            Assert.AreEqual(end, path[path.Count - 1]);

            var stepCost = 0;
            for (var i = 1; i < path.Count; i++)
            {
                Assert.IsTrue(path[i - 1].IsBeside(path[i]), $"Path to {end} broke between {path[i - 1]} and {path[i]}.");
                Assert.IsFalse(grid.IsBlocked(path[i]));
                Assert.AreNotEqual(enemy.Hex, path[i]);
                stepCost += mover.Stats.On(grid.KindAt(path[i])).Steps;
            }

            Assert.AreEqual(map.CostTo(end), stepCost);
        }
    }
}
