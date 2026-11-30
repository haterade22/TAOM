using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.OrderFlagColour;

namespace TAOM.Tests.Features.OrderFlagColour;

/// <summary>
/// The arrowhead each order marker draws, and the facing it is turned to: the shape, the facing of a drawn line, the nearest formation's own
/// direction, and the heading along a queued route. Pure arithmetic; the look is an in-game row.
/// </summary>
[TestClass]
public class OrderArrowheadTests
{
    private const float Tolerance = 1e-5f;

    private static float SignedArea((float X, float Y) a, (float X, float Y) b, (float X, float Y) c) =>
        ((b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X)) / 2f;

    [TestMethod]
    public void TheShape_IsTwoTrianglesWoundCounterClockwiseFromAbove()
    {
        var t = OrderArrowhead.Triangles;
        Assert.AreEqual(6, t.Count, "two triangles");
        for (var i = 0; i < t.Count; i += 3)
            Assert.IsTrue(SignedArea(t[i], t[i + 1], t[i + 2]) > 0f, $"triangle {i / 3} faces up");
    }

    [TestMethod]
    public void TheShape_PointsAlongLocalForward_AndIsBetweenSixtyAndEightyCentimetresLong()
    {
        var t = OrderArrowhead.Triangles;
        var length = t.Max(p => p.Y) - t.Min(p => p.Y);
        Assert.IsTrue(length >= 0.6f && length <= 0.8f, $"length {length}");
        var tip = t.OrderByDescending(p => p.Y).First();
        Assert.AreEqual(0f, tip.X, Tolerance, "the tip is on the centre line");
        Assert.IsTrue(t.Max(p => p.X) - t.Min(p => p.X) < length, "narrower than long, so it reads as an arrowhead");
    }

    [TestMethod]
    public void TheShape_IsMirrorSymmetric_AndCentredOnTheSoldiersPlace()
    {
        var t = OrderArrowhead.Triangles;
        foreach (var p in t)
            Assert.IsTrue(t.Any(q => System.Math.Abs(q.X + p.X) < Tolerance && System.Math.Abs(q.Y - p.Y) < Tolerance), $"mirror of {p}");
        Assert.AreEqual(0f, (t.Max(p => p.Y) + t.Min(p => p.Y)) / 2f, Tolerance);
    }

    [TestMethod]
    public void TheShape_HasANotch_SoItIsNotAPlainTriangle()
    {
        var t = OrderArrowhead.Triangles;
        var back = t.Min(p => p.Y);
        Assert.IsTrue(t.Any(p => p.X == 0f && p.Y > back + 0.05f && p.Y < t.Max(q => q.Y)), "a centre point raised above the back corners");
    }

    [TestMethod]
    public void TheLift_RaisesItAFewCentimetresOffTheGround()
    {
        Assert.IsTrue(OrderArrowhead.Lift > 0.02f && OrderArrowhead.Lift <= 0.15f);
    }

    [TestMethod]
    public void LineFacing_ALongLine_FacesItsLeftNormal_AsTheBaseGameDoes()
    {
        // OrderController.cs:1318 and :1382: formationDirection = new Vec2(-vec.y, vec.x).Normalized(), vec = end - begin.
        Assert.IsTrue(OrderArrowhead.LineFacing(10f, 0f, 3f, 1f, 0f, out var x, out var y));
        Assert.AreEqual(0f, x, Tolerance);
        Assert.AreEqual(1f, y, Tolerance);

        Assert.IsTrue(OrderArrowhead.LineFacing(0f, 4f, 3f, 1f, 0f, out x, out y));
        Assert.AreEqual(-1f, x, Tolerance);
        Assert.AreEqual(0f, y, Tolerance);
    }

    [TestMethod]
    public void LineFacing_AShortLineOrAClick_KeepsTheLargestFormationsDirection_Normalised()
    {
        // OrderController.cs:1234-1238: a short line is rebuilt across the largest formation's direction, so the facing is that direction.
        Assert.IsTrue(OrderArrowhead.LineFacing(1f, 0f, 3f, 0f, -2f, out var x, out var y));
        Assert.AreEqual(0f, x, Tolerance);
        Assert.AreEqual(-1f, y, Tolerance);
        Assert.IsTrue(OrderArrowhead.LineFacing(0f, 0f, 0.5f, 3f, 4f, out x, out y));
        Assert.AreEqual(0.6f, x, Tolerance);
        Assert.AreEqual(0.8f, y, Tolerance);
    }

    [TestMethod]
    public void LineFacing_NoUsableDirection_ReturnsFalse()
    {
        Assert.IsFalse(OrderArrowhead.LineFacing(0f, 0f, 1f, 0f, 0f, out _, out _));
        Assert.IsFalse(OrderArrowhead.LineFacing(float.NaN, 0f, 1f, float.NaN, 0f, out _, out _));
    }

    [TestMethod]
    public void MinLineLength_IsTheBaseGamesShortLineThreshold()
    {
        // OrderController.cs:1210-1217: shorter than the bipedal radius, or than the summed minimum widths plus 1.5 m gaps (vertical),
        // or than the widest formation (horizontal).
        Assert.AreEqual(13f, OrderArrowhead.MinLineLength(vertical: true, count: 3, sumMinimumWidth: 10f, maxWidth: 20f, bipedalRadius: 0.5f), Tolerance);
        Assert.AreEqual(20f, OrderArrowhead.MinLineLength(vertical: false, count: 3, sumMinimumWidth: 10f, maxWidth: 20f, bipedalRadius: 0.5f), Tolerance);
        Assert.AreEqual(0.5f, OrderArrowhead.MinLineLength(vertical: true, count: 1, sumMinimumWidth: 0.1f, maxWidth: 0.1f, bipedalRadius: 0.5f), Tolerance);
    }

    [TestMethod]
    public void Nearest_PicksTheFormationWhoseOrderPositionIsClosest()
    {
        var sources = new[] { new FacingSource(0f, 0f, 1f, 0f), new FacingSource(100f, 0f, 0f, 1f), new FacingSource(50f, 50f, -1f, 0f) };
        Assert.AreEqual(1, OrderArrowhead.Nearest(sources, 90f, 5f));
        Assert.AreEqual(0, OrderArrowhead.Nearest(sources, 2f, -3f));
        Assert.AreEqual(2, OrderArrowhead.Nearest(sources, 49f, 45f));
        Assert.AreEqual(-1, OrderArrowhead.Nearest(new FacingSource[0], 0f, 0f));
    }

    [TestMethod]
    public void RouteHeading_EachPointFacesTheLegThatArrivesAtIt_TheFirstTheLegThatLeavesIt()
    {
        var route = new[] { (0f, 0f), (10f, 0f), (10f, 5f) };
        Assert.IsTrue(OrderArrowhead.RouteHeading(route, 0, out var x, out var y));
        Assert.AreEqual((1f, 0f), (x, y));
        Assert.IsTrue(OrderArrowhead.RouteHeading(route, 1, out x, out y));
        Assert.AreEqual((1f, 0f), (x, y));
        Assert.IsTrue(OrderArrowhead.RouteHeading(route, 2, out x, out y));
        Assert.AreEqual(0f, x, Tolerance);
        Assert.AreEqual(1f, y, Tolerance);
    }

    [TestMethod]
    public void RouteHeading_ALonePointOrARepeatedPoint_HasNone()
    {
        Assert.IsFalse(OrderArrowhead.RouteHeading(new[] { (3f, 4f) }, 0, out _, out _));
        Assert.IsFalse(OrderArrowhead.RouteHeading(new[] { (3f, 4f), (3f, 4f) }, 1, out _, out _));
    }

    [TestMethod]
    public void Basis_TurnsLocalForwardOntoTheFacing_WithSideToItsRight()
    {
        // The engine's identity basis: s = +x, f = +y, u = +z. Facing north keeps it; facing east puts s at -y.
        OrderArrowhead.Basis(0f, 1f, out var sx, out var sy);
        Assert.AreEqual((1f, 0f), (sx, sy));
        OrderArrowhead.Basis(1f, 0f, out sx, out sy);
        Assert.AreEqual(0f, sx, Tolerance);
        Assert.AreEqual(-1f, sy, Tolerance);
    }
}
