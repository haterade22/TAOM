// Adapted from yotthani's VanillaTuning (MIT, (c) 2026 yotthani), frame-buffer-guard and frame-buffer-watch.
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.SkeletonBuffer;

namespace TAOM.Tests.Features.SkeletonBuffer;

/// <summary>The exact text of every <c>[SkeletonBuffer]</c> log line.</summary>
[TestClass]
public class SkeletonBufferLinesTests
{
    [TestMethod]
    public void Lines_GuardOn_ListsTheConfigurationOfEachPool()
    {
        Assert.AreEqual(
            "[SkeletonBuffer] guard ON pool 1: site=0x69D14 resume=0x69D21 cave=0x7FF5FFF00000 counter=0x7FF5FFF01000 scanMs=12.3 scan=cached",
            SkeletonBufferLines.GuardOn(1, 0x69D14, 0x69D21, 0x7FF5FFF00000, 0x7FF5FFF01000, 12.34, "cached"));
        Assert.AreEqual(
            "[SkeletonBuffer] guard ON pool 2: site=0x6AF50 resume=0x6AF5D cave=0x7FF5FFF00040 counter=0x7FF5FFF01040 scanMs=12.3 scan=scanned",
            SkeletonBufferLines.GuardOn(2, 0x6AF50, 0x6AF5D, 0x7FF5FFF00040, 0x7FF5FFF01040, 12.34, "scanned"));
    }

    [TestMethod]
    public void Lines_GuardOffPool_NamesThePoolAndTheReason()
    {
        Assert.AreEqual("[SkeletonBuffer] guard OFF pool 2: the guard signature matched nothing in .text",
            SkeletonBufferLines.GuardOffPool(2, "the guard signature matched nothing in .text"));
    }

    [TestMethod]
    public void Lines_GuardOff_NamesTheReason()
    {
        Assert.AreEqual("[SkeletonBuffer] guard OFF: setting off (MCM Skeleton Buffer Guard)",
            SkeletonBufferLines.GuardOff("setting off (MCM Skeleton Buffer Guard)"));
    }

    [TestMethod]
    public void Lines_Peak_WithAGuard_ListsEveryFigure()
    {
        var state = new SkeletonBufferWatchState();
        state.RecordPeak(41230, 38.24, 1650);

        Assert.AreEqual(
            "[SkeletonBuffer] mission peak: 41230 of 65536 entries (62.9 %), about 1472 skeletons, 1650 agents, 38.2 s into the mission; guard overflows this mission: 0",
            SkeletonBufferLines.Peak(state, SkeletonBufferLines.GuardOverflows(0), null));
    }

    [TestMethod]
    public void Lines_Peak_WithoutAGuard_SaysSo()
    {
        var state = new SkeletonBufferWatchState();
        state.RecordPeak(100, 1.0, 5);

        StringAssert.EndsWith(SkeletonBufferLines.Peak(state, SkeletonBufferLines.NoGuard, null),
            "; no guard installed");
    }

    [TestMethod]
    public void Lines_Peak_UsesInvariantCultureForDecimals()
    {
        var previous = System.Threading.Thread.CurrentThread.CurrentCulture;
        try
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            var state = new SkeletonBufferWatchState();
            state.RecordPeak(41230, 38.24, 1650);

            StringAssert.Contains(SkeletonBufferLines.Peak(state, SkeletonBufferLines.NoGuard, null), "(62.9 %)");
            StringAssert.Contains(SkeletonBufferLines.Peak(state, SkeletonBufferLines.NoGuard, null), "38.2 s");
        }
        finally
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [TestMethod]
    public void Lines_NoReadings_SaysNothingWasRead()
    {
        Assert.AreEqual("[SkeletonBuffer] mission ended with no readings of the skeleton buffer",
            SkeletonBufferLines.NoReadings);
    }

    [TestMethod]
    public void Lines_ForeignGuardNote_NamesAnotherModule()
    {
        Assert.AreEqual("guarded by another module", SkeletonBufferLines.ForeignGuard);
    }

    [TestMethod]
    public void Lines_Peak_WithPool2_NamesBothPeaksWithTheirCapacities()
    {
        var state = new SkeletonBufferWatchState();
        state.RecordPeak(41230, 38.24, 1650);
        state.ObservePool2(70000);

        Assert.AreEqual(
            "[SkeletonBuffer] mission peak: 41230 of 65536 entries (62.9 %), about 1472 skeletons, 1650 agents, 38.2 s into the mission; guard overflows this mission: 0; "
            + "pool 2 peak: 70000 of 262144 entries (26.7 %); guard overflows this mission: 0",
            SkeletonBufferLines.Peak(state, SkeletonBufferLines.GuardOverflows(0), SkeletonBufferLines.GuardOverflows(0)));
    }

    [TestMethod]
    public void Lines_Peak_WithPool2_PutsEachPoolsGuardNoteNextToItsPeak()
    {
        var state = new SkeletonBufferWatchState();
        state.RecordPeak(65000, 38.24, 1650);
        state.ObservePool2(70000);

        Assert.AreEqual(
            "[SkeletonBuffer] mission peak: 65000 of 65536 entries (99.2 %), over 90 %, about 2321 skeletons, 1650 agents, 38.2 s into the mission; guard overflows this mission: 2; "
            + "pool 2 peak: 70000 of 262144 entries (26.7 %); guard overflows this mission: 5",
            SkeletonBufferLines.Peak(state, SkeletonBufferLines.GuardOverflows(2), SkeletonBufferLines.GuardOverflows(5)));
    }

    [TestMethod]
    public void Lines_Peak_Pool1OverNinety_SaysSoAfterItsPercentage()
    {
        var state = new SkeletonBufferWatchState();
        state.RecordPeak(58983, 1.0, 5);

        StringAssert.Contains(SkeletonBufferLines.Peak(state, SkeletonBufferLines.NoGuard, null),
            "58983 of 65536 entries (90.0 %), over 90 %, about 2106 skeletons");
    }

    [TestMethod]
    public void Lines_Peak_Pool1JustBelowNinety_HasNoMarker()
    {
        var state = new SkeletonBufferWatchState();
        state.RecordPeak(58982, 1.0, 5);

        Assert.IsFalse(SkeletonBufferLines.Peak(state, SkeletonBufferLines.NoGuard, null).Contains("over 90 %"));
    }

    [TestMethod]
    public void Lines_Peak_Pool2WithoutReadings_HasNoPool2Clause()
    {
        var state = new SkeletonBufferWatchState();
        state.RecordPeak(100, 1.0, 5);

        var line = SkeletonBufferLines.Peak(state, SkeletonBufferLines.NoGuard, SkeletonBufferLines.NoGuard);

        Assert.IsFalse(line.Contains("pool 2"));
        StringAssert.EndsWith(line, "; no guard installed");
    }

    [TestMethod]
    public void Lines_Peak_Pool2OverNinety_SaysSo()
    {
        var state = new SkeletonBufferWatchState();
        state.RecordPeak(100, 1.0, 5);
        state.ObservePool2(250000);

        StringAssert.Contains(SkeletonBufferLines.Peak(state, SkeletonBufferLines.NoGuard, SkeletonBufferLines.NoGuard), "pool 2 peak: 250000 of 262144 entries (95.4 %), over 90 %; no guard installed");
    }

    [TestMethod]
    public void Lines_Pool2Off_SaysTheWatchReadsPool1Only()
    {
        Assert.AreEqual("[SkeletonBuffer] pool 2 watch OFF: the pool 2 signature matched nothing in .text; the watch reads pool 1 only",
            SkeletonBufferLines.Pool2Off("the pool 2 signature matched nothing in .text"));
    }

    [TestMethod]
    public void Lines_WatchFaults_SayWhatHappensNext()
    {
        Assert.AreEqual("[SkeletonBuffer] the watch could not start for this mission: IOException: gone",
            SkeletonBufferLines.WatchStartFault("IOException", "gone"));
        Assert.AreEqual("[SkeletonBuffer] one watch read failed (IOException: gone); the watch goes on, and this is the only read failure logged for this mission",
            SkeletonBufferLines.WatchReadFault("IOException", "gone"));
        Assert.AreEqual("[SkeletonBuffer] the mission-end peak line could not be written: IOException: gone",
            SkeletonBufferLines.WatchEndFault("IOException", "gone"));
    }

    [TestMethod]
    public void Lines_TableThreshold_ListsNamePlacesPercentAgentsAndSeconds()
    {
        Assert.AreEqual(
            "[SkeletonBuffer] pool 1 passed 75 %: 50000 of 65536 entries (76.3 %), 1800 agents, 42.5 s into the mission",
            SkeletonBufferLines.TableThreshold("pool 1", 75, 50000, 65536, 1800, 42.54));
    }

    [TestMethod]
    public void Lines_GuardFirstRefusal_ListsPoolRefusalsAgentsAndSeconds()
    {
        Assert.AreEqual(
            "[SkeletonBuffer] guard first refusal on pool 1: 3 refusal(s), 2400 agents, 19.2 s into the mission",
            SkeletonBufferLines.GuardFirstRefusal(1, 3, 2400, 19.24));
    }

    [TestMethod]
    public void Lines_ExtraTablesAndBudgetPeak_ListsEachSampledTableAndHelmetCounts()
    {
        var state = new SkeletonBufferWatchState();
        state.ObserveExtra(0, 12000);
        state.ObserveExtra(2, 65536);

        Assert.AreEqual(
            "[SkeletonBuffer] other tables peak: mesh records A 12000/262144 (4.6 %), skinning jobs 65536/131072 (50.0 %); helmets: fitted=2100, not fitted=450, peak=2050 meshes (57400 entries) (budget)",
            SkeletonBufferLines.ExtraTablesAndBudgetPeak(state, budgetEnabled: true, fitted: 2100, notFitted: 450, peakMeshes: 2050));
    }

    [TestMethod]
    public void Lines_ExtraTablesAndBudgetPeak_BudgetOnly_FormatsHelmetCountsAlone()
    {
        var state = new SkeletonBufferWatchState();

        Assert.AreEqual(
            "[SkeletonBuffer] helmets: fitted=120, not fitted=0, peak=120 meshes (3360 entries) (budget)",
            SkeletonBufferLines.ExtraTablesAndBudgetPeak(state, budgetEnabled: true, fitted: 120, notFitted: 0, peakMeshes: 120));
    }

    [TestMethod]
    public void Lines_ExtraTablesAndBudgetPeak_ExtraOnlyWithBudgetOff_SaysBudgetOff()
    {
        var state = new SkeletonBufferWatchState();
        state.ObserveExtra(4, 1000);

        Assert.AreEqual(
            "[SkeletonBuffer] other tables peak: flagged lists 1000/262144 (0.4 %); helmets: budget off",
            SkeletonBufferLines.ExtraTablesAndBudgetPeak(state, budgetEnabled: false, fitted: 0, notFitted: 0, peakMeshes: 0));
    }

    [TestMethod]
    public void Lines_ExtraTablesAndBudgetPeak_NeitherExtraNorBudget_ReturnsNull()
    {
        Assert.IsNull(SkeletonBufferLines.ExtraTablesAndBudgetPeak(new SkeletonBufferWatchState(), budgetEnabled: false, fitted: 0, notFitted: 0, peakMeshes: 0));
    }

    [TestMethod]
    public void Lines_PresentFill_ListsTablesUnreadableAsNaAndGuardNotes()
    {
        var readings = new (string Name, int? Fill, int Capacity)[]
        {
            ("pool 1", 32768, 65536),
            ("mesh records A", null, 262144),
        };

        Assert.AreEqual(
            "[SkeletonBuffer] present fill: pool 1 32768/65536 (50.0 %), mesh records A na/262144; guard: pool 1 guard overflows this mission: 2, pool 2 no guard installed",
            SkeletonBufferLines.PresentFill(readings, SkeletonBufferLines.GuardOverflows(2), SkeletonBufferLines.NoGuard));
    }
}
