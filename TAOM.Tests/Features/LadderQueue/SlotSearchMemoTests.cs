using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.LadderQueue;

namespace TAOM.Tests.Features.LadderQueue;

[TestClass]
public class SlotSearchMemoTests
{
    [TestCleanup]
    public void Cleanup() => SlotSearchMemo.EndSearch();

    private static SlotSearchMemo Begin()
    {
        SlotSearchMemo.BeginSearch();
        return SlotSearchMemo.Open!;
    }

    [TestMethod]
    public void TryGet_StoredSlot_ReturnsItsScoreAndChosenSlot()
    {
        var memo = Begin();
        memo.Store(7, -2.5f, 3, memo.StartScoring());

        Assert.IsTrue(memo.TryGet(7, out float score, out int slot));
        Assert.AreEqual((-2.5f, 3), (score, slot));
        Assert.IsFalse(memo.TryGet(6, out _, out _));
    }

    [TestMethod]
    public void TryGet_SlotZeroAndSlotPastTheFirstArray_AreKept()
    {
        var memo = Begin();
        memo.Store(0, 1f, 0, memo.StartScoring());
        memo.Store(5000, 2f, 5000, memo.StartScoring());

        Assert.IsTrue(memo.TryGet(0, out _, out _));
        Assert.IsTrue(memo.TryGet(5000, out _, out _));
    }

    [TestMethod]
    public void NegativeSlot_IsNeitherKeptNorFound()
    {
        var memo = Begin();
        memo.Store(-1, 1f, 0, memo.StartScoring());

        Assert.IsFalse(memo.TryGet(-1, out _, out _));
    }

    [TestMethod]
    public void BeginSearch_ForgetsTheLastSearch()
    {
        var memo = Begin();
        memo.Store(7, 1f, 7, memo.StartScoring());

        memo = Begin();

        Assert.IsFalse(memo.TryGet(7, out _, out _));
        Assert.AreEqual((0d, 0), (memo.EngineCalls, memo.SlotsScored));
    }

    [TestMethod]
    public void EngineCalls_AHitCostsWhatItsScoringCost()
    {
        var memo = Begin();
        double parent = memo.StartScoring();
        memo.Store(1, 1f, 1, memo.StartScoring());
        memo.Store(0, 1f, 0, parent);

        memo.TryGet(0, out _, out _);

        Assert.AreEqual((4d, 2), (memo.EngineCalls, memo.SlotsScored));
    }

    [TestMethod]
    public void EndSearch_WithNoSearchOpen_ReturnsNull()
    {
        Begin();

        Assert.IsNotNull(SlotSearchMemo.EndSearch());
        Assert.IsNull(SlotSearchMemo.EndSearch());
        Assert.IsNull(SlotSearchMemo.Open);
    }

    [TestMethod]
    public void AnOpenSearch_IsNotSeenByAnotherThread()
    {
        Begin();
        SlotSearchMemo? seen = SlotSearchMemo.Open;
        var other = new Thread(() => seen = SlotSearchMemo.Open);

        other.Start();
        other.Join();

        Assert.IsNull(seen);
        Assert.IsNotNull(SlotSearchMemo.Open);
    }
}
