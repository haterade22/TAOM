using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.MapTour;

namespace TAOM.Tests.Features.MapTour;

[TestClass]
public class MapTourMeasureTests
{
    private static MapTourThreadTimes Times(double process, params (int Id, double Ms)[] threads) =>
        new(1, threads.ToDictionary(t => t.Id, t => t.Ms), process);

    [TestMethod]
    public void FramesOf_HundredFrames_GivesTheNearestRankPercentiles()
    {
        var frames = MapTourFrames.Of(Enumerable.Range(1, 100).Reverse().Select(i => (double)i).ToList());

        Assert.AreEqual(100, frames.Count);
        Assert.AreEqual(50.5, frames.Mean, 1e-9);
        Assert.AreEqual(50.0, frames.P50);
        Assert.AreEqual(95.0, frames.P95);
        Assert.AreEqual(99.0, frames.P99);
        Assert.AreEqual(100.0, frames.Max);
        Assert.AreEqual(67, frames.Over33);
    }

    [TestMethod]
    public void FramesOf_OneFrame_IsEveryNumber()
    {
        var frames = MapTourFrames.Of(new List<double> { 7.0 });

        Assert.AreEqual(1, frames.Count);
        Assert.AreEqual(7.0, frames.P50);
        Assert.AreEqual(7.0, frames.P99);
        Assert.AreEqual(7.0, frames.Max);
        Assert.AreEqual(0, frames.Over33);
    }

    [TestMethod]
    public void FramesOf_LeavesItsInputInOrder()
    {
        var source = new List<double> { 3.0, 1.0, 2.0 };

        MapTourFrames.Of(source);

        CollectionAssert.AreEqual(new[] { 3.0, 1.0, 2.0 }, source);
    }

    [TestMethod]
    public void CpuBetween_ReportsTheMainThreadAndTheTwoBusiestOthersForEachFrame()
    {
        var cpu = MapTourCpu.Between(
            Times(1000, (1, 100), (2, 500), (3, 10), (4, 0)),
            Times(1900, (1, 300), (2, 900), (3, 110), (4, 5)), 100);

        Assert.AreEqual(2.0, cpu.Main, 1e-9);
        Assert.AreEqual(2, cpu.SecondThreadId);
        Assert.AreEqual(4.0, cpu.Second, 1e-9);
        Assert.AreEqual(3, cpu.ThirdThreadId);
        Assert.AreEqual(1.0, cpu.Third, 1e-9);
        Assert.AreEqual(9.0, cpu.Process, 1e-9);
    }

    [TestMethod]
    public void CpuBetween_TheMainThreadIsTheBusiest_IsNotAlsoTheSecond()
    {
        var cpu = MapTourCpu.Between(Times(0, (1, 0), (2, 0)), Times(0, (1, 900), (2, 10)), 10);

        Assert.AreEqual(90.0, cpu.Main, 1e-9);
        Assert.AreEqual(2, cpu.SecondThreadId);
    }

    [TestMethod]
    public void CpuBetween_AThreadThatStartedInsideTheWindow_CountsFromZero()
    {
        var cpu = MapTourCpu.Between(Times(0, (1, 0)), Times(50, (1, 10), (9, 40)), 10);

        Assert.AreEqual(9, cpu.SecondThreadId);
        Assert.AreEqual(4.0, cpu.Second, 1e-9);
    }

    [TestMethod]
    public void CpuBetween_AThreadThatEnded_IsIgnored()
    {
        var cpu = MapTourCpu.Between(Times(0, (1, 0), (2, 5000)), Times(50, (1, 10)), 10);

        Assert.AreEqual(0, cpu.SecondThreadId);
        Assert.AreEqual(0.0, cpu.Second);
        Assert.AreEqual(0.0, cpu.Third);
    }

    [TestMethod]
    public void CpuBetween_AReusedThreadId_CountsFromZero()
    {
        var cpu = MapTourCpu.Between(Times(0, (1, 0), (2, 5000)), Times(50, (1, 10), (2, 30)), 10);

        Assert.AreEqual(3.0, cpu.Second, 1e-9);
    }

    [TestMethod]
    public void CpuOfThread_FollowsTheIdAndNotTheRank()
    {
        var cpu = MapTourCpu.Between(Times(0, (1, 0)), Times(0, (1, 10), (2, 20), (3, 30)), 10);

        Assert.AreEqual(2.0, cpu.OfThread(2), 1e-9);
        Assert.AreEqual(0.0, cpu.OfThread(77));
    }
}
