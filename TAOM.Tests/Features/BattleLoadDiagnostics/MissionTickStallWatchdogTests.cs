using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Diagnostics;
using TAOM.Core.Logging;
using TAOM.Features.BattleLoadDiagnostics;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.BattleLoadDiagnostics;

/// <summary>
/// A player's game froze mid-battle with the heap flat and no exception (#634). The engine's next
/// frame spins in <c>Mission.WaitTickCompletion</c> until the asynchronous agent tick finishes, so a
/// stuck agent tick freezes the game with nothing in the log. The watchdog reads two in-flight probes
/// (the agent tick and the main thread's whole mission frame) from a timer thread and photographs the
/// stuck thread.
/// </summary>
[TestClass]
public class MissionTickStallWatchdogTests
{
    private static readonly long T0 = new DateTime(2026, 9, 22, 12, 0, 0, DateTimeKind.Utc).Ticks;
    private static long At(double seconds) => T0 + TimeSpan.FromSeconds(seconds).Ticks;

    private IModLogger _logger = null!;
    private IBattleLoadDiagnosticsSettingsProvider _settings = null!;
    private IBattleLoadDiagnosticsService _service = null!;
    private MissionTickStallProbe _asyncTick = null!;
    private MissionTickStallProbe _missionFrame = null!;
    private MissionTickStallWatchdog _sut = null!;
    private List<string> _errors = null!;

    [TestInitialize]
    public void Setup()
    {
        _logger = Substitute.For<IModLogger>();
        _errors = new List<string>();
        _logger.When(l => l.LogError(Arg.Any<string>())).Do(c => _errors.Add(c.Arg<string>()));
        _settings = Substitute.For<IBattleLoadDiagnosticsSettingsProvider>();
        _settings.MissionTickStallSamplerEnabled.Returns(true);
        _service = Substitute.For<IBattleLoadDiagnosticsService>();
        _asyncTick = new MissionTickStallProbe("async agent tick");
        _missionFrame = new MissionTickStallProbe("mission frame");
        _sut = new MissionTickStallWatchdog(_logger, _settings, _service, _missionFrame, _asyncTick)
        {
            DescribeStack = thread => $"    at Fake.Frame(thread {thread.ManagedThreadId})",
        };
    }

    [TestMethod]
    public void NothingInFlight_LogsNothing()
    {
        _sut.Poll(At(100));

        Assert.AreEqual(0, _errors.Count);
    }

    [TestMethod]
    public void ATickShorterThanTheFirstThreshold_LogsNothing()
    {
        _asyncTick.EnterAt(T0);

        _sut.Poll(At(9.9));

        Assert.AreEqual(0, _errors.Count);
    }

    [TestMethod]
    public void AStuckAgentTick_IsPhotographedAtTenTwentyAndFortySeconds_ThenLeftAlone()
    {
        _asyncTick.EnterAt(T0);

        foreach (var s in new[] { 10.0, 11, 12, 20, 21, 40, 41, 80, 300 })
            _sut.Poll(At(s));

        Assert.AreEqual(3, _errors.Count);
        StringAssert.Contains(_errors[0], "[MissionStall]");
        StringAssert.Contains(_errors[0], "async agent tick");
        StringAssert.Contains(_errors[0], "sample#1");
        StringAssert.Contains(_errors[0], $"thread {Thread.CurrentThread.ManagedThreadId}");
        StringAssert.Contains(_errors[0], "Fake.Frame");
        StringAssert.Contains(_errors[2], "sample#3");
    }

    [TestMethod]
    public void ATickThatFinishes_StartsAFreshEpisodeNextTime()
    {
        _asyncTick.EnterAt(T0);
        _sut.Poll(At(10));
        _asyncTick.Exit();
        _sut.Poll(At(11));

        _asyncTick.EnterAt(At(50));
        _sut.Poll(At(60));

        Assert.AreEqual(2, _errors.Count);
        StringAssert.Contains(_errors[1], "sample#1");
    }

    [TestMethod]
    public void AStuckMissionFrame_NamesTheMissionFrame()
    {
        _missionFrame.EnterAt(T0);

        _sut.Poll(At(12));

        Assert.AreEqual(1, _errors.Count);
        StringAssert.Contains(_errors[0], "mission frame");
    }

    // Fast-forward runs the agent tick inline, inside the main frame, on the same thread: one stack
    // answers both, so the thread is suspended once and the outer frame is the one reported.
    [TestMethod]
    public void AnAgentTickNestedInTheFrameOnTheSameThread_IsPhotographedOnceAsTheFrame()
    {
        _missionFrame.EnterAt(T0);
        _asyncTick.EnterAt(At(0.1));

        _sut.Poll(At(12));

        Assert.AreEqual(1, _errors.Count);
        StringAssert.Contains(_errors[0], "mission frame");
    }

    // The frozen shape in #634: the agent tick stuck on its own thread, the next frame waiting for it.
    [TestMethod]
    public void AStuckAgentTickOnItsOwnThread_AndTheWaitingFrame_AreEachPhotographed()
    {
        var worker = new Thread(() => _asyncTick.EnterAt(T0));
        worker.Start();
        worker.Join();
        _missionFrame.EnterAt(At(1));

        _sut.Poll(At(12));

        Assert.AreEqual(2, _errors.Count);
        Assert.AreEqual(1, _errors.Count(e => e.Contains("async agent tick") && e.Contains("WaitTickCompletion")));
        Assert.AreEqual(1, _errors.Count(e => e.Contains("mission frame")));
    }

    // Crash forensics, not phase logging: like the memory sampler it answers to its own switch only,
    // and costs nothing until a frame has already been stuck for 10 s.
    [TestMethod]
    public void MasterDiagnosticsToggleOff_StillSamples()
    {
        _settings.IsEnabled.Returns(false);
        _asyncTick.EnterAt(T0);

        _sut.Poll(At(10));

        Assert.AreEqual(1, _errors.Count);
    }

    [TestMethod]
    public void Disabled_LogsNothing()
    {
        _settings.MissionTickStallSamplerEnabled.Returns(false);
        _asyncTick.EnterAt(T0);

        _sut.Poll(At(60));

        Assert.AreEqual(0, _errors.Count);
    }

    // ExitStallSampler owns the exit window and suspends the main thread itself; two samplers must
    // never suspend the same thread at once.
    [TestMethod]
    public void DuringTheExitWindow_LeavesTheMainThreadToTheExitSampler()
    {
        _service.IsExitWindowActive.Returns(true);
        _missionFrame.EnterAt(T0);

        _sut.Poll(At(60));

        Assert.AreEqual(0, _errors.Count);
    }

    [TestMethod]
    public void ACaptureThatThrows_IsReportedWithoutEscapingTheTimer()
    {
        _sut.DescribeStack = _ => throw new InvalidOperationException("thread gone");
        _asyncTick.EnterAt(T0);

        _sut.Poll(At(10));

        Assert.AreEqual(1, _errors.Count, "the stall itself is still reported");
        StringAssert.Contains(_errors[0], "thread gone");
    }

    [TestMethod]
    public void Start_CalledTwice_ReusesTheSameTimer()
    {
        var field = typeof(MissionTickStallWatchdog).GetField("_timer", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "MissionTickStallWatchdog._timer was renamed; this guard no longer sees the timer.");
        try
        {
            _sut.Start();
            var first = field.GetValue(_sut);
            Assert.IsNotNull(first);

            _sut.Start();

            Assert.AreSame(first, field.GetValue(_sut), "every game initialisation calls Start(); a second timer would double every sample");
        }
        finally
        {
            _sut.Dispose();
        }
    }

    [TestMethod]
    public void Probe_EnterRecordsTheCallingThread_ExitClearsIt()
    {
        var probe = new MissionTickStallProbe("x");
        Thread worker = null!;
        var t = new Thread(() => { worker = Thread.CurrentThread; probe.EnterAt(T0); });
        t.Start();
        t.Join();

        Assert.IsTrue(probe.TryRead(out var since, out var thread));
        Assert.AreEqual(T0, since);
        Assert.AreSame(worker, thread);

        probe.Exit();

        Assert.IsFalse(probe.TryRead(out _, out _));
    }

    // ---- between frames (last frame ended normally, no new frame started) ----

    [TestMethod]
    public void NoNewFrameAfterNormalExit_IsPhotographedAtTenTwentyAndFortySecondsWithTablesAndStack()
    {
        var tables = Substitute.For<IFrameTableSnapshotProvider>();
        tables.ReadPresentFillSummary().Returns("[SkeletonBuffer] present fill: pool 1 50000/65536 (76.3 %); guard: pool 1 guard overflows this mission: 0");
        var sut = new MissionTickStallWatchdog(_logger, _settings, _service, _missionFrame, _asyncTick, tables)
        {
            DescribeStack = thread => $"    at Fake.Frame(thread {thread.ManagedThreadId})",
        };
        _missionFrame.EnterAt(T0);
        _missionFrame.ExitNormallyAt(At(1));

        foreach (var s in new[] { 10.9, 11, 12, 21, 22, 41, 42, 90, 300 })
            sut.Poll(At(s));

        Assert.AreEqual(3, _errors.Count);
        StringAssert.Contains(_errors[0], "[MissionStall]");
        StringAssert.Contains(_errors[0], "no mission frame since 10 s; the last one ended normally, so the engine itself waits, or the game window stands still");
        StringAssert.Contains(_errors[0], "sample#1");
        StringAssert.Contains(_errors[0], $"thread {Thread.CurrentThread.ManagedThreadId}");
        StringAssert.Contains(_errors[0], "Fake.Frame");
        StringAssert.Contains(_errors[0], "[SkeletonBuffer] present fill: pool 1 50000/65536");
        StringAssert.Contains(_errors[1], "sample#2");
        StringAssert.Contains(_errors[2], "sample#3");
    }

    [TestMethod]
    public void NoNewFrameAfterNormalExit_BelowTenSeconds_LogsNothing()
    {
        _missionFrame.EnterAt(T0);
        _missionFrame.ExitNormallyAt(At(1));

        _sut.Poll(At(10.9));

        Assert.AreEqual(0, _errors.Count);
    }

    [TestMethod]
    public void NoNewFrameAfterNormalExit_BattleResumesThenStopsAgain_StartsAFreshEpisode()
    {
        _missionFrame.EnterAt(T0);
        _missionFrame.ExitNormallyAt(At(1));
        _sut.Poll(At(11));
        _sut.Poll(At(21));

        _missionFrame.EnterAt(At(25));
        _missionFrame.ExitNormallyAt(At(26));
        _sut.Poll(At(36));

        Assert.AreEqual(3, _errors.Count);
        StringAssert.Contains(_errors[0], "sample#1");
        StringAssert.Contains(_errors[1], "sample#2");
        StringAssert.Contains(_errors[2], "sample#1");
    }

    [TestMethod]
    public void NoNewFrameAfterNormalExit_DisarmedWhenMissionEnded_NeverSpeaks()
    {
        _missionFrame.EnterAt(T0);
        _missionFrame.ExitNormallyAt(At(1));
        _missionFrame.Disarm();

        _sut.Poll(At(60));

        Assert.AreEqual(0, _errors.Count);
    }

    [TestMethod]
    public void NoNewFrameAfterNormalExit_ContinuingCheckFalse_NeverSpeaks()
    {
        var continuing = true;
        _missionFrame.SetContinuingCheck(() => continuing);
        _missionFrame.EnterAt(T0);
        _missionFrame.ExitNormallyAt(At(1));
        continuing = false;

        _sut.Poll(At(60));

        Assert.AreEqual(0, _errors.Count);
    }

    [TestMethod]
    public void NoNewFrameAfterNormalExit_CheckFalseForSixtySecondsThenTrueBeforeNextFrame_StaysSilentThenSamplesAfterTenSeconds()
    {
        var continuing = true;
        _missionFrame.SetContinuingCheck(() => continuing);
        _missionFrame.EnterAt(T0);
        _missionFrame.ExitNormallyAt(At(1));
        continuing = false;
        _sut.Poll(At(2));
        _sut.Poll(At(61));
        Assert.AreEqual(0, _errors.Count);

        continuing = true;
        _sut.Poll(At(62));
        Assert.AreEqual(0, _errors.Count, "returning from a long pause must not count the pause");
        _sut.Poll(At(70.9));
        Assert.AreEqual(0, _errors.Count);

        _sut.Poll(At(71));
        Assert.AreEqual(1, _errors.Count);
        StringAssert.Contains(_errors[0], "sample#1");
    }

    [TestMethod]
    public void NoNewFrameAfterNormalExit_BeforeFirstFrameDuringLoad_NeverSpeaks()
    {
        _missionFrame.SetContinuingCheck(() => true);

        _sut.Poll(At(60));

        Assert.AreEqual(0, _errors.Count);
    }

    [TestMethod]
    public void NoNewFrameAfterNormalExit_DuringExitWindow_NeverSpeaks()
    {
        _missionFrame.EnterAt(T0);
        _missionFrame.ExitNormallyAt(At(1));
        _service.IsExitWindowActive.Returns(true);

        _sut.Poll(At(60));

        Assert.AreEqual(0, _errors.Count);
    }

    [TestMethod]
    public void NoNewFrameAfterNormalExit_WhenSamplerDisabled_NeverSpeaks()
    {
        _missionFrame.EnterAt(T0);
        _missionFrame.ExitNormallyAt(At(1));
        _settings.MissionTickStallSamplerEnabled.Returns(false);

        _sut.Poll(At(60));

        Assert.AreEqual(0, _errors.Count);
    }

    [TestMethod]
    public void NoNewFrameAfterNormalExit_WhenFrameExitedByException_NeverSpeaks()
    {
        _missionFrame.EnterAt(T0);
        _missionFrame.Exit();

        _sut.Poll(At(60));

        Assert.AreEqual(0, _errors.Count);
    }

    [TestMethod]
    public void NoNewFrameAfterNormalExit_WhenFrameTablesThrow_StillLogsTheStallError()
    {
        var tables = Substitute.For<IFrameTableSnapshotProvider>();
        tables.ReadPresentFillSummary().Returns(_ => throw new InvalidOperationException("read failed"));
        var sut = new MissionTickStallWatchdog(_logger, _settings, _service, _missionFrame, _asyncTick, tables)
        {
            DescribeStack = thread => $"    at Fake.Frame(thread {thread.ManagedThreadId})",
        };
        _missionFrame.EnterAt(T0);
        _missionFrame.ExitNormallyAt(At(1));

        sut.Poll(At(12));

        Assert.AreEqual(1, _errors.Count);
        StringAssert.Contains(_errors[0], "no mission frame since");
        StringAssert.Contains(_errors[0], "read failed");
    }

    [TestMethod]
    public void Probe_BeginFrame_ContinuingArmsInFlightAndCheck_NotContinuingDisarmsIdle()
    {
        var probe = new MissionTickStallProbe("mission frame");
        var continuing = true;

        probe.BeginFrameAt(continuing: true, T0, () => continuing);
        Assert.IsTrue(probe.TryRead(out var since, out var thread));
        Assert.AreEqual(T0, since);
        Assert.AreSame(Thread.CurrentThread, thread);
        Assert.IsFalse(probe.TryReadIdle(out _, out _, out var checkFalse));
        Assert.IsFalse(checkFalse);

        probe.EndFrameAt(startedContinuing: true, threw: false, stillContinuing: true, At(1));
        continuing = false;
        Assert.IsFalse(probe.TryReadIdle(out _, out _, out checkFalse));
        Assert.IsTrue(checkFalse);
        continuing = true;
        Assert.IsTrue(probe.TryReadIdle(out _, out _, out _));

        probe.BeginFrame(continuing: false, () => continuing);
        Assert.IsFalse(probe.TryRead(out _, out _));
        Assert.IsFalse(probe.TryReadIdle(out _, out _, out _));
    }

    [TestMethod]
    public void Probe_EndFrame_ArmsIdleOnlyWhenStartedContinuingWithoutExceptionAndStillContinuing()
    {
        var probe = new MissionTickStallProbe("mission frame");

        probe.BeginFrameAt(continuing: true, T0);
        probe.EndFrameAt(startedContinuing: true, threw: false, stillContinuing: true, At(1));
        Assert.IsFalse(probe.TryRead(out _, out _));
        Assert.IsTrue(probe.TryReadIdle(out var ended, out var thread, out var checkFalse));
        Assert.AreEqual(At(1), ended);
        Assert.AreSame(Thread.CurrentThread, thread);
        Assert.IsFalse(checkFalse);

        probe.BeginFrameAt(continuing: true, At(2));
        probe.EndFrameAt(startedContinuing: true, threw: true, stillContinuing: true, At(3));
        Assert.IsFalse(probe.TryRead(out _, out _));
        Assert.IsFalse(probe.TryReadIdle(out _, out _, out _));

        probe.BeginFrameAt(continuing: true, At(4));
        probe.EndFrameAt(startedContinuing: true, threw: false, stillContinuing: false, At(5));
        Assert.IsFalse(probe.TryRead(out _, out _));
        Assert.IsFalse(probe.TryReadIdle(out _, out _, out _));

        probe.BeginFrameAt(continuing: true, At(6));
        probe.EndFrameAt(startedContinuing: true, threw: false, stillContinuing: true, At(7));
        probe.EndFrame(startedContinuing: false, threw: false, stillContinuing: true);
        Assert.IsFalse(probe.TryRead(out _, out _));
        Assert.IsFalse(probe.TryReadIdle(out _, out _, out _));
    }

    [TestMethod]
    public void Probe_TryReadIdle_ContinuingCheckThrows_CountsAsFalse()
    {
        var probe = new MissionTickStallProbe("mission frame");
        probe.BeginFrameAt(continuing: true, T0, () => throw new InvalidOperationException("state unavailable"));
        probe.EndFrameAt(startedContinuing: true, threw: false, stillContinuing: true, At(1));

        Assert.IsFalse(probe.TryReadIdle(out var ended, out var thread, out var checkFalse));
        Assert.IsTrue(checkFalse);
        Assert.AreEqual(0L, ended);
        Assert.IsNull(thread);
    }

    [TestMethod]
    public void NoNewFrameAfterNormalExit_ContinuingCheckThrowsThenRecovers_StaysSilentAndRestartsGap()
    {
        var shouldThrow = true;
        _missionFrame.BeginFrameAt(continuing: true, T0, () => shouldThrow ? throw new InvalidOperationException("state unavailable") : true);
        _missionFrame.EndFrameAt(startedContinuing: true, threw: false, stillContinuing: true, At(1));

        _sut.Poll(At(2));
        _sut.Poll(At(61));
        Assert.AreEqual(0, _errors.Count);

        shouldThrow = false;
        _sut.Poll(At(62));
        Assert.AreEqual(0, _errors.Count, "recovering from a throwing check must restart the gap");
        _sut.Poll(At(70.9));
        Assert.AreEqual(0, _errors.Count);

        _sut.Poll(At(71));
        Assert.AreEqual(1, _errors.Count);
        StringAssert.Contains(_errors[0], "sample#1");
    }

    [TestMethod]
    public void Patch91_DelegatesFrameBoundariesToProbe_AndLiveCheckReadsMissionAndActiveState()
    {
        var source = RepoPaths.ReadSource("Main/Features/BattleLoadDiagnostics/Hooks/Patch91_MissionTickStallProbes.cs", stripComments: true);

        StringAssert.Matches(source, new Regex(@"MissionTickStallProbe\.MissionFrame\.BeginFrame\(\s*__state\s*,\s*IsCurrentMissionContinuing\s*\)"));
        StringAssert.Matches(source, new Regex(@"MissionTickStallProbe\.MissionFrame\.EndFrame\(\s*__state\s*,\s*__exception\s*!=\s*null\s*,\s*__instance\.CurrentMission\?\.CurrentState\s*==\s*Mission\.State\.Continuing\s*\)"));
        StringAssert.Contains(source, "Mission.Current?.CurrentState == Mission.State.Continuing");
        StringAssert.Contains(source, "ActiveState is MissionState");
        StringAssert.Matches(source, new Regex(@"&&\s*!\s*\w+\.ActiveStateDisabledByUser"), "a paused mission is not live");
    }
}
