using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.Library;
using TAOM.Client.Adapters;
using TAOM.Features.OrderFlagColour;

namespace TAOM.Tests.Features.OrderFlagColour;

/// <summary>
/// The size of each order marker: 0.7 m up close, larger with the camera's distance so it reads from the Seat's height, and never so large that
/// neighbouring soldiers' arrowheads overlap. Pure arithmetic; the look is an in-game row.
/// </summary>
[TestClass]
public class OrderMarkerSizeTests
{
    private const float Tolerance = 1e-4f;

    // Infantry at unit spacing 2 with a bipedal radius of 0.38 m: diameter 0.76, interval 0.76, distance 0.8 (Formation.cs:3096-3108).
    private const float FilePitch = 1.52f;
    private const float RankPitch = 1.56f;

    [DataTestMethod]
    [DataRow(0f)]
    [DataRow(10f)]
    [DataRow(25f)]
    public void UpClose_TheMarkerKeepsItsOwnSize(float distance) =>
        Assert.AreEqual(1f, OrderMarkerSize.Scale(distance, OrderMarkerSize.MaxScale), Tolerance);

    [TestMethod]
    public void FurtherOut_TheMarkerGrowsWithTheDistance()
    {
        Assert.AreEqual(2f, OrderMarkerSize.Scale(50f, OrderMarkerSize.MaxScale), Tolerance);
        Assert.AreEqual(4f, OrderMarkerSize.Scale(100f, OrderMarkerSize.MaxScale), Tolerance);
    }

    [TestMethod]
    public void FarAway_TheMarkerStopsAtSixTimesItsSize() =>
        Assert.AreEqual(6f, OrderMarkerSize.Scale(1000f, OrderMarkerSize.MaxScale), Tolerance);

    [TestMethod]
    public void TheCap_KeepsNeighbouringArrowheadsApart_AcrossTheRankAndDownTheFile()
    {
        var cap = OrderMarkerSize.Cap(FilePitch, RankPitch);
        var scale = OrderMarkerSize.Scale(1000f, cap);

        Assert.AreEqual(cap, scale, Tolerance, "far away the soldier spacing decides");
        Assert.IsTrue(OrderMarkerSize.Width * scale <= FilePitch + Tolerance, $"width {OrderMarkerSize.Width * scale} fits the file pitch");
        Assert.IsTrue(OrderMarkerSize.Length * scale <= RankPitch + Tolerance, $"length {OrderMarkerSize.Length * scale} fits the rank pitch");
        Assert.IsTrue(scale > 2f, "a line at normal spacing still more than doubles");
    }

    [TestMethod]
    public void ATightFormation_NeverShrinksTheMarkerBelowItsOwnSize() =>
        Assert.AreEqual(1f, OrderMarkerSize.Scale(1000f, OrderMarkerSize.Cap(0.5f, 0.5f)), Tolerance);

    [DataTestMethod]
    [DataRow(0f, 0f)]
    [DataRow(float.NaN, float.NaN)]
    [DataRow(-1f, float.PositiveInfinity)]
    public void NoKnownSpacing_LeavesOnlyTheDistanceCap(float file, float rank) =>
        Assert.AreEqual(OrderMarkerSize.MaxScale, OrderMarkerSize.Cap(file, rank), Tolerance);

    [TestMethod]
    public void OneKnownPitch_AloneSetsTheCap() =>
        Assert.AreEqual(RankPitch / OrderMarkerSize.Length, OrderMarkerSize.Cap(float.NaN, RankPitch), Tolerance);

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(-5f)]
    public void ABadDistance_KeepsTheMarkerAtItsOwnSize(float distance) =>
        Assert.AreEqual(1f, OrderMarkerSize.Scale(distance, OrderMarkerSize.MaxScale), Tolerance);

    [TestMethod]
    public void TheFootprint_IsTheArrowheadsOwnShape()
    {
        Assert.AreEqual(0.7f, OrderMarkerSize.Length, Tolerance);
        Assert.AreEqual(0.52f, OrderMarkerSize.Width, Tolerance);
    }

    [TestMethod]
    public void TheFrame_ScalesTheGroundAxesOnly_SoTheLiftAboveTheGroundStays()
    {
        var frame = OrderMarkerFacing.Frame(new Vec3(1f, 2f, 3f), 0f, 1f, 3f);

        Assert.AreEqual(3f, frame.rotation.s.Length, Tolerance);
        Assert.AreEqual(3f, frame.rotation.f.Length, Tolerance);
        Assert.AreEqual(1f, frame.rotation.u.Length, Tolerance);
        Assert.AreEqual(1f, frame.rotation.f.y / 3f, Tolerance, "still faces the facing");
        Assert.AreEqual(3f, frame.origin.z, Tolerance);
    }

    [TestMethod]
    public void Smaller_IgnoresNonPositiveAndNonFinitePitches_InEitherOrder()
    {
        Assert.AreEqual(FilePitch, OrderMarkerSizing.Smaller(FilePitch, 0f), Tolerance);
        Assert.AreEqual(FilePitch, OrderMarkerSizing.Smaller(OrderMarkerSizing.Smaller(float.NaN, 0f), FilePitch), Tolerance);
        Assert.AreEqual(FilePitch, OrderMarkerSizing.Smaller(FilePitch, -1f), Tolerance);
        Assert.AreEqual(FilePitch, OrderMarkerSizing.Smaller(FilePitch, float.NegativeInfinity), Tolerance);
        Assert.AreEqual(FilePitch, OrderMarkerSizing.Smaller(FilePitch, float.PositiveInfinity), Tolerance);
        Assert.AreEqual(FilePitch, OrderMarkerSizing.Smaller(FilePitch, float.NaN), Tolerance);
        Assert.AreEqual(1.2f, OrderMarkerSizing.Smaller(FilePitch, 1.2f), Tolerance);
    }
}
