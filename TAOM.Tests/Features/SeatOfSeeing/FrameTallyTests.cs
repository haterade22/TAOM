using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>The frame time record of a trial step: the count, the mean, the share marks and the slow frames, from the real seconds of each frame.</summary>
[TestClass]
public class FrameTallyTests
{
    private static FrameTally Of(params float[] frames)
    {
        var tally = new FrameTally();
        foreach (var frame in frames)
            tally.Add(frame);
        return tally;
    }

    [TestMethod]
    public void AnEmptyTally_HasNoFrames_AndNoNumbers()
    {
        var tally = new FrameTally();

        Assert.AreEqual(0, tally.Frames);
        Assert.IsTrue(float.IsNaN(tally.MeanMs));
        Assert.IsTrue(float.IsNaN(tally.FramesPerSecond));
        Assert.IsTrue(float.IsNaN(tally.ShareMarkMs(0.95f)));
        Assert.AreEqual(0f, tally.SlowestMs);
        Assert.AreEqual(0, tally.SlowFrames);
    }

    [TestMethod]
    public void TheMean_AndTheRate_ComeFromTheSumOfTheFrames()
    {
        var tally = Of(0.010f, 0.020f, 0.030f);

        Assert.AreEqual(3, tally.Frames);
        Assert.AreEqual(20f, tally.MeanMs, 0.01f);
        Assert.AreEqual(50f, tally.FramesPerSecond, 0.01f);
        Assert.AreEqual(30f, tally.SlowestMs, 0.01f);
    }

    [TestMethod]
    public void AShareMark_IsTheUpperEdgeOfTheMillisecondThatHoldsTheFrameAtThatShare()
    {
        var tally = new FrameTally();
        for (var i = 0; i < 95; i++)
            tally.Add(0.0105f);
        for (var i = 0; i < 5; i++)
            tally.Add(0.0405f);

        Assert.AreEqual(11f, tally.ShareMarkMs(0.5f));
        Assert.AreEqual(11f, tally.ShareMarkMs(0.95f));
        Assert.AreEqual(41f, tally.ShareMarkMs(0.99f));
    }

    [DataTestMethod]
    [DataRow(0f)]
    [DataRow(-0.5f)]
    [DataRow(1.01f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    public void AShareThatIsNotAboveZeroAndAtMostOne_HasNoMark(float share)
    {
        Assert.IsTrue(float.IsNaN(Of(0.010f, 0.020f).ShareMarkMs(share)));
    }

    [TestMethod]
    public void TheWholeShare_IsTheMillisecondOfTheSlowestFrame()
    {
        Assert.AreEqual(21f, Of(0.0105f, 0.0205f).ShareMarkMs(1f));
    }

    [TestMethod]
    public void TheSlowestFrame_IsReportedWithTheSecondsOfTheTallyAtWhichItBegan()
    {
        var tally = Of(0.010f, 0.020f, 0.500f, 0.010f);

        Assert.AreEqual(0.030f, tally.SlowestAtSeconds, 0.0001f);
    }

    [TestMethod]
    public void OfTwoFramesOfTheSameLength_TheFirstIsTheSlowest()
    {
        var tally = Of(0.050f, 0.010f, 0.050f);

        Assert.AreEqual(0f, tally.SlowestAtSeconds, 0.0001f);
    }

    [TestMethod]
    public void AnEmptyTally_HasNoTimeOfASlowestFrame()
    {
        Assert.IsTrue(float.IsNaN(new FrameTally().SlowestAtSeconds));
    }

    [TestMethod]
    public void AFrameBeyondTheTable_IsKept_AndItsShareMarkIsTheSlowestFrame()
    {
        var tally = Of(0.010f, 0.900f);

        Assert.AreEqual(900f, tally.SlowestMs, 0.01f);
        Assert.AreEqual(900f, tally.ShareMarkMs(0.99f), 0.01f);
    }

    [TestMethod]
    public void ASlowFrame_IsOneLongerThanTheThirtyFramesASecondLimit()
    {
        var tally = Of(0.016f, 0.033f, 0.034f, 0.100f);

        Assert.AreEqual(2, tally.SlowFrames);
    }

    [DataTestMethod]
    [DataRow(0f)]
    [DataRow(-0.01f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    public void AFrameThatIsNoPositiveNumber_IsNotCounted(float frame)
    {
        var tally = Of(0.010f, frame);

        Assert.AreEqual(1, tally.Frames);
        Assert.AreEqual(10f, tally.MeanMs, 0.01f);
    }
}
