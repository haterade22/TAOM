using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.Warg;

namespace TAOM.Tests.Features.Warg;

/// <summary>The two process-wide bite counters the warg battle of the command trial reads (#1717): each counts its own event, and a reader takes differences.</summary>
[TestClass]
public class WargBiteCountsTests
{
    [TestMethod]
    public void CountStarted_AddsOneToStartedAndNothingToLanded()
    {
        long started = WargBiteCounts.Started;
        long landed = WargBiteCounts.Landed;

        WargBiteCounts.CountStarted();

        Assert.AreEqual(started + 1, WargBiteCounts.Started);
        Assert.AreEqual(landed, WargBiteCounts.Landed);
    }

    [TestMethod]
    public void CountLanded_AddsOneToLandedAndNothingToStarted()
    {
        long started = WargBiteCounts.Started;
        long landed = WargBiteCounts.Landed;

        WargBiteCounts.CountLanded();

        Assert.AreEqual(landed + 1, WargBiteCounts.Landed);
        Assert.AreEqual(started, WargBiteCounts.Started);
    }

    [TestMethod]
    public void Counts_FromManyThreads_LoseNone()
    {
        long started = WargBiteCounts.Started;

        System.Threading.Tasks.Parallel.For(0, 8, _ =>
        {
            for (int i = 0; i < 1000; i++)
                WargBiteCounts.CountStarted();
        });

        Assert.AreEqual(started + 8000, WargBiteCounts.Started, "a bite can start on any thread the engine picks");
    }
}
