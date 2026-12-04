using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Client.Features.MapWarmup;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;

namespace TAOM.Tests.Features.MapWarmup;

[TestClass]
public class MapWarmupServiceTests
{
    private const string CheckId = "taom.mapwarmup.run";

    /// <summary>A host with a clock that only the work moves: each Prepare costs CostMs.</summary>
    private sealed class FakeHost : IMapWarmupHost
    {
        public bool IsMapFrame { get; set; } = true;
        public bool IsLoadingWindowActive { get; set; } = true;
        public bool IsCampaignTimeStopped { get; set; } = true;
        public double NowMs { get; private set; }
        public double CostMs { get; set; } = 1.0;
        public double ReadListCostMs { get; set; }
        public List<string> Lines { get; set; } = new List<string>();
        public int ListReads { get; private set; }
        public List<string> Prepared { get; } = new List<string>();
        public HashSet<string> Missing { get; } = new HashSet<string>();
        public Dictionary<string, Exception> Throws { get; } = new Dictionary<string, Exception>();
        public Exception? MapFrameThrows { get; set; }

        bool IMapWarmupHost.IsMapFrame => MapFrameThrows != null ? throw MapFrameThrows : IsMapFrame;

        public IReadOnlyList<string> ReadList()
        {
            ListReads++;
            NowMs += ReadListCostMs;
            return Lines;
        }

        public int Prepare(WarmupEntry entry)
        {
            NowMs += CostMs;
            Prepared.Add(entry.MethodName);
            if (Throws.TryGetValue(entry.MethodName, out var ex))
                throw ex;
            return Missing.Contains(entry.MethodName) ? 0 : 1;
        }

        public FakeHost WithEntries(int count, double ms = 1.0)
        {
            Lines = Enumerable.Range(0, count).Select(i => $"A\tT\tM{i}\t{ms.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}").ToList();
            return this;
        }
    }

    private readonly ICoopPresenceProvider _coopPresence = Substitute.For<ICoopPresenceProvider>();
    private readonly ICoopSessionProvider _coopSession = Substitute.For<ICoopSessionProvider>();
    private readonly IModLogger _logger = Substitute.For<IModLogger>();
    private readonly IOutcomeLog _outcomes = Substitute.For<IOutcomeLog>();

    private MapWarmupService Service(FakeHost host) => new MapWarmupService(host, _coopPresence, _coopSession, _logger, _outcomes);

    private static void Ticks(MapWarmupService service, int count)
    {
        for (int i = 0; i < count; i++)
            service.Tick();
    }

    private string SingleDetail(string result)
    {
        var calls = _outcomes.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == result && (string)c.GetArguments()[0]! == CheckId)
            .ToList();
        Assert.AreEqual(1, calls.Count, "the run writes one line, with the result " + result);
        return (string)calls[0].GetArguments()[2]!;
    }

    [TestMethod]
    public void Tick_NotAMapFrame_ReadsNothingAndPreparesNothing()
    {
        var host = new FakeHost { IsMapFrame = false }.WithEntries(5);

        Ticks(Service(host), 3);

        Assert.AreEqual(0, host.ListReads);
        Assert.AreEqual(0, host.Prepared.Count);
    }

    [TestMethod]
    public void Tick_FirstMapFrameAfterOtherFrames_StartsThere()
    {
        var host = new FakeHost { IsMapFrame = false }.WithEntries(5);
        var service = Service(host);
        Ticks(service, 2);

        host.IsMapFrame = true;
        service.Tick();

        Assert.AreEqual(1, host.ListReads);
        Assert.AreEqual(5, host.Prepared.Count);
    }

    [TestMethod]
    public void Tick_EmptyList_SkipsWithOneLineAndNeverReadsAgain()
    {
        var host = new FakeHost();
        var service = Service(host);

        Ticks(service, 3);

        Assert.AreEqual(1, host.ListReads);
        StringAssert.Contains(SingleDetail("Skip"), "end=no-list");
        _outcomes.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
    }

    [TestMethod]
    public void Tick_OnlyUnreadableLines_SkipsLikeAnEmptyList()
    {
        var host = new FakeHost { Lines = new List<string> { "# header", "not a line" } };

        Ticks(Service(host), 2);

        StringAssert.Contains(SingleDetail("Skip"), "end=no-list");
    }

    [TestMethod]
    public void Tick_LoadingWindow_PreparesInFileOrder()
    {
        var host = new FakeHost().WithEntries(4);

        Ticks(Service(host), 1);

        CollectionAssert.AreEqual(new[] { "M0", "M1", "M2", "M3" }, host.Prepared);
    }

    [TestMethod]
    public void Tick_LoadingWindow_StopsAt25MsAFrame()
    {
        var host = new FakeHost().WithEntries(100, ms: 0.5);

        Ticks(Service(host), 1);

        Assert.AreEqual(25, host.Prepared.Count);
    }

    [TestMethod]
    public void Tick_LoadingWindow_NextFrameTakesAnother25Ms()
    {
        var host = new FakeHost().WithEntries(100, ms: 0.5);

        Ticks(Service(host), 2);

        Assert.AreEqual(50, host.Prepared.Count);
        Assert.AreEqual("M25", host.Prepared[25]);
    }

    [TestMethod]
    public void Tick_LoadingWindow_AlwaysPreparesAtLeastOneEntry()
    {
        var host = new FakeHost { CostMs = 40 }.WithEntries(3, ms: 50);

        Ticks(Service(host), 1);

        Assert.AreEqual(1, host.Prepared.Count);
    }

    [TestMethod]
    public void Tick_LoadingWindow_PreparesWhileTimeRuns()
    {
        // The window hides the frames, and the scripted runs set a speed at once: stopping here would lose the warm-up.
        var host = new FakeHost { IsCampaignTimeStopped = false }.WithEntries(100, ms: 0.5);

        Ticks(Service(host), 1);

        Assert.AreEqual(25, host.Prepared.Count);
    }

    [TestMethod]
    public void Tick_AfterTheWindowWithTimeStopped_StopsAt3MsAFrame()
    {
        var host = new FakeHost { IsLoadingWindowActive = false, CostMs = 0.5 }.WithEntries(100, ms: 0.5);

        Ticks(Service(host), 1);

        Assert.AreEqual(6, host.Prepared.Count);
    }

    [TestMethod]
    public void Tick_AfterTheWindow_SkipsEntriesAt3MsAndAbove()
    {
        var host = new FakeHost { IsLoadingWindowActive = false };
        host.Lines = new List<string> { "A\tT\tHeavy\t3.00", "A\tT\tJustBelow\t2.99", "A\tT\tLight\t0.10" };

        Ticks(Service(host), 1);

        CollectionAssert.AreEqual(new[] { "JustBelow", "Light" }, host.Prepared);
    }

    [TestMethod]
    public void Tick_WindowEndsMidRun_SwitchesFrom25MsTo3Ms()
    {
        var host = new FakeHost { CostMs = 0.5 }.WithEntries(100, ms: 0.5);
        var service = Service(host);
        service.Tick();
        Assert.AreEqual(50, host.Prepared.Count);

        host.IsLoadingWindowActive = false;
        service.Tick();

        Assert.AreEqual(56, host.Prepared.Count);
    }

    [TestMethod]
    public void Tick_AfterTheWindowWithTimeRunning_StopsForGood()
    {
        var host = new FakeHost { IsLoadingWindowActive = false, IsCampaignTimeStopped = false }.WithEntries(10);
        var service = Service(host);

        service.Tick();
        host.IsCampaignTimeStopped = true;
        Ticks(service, 3);

        Assert.AreEqual(0, host.Prepared.Count);
        StringAssert.Contains(SingleDetail("Pass"), "end=time");
    }

    [TestMethod]
    public void Tick_TimeStartsRunningMidRun_StopsWithTheRestLeftOver()
    {
        var host = new FakeHost { IsLoadingWindowActive = false, CostMs = 1.0 }.WithEntries(10, ms: 1.0);
        var service = Service(host);
        service.Tick();
        host.IsCampaignTimeStopped = false;

        Ticks(service, 3);

        Assert.AreEqual(3, host.Prepared.Count);
        var detail = SingleDetail("Pass");
        StringAssert.Contains(detail, "prepared=3");
        StringAssert.Contains(detail, "left=7");
        StringAssert.Contains(detail, "end=time");
    }

    [TestMethod]
    public void Tick_EveryEntryPrepared_WritesOneLineAndStops()
    {
        var host = new FakeHost().WithEntries(4);
        var service = Service(host);

        Ticks(service, 5);

        Assert.AreEqual(4, host.Prepared.Count);
        Assert.AreEqual(1, host.ListReads);
        var detail = SingleDetail("Pass");
        StringAssert.Contains(detail, "prepared=4");
        StringAssert.Contains(detail, "skipped=0");
        StringAssert.Contains(detail, "left=0");
        StringAssert.Contains(detail, "end=done");
    }

    [TestMethod]
    public void Tick_FinalLine_CountsMsAndTheFramesThatDidWork()
    {
        var host = new FakeHost().WithEntries(60, ms: 1.0);

        Ticks(Service(host), 10);

        var detail = SingleDetail("Pass");
        StringAssert.Contains(detail, "frames=3");
        StringAssert.Contains(detail, "ms=60");
    }

    [TestMethod]
    public void Tick_AfterTheEnd_AFurtherMapLoadInTheSameProcessDoesNotRestart()
    {
        var host = new FakeHost().WithEntries(3);
        var service = Service(host);
        Ticks(service, 2);

        host.IsMapFrame = false;
        service.Tick();
        host.IsMapFrame = true;
        Ticks(service, 2);

        Assert.AreEqual(1, host.ListReads);
        Assert.AreEqual(3, host.Prepared.Count);
        Assert.AreEqual(1, _outcomes.ReceivedCalls().Count(c => c.GetMethodInfo().Name == "Pass"));
    }

    [TestMethod]
    public void Tick_MissingName_CountsAsSkippedAndTheRunGoesOn()
    {
        var host = new FakeHost().WithEntries(3);
        host.Missing.Add("M1");

        Ticks(Service(host), 1);

        var detail = SingleDetail("Pass");
        StringAssert.Contains(detail, "prepared=2");
        StringAssert.Contains(detail, "skipped=1");
        _logger.DidNotReceiveWithAnyArgs().LogError(default!);
    }

    [TestMethod]
    public void Tick_OtherException_CountsAsSkippedLogsNothingAndGoesOn()
    {
        var host = new FakeHost().WithEntries(3);
        host.Throws["M0"] = new ArgumentException("abstract");

        Ticks(Service(host), 1);

        Assert.AreEqual(3, host.Prepared.Count);
        var detail = SingleDetail("Pass");
        StringAssert.Contains(detail, "prepared=2");
        StringAssert.Contains(detail, "skipped=1");
        _logger.DidNotReceiveWithAnyArgs().LogError(default!);
    }

    [TestMethod]
    public void Tick_TypeInitializationException_LogsAnErrorWithItsTypeAndEnds()
    {
        var host = new FakeHost().WithEntries(5);
        host.Throws["M1"] = new TypeInitializationException("Ns.Broken", new InvalidOperationException("boom"));
        var service = Service(host);

        Ticks(service, 3);

        CollectionAssert.AreEqual(new[] { "M0", "M1" }, host.Prepared);
        _logger.Received(1).LogError(Arg.Is<string>(m => m.Contains("Ns.Broken") && m.Contains("T.M1")));
        var detail = SingleDetail("Fail");
        StringAssert.Contains(detail, "end=static-init");
        StringAssert.Contains(detail, "prepared=1");
        StringAssert.Contains(detail, "left=4");
        _outcomes.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
    }

    [TestMethod]
    public void Tick_HostThrows_LogsOnceEndsAndNeverThrows()
    {
        var host = new FakeHost { MapFrameThrows = new InvalidOperationException("engine") }.WithEntries(3);
        var service = Service(host);

        Ticks(service, 3);

        _logger.Received(1).LogError(Arg.Is<string>(m => m.Contains("engine")));
        StringAssert.Contains(SingleDetail("Fail"), "end=fault");
    }

    [TestMethod]
    public void Tick_FinalLine_RoundsElapsedMsToWholeMilliseconds()
    {
        var host = new FakeHost { CostMs = 0.25 }.WithEntries(3);

        Ticks(Service(host), 1);

        StringAssert.Contains(SingleDetail("Pass"), "ms=1");
    }

    [TestMethod]
    public void Tick_UnderGermanCulture_ParsesDecimalMsFromTheList()
    {
        var saved = System.Threading.Thread.CurrentThread.CurrentCulture;
        try
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            var host = new FakeHost { IsLoadingWindowActive = false };
            host.Lines = new List<string> { "A\tT\tHeavy\t3.00", "A\tT\tLight\t2.50" };

            Ticks(Service(host), 1);

            CollectionAssert.AreEqual(new[] { "Light" }, host.Prepared);
        }
        finally
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = saved;
        }
    }

    [TestMethod]
    public void Tick_SlowListRead_DoesNotUseUpFirstFrameBudget()
    {
        var host = new FakeHost { ReadListCostMs = 30.0 }.WithEntries(30);
        var service = Service(host);

        service.Tick();

        Assert.AreEqual(1, host.ListReads);
        Assert.AreEqual(25, host.Prepared.Count);

        service.Tick();

        Assert.AreEqual(1, host.ListReads);
        Assert.AreEqual(30, host.Prepared.Count);
        var detail = SingleDetail("Pass");
        StringAssert.Contains(detail, "frames=2");
        StringAssert.Contains(detail, "ms=30");
    }

    [TestMethod]
    public void Tick_AfterTheWindow_SkipsHeavyEntriesAndStillPreparesOneFittingEntry()
    {
        var host = new FakeHost { IsLoadingWindowActive = false, CostMs = 5.0 };
        host.Lines = new List<string> { "A\tT\tHeavy\t3.00", "A\tT\tFitting\t2.50", "A\tT\tSecond\t1.00" };

        Ticks(Service(host), 1);

        CollectionAssert.AreEqual(new[] { "Fitting" }, host.Prepared);
    }

    [TestMethod]
    public void Tick_CoopModuleActiveWithNoSession_WaitsWithoutReadingOrFinishing()
    {
        _coopPresence.IsCoopActive.Returns(true);
        _coopSession.IsSessionActive.Returns(false);
        var host = new FakeHost().WithEntries(5);

        Ticks(Service(host), 3);

        Assert.AreEqual(0, host.ListReads);
        Assert.AreEqual(0, host.Prepared.Count);
        _outcomes.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
        _outcomes.DidNotReceiveWithAnyArgs().Fail(default!, default!, default!);
        _outcomes.DidNotReceiveWithAnyArgs().Skip(default!, default!, default!);
    }

    [TestMethod]
    public void Tick_CoopModuleActiveThenSessionStartsOnNextMap_StartsAndPrepares()
    {
        _coopPresence.IsCoopActive.Returns(true);
        _coopSession.IsSessionActive.Returns(false);
        var host = new FakeHost().WithEntries(5);
        var service = Service(host);
        Ticks(service, 2);

        host.IsMapFrame = false;
        service.Tick();
        _coopSession.IsSessionActive.Returns(true);
        host.IsMapFrame = true;
        service.Tick();

        Assert.AreEqual(1, host.ListReads);
        Assert.AreEqual(5, host.Prepared.Count);
        StringAssert.Contains(SingleDetail("Pass"), "end=done");
    }

    [TestMethod]
    public void Tick_NoCoopModuleActive_StartsWithoutCheckingSession()
    {
        _coopPresence.IsCoopActive.Returns(false);
        var host = new FakeHost().WithEntries(3);

        Ticks(Service(host), 1);

        Assert.AreEqual(3, host.Prepared.Count);
        _ = _coopSession.DidNotReceive().IsSessionActive;
    }

    [TestMethod]
    public void Tick_LoadingWindow_StopsAfter350MsTotalBehindTheWindow()
    {
        var host = new FakeHost { CostMs = 1.0 }.WithEntries(500, ms: 0.5);
        var service = Service(host);

        Ticks(service, 20);

        Assert.AreEqual(350, host.Prepared.Count);
        _outcomes.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
    }

    [TestMethod]
    public void Tick_LoadingWindow_LastFrameBeforeCapUsesOnlyTheRemainingCap()
    {
        var host = new FakeHost { CostMs = 10.0 }.WithEntries(100, ms: 0.5);
        var service = Service(host);

        Ticks(service, 15);

        Assert.AreEqual(35, host.Prepared.Count);
    }

    [TestMethod]
    public void Tick_After350MsCap_WhenWindowCloses_RestRunsInThe3MsPhase()
    {
        var host = new FakeHost { CostMs = 1.0 }.WithEntries(360, ms: 0.5);
        host.Lines[350] = "A\tT\tHeavyAfterCap\t3.00";
        var service = Service(host);
        Ticks(service, 16);
        Assert.AreEqual(350, host.Prepared.Count);

        host.IsLoadingWindowActive = false;
        service.Tick();

        Assert.AreEqual(353, host.Prepared.Count);
        CollectionAssert.DoesNotContain(host.Prepared, "HeavyAfterCap");
        Assert.AreEqual("M351", host.Prepared[350]);
    }

    private static int _staticCtorProbeRuns;

    private sealed class StaticCtorProbe
    {
        static StaticCtorProbe() => _staticCtorProbeRuns++;

        public static int Value() => 1;
    }

    [TestMethod]
    public void MapWarmupHost_Prepare_RunsTheDeclaringTypesStaticConstructor()
    {
        Assert.AreEqual(0, _staticCtorProbeRuns, "nothing has touched StaticCtorProbe yet");
        var type = typeof(StaticCtorProbe);
        var entry = new WarmupEntry(type.Assembly.GetName().Name!, type.FullName!, nameof(StaticCtorProbe.Value), 0.1);
        var host = new MapWarmupHost(Substitute.For<IPathService>());

        var prepared = host.Prepare(entry);

        Assert.AreEqual(1, prepared);
        Assert.AreEqual(1, _staticCtorProbeRuns, "RuntimeHelpers.PrepareMethod runs the declaring type's static constructor");
    }

    [TestMethod]
    public void ResolveOnce_WhenResolveSucceeds_ReturnsServiceAndLogsNothing()
    {
        var expected = Service(new FakeHost());

        var actual = MapWarmupService.ResolveOnce(() => expected, () => _logger);

        Assert.AreSame(expected, actual);
        _logger.DidNotReceiveWithAnyArgs().LogError(default!);
    }

    [TestMethod]
    public void ResolveOnce_WhenResolveThrows_LogsOnceAndReturnsNull()
    {
        var actual = MapWarmupService.ResolveOnce(
            () => throw new InvalidOperationException("container"),
            () => _logger);

        Assert.IsNull(actual);
        _logger.Received(1).LogError(Arg.Is<string>(m => m.Contains("container")));
    }

    [TestMethod]
    public void ResolveOnce_WhenResolveAndLoggerThrow_ReturnsNullWithoutThrowing()
    {
        var actual = MapWarmupService.ResolveOnce(
            () => throw new InvalidOperationException("container"),
            () => throw new InvalidOperationException("logger"));

        Assert.IsNull(actual);
    }

    [TestMethod]
    public void Tick_Fault_SetsFinishedBeforeLoggingAndSurvivesAThrowingLogger()
    {
        var host = new FakeHost { MapFrameThrows = new InvalidOperationException("engine") }.WithEntries(3);
        var service = Service(host);
        var logCalls = 0;
        _logger.When(l => l.LogError(Arg.Any<string>())).Do(_ =>
        {
            logCalls++;
            if (logCalls == 1)
                service.Tick();
            throw new InvalidOperationException("logger");
        });

        Ticks(service, 2);

        Assert.AreEqual(1, logCalls, "_finished must be set before logging so a fault never re-enters or retries");
        StringAssert.Contains(SingleDetail("Fail"), "end=fault");
    }

    [TestMethod]
    public void Tick_StaticInit_SetsFinishedBeforeLoggingAndSurvivesAThrowingLogger()
    {
        var host = new FakeHost().WithEntries(3);
        host.Throws["M0"] = new TypeInitializationException("Ns.Broken", new InvalidOperationException("boom"));
        var service = Service(host);
        var logCalls = 0;
        _logger.When(l => l.LogError(Arg.Any<string>())).Do(_ =>
        {
            logCalls++;
            if (logCalls == 1)
                service.Tick();
            throw new InvalidOperationException("logger");
        });

        Ticks(service, 2);

        Assert.AreEqual(1, logCalls, "_finished must be set before logging so a static-init stop never re-enters");
        var detail = SingleDetail("Fail");
        StringAssert.Contains(detail, "end=static-init");
        StringAssert.Contains(detail, "type=Ns.Broken");
    }

    private sealed class OverloadedProbe
    {
        public static int Work(int a) => a;
        public static int Work(string s) => s.Length;
    }

    [TestMethod]
    public void MapWarmupHost_PrepareOverloads_ThrowingOverloadDoesNotStopRemainingOverloads()
    {
        var overloads = typeof(OverloadedProbe).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
        Assert.AreEqual(2, overloads.Length);
        var seen = new List<MethodBase>();

        var prepared = MapWarmupHost.PrepareOverloads(overloads, m =>
        {
            seen.Add(m);
            if (seen.Count == 1)
                throw new ArgumentException("bad overload");
        });

        Assert.AreEqual(2, seen.Count);
        Assert.AreEqual(1, prepared);
    }

    [TestMethod]
    public void MapWarmupHost_PrepareOverloads_RethrowsTypeInitializationException()
    {
        var overloads = typeof(OverloadedProbe).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
        var seen = 0;

        Assert.ThrowsException<TypeInitializationException>(() => MapWarmupHost.PrepareOverloads(overloads, _ =>
        {
            seen++;
            throw new TypeInitializationException("Ns.Broken", new InvalidOperationException("boom"));
        }));

        Assert.AreEqual(1, seen);
    }
}
