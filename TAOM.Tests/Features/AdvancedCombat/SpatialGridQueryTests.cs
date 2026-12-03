using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.Library;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.MissionPerf;

namespace TAOM.Tests.Features.AdvancedCombat;

/// <summary>
/// Pins SpatialGrid's radius query against a brute-force sphere scan. The Agent-typed API reads
/// native positions, so these tests drive the generic BuildCells / CollectInRadius helpers it
/// delegates to, on plain points (plan 015).
/// </summary>
[TestCategory("RequiresGame")]
[TestClass]
public class SpatialGridQueryTests
{
    private const float CellSize = 20f;

    private sealed class Point
    {
        public Point(float x, float y, float z) => P = new Vec3(x, y, z);
        public Vec3 P { get; set; }
        public int Side { get; set; }
        public override string ToString() => $"({P.x}, {P.y}, {P.z}) side {Side}";
    }

    private static readonly Func<Point, Vec3> PositionOf = p => p.P;
    private static readonly Func<Point, bool> Everyone = _ => true;

    private static List<Point> Query(List<Point> points, Vec3 center, float radius)
    {
        var cells = SpatialGrid.BuildCells(points, Everyone, PositionOf, CellSize);
        var buffer = new List<Point>();
        SpatialGrid.CollectInRadius(cells, center, radius, CellSize, PositionOf, buffer);
        return buffer;
    }

    private static List<Point> BruteForce(List<Point> points, Vec3 center, float radius)
    {
        float radiusSquared = radius * radius;
        return points.Where(p =>
        {
            float dx = p.P.x - center.x;
            float dy = p.P.y - center.y;
            float dz = p.P.z - center.z;
            return dx * dx + dy * dy + dz * dz <= radiusSquared;
        }).ToList();
    }

    [TestMethod]
    public void CollectInRadius_RandomPointsAndCentres_MatchesABruteForceSphereScan()
    {
        var rng = new Random(15);
        float Next(float min, float max) => (float)(min + rng.NextDouble() * (max - min));
        var points = new List<Point>();
        for (int i = 0; i < 600; i++)
            points.Add(new Point(Next(-150f, 150f), Next(-150f, 150f), Next(-45f, 45f)));

        foreach (float radius in new[] { 0.5f, 10f, 20f, 60f, 75f })
        {
            for (int c = 0; c < 25; c++)
            {
                var center = new Vec3(Next(-120f, 120f), Next(-120f, 120f), Next(-30f, 30f));
                CollectionAssert.AreEquivalent(BruteForce(points, center, radius), Query(points, center, radius),
                    $"radius {radius}, center ({center.x}, {center.y}, {center.z})");
            }
        }
    }

    [TestMethod]
    public void CollectInRadius_PointExactlyOnTheSphere_IsIncluded()
    {
        var onTheSphere = new Point(3f, 4f, 0f); // 3-4-5 triangle: distance squared is exactly 25
        var result = Query(new List<Point> { onTheSphere }, new Vec3(0f, 0f, 0f), 5f);
        CollectionAssert.AreEqual(new List<Point> { onTheSphere }, result);
    }

    [TestMethod]
    public void CollectInRadius_SameColumnDifferentHeights_KeepsOnlyThoseInsideTheSphere()
    {
        var ground = new Point(1f, 1f, 0f);
        var below = new Point(1f, 1f, -9f);    // 83 square metres: inside a 10 m sphere
        var wallTop = new Point(1f, 1f, 45f);  // same (x, y) column, 45 m up: outside
        var result = Query(new List<Point> { ground, below, wallTop }, new Vec3(0f, 0f, 0f), 10f);
        CollectionAssert.AreEquivalent(new List<Point> { ground, below }, result);
    }

    [TestMethod]
    public void BuildCells_ExcludedItems_AreNeverReturned()
    {
        var kept = new Point(1f, 1f, 0f);
        var excluded = new Point(2f, 2f, 0f);
        var cells = SpatialGrid.BuildCells(new List<Point> { kept, excluded }, p => p != excluded, PositionOf, CellSize);
        var buffer = new List<Point>();
        SpatialGrid.CollectInRadius(cells, new Vec3(0f, 0f, 0f), 10f, CellSize, PositionOf, buffer);
        CollectionAssert.AreEqual(new List<Point> { kept }, buffer);
    }

    [TestMethod]
    public void CollectInRadius_BufferHoldsAnEarlierResult_ClearsItBeforeFilling()
    {
        var stale = new Point(500f, 500f, 0f);
        var near = new Point(1f, 0f, 0f);
        var cells = SpatialGrid.BuildCells(new List<Point> { near }, Everyone, PositionOf, CellSize);
        var buffer = new List<Point> { stale };
        SpatialGrid.CollectInRadius(cells, new Vec3(0f, 0f, 0f), 10f, CellSize, PositionOf, buffer);
        CollectionAssert.AreEqual(new List<Point> { near }, buffer);
    }

    [TestMethod]
    public void CollectInRadius_SixtyMetreQuery_ProbesSevenBySevenColumns()
    {
        var cells = SpatialGrid.BuildCells(new List<Point>(), Everyone, PositionOf, CellSize);
        int probes = SpatialGrid.CollectInRadius(cells, new Vec3(5f, 5f, 5f), 60f, CellSize, PositionOf, new List<Point>());
        Assert.AreEqual(49, probes, "the warg's 60 m scan should look up 7 x 7 columns, not 7 x 7 x 7 cells");
    }

    [TestMethod]
    public void CollectInRadius_TenMetreQuery_ProbesTwoByTwoColumns()
    {
        var cells = SpatialGrid.BuildCells(new List<Point>(), Everyone, PositionOf, CellSize);
        int probes = SpatialGrid.CollectInRadius(cells, new Vec3(5f, 5f, 5f), 10f, CellSize, PositionOf, new List<Point>());
        Assert.AreEqual(4, probes);
    }

    [TestMethod]
    public void CollectInRadius_OneColumnAtTwoHeights_ReturnsThemInBuildOrder()
    {
        // Order inside a column is the rebuild's order; it decides which of two in-reach targets a
        // stop-on-first-hit bite lands on, and which of two equidistant spiders' prey is engaged.
        // The z-keyed grid returned the lower height band first.
        var high = new Point(1f, 1f, 25f);
        var low = new Point(1f, 1f, 5f);
        var result = Query(new List<Point> { high, low }, new Vec3(0f, 0f, 15f), 30f);
        CollectionAssert.AreEqual(new List<Point> { high, low }, result);
    }

    [TestMethod]
    public void CollectInRadius_PointMovedVerticallySinceTheBuild_IsJudgedOnItsCurrentPosition()
    {
        // The grid is rebuilt every 2 s and queried with live positions. A point bucketed at z 21 that
        // has since dropped to z 18 is inside a 10 m sphere around z 9. The z-keyed grid never probed
        // its old z cell and missed it; the (x, y) column finds it (Codex review of plan 015, P2).
        var moving = new Point(1f, 0f, 21f);
        var cells = SpatialGrid.BuildCells(new List<Point> { moving }, Everyone, PositionOf, CellSize);
        moving.P = new Vec3(1f, 0f, 18f);
        var buffer = new List<Point>();
        SpatialGrid.CollectInRadius(cells, new Vec3(0f, 0f, 9f), 10f, CellSize, PositionOf, buffer);
        CollectionAssert.AreEqual(new List<Point> { moving }, buffer);
    }

    // AnyInRadius: the yes-or-no question the warg trees ask in every frame. It must give the answer that
    // CollectInRadius plus a loop gives, and read fewer positions to do it (#1717).

    private readonly struct SideState
    {
        public SideState(int side) => Side = side;
        public int Side { get; }
    }

    private static readonly Func<Point, SideState, bool> OtherSide = static (point, state) => point.Side != state.Side;
    private static readonly Func<Point, SideState, bool> Anyone = static (_, _) => true;

    private static bool CollectThenLoop(Dictionary<(int, int), List<Point>> cells, Vec3 center, float radius, int side)
    {
        var buffer = new List<Point>();
        SpatialGrid.CollectInRadius(cells, center, radius, CellSize, PositionOf, buffer);
        foreach (Point point in buffer)
        {
            if (point.Side != side)
                return true;
        }

        return false;
    }

    private static bool Any(Dictionary<(int, int), List<Point>> cells, Vec3 center, float radius, int side) =>
        SpatialGrid.AnyInRadius(cells, center, radius, CellSize, PositionOf, OtherSide, new SideState(side));

    [TestMethod]
    public void AnyInRadius_ThousandRandomPointSets_AnswersLikeCollectInRadiusAndALoop()
    {
        // Points sit on cell borders (multiples of 20, and a hair either side) as well as anywhere, and half the sets
        // move every point after the build, as the live grid does between its two-second rebuilds: the query must
        // look in the same cells as the old one, so a point bucketed in another cell is missed by both or by neither.
        var rng = new Random(1717);
        float Next(float min, float max) => (float)(min + rng.NextDouble() * (max - min));
        float OnBorder() => 20f * rng.Next(-7, 8) + new[] { 0f, 0.0001f, -0.0001f }[rng.Next(3)];
        int yes = 0, no = 0;
        for (int set = 0; set < 1000; set++)
        {
            var points = new List<Point>();
            int count = rng.Next(0, 60);
            for (int i = 0; i < count; i++)
            {
                bool border = rng.Next(3) == 0;
                points.Add(new Point(border ? OnBorder() : Next(-150f, 150f), border ? OnBorder() : Next(-150f, 150f), Next(-45f, 45f)) { Side = rng.Next(3) });
            }

            var cells = SpatialGrid.BuildCells(points, Everyone, PositionOf, CellSize);
            if (set % 2 == 1)
            {
                foreach (Point point in points)
                    point.P = new Vec3(point.P.x + Next(-25f, 25f), point.P.y + Next(-25f, 25f), point.P.z);
            }

            foreach (float radius in new[] { 60f, 10f })
            {
                for (int c = 0; c < 3; c++)
                {
                    var center = c == 0 ? new Vec3(OnBorder(), OnBorder(), 0f) : new Vec3(Next(-120f, 120f), Next(-120f, 120f), Next(-30f, 30f));
                    int side = rng.Next(3);
                    bool expected = CollectThenLoop(cells, center, radius, side);
                    Assert.AreEqual(expected, Any(cells, center, radius, side), $"set {set}, radius {radius}, center ({center.x}, {center.y}, {center.z}), side {side}");
                    if (expected) yes++; else no++;
                }
            }
        }

        Assert.IsTrue(yes > 500 && no > 500, $"the sets must hold both answers, or the comparison proves nothing: {yes} yes, {no} no");
    }

    [TestMethod]
    public void AnyInRadius_PointsOnTheCellBorderAndTheSphere_AreJudgedLikeTheOldQuery()
    {
        var onTheCellBorder = new Point(20f, 0f, 0f) { Side = 1 };
        var negativeBorder = new Point(-20f, 0f, 0f) { Side = 1 };
        var justOutside = new Point(20.001f, 0f, 0f) { Side = 1 };

        Assert.IsTrue(Any(SpatialGrid.BuildCells(new List<Point> { onTheCellBorder }, Everyone, PositionOf, CellSize), new Vec3(0f, 0f, 0f), 20f, 0), "a point exactly 20 m away is inside a 20 m query");
        Assert.IsTrue(Any(SpatialGrid.BuildCells(new List<Point> { negativeBorder }, Everyone, PositionOf, CellSize), new Vec3(0f, 0f, 0f), 20f, 0), "and so is one on the cell border behind the center");
        Assert.IsFalse(Any(SpatialGrid.BuildCells(new List<Point> { justOutside }, Everyone, PositionOf, CellSize), new Vec3(0f, 0f, 0f), 20f, 0), "a point 20.001 m away is outside");
    }

    [DataTestMethod]
    [DataRow(float.NaN, 0f, 0f, 60f)]
    [DataRow(0f, float.NaN, 0f, 60f)]
    [DataRow(0f, 0f, float.NaN, 60f)]
    [DataRow(float.NaN, float.NaN, float.NaN, 60f)]
    [DataRow(float.PositiveInfinity, 0f, 0f, 60f)]
    [DataRow(0f, float.NegativeInfinity, 0f, 60f)]
    [DataRow(0f, 0f, 0f, float.NaN)]
    [DataRow(0f, 0f, 0f, float.PositiveInfinity)]
    [DataRow(0f, 0f, 0f, -1f)]
    public void AnyInRadius_CenterOrRadiusThatIsNoNumber_AnswersNobody(float x, float y, float z, float radius)
    {
        // A NaN cast to int is int.MinValue and so is an infinity: the box would be a wrong cell, and an infinite radius would
        // walk billions of cells. The gate is a positive requirement, so NaN fails it.
        var cells = SpatialGrid.BuildCells(new List<Point> { new Point(0f, 0f, 0f) { Side = 1 } }, Everyone, PositionOf, CellSize);
        Assert.IsFalse(Any(cells, new Vec3(x, y, z), radius, 0));
    }

    [TestMethod]
    public void AnyInRadius_MatchInTheCenterCellOfAFullField_ReadsNoMorePositionsThanThatCellHolds()
    {
        // Cells -3..3 on both axes around the center (5, 5): the 7 x 7 field of a 60 m query, six soldiers in each.
        const int perCell = 6;
        var points = new List<Point>();
        for (int i = -3; i <= 3; i++)
        for (int j = -3; j <= 3; j++)
        for (int k = 0; k < perCell; k++)
            points.Add(new Point(i * CellSize + 10f, j * CellSize + 10f, 0f) { Side = i == 0 && j == 0 && k == 4 ? 1 : 0 });

        var cells = SpatialGrid.BuildCells(points, Everyone, PositionOf, CellSize);
        int reads = 0;
        Func<Point, Vec3> counting = point =>
        {
            reads++;
            return point.P;
        };
        var center = new Vec3(5f, 5f, 0f);

        bool found = SpatialGrid.AnyInRadius(cells, center, 60f, CellSize, counting, Anyone, new SideState(0));
        int anyoneReads = reads;
        reads = 0;
        bool foundOther = SpatialGrid.AnyInRadius(cells, center, 60f, CellSize, counting, OtherSide, new SideState(0));
        int otherSideReads = reads;
        reads = 0;
        SpatialGrid.CollectInRadius(cells, center, 60f, CellSize, counting, new List<Point>());

        Assert.IsTrue(found && foundOther);
        Assert.IsTrue(anyoneReads <= perCell, $"the first soldier of the center cell is in range: {anyoneReads} reads");
        Assert.IsTrue(otherSideReads <= perCell, $"the cheap test rejects the five of his own side with no read: {otherSideReads} reads");
        Assert.AreEqual(49 * perCell, reads, "the old query reads every soldier of the 49 cells, the control that shows what the new one saves");
    }

    [TestMethod]
    public void AnyInRadius_ItemTheTestRefuses_IsNeverReadForItsPosition()
    {
        var points = new List<Point>();
        for (int i = 0; i < 40; i++)
            points.Add(new Point(i * 2f, 0f, 0f) { Side = 0 });
        var cells = SpatialGrid.BuildCells(points, Everyone, PositionOf, CellSize);
        int reads = 0;
        Func<Point, Vec3> counting = point =>
        {
            reads++;
            return point.P;
        };

        bool found = SpatialGrid.AnyInRadius(cells, new Vec3(0f, 0f, 0f), 60f, CellSize, counting, OtherSide, new SideState(0));

        Assert.IsFalse(found);
        Assert.AreEqual(0, reads, "the test runs before the distance, so a soldier of the warg's own side costs no position read");
    }

    [DataTestMethod]
    [DataRow(62f, 5f)]
    [DataRow(-54f, 5f)]
    [DataRow(5f, 62f)]
    [DataRow(5f, -54f)]
    public void AnyInRadius_AMatchInTheFarCellOfTheBox_IsFound(float x, float y)
    {
        // Cells -3 and 3 are the far edges of a 60 m query around (5, 5). The ring walk must reach each of the four sides.
        var far = new Point(x, y, 0f) { Side = 1 };
        var cells = SpatialGrid.BuildCells(new List<Point> { far }, Everyone, PositionOf, CellSize);
        Assert.IsTrue(Any(cells, new Vec3(5f, 5f, 0f), 60f, 0), "57 m away, in the outermost ring");
        Assert.IsFalse(Any(cells, new Vec3(5f, 5f, 0f), 50f, 0), "out of reach of a 50 m query");
    }

    [TestMethod]
    public void AnyInRadius_ReadsTheCenterCellBeforeAnyOuterRing()
    {
        var outer = new Point(45f, 5f, 0f) { Side = 1 };
        var inner = new Point(6f, 5f, 0f) { Side = 1 };
        var cells = SpatialGrid.BuildCells(new List<Point> { outer, inner }, Everyone, PositionOf, CellSize);
        var order = new List<Point>();
        Func<Point, Vec3> recording = point =>
        {
            order.Add(point);
            return point.P;
        };

        SpatialGrid.AnyInRadius(cells, new Vec3(5f, 5f, 0f), 60f, CellSize, recording, OtherSide, new SideState(0));

        CollectionAssert.AreEqual(new[] { inner }, order, "the center cell answers first and the walk stops there");
    }

    [TestMethod]
    public void AnyInRadius_ManyCalls_AllocateNothing()
    {
        Assert.IsTrue(AllocationCounter.Available, "without the counter this test proves nothing");
        var points = new List<Point>();
        for (int i = -3; i <= 3; i++)
        for (int j = -3; j <= 3; j++)
            points.Add(new Point(i * CellSize + 10f, j * CellSize + 10f, 0f) { Side = (i + j) % 2 == 0 ? 0 : 1 });
        var cells = SpatialGrid.BuildCells(points, Everyone, PositionOf, CellSize);
        var center = new Vec3(5f, 5f, 0f);

        int answers = 0;
        answers += Any(cells, center, 60f, 0) ? 1 : 0;
        // A collection that another thread starts gives back the rest of this thread's 8 KB block, and the counter then counts it. What the path allocates shows in every run.
        long allocated = long.MaxValue;
        for (int run = 0; run < 5 && allocated != 0; run++)
        {
            long before = AllocationCounter.ReadOrZero();
            for (int call = 0; call < 2000; call++)
            {
                answers += Any(cells, center, 60f, call % 2) ? 1 : 0;
                answers += Any(cells, center, 10f, call % 2) ? 1 : 0;
            }

            allocated = Math.Min(allocated, AllocationCounter.ReadOrZero() - before);
        }

        Assert.AreEqual(0, allocated, "bytes for 4000 calls of a static test and a struct state");
        Assert.IsTrue(answers > 0, "the calls answered yes at least once, so the walk ran");
    }
}
