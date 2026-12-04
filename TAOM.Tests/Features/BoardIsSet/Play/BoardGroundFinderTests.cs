using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;
using TAOM.Adapters;

namespace TAOM.Tests.Features.BoardIsSet.Play;

/// <summary>Board placement search: early return on level ground, avoiding hills, preferring fewer bad hexes, and null when no ground exists.</summary>
[TestClass]
public class BoardGroundFinderTests
{
    [TestMethod]
    public void Find_LevelGroundAtMiddle_TakesMiddleAtOnce()
    {
        var finder = new BoardGroundFinder(6, 4, 4f);
        var ground = new FakeGround(_ => 12f);
        var around = new GroundPoint(50f, 30f);

        var place = finder.Find(ground, around, reach: 40f, step: 10f);

        Assert.IsNotNull(place);
        Assert.AreEqual(0, place.BadHexes);
        Assert.AreEqual(0f, place.Roughness, 1e-3f);
        Assert.AreEqual(around.X, place.Geometry.Centre.X, 1e-3f);
        Assert.AreEqual(around.Y, place.Geometry.Centre.Y, 1e-3f);
        Assert.AreEqual(6 * 4, ground.Calls);
    }

    [TestMethod]
    public void Find_Turned_LaysTheSamePlaceTheOtherWayRound()
    {
        var finder = new BoardGroundFinder(6, 4, 4f);
        var around = new GroundPoint(50f, 30f);

        var place = finder.Find(new FakeGround(_ => 12f), around, reach: 40f, step: 10f)!.Geometry;
        var turned = finder.Find(new FakeGround(_ => 12f), around, reach: 40f, step: 10f, turned: true)!.Geometry;

        Assert.AreEqual(-Math.Cos(place.Axis), Math.Cos(turned.Axis), 1e-4);
        Assert.AreEqual(-Math.Sin(place.Axis), Math.Sin(turned.Axis), 1e-4);
        Assert.AreEqual(place.Centre.X, turned.Centre.X, 1e-3f);
        Assert.AreEqual(place.Centre.Y, turned.Centre.Y, 1e-3f);
    }

    [TestMethod]
    public void Find_HillAtMiddleWithLevelGroundNearIt_LeavesHillForLevelGround()
    {
        var finder = new BoardGroundFinder(4, 3, 4f);
        var around = new GroundPoint(0f, 0f);
        var ground = new FakeGround(p => p.X < 25f ? Math.Abs(p.X) * 2f + Math.Abs(p.Y) : 5f);

        var place = finder.Find(ground, around, reach: 60f, step: 10f);

        Assert.IsNotNull(place);
        Assert.AreEqual(0, place.BadHexes);
        Assert.IsTrue(place.Roughness < 0.25f, $"Expected level ground, got roughness {place.Roughness}.");
        Assert.IsTrue(place.Geometry.Centre.X >= 25f, $"Expected centre to leave the hill, got {place.Geometry.Centre}.");
    }

    [TestMethod]
    public void Find_FewerUnusableHexesVsSmootherGround_PrefersFewerUnusableHexes()
    {
        var finder = new BoardGroundFinder(4, 3, 4f);
        var flatWithHole = new GroundPoint(0f, 0f);
        var bumpyAllGood = new GroundPoint(30f, 0f);
        var ground = new FakeGround(p =>
        {
            if (Math.Abs(p.X - flatWithHole.X) <= 12f && Math.Abs(p.Y - flatWithHole.Y) <= 12f)
                return p.DistanceSquaredTo(flatWithHole) < 4f ? null : 0f;
            if (Math.Abs(p.X - bumpyAllGood.X) <= 12f && Math.Abs(p.Y - bumpyAllGood.Y) <= 12f)
                return p.DistanceSquaredTo(bumpyAllGood) * 0.1f;
            return null;
        });

        var place = finder.Find(ground, flatWithHole, reach: 30f, step: 30f);

        Assert.IsNotNull(place);
        Assert.AreEqual(0, place.BadHexes);
        Assert.IsTrue(place.Roughness > 0.5f);
        Assert.AreEqual(bumpyAllGood.X, place.Geometry.Centre.X, 1e-3f);
        Assert.AreEqual(bumpyAllGood.Y, place.Geometry.Centre.Y, 1e-3f);
    }

    [TestMethod]
    public void Find_NoWalkableGround_ReturnsNull()
    {
        var finder = new BoardGroundFinder(4, 3, 4f);
        var ground = new FakeGround(_ => null);

        var place = finder.Find(ground, new GroundPoint(0f, 0f), reach: 20f, step: 10f);

        Assert.IsNull(place);
    }

    [TestMethod]
    public void Find_LessThanHalfHexesWalkable_ReturnsNull()
    {
        var finder = new BoardGroundFinder(4, 3, 4f);
        var around = new GroundPoint(0f, 0f);
        var ground = new FakeGround(p => p.DistanceSquaredTo(around) < 4f ? 1f : float.NaN);

        var place = finder.Find(ground, around, reach: 10f, step: 10f);

        Assert.IsNull(place);
    }

    [TestMethod]
    public void BlockedHexes_AHexWithNoGroundToStandOn_IsTheOneBlocked()
    {
        var geometry = new BoardGeometry(4, 3, new GroundPoint(0f, 0f), 0f, 4f);
        var wet = geometry.CentreOf(new Hex(1, 2));
        var ground = new FakeGround(p => p.DistanceSquaredTo(wet) < 1f ? null : 1f);

        var blocked = BoardGroundFinder.BlockedHexes(ground, geometry);

        CollectionAssert.AreEquivalent(new[] { new Hex(1, 2) }, blocked.Keys.ToArray());
        Assert.AreEqual(HexKind.Blocked, blocked[new Hex(1, 2)]);
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    public void BlockedHexes_AHeightThatIsNoNumber_IsBlockedAsTheSearchJudgesIt(float height)
    {
        var geometry = new BoardGeometry(4, 3, new GroundPoint(0f, 0f), 0f, 4f);
        var odd = geometry.CentreOf(new Hex(2, 1));
        var ground = new FakeGround(p => p.DistanceSquaredTo(odd) < 1f ? height : 1f);

        var blocked = BoardGroundFinder.BlockedHexes(ground, geometry);

        CollectionAssert.AreEquivalent(new[] { new Hex(2, 1) }, blocked.Keys.ToArray());
    }

    private sealed class FakeGround : IBoardGroundAdapter
    {
        private readonly Func<GroundPoint, float?> _height;

        public FakeGround(Func<GroundPoint, float?> height) => _height = height;

        public int Calls { get; private set; }

        public GroundPoint Middle() => new(0f, 0f);

        public float? StandingHeightAt(GroundPoint point)
        {
            Calls++;
            return _height(point);
        }
    }
}
