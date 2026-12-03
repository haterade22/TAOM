using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.SiegeGateLink.Domain;

namespace TAOM.Tests.Features.SiegeGateLink;

[TestClass]
public class GateSquadProgressTests
{
    [TestMethod]
    public void Observe_ArrivesLate_GetsItsFullTimeAtTheGate()
    {
        var progress = new GateSquadProgress(30d);
        progress.Start(0f, 100f);
        Assert.IsNull(progress.Observe(1f, 100f, true, false));
        Assert.IsNull(progress.Observe(100f, 100f, true, true));
        Assert.IsNull(progress.Observe(120f, 100f, true, true));
        Assert.IsNull(progress.Observe(129.5f, 100f, true, true));
        Assert.AreEqual("no-progress", progress.Observe(130f, 100f, true, true));
    }

    [DataTestMethod]
    [DataRow(30d, 120f)]
    [DataRow(200d, 200f)]
    public void Observe_NeverAtTheGate_StopsAtTheLongerLimit(double giveUpSeconds, float limit)
    {
        var progress = new GateSquadProgress(giveUpSeconds);
        progress.Start(0f, 100f);
        Assert.IsNull(progress.Observe(limit - 0.5f, 100f, true, false));
        Assert.AreEqual("no-arrival", progress.Observe(limit, 100f, true, false));
    }

    [TestMethod]
    public void Reset_AfterALongAttempt_GivesTheNextOneFreshClocks()
    {
        var progress = new GateSquadProgress(30d);
        progress.Start(0f, 100f);
        Assert.IsNull(progress.Observe(29f, 100f, true, true));
        progress.Reset();
        progress.Start(200f, 100f);
        Assert.IsNull(progress.Observe(229f, 100f, true, true));
        Assert.AreEqual("no-progress", progress.Observe(230f, 100f, true, true));
    }

    [TestMethod]
    public void Observe_FlatHitPoints_GivesUpAtConfiguredLimit()
    {
        var progress = new GateSquadProgress(30);
        progress.Start(10, 1000);
        Assert.IsNull(progress.Observe(39.5f, 1000, true));
        Assert.AreEqual("no-progress", progress.Observe(40, 1000, true));
    }

    [TestMethod]
    public void Observe_FallingHitPoints_RestartsNoProgressClock()
    {
        var progress = new GateSquadProgress(30);
        progress.Start(0, 1000);
        Assert.IsNull(progress.Observe(29, 900, true));
        Assert.IsNull(progress.Observe(58.5f, 900, true));
        Assert.AreEqual("no-progress", progress.Observe(59, 900, true));
    }

    [TestMethod]
    public void Observe_HitPointsRise_DoesNotRestartNoProgressClock()
    {
        var progress = new GateSquadProgress(30);
        progress.Start(0, 1000);
        Assert.IsNull(progress.Observe(20, 1100, true));
        Assert.AreEqual("no-progress", progress.Observe(30, 1100, true));
    }

    [TestMethod]
    public void Observe_NoReachableSlot_GivesUpAfterTenSeconds()
    {
        var progress = new GateSquadProgress(30);
        progress.Start(0, 1000);
        Assert.IsNull(progress.Observe(0, 1000, false));
        Assert.IsNull(progress.Observe(9.5f, 1000, false));
        Assert.AreEqual("unreachable", progress.Observe(10, 1000, false));
    }

    [TestMethod]
    public void Observe_ReachabilityRecovers_RestartsUnreachableClock()
    {
        var progress = new GateSquadProgress(30);
        progress.Start(0, 1000);
        Assert.IsNull(progress.Observe(0, 1000, false));
        Assert.IsNull(progress.Observe(9, 1000, true));
        Assert.IsNull(progress.Observe(10, 1000, false));
        Assert.IsNull(progress.Observe(19.5f, 1000, false));
        Assert.AreEqual("unreachable", progress.Observe(20, 1000, false));
    }

    [TestMethod]
    public void Observe_BothLimitsReached_ReportsUnreachable()
    {
        var progress = new GateSquadProgress(10);
        progress.Start(0, 1000);
        progress.Observe(0, 1000, false);
        Assert.AreEqual("unreachable", progress.Observe(10, 1000, false));
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    public void Observe_InvalidHitPoints_DoesNotCountAsDamage(float hp)
    {
        var progress = new GateSquadProgress(30);
        progress.Start(0, 1000);
        Assert.IsNull(progress.Observe(29, hp, true));
        Assert.AreEqual("no-progress", progress.Observe(30, 1000, true));
    }

    [TestMethod]
    public void Observe_NaNTime_DoesNotResetNoProgressClock()
    {
        var progress = new GateSquadProgress(30);
        progress.Start(0, 1000);
        Assert.IsNull(progress.Observe(float.NaN, 900, true));
        Assert.AreEqual("no-progress", progress.Observe(30, 1000, true));
    }

    [TestMethod]
    public void Observe_NoSquadYet_DoesNotStartNoProgressClock()
    {
        var progress = new GateSquadProgress(5);
        progress.Start(0, 1000);
        Assert.IsNull(progress.Observe(0, 1000, false, false));
        Assert.IsNull(progress.Observe(9, 1000, true, false));
        Assert.IsNull(progress.Observe(10, 1000, true, true));
        Assert.IsNull(progress.Observe(14.5f, 1000, true, true));
        Assert.AreEqual("no-progress", progress.Observe(15, 1000, true, true));
    }

    [TestMethod]
    public void Observe_NoSquadAndUnreachable_StillGivesUpAtTenSeconds()
    {
        var progress = new GateSquadProgress(30);
        progress.Start(0, 1000);
        Assert.IsNull(progress.Observe(0, 1000, false, false));
        Assert.AreEqual("unreachable", progress.Observe(10, 1000, false, false));
    }

    [TestMethod]
    public void Reset_ActiveAttempt_ClearsBothClocksUntilRestarted()
    {
        var progress = new GateSquadProgress(30);
        progress.Start(0, 1000);
        progress.Observe(0, 1000, false);
        progress.Reset();
        Assert.IsNull(progress.Observe(100, 1000, false));
        progress.Start(100, 1000);
        Assert.IsNull(progress.Observe(100, 1000, false));
        Assert.IsNull(progress.Observe(109.5f, 1000, false));
        Assert.AreEqual("unreachable", progress.Observe(110, 1000, false));
    }
}
