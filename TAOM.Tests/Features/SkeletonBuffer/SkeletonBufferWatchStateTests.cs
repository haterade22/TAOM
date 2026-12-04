// Adapted from yotthani's VanillaTuning (MIT, (c) 2026 yotthani), frame-buffer-guard and frame-buffer-watch.
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.SkeletonBuffer;

namespace TAOM.Tests.Features.SkeletonBuffer;

/// <summary>The watch's peak tracking for both pools and its one-time warning level.</summary>
[TestClass]
public class SkeletonBufferWatchStateTests
{
    [TestMethod]
    public void RecordPeak_FirstReading_BecomesThePeakWithItsContext()
    {
        var state = new SkeletonBufferWatchState();

        Assert.IsTrue(state.IsNewPeak(1200));
        state.RecordPeak(1200, 3.5, 640);

        Assert.IsTrue(state.HasSamples);
        Assert.AreEqual(1200, state.PeakFill);
        Assert.AreEqual(640, state.PeakAgents);
        Assert.AreEqual(3.5, state.PeakSeconds, 1e-9);
    }

    [TestMethod]
    public void RecordPeak_FirstReadingOfZero_StillCountsAsASample()
    {
        var state = new SkeletonBufferWatchState();

        Assert.IsTrue(state.IsNewPeak(0));
        state.RecordPeak(0, 0.1, 0);

        Assert.IsTrue(state.HasSamples);
        Assert.AreEqual(0, state.PeakFill);
    }

    [TestMethod]
    public void IsNewPeak_NoReadingYet_HasNoSamplesAndAcceptsAnyFill()
    {
        var state = new SkeletonBufferWatchState();
        Assert.IsFalse(state.HasSamples);
        Assert.IsTrue(state.IsNewPeak(0));
    }

    [TestMethod]
    public void RecordPeak_HigherReading_ReplacesThePeakAndItsContext()
    {
        var state = new SkeletonBufferWatchState();
        state.RecordPeak(1200, 3.5, 640);

        Assert.IsTrue(state.IsNewPeak(30000));
        state.RecordPeak(30000, 40.0, 1650);

        Assert.AreEqual(30000, state.PeakFill);
        Assert.AreEqual(1650, state.PeakAgents);
        Assert.AreEqual(40.0, state.PeakSeconds, 1e-9);
    }

    [TestMethod]
    public void IsNewPeak_LowerOrEqualReading_IsFalse_AndHigherIsTrue()
    {
        var state = new SkeletonBufferWatchState();
        state.RecordPeak(30000, 40.0, 1650);

        Assert.IsFalse(state.IsNewPeak(29999));
        Assert.IsFalse(state.IsNewPeak(30000));
        Assert.IsTrue(state.IsNewPeak(30001));
        Assert.AreEqual(30000, state.PeakFill);
        Assert.AreEqual(1650, state.PeakAgents);
        Assert.AreEqual(40.0, state.PeakSeconds, 1e-9);
    }

    [TestMethod]
    public void Percent_AndSkeletons_AreDerivedFromThePeak()
    {
        var state = new SkeletonBufferWatchState();
        state.RecordPeak(41230, 38.2, 1650);

        Assert.AreEqual(62.9, state.PeakPercent, 0.05);
        Assert.AreEqual(1472, state.PeakSkeletons);   // 41230 / 28
        Assert.AreEqual(65536, SkeletonBufferWatchState.Capacity);
        Assert.AreEqual(28, SkeletonBufferWatchState.EntriesPerSkeleton);
    }

    [TestMethod]
    public void TakeWarning_BelowNinetyPercent_IsFalse()
    {
        var state = new SkeletonBufferWatchState();
        state.RecordPeak(58982, 10, 1);   // 89.9985 %

        Assert.IsFalse(state.TakeWarning(guarded: false));
    }

    [TestMethod]
    public void TakeWarning_AtNinetyPercentWithoutAGuard_IsTrueOnceOnly()
    {
        var state = new SkeletonBufferWatchState();
        state.RecordPeak(58983, 10, 1);

        Assert.IsTrue(state.TakeWarning(guarded: false));
        Assert.IsFalse(state.TakeWarning(guarded: false));
        state.RecordPeak(65000, 11, 1);
        Assert.IsFalse(state.TakeWarning(guarded: false), "once per mission");
    }

    [TestMethod]
    public void TakeWarning_AtNinetyPercentWithAGuard_IsFalse()
    {
        var state = new SkeletonBufferWatchState();
        state.RecordPeak(65000, 10, 1);

        Assert.IsFalse(state.TakeWarning(guarded: true));
    }

    [TestMethod]
    public void TakeWarning_AGuardedCallDoesNotSpendTheOneWarning()
    {
        var state = new SkeletonBufferWatchState();
        state.RecordPeak(65000, 10, 1);

        Assert.IsFalse(state.TakeWarning(guarded: true));
        Assert.IsTrue(state.TakeWarning(guarded: false));
    }

    [TestMethod]
    public void ObservePool2_KeepsItsOwnPeakApartFromPool1()
    {
        var state = new SkeletonBufferWatchState();
        state.RecordPeak(30000, 1.0, 5);

        state.ObservePool2(70000);
        state.ObservePool2(60000);

        Assert.IsTrue(state.Pool2HasSamples);
        Assert.AreEqual(70000, state.Pool2PeakFill);
        Assert.AreEqual(30000, state.PeakFill);
    }

    [TestMethod]
    public void ObservePool2_NoReadingYet_HasNoSamples()
    {
        Assert.IsFalse(new SkeletonBufferWatchState().Pool2HasSamples);
    }

    [TestMethod]
    public void ObservePool2_AFirstReadingOfZero_StillCountsAsASample()
    {
        var state = new SkeletonBufferWatchState();

        state.ObservePool2(0);

        Assert.IsTrue(state.Pool2HasSamples);
    }

    [TestMethod]
    public void Pool2Percent_IsAgainstItsOwnCapacity()
    {
        var state = new SkeletonBufferWatchState();
        state.ObservePool2(131072);

        Assert.AreEqual(262144, SkeletonBufferWatchState.Pool2Capacity);
        Assert.AreEqual(50.0, state.Pool2PeakPercent, 1e-9);
    }

    [TestMethod]
    public void Pool1OverNinety_IsTrueFrom58983EntriesAndNotBefore()
    {
        var state = new SkeletonBufferWatchState();
        state.RecordPeak(58982, 1.0, 1);
        Assert.IsFalse(state.Pool1OverNinety);

        state.RecordPeak(58983, 2.0, 1);

        Assert.IsTrue(state.Pool1OverNinety);
    }

    [TestMethod]
    public void Pool2OverNinety_IsTrueFrom235930EntriesAndNotBefore()
    {
        var state = new SkeletonBufferWatchState();
        state.ObservePool2(235929);
        Assert.IsFalse(state.Pool2OverNinety);

        state.ObservePool2(235930);

        Assert.IsTrue(state.Pool2OverNinety);
    }

    [TestMethod]
    public void TakeWarning_ReadsPool1OnlyAndIgnoresAFullPool2()
    {
        var state = new SkeletonBufferWatchState();
        state.RecordPeak(100, 1.0, 1);
        state.ObservePool2(262000);

        Assert.IsFalse(state.TakeWarning(guarded: false));
    }

    [TestMethod]
    public void ObservePool1Threshold_Reports75_90_100OnceEach()
    {
        var state = new SkeletonBufferWatchState();

        Assert.AreEqual(0, state.ObservePool1Threshold(49151));
        Assert.AreEqual(75, state.ObservePool1Threshold(49152));
        Assert.AreEqual(0, state.ObservePool1Threshold(55000));
        Assert.AreEqual(90, state.ObservePool1Threshold(58983));
        Assert.AreEqual(0, state.ObservePool1Threshold(60000));
        Assert.AreEqual(100, state.ObservePool1Threshold(65536));
        Assert.AreEqual(0, state.ObservePool1Threshold(65536));
    }

    [TestMethod]
    public void ObservePool1Threshold_JumpPast75To90_Reports90OnceAndNever75Later()
    {
        var state = new SkeletonBufferWatchState();

        Assert.AreEqual(90, state.ObservePool1Threshold(60000));
        Assert.AreEqual(0, state.ObservePool1Threshold(50000));
        Assert.AreEqual(100, state.ObservePool1Threshold(65536));
    }

    [TestMethod]
    public void ObservePool2Threshold_UsesPool2Capacity()
    {
        var state = new SkeletonBufferWatchState();

        Assert.AreEqual(0, state.ObservePool2Threshold(196607));
        Assert.AreEqual(75, state.ObservePool2Threshold(196608));
        Assert.AreEqual(90, state.ObservePool2Threshold(235930));
        Assert.AreEqual(100, state.ObservePool2Threshold(262144));
    }

    [TestMethod]
    public void ObserveExtra_TracksAllFiveAddedTablesPeaksAndThresholds()
    {
        var state = new SkeletonBufferWatchState();
        Assert.AreEqual(5, SkeletonBufferWatchState.ExtraTables.Length);
        Assert.IsFalse(state.AnyExtraHasSamples);

        Assert.AreEqual(0, state.ObserveExtra(0, 1000));
        Assert.AreEqual(75, state.ObserveExtra(2, 98304));
        Assert.AreEqual(0, state.ObserveExtra(2, 50000));
        Assert.AreEqual(90, state.ObserveExtra(3, 943719));

        Assert.IsTrue(state.AnyExtraHasSamples);
        Assert.IsTrue(state.AnyExtraOverNinety);
        Assert.AreEqual(1000, state.ExtraPeakFill(0));
        Assert.AreEqual(98304, state.ExtraPeakFill(2));
        Assert.AreEqual(75.0, state.ExtraPeakPercent(2), 1e-6);
        Assert.IsFalse(state.ExtraHasSamples(1));
    }

    [TestMethod]
    public void TakeFirstRefusal_IsTrueOncePerPool()
    {
        var state = new SkeletonBufferWatchState();

        Assert.IsTrue(state.TakeFirstRefusal(1));
        Assert.IsFalse(state.TakeFirstRefusal(1));
        Assert.IsTrue(state.TakeFirstRefusal(2));
        Assert.IsFalse(state.TakeFirstRefusal(2));
    }
}
