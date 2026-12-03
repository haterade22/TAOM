using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Features.AgentCapacity;
using static TAOM.Tests.Features.AgentCapacity.AgentCapacitySiteListParserTests;

namespace TAOM.Tests.Features.AgentCapacity;

/// <summary>
/// The apply service against a synthetic engine (<see cref="World"/>): every gate, every refusal, the retries, and the
/// four recovery paths (rolled back, rolled forward, poisoned, and the breaker) through fakes, because no in-game test can
/// provoke them.
/// </summary>
[TestClass]
public class AgentCapacityApplyServiceTests
{
    private const string Id = "taom.agentcap.apply";

    private static void AssertSkip(World w, string reason)
    {
        w.Outcomes.Received(1).Skip(Id, "", "reason=" + reason);
        Assert.AreEqual(1, w.Outcomes.ReceivedCalls().Count(), "exactly one outcome line");
    }

    private static void AssertFail(World w, string reason)
    {
        w.Outcomes.Received(1).Fail(Id, "", "reason=" + reason);
        Assert.AreEqual(1, w.Outcomes.ReceivedCalls().Count(), "exactly one outcome line");
    }

    private static void Apply(World w) => w.Service().Apply();

    [TestMethod]
    public void Apply_EverythingMet_WritesAndPasses()
    {
        var w = new World().Ready();

        Apply(w);

        w.Outcomes.Received(1).Pass(Id, "", "n=4080 regions=2 pages=1 threads=7 passes=2 attempts=1 ms=10.0 managed=4080");
        Assert.AreEqual(1, w.Outcomes.ReceivedCalls().Count());
        Assert.IsTrue(w.Logger.Has("info", "[AgentCapacity] on: N=4080, 2 regions on 1 pages, 7 threads held for 10.0 ms, attempt 1"));
        Assert.AreEqual(2, w.Writer.Batch!.RegionRva.Length);
        Assert.AreEqual(World.Base + 0x1000, w.Writer.Batch.PageAddress.Single());
    }

    [DataTestMethod]
    [DataRow(1, 4080)]
    [DataRow(2, 6120)]
    [DataRow(3, 8160)]
    [DataRow(4, 12240)]
    [DataRow(5, 16320)]
    [DataRow(6, 20400)]
    public void Apply_EachRaisedChoice_PlansThatCapacity(int index, int n)
    {
        var w = new World();
        w.Environment.EngineValue = n;
        w.Ready().SettingIndex(index);

        Apply(w);

        Assert.AreEqual($"hash={w.FileHash16()} n={n}", w.Marker.Written);
        w.Outcomes.Received(1).Pass(Id, "", Arg.Is<string>(d => d.StartsWith($"n={n} ", StringComparison.Ordinal)));
    }

    [DataTestMethod]
    [DataRow("server")]
    [DataRow("not-singleplayer")]
    [DataRow("coop")]
    [DataRow("game-exists")]
    [DataRow("setting-unreadable")]
    [DataRow("setting-off")]
    [DataRow("breaker")]
    [DataRow("debugger")]
    [DataRow("not-loaded")]
    [DataRow("headers")]
    public void Apply_EachGateNotMet_SkipsOnceAndTouchesNothingAfterIt(string gate)
    {
        var w = new World();
        switch (gate)
        {
            case "server": w.Server.IsDedicatedServer.Returns(true); break;
            case "not-singleplayer": w.Environment.SinglePlayer = false; break;
            case "coop": w.Coop.IsCoopActive.Returns(true); break;
            case "game-exists": w.Environment.GameExists = true; break;
            case "setting-unreadable": w.SettingIndex(null); break;
            case "setting-off": w.SettingIndex(0); break;
            case "breaker": w.Marker.Text = "left over"; break;
            case "debugger": w.Environment.Debugger = true; break;
            case "not-loaded": w.Image.LoadedBase = 0; break;
            case "headers": w.SectionNames = new string?[] { ".data" }; break;
        }

        w.Ready();
        Apply(w);

        AssertSkip(w, gate);
        Assert.AreEqual(0, w.Writer.Touched, "no writer call");
        Assert.AreEqual(0, w.Image.FileReads, "no file read");
        Assert.AreEqual(0, w.Environment.PropertyReads, "no managed read");
        w.Settings.ReceivedWithAnyArgs();
    }

    [DataTestMethod]
    [DataRow("server")]
    [DataRow("not-singleplayer")]
    [DataRow("coop")]
    [DataRow("game-exists")]
    [DataRow("setting-unreadable")]
    [DataRow("setting-off")]
    [DataRow("breaker")]
    [DataRow("debugger")]
    public void Apply_GateBeforeTheModuleIsRead_NeverAsksTheImageAdapter(string gate)
    {
        var w = new World();
        switch (gate)
        {
            case "server": w.Server.IsDedicatedServer.Returns(true); break;
            case "not-singleplayer": w.Environment.SinglePlayer = false; break;
            case "coop": w.Coop.IsCoopActive.Returns(true); break;
            case "game-exists": w.Environment.GameExists = true; break;
            case "setting-unreadable": w.SettingIndex(null); break;
            case "setting-off": w.SettingIndex(0); break;
            case "breaker": w.Marker.Text = "left over"; break;
            case "debugger": w.Environment.Debugger = true; break;
        }

        Apply(w.Ready());

        Assert.AreEqual(0, w.Image.Calls);
    }

    [TestMethod]
    public void Apply_ServerAndNotSinglePlayer_StopsAtTheFirstGate()
    {
        var w = new World();
        w.Server.IsDedicatedServer.Returns(true);
        w.Environment.SinglePlayer = false;

        Apply(w.Ready());

        AssertSkip(w, "server");
        Assert.AreEqual(0, w.Environment.PropertyTouches);
        _ = w.Coop.DidNotReceiveWithAnyArgs().IsCoopActive;
        _ = w.Settings.DidNotReceiveWithAnyArgs().SelectedIndex;
    }

    [TestMethod]
    public void Apply_SettingOff_LogsItAndReadsNoFile()
    {
        var w = new World().Ready().SettingIndex(0);

        Apply(w);

        Assert.IsTrue(w.Logger.Has("info", "[AgentCapacity] off: setting is Off; engine capacity stays 2,040"));
        Assert.AreEqual(0, w.Image.Calls);
    }

    [TestMethod]
    public void Apply_SettingOffWithALeftoverMarker_ClearsItWithoutANotice()
    {
        var w = new World();
        w.Marker.Text = "left over";

        Apply(w.Ready().SettingIndex(0));

        AssertSkip(w, "setting-off");
        Assert.AreEqual(1, w.Journal.Count("marker.Clear"));
        Assert.AreEqual(0, w.Journal.Count("env.ShowInquiry"));
    }

    [TestMethod]
    public void Apply_MarkerFromTheLastLaunch_SkipsClearsAndShowsOneInquiryWithoutPreparing()
    {
        var w = new World();
        w.Marker.Text = "hash=abc n=4080";

        Apply(w.Ready());

        AssertSkip(w, "breaker");
        Assert.AreEqual(1, w.Journal.Count("marker.Clear"));
        Assert.AreEqual(1, w.Journal.Count("env.ShowInquiry"));
        Assert.AreEqual(0, w.Writer.Touched);
        Assert.IsTrue(w.Logger.Has("warning", "[AgentCapacity] off: the previous launch stopped during the engine change; skipped for this launch"));
        StringAssert.Contains(w.Environment.Inquiry, "next launch tries again");
    }

    [TestMethod]
    public void Apply_UnknownBuild_SkipsNamingTheFileHashAndPreparesNothing()
    {
        var w = new World().Ready();
        w.Image.Files[World.ResourcePath] = System.Text.Encoding.UTF8.GetBytes(ShippedJson());

        Apply(w);

        AssertSkip(w, "unknown-build");
        Assert.IsTrue(w.Logger.Has("info", $"[AgentCapacity] off: TaleWorlds.Native.dll {w.FileHash16()} has no site list; engine capacity stays 2,040"));
        Assert.AreEqual(0, w.Writer.Touched);
    }

    [TestMethod]
    public void Apply_ListRowWithAnotherTimestamp_SkipsWithImageMismatch()
    {
        var w = new World();
        w.Ready();
        ((Newtonsoft.Json.Linq.JObject)w.Doc["builds"]![0]!)["peTimestamp"] = World.Timestamp + 1;
        w.Image.Files[World.ResourcePath] = System.Text.Encoding.UTF8.GetBytes(w.Doc.ToString());

        Apply(w);

        AssertSkip(w, "image-mismatch");
        Assert.AreEqual(0, w.Writer.Touched);
    }

    [TestMethod]
    public void Apply_ResourceMissing_FailsWithResource()
    {
        var w = new World().Ready();
        w.Image.Files.Remove(World.ResourcePath);

        Apply(w);

        AssertFail(w, "resource");
        Assert.AreEqual(0, w.Writer.Touched);
    }

    [TestMethod]
    public void Apply_ResourceNotJson_FailsWithResource()
    {
        var w = new World().Ready();
        w.Image.Files[World.ResourcePath] = new byte[] { (byte)'{', (byte)'x' };

        Apply(w);

        AssertFail(w, "resource");
    }

    [TestMethod]
    public void Apply_ResourceWithAByteOrderMark_StillParses()
    {
        var w = new World().Ready();
        var json = System.Text.Encoding.UTF8.GetBytes(w.Doc.ToString());
        w.Image.Files[World.ResourcePath] = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(json).ToArray();

        Apply(w);

        w.Outcomes.Received(1).Pass(Id, "", Arg.Any<string>());
    }

    [TestMethod]
    public void Apply_FileBytesDifferFromTheList_FailsAndWritesNothing()
    {
        var w = new World().Ready();
        w.File[0x401] = 0x11;
        w.Resync();

        Apply(w);

        AssertFail(w, "file-mismatch");
        Assert.IsTrue(w.Logger.Has("warning", "[AgentCapacity] off: 1 of 2 sites differ in the file, first at RVA 1000"));
        Assert.AreEqual(0, w.Writer.Touched);
    }

    [TestMethod]
    public void Apply_EngineFileUnreadable_FailsWithFileMismatch()
    {
        var w = new World().Ready();
        w.Image.Files.Remove(w.Image.Path!);

        Apply(w);

        AssertFail(w, "file-mismatch");
    }

    [TestMethod]
    public void Apply_MemoryBytesDifferFromTheList_FailsAndNeverPrepares()
    {
        var w = new World().Ready();
        w.Mapped[0x1008] ^= 0xFF;

        Apply(w);

        AssertFail(w, "memory-mismatch");
        Assert.IsTrue(w.Logger.Has("warning", "[AgentCapacity] off: 1 of 2 sites differ in memory, first at RVA 1008"));
        Assert.AreEqual(0, w.Writer.Touched);
        Assert.AreEqual(0, w.Journal.Count("marker.Write"));
    }

    [TestMethod]
    public void Apply_RegionOutsideTextAndRdata_FailsWithBatch()
    {
        var w = new World();
        w.SectionNames = new string?[] { ".code", ".rdata", ".text" };

        Apply(w.Ready());

        AssertFail(w, "batch");
        Assert.AreEqual(0, w.Writer.Touched);
    }

    [TestMethod]
    public void Apply_PrepareFails_StillRestoresAndReleasesAndNeverWritesTheMarker()
    {
        var w = new World().Ready();
        w.Writer.PrepareResult = false;
        w.Writer.PrepareReason = "no no-GC region";

        Apply(w);

        AssertFail(w, "prepare");
        CollectionAssert.AreEqual(new[] { "writer.Prepare", "writer.Restore", "writer.Release" },
            w.Journal.Calls.Where(c => c.StartsWith("writer.", StringComparison.Ordinal)).ToArray());
        Assert.AreEqual(0, w.Journal.Count("marker.Write"));
        Assert.AreEqual(0, w.Journal.Count("marker.Clear"));
        Assert.IsTrue(w.Logger.Lines.Any(l => l.Level == "warning" && l.Message.Contains("no no-GC region")));
    }

    [TestMethod]
    public void Apply_MakeWritableFails_StillRestoresAndReleasesAndNeverTries()
    {
        var w = new World().Ready();
        w.Writer.MakeWritableResult = 3;

        Apply(w);

        AssertFail(w, "protect");
        CollectionAssert.AreEqual(new[] { "writer.Prepare", "writer.MakeWritable", "writer.Restore", "writer.Release" },
            w.Journal.Calls.Where(c => c.StartsWith("writer.", StringComparison.Ordinal)).ToArray());
        Assert.AreEqual(0, w.Journal.Count("marker.Write"));
    }

    [TestMethod]
    public void Apply_MarkerCannotBeWritten_FailsBeforeTheBarrierAndStillCleansUp()
    {
        var w = new World().Ready();
        w.Marker.WriteResult = false;

        Apply(w);

        AssertFail(w, "marker");
        Assert.AreEqual(0, w.Journal.Count("writer.TryOnce"));
        Assert.AreEqual(1, w.Journal.Count("writer.Restore"));
        Assert.AreEqual(1, w.Journal.Count("writer.Release"));
        Assert.AreEqual(1, w.Journal.Count("marker.Clear"));
    }

    [TestMethod]
    public void Apply_TheMarkerIsWrittenBeforeTheFirstWindowAndClearedAfterTheWriterIsReleased()
    {
        var w = new World().Ready();

        Apply(w);

        CollectionAssert.AreEqual(new[]
            {
                "marker.Read", "writer.Prepare", "writer.MakeWritable", "marker.Write", "writer.TryOnce", "writer.Restore",
                "writer.Release", "env.ReadManagedCapacity", "marker.Clear",
            },
            w.Journal.Calls.ToArray());
        StringAssert.StartsWith(w.Marker.Written, "hash=" + w.FileHash16());
    }

    [TestMethod]
    public void Apply_BusyOnAllFiveAttempts_FailsWithBusyAndPausesFourTimes()
    {
        var w = new World().Ready();
        w.Writer.Outcomes.Clear();
        for (int i = 0; i < 5; i++)
            w.Writer.Outcomes.Enqueue(World.Result(NativeBarrierResult.Busy));

        Apply(w);

        AssertFail(w, "busy");
        Assert.AreEqual(5, w.Journal.Count("writer.TryOnce"));
        CollectionAssert.AreEqual(new[] { 10, 10, 10, 10 }, w.Writer.Pauses);
        Assert.IsTrue(w.Logger.Has("warning",
            "[AgentCapacity] off: thread 77 was inside the engine code being changed (RVA 1004, stack) on all 5 attempts"));
        Assert.AreEqual(0, w.Environment.PropertyReads);
    }

    [TestMethod]
    public void Apply_BusyTwiceThenWritten_PassesOnTheThirdAttempt()
    {
        var w = new World().Ready();
        w.Writer.Outcomes.Clear();
        w.Writer.Outcomes.Enqueue(World.Result(NativeBarrierResult.Busy));
        w.Writer.Outcomes.Enqueue(World.Result(NativeBarrierResult.Busy));
        w.Writer.Outcomes.Enqueue(World.Written());

        Apply(w);

        w.Outcomes.Received(1).Pass(Id, "", Arg.Is<string>(d => d.Contains("attempts=3")));
        Assert.AreEqual(3, w.Journal.Count("writer.TryOnce"));
        Assert.AreEqual(2, w.Writer.Pauses.Count);
        Assert.IsTrue(w.Logger.Lines.Any(l => l.Message.EndsWith("attempt 3", StringComparison.Ordinal)));
    }

    [DataTestMethod]
    [DataRow(NativeBarrierResult.ThreadError, "thread-error")]
    [DataRow(NativeBarrierResult.TimedOut, "timed-out")]
    public void Apply_BarrierErrorOnAllFiveAttempts_FailsAfterRetrying(NativeBarrierResult result, string reason)
    {
        var w = new World().Ready();
        w.Writer.Outcomes.Clear();
        for (int i = 0; i < 5; i++)
            w.Writer.Outcomes.Enqueue(World.Result(result));

        Apply(w);

        AssertFail(w, reason);
        Assert.AreEqual(5, w.Journal.Count("writer.TryOnce"));
        Assert.AreEqual(4, w.Writer.Pauses.Count);
        Assert.IsTrue(w.Logger.Has("warning", $"[AgentCapacity] off: the thread barrier failed ({result}, 3 threads, pass 2) on all 5 attempts"));
    }

    [DataTestMethod]
    [DataRow(NativeBarrierResult.TooManyThreads, "too-many-threads")]
    [DataRow(NativeBarrierResult.PreflightChanged, "preflight-changed")]
    [DataRow(NativeBarrierResult.NotPrepared, "prepare")]
    public void Apply_ResultThatIsNotRetried_EndsAtOnce(NativeBarrierResult result, string reason)
    {
        var w = new World().Ready();
        w.Writer.Outcomes.Clear();
        w.Writer.Outcomes.Enqueue(World.Result(result, firstFailedRva: 0x1008));

        Apply(w);

        AssertFail(w, reason);
        Assert.AreEqual(1, w.Journal.Count("writer.TryOnce"));
        Assert.AreEqual(0, w.Writer.Pauses.Count);
        Assert.AreEqual(1, w.Journal.Count("writer.Release"));
    }

    [TestMethod]
    public void Apply_PreflightChanged_NamesTheRegion()
    {
        var w = new World().Ready();
        w.Writer.Outcomes.Clear();
        w.Writer.Outcomes.Enqueue(World.Result(NativeBarrierResult.PreflightChanged, 0x1008));

        Apply(w);

        Assert.IsTrue(w.Logger.Has("warning",
            "[AgentCapacity] off: the engine bytes changed after the preflight, first at RVA 1008; nothing was written"));
    }

    [TestMethod]
    public void Apply_RolledBack_IsOffWithTheRestoredLineAndNoManagedRead()
    {
        var w = new World().Ready();
        w.Writer.Outcomes.Clear();
        w.Writer.Outcomes.Enqueue(World.Result(NativeBarrierResult.RolledBack, 0x1008));

        Apply(w);

        AssertFail(w, "rolled-back");
        Assert.IsTrue(w.Logger.Has("warning", "[AgentCapacity] off: a write failed at RVA 1008; the engine bytes were restored and verified"));
        Assert.AreEqual(0, w.Environment.PropertyReads);
        Assert.AreEqual(0, w.Journal.Count("env.ShowExitBox"));
        Assert.AreEqual(1, w.Journal.Count("marker.Clear"));
    }

    [TestMethod]
    public void Apply_RolledForward_IsOnWithAWarningAndTheManagedCheck()
    {
        var w = new World().Ready();
        w.Writer.Outcomes.Clear();
        w.Writer.Outcomes.Enqueue(World.Result(NativeBarrierResult.RolledForward, 0x1008));

        Apply(w);

        w.Outcomes.Received(1).Pass(Id, "", Arg.Any<string>());
        Assert.IsTrue(w.Logger.Has("warning", "[AgentCapacity] on: N=4080 after a failed write at RVA 1008 was completed and verified"));
        Assert.AreEqual(1, w.Environment.PropertyReads);
        Assert.AreEqual(0, w.Journal.Count("env.ShowExitBox"));
    }

    [TestMethod]
    public void Apply_Poisoned_LogsTheErrorKeepsTheMarkerAndShowsTheExitBox()
    {
        var w = new World().Ready();
        w.Writer.Outcomes.Clear();
        w.Writer.Outcomes.Enqueue(World.Result(NativeBarrierResult.Poisoned, 0x1008));

        Apply(w);

        AssertFail(w, "poisoned");
        Assert.IsTrue(w.Logger.Has("error", "[AgentCapacity] engine code is half changed after a failed write at RVA 1008; the game must close"));
        Assert.AreEqual(1, w.Journal.Count("env.ShowExitBox"));
        Assert.AreEqual(0, w.Journal.Count("marker.Clear"), "the marker stays so the next launch takes the breaker skip");
        Assert.IsTrue(w.Journal.Index("writer.Release") < w.Journal.Index("env.ShowExitBox"));
        StringAssert.Contains(w.Environment.ExitBox, "The game must close now");
        Assert.AreEqual(0, w.Environment.PropertyReads);
    }

    [TestMethod]
    public void Apply_TheMarkerStaysUntilTheFirstCallIntoPatchedCodeHasReturned()
    {
        var w = new World().Ready();

        Apply(w);

        Assert.IsTrue(w.Journal.Index("env.ReadManagedCapacity") < w.Journal.Index("marker.Clear"));
        Assert.IsTrue(w.Journal.Index("writer.Release") < w.Journal.Index("marker.Clear"));
        Assert.AreEqual(1, w.Journal.Count("marker.Clear"));
    }

    [TestMethod]
    public void Apply_ManagedReadThrows_KeepsTheMarkerSoTheNextLaunchSkips()
    {
        var w = new World().Ready();
        w.Environment.ThrowOnRead = new InvalidOperationException("boom");

        Apply(w);

        AssertFail(w, "exception");
        Assert.AreEqual(0, w.Journal.Count("marker.Clear"));
    }

    [TestMethod]
    public void Apply_Poisoned_ErrorLogThrows_StillShowsTheExitBoxAndKeepsTheMarker()
    {
        var w = new World().Ready();
        w.Writer.Outcomes.Clear();
        w.Writer.Outcomes.Enqueue(World.Result(NativeBarrierResult.Poisoned, 0x1008));
        w.Logger.ThrowOnError = new InvalidOperationException("log file locked");

        Apply(w);

        Assert.AreEqual(1, w.Journal.Count("env.ShowExitBox"));
        Assert.AreEqual(0, w.Journal.Count("marker.Clear"));
    }

    [TestMethod]
    public void Apply_Poisoned_ReleaseThrows_StillShowsTheExitBoxAndKeepsTheMarker()
    {
        var w = new World().Ready();
        w.Writer.Outcomes.Clear();
        w.Writer.Outcomes.Enqueue(World.Result(NativeBarrierResult.Poisoned, 0x1008));
        w.Writer.ThrowOnRelease = new InvalidOperationException("free failed");

        Apply(w);

        Assert.AreEqual(1, w.Journal.Count("env.ShowExitBox"));
        Assert.AreEqual(0, w.Journal.Count("marker.Clear"));
    }

    [TestMethod]
    public void Apply_WrittenThenReleaseThrows_KeepsTheMarker()
    {
        var w = new World().Ready();
        w.Writer.ThrowOnRelease = new InvalidOperationException("free failed");

        Apply(w);

        AssertFail(w, "exception");
        Assert.AreEqual(0, w.Journal.Count("marker.Clear"));
        Assert.AreEqual(0, w.Journal.Count("env.ShowExitBox"));
    }

    [TestMethod]
    public void Apply_Poisoned_NeverClearsTheMarker()
    {
        var w = new World().Ready();
        w.Writer.Outcomes.Clear();
        w.Writer.Outcomes.Enqueue(World.Result(NativeBarrierResult.Poisoned, 0x1008));

        Apply(w);

        Assert.AreEqual(0, w.Journal.Count("marker.Clear"));
        Assert.AreEqual(1, w.Journal.Count("marker.Write"));
    }

    [TestMethod]
    public void Apply_GcRegionEnded_IsNotRetriedBecauseThePrepareRegionIsGone()
    {
        var w = new World().Ready();
        w.Writer.Outcomes.Clear();
        w.Writer.Outcomes.Enqueue(World.Result(NativeBarrierResult.GcRegionEnded));
        w.Writer.Outcomes.Enqueue(World.Result(NativeBarrierResult.Written));

        Apply(w);

        AssertFail(w, "gc-region-ended");
        Assert.AreEqual(1, w.Journal.Count("writer.TryOnce"));
        Assert.AreEqual(0, w.Writer.Pauses.Count);
    }

    [TestMethod]
    public void Apply_DebuggerAttachedInsideTheWindow_FailsOnceWithItsOwnReason()
    {
        var w = new World().Ready();
        w.Writer.Outcomes.Clear();
        w.Writer.Outcomes.Enqueue(World.Result(NativeBarrierResult.DebuggerAttached));
        w.Writer.Outcomes.Enqueue(World.Result(NativeBarrierResult.Written));

        Apply(w);

        AssertFail(w, "debugger");
        Assert.AreEqual(1, w.Journal.Count("writer.TryOnce"));
        Assert.AreEqual(1, w.Journal.Count("marker.Clear"));
    }

    [TestMethod]
    public void Apply_ManagedCacheHoldsTheOldCapacity_IsClearedSoTheEngineIsAskedAgain()
    {
        var w = new World().Ready();
        w.Environment.Cache = 2040;

        Apply(w);

        Assert.AreEqual(1, w.Environment.Clears);
        w.Outcomes.Received(1).Pass(Id, "", Arg.Is<string>(d => d.EndsWith("managed=4080", StringComparison.Ordinal)));
    }

    [DataTestMethod]
    [DataRow(0)]
    [DataRow(4080)]
    public void Apply_ManagedCacheZeroOrAlreadyN_IsLeftAlone(int cache)
    {
        var w = new World().Ready();
        w.Environment.Cache = cache;

        Apply(w);

        Assert.AreEqual(0, w.Environment.Clears);
        w.Outcomes.Received(1).Pass(Id, "", Arg.Any<string>());
    }

    [TestMethod]
    public void Apply_ManagedCacheNotFound_StillReadsTheProperty()
    {
        var w = new World().Ready();
        w.Environment.Cache = null;

        Apply(w);

        Assert.AreEqual(0, w.Environment.Clears);
        Assert.AreEqual(1, w.Environment.PropertyReads);
    }

    [TestMethod]
    public void Apply_ManagedPropertyDisagrees_WarnsAndFails()
    {
        var w = new World().Ready();
        w.Environment.EngineValue = 2040;

        Apply(w);

        AssertFail(w, "managed-mismatch");
        Assert.IsTrue(w.Logger.Has("warning", "[AgentCapacity] managed capacity reads 2040, not 4080"));
        Assert.AreEqual(0, w.Journal.Count("marker.Clear"), "the next launch must not repeat a raise that failed its check");
    }

    [TestMethod]
    public void Apply_PagesNotRestoredAndAReleaseWarning_AreLogged()
    {
        var w = new World().Ready();
        w.Writer.PagesNotRestored = 3;
        w.Writer.ReleaseWarning = "a garbage collection ran during the change";

        Apply(w);

        Assert.IsTrue(w.Logger.Has("warning", "[AgentCapacity] 3 pages could not get their old protection back"));
        Assert.IsTrue(w.Logger.Has("warning", "[AgentCapacity] a garbage collection ran during the change"));
    }

    [TestMethod]
    public void Apply_CalledTwice_DoesNothingTheSecondTime()
    {
        var w = new World().Ready();
        var sut = w.Service();

        sut.Apply();
        var calls = w.Journal.Calls.Count;
        var outcomeCalls = w.Outcomes.ReceivedCalls().Count();
        sut.Apply();

        Assert.AreEqual(calls, w.Journal.Calls.Count);
        Assert.AreEqual(outcomeCalls, w.Outcomes.ReceivedCalls().Count());
    }

    [TestMethod]
    public void Apply_AnAdapterThrowsBeforeTheWindow_FailsWithoutThrowing()
    {
        var w = new World().Ready();
        w.Image.ThrowOnBase = new InvalidOperationException("boom");

        Apply(w);

        AssertFail(w, "exception");
        Assert.IsTrue(w.Logger.Lines.Any(l => l.Level == "warning" && l.Message.Contains("InvalidOperationException: boom")));
    }

    [TestMethod]
    public void Apply_PrepareThrows_StillRestoresReleasesAndDoesNotThrow()
    {
        var w = new World().Ready();
        w.Writer.ThrowOnPrepare = new InvalidOperationException("boom");

        Apply(w);

        AssertFail(w, "exception");
        Assert.AreEqual(1, w.Journal.Count("writer.Restore"));
        Assert.AreEqual(1, w.Journal.Count("writer.Release"));
    }

    [TestMethod]
    public void TryReadHeaderIdentity_ValidHeaders_ReturnsTimestampAndImageSize()
    {
        Assert.IsTrue(AgentCapacityApplyService.TryReadHeaderIdentity(World.BuildHeaders(new string?[] { ".text" }), out var stamp, out var size));
        Assert.AreEqual(World.Timestamp, stamp);
        Assert.AreEqual(World.ImageSize, size);
    }

    [TestMethod]
    public void TryReadHeaderIdentity_ShortOrWildHeaders_ReturnsFalse()
    {
        Assert.IsFalse(AgentCapacityApplyService.TryReadHeaderIdentity(new byte[0x20], out _, out _));
        var wild = new byte[0x100];
        BitConverter.GetBytes(0x7FFFFFF0).CopyTo(wild, 0x3C);
        Assert.IsFalse(AgentCapacityApplyService.TryReadHeaderIdentity(wild, out _, out _));
    }

    [TestMethod]
    public void Sha256Hex_KnownVector_IsLowercaseHex()
    {
        Assert.AreEqual("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
            AgentCapacityApplyService.Sha256Hex(System.Text.Encoding.ASCII.GetBytes("abc")));
    }
}
