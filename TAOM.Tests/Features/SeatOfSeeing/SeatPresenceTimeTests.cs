using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.SeatOfSeeing;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>The time buttons' mailbox and published state in <see cref="SeatPresence"/>.</summary>
[TestClass]
public class SeatPresenceTimeTests
{
    [TestInitialize]
    public void Setup() => SeatPresence.Set(true);

    [TestCleanup]
    public void Cleanup() => SeatPresence.Set(false);

    [TestMethod]
    public void TakeTime_NothingAsked_ReturnsFalse() => Assert.IsFalse(SeatPresence.TakeTime(out _));

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    public void TakeTime_AfterARequest_ReturnsTheKeyOnce(int asInt)
    {
        var key = (SeatTimeKey)asInt;
        SeatPresence.RequestTime(key);

        Assert.IsTrue(SeatPresence.TakeTime(out var taken));
        Assert.AreEqual(key, taken);
        Assert.IsFalse(SeatPresence.TakeTime(out _), "the mailbox is empty after a take");
    }

    [TestMethod]
    public void RequestTime_TwiceBeforeATake_KeepsTheSecond()
    {
        SeatPresence.RequestTime(SeatTimeKey.Quicken);
        SeatPresence.RequestTime(SeatTimeKey.Slow);

        Assert.IsTrue(SeatPresence.TakeTime(out var taken));
        Assert.AreEqual(SeatTimeKey.Slow, taken);
    }

    [TestMethod]
    public void RequestTime_NotSeated_IsIgnored()
    {
        SeatPresence.Set(false);

        SeatPresence.RequestTime(SeatTimeKey.Stay);

        Assert.IsFalse(SeatPresence.TakeTime(out _));
    }

    [TestMethod]
    public void Set_False_DropsAPendingRequest_AndTheHoverAndThePublishedState()
    {
        SeatPresence.RequestTime(SeatTimeKey.Stay);
        SeatPresence.SetPointerOverTimeButtons(true);
        SeatPresence.PublishTime(4, 5, true);

        SeatPresence.Set(false);
        SeatPresence.Set(true);

        Assert.IsFalse(SeatPresence.TakeTime(out _));
        Assert.IsFalse(SeatPresence.PointerOverTimeButtons);
        Assert.IsFalse(SeatPresence.TimeAllowed);
        Assert.AreEqual(SeatTimeLadder.Normal, SeatPresence.TimeIndex);
        Assert.AreEqual(SeatTimeLadder.Normal, SeatPresence.TimeCeiling);
    }

    [TestMethod]
    public void PublishTime_Seated_StoresTheThreeValues()
    {
        SeatPresence.PublishTime(3, 5, true);

        Assert.AreEqual(3, SeatPresence.TimeIndex);
        Assert.AreEqual(5, SeatPresence.TimeCeiling);
        Assert.IsTrue(SeatPresence.TimeAllowed);
    }

    [TestMethod]
    public void PublishTime_NotSeated_StoresNothing()
    {
        SeatPresence.Set(false);

        SeatPresence.PublishTime(3, 5, true);

        Assert.IsFalse(SeatPresence.TimeAllowed);
    }
}
