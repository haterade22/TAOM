using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using TaleWorlds.SaveSystem.Load;
using TAOM.Core.Logging;
using TAOM.Features.SaveLoadDiagnostics;
using TAOM.Features.SaveLoadDiagnostics.Domain;
using TAOM.Features.SaveLoadDiagnostics.Hooks;

namespace TAOM.Tests.Features.SaveLoadDiagnostics;

[TestClass]
public class SaveLoadDiagnosticsServiceTests
{
    private IModLogger _logger;
    private SaveLoadDiagnosticsService _sut;

    [TestInitialize]
    public void Setup()
    {
        _logger = Substitute.For<IModLogger>();
        _sut = new SaveLoadDiagnosticsService(_logger);
    }

    // ---- lifecycle / emit format ----

    [TestMethod]
    public void BeginLoadAttempt_EmitsLoadRequested_WithNameAndSeq1()
    {
        _sut.BeginLoadAttempt("save007");
        _logger.Received().LogInfo(Arg.Is<string>(s =>
            s.Contains("[SaveLoad]") && s.Contains("seq=1") &&
            s.Contains("phase=LoadRequested") && s.Contains("name='save007'")));
    }

    [TestMethod]
    public void BeginSaveAttempt_EmitsSaveBegin_WithName()
    {
        _sut.BeginSaveAttempt("saveauto2");
        _logger.Received().LogInfo(Arg.Is<string>(s =>
            s.Contains("phase=SaveBegin") && s.Contains("name='saveauto2'")));
    }

    // The two campaign-launch phases added 2026-09-12 carry the process memory tokens as their
    // detail, so the 95 s / 2.7 GB stretch after AllBehaviorDataLoaded gets attributed by phase.
    // They ride the same seq/clock as the load attempt they follow.
    [TestMethod]
    public void LogPhase_CampaignLaunchPhases_CarryProcessMemoryTokensOnTheLoadAttemptClock()
    {
        _sut.BeginLoadAttempt("save010");

        _sut.LogPhase(SaveLoadPhase.GameLoaded, TAOM.Features.BattleLoadDiagnostics.ProcessMemoryTokens.Format());
        _sut.LogPhase(SaveLoadPhase.GameInitializationFinished, TAOM.Features.BattleLoadDiagnostics.ProcessMemoryTokens.Format());

        _logger.Received().LogInfo(Arg.Is<string>(s =>
            s.Contains("seq=2") && s.Contains("phase=GameLoaded") && s.Contains("privMB=") && s.Contains("heapMB=")));
        _logger.Received().LogInfo(Arg.Is<string>(s =>
            s.Contains("seq=3") && s.Contains("phase=GameInitializationFinished") && s.Contains("privMB=")));
    }

    [TestMethod]
    public void LogPhase_SecondCall_IncrementsSeq()
    {
        _sut.BeginLoadAttempt("save001");
        _sut.LogPhase(SaveLoadPhase.LoadDataOk, "x=1");
        _logger.Received().LogInfo(Arg.Is<string>(s => s.Contains("seq=2") && s.Contains("phase=LoadDataOk")));
    }

    [TestMethod]
    public void BeginLoadAttempt_AfterPriorEmits_ResetsSeqTo1()
    {
        _sut.BeginLoadAttempt("save001");
        _sut.LogPhase(SaveLoadPhase.LoadDataOk, string.Empty);
        _logger.ClearReceivedCalls();

        _sut.BeginLoadAttempt("save002");

        _logger.Received().LogInfo(Arg.Is<string>(s => s.Contains("seq=1") && s.Contains("name='save002'")));
    }

    [TestMethod]
    public void LogPhase_ContainsElapsedTimestamp()
    {
        _sut.BeginLoadAttempt("save001");
        _sut.LogPhase(SaveLoadPhase.LoadDataOk, string.Empty);
        _logger.Received().LogInfo(Arg.Is<string>(s => s.Contains("t=+") && s.Contains("ms")));
    }

    // ---- fault logging / exception flattening ----

    [TestMethod]
    public void LogFault_AggregateException_NamesAllInners()
    {
        var agg = new AggregateException(
            new NullReferenceException("null buffer"),
            new InvalidCastException("bad cast"));

        _sut.LogFault(SaveLoadPhase.GraphFault, "kind=object", agg);

        _logger.Received().LogError(Arg.Is<string>(s =>
            s.Contains("phase=GraphFault") && s.Contains("kind=object") &&
            s.Contains("NullReferenceException") && s.Contains("InvalidCastException")));
    }

    [TestMethod]
    public void LogFault_TargetInvocationException_UnwrapsToInner()
    {
        var tie = new TargetInvocationException(new InvalidOperationException("real cause"));

        _sut.LogFault(SaveLoadPhase.BehaviorSyncFault, "behavior='X'", tie);

        _logger.Received().LogError(Arg.Is<string>(s =>
            s.Contains("InvalidOperationException") && s.Contains("real cause")));
    }

    [TestMethod]
    public void LogFault_ExceptionWithStack_EmitsStackLine()
    {
        Exception thrown;
        try { throw new InvalidOperationException("boom"); }
        catch (Exception ex) { thrown = ex; }

        _sut.LogFault(SaveLoadPhase.SaveWriteFault, "name='saveauto2'", thrown);

        // Compact line + stack line.
        _logger.Received(2).LogError(Arg.Any<string>());
        _logger.Received().LogError(Arg.Is<string>(s => s.Contains("stack=")));
    }

    [TestMethod]
    public void LogFault_NullException_LogsDetailOnly()
    {
        _sut.LogFault(SaveLoadPhase.LoadFailed, "dialog shown", null);
        _logger.Received(1).LogError(Arg.Is<string>(s => s.Contains("phase=LoadFailed") && s.Contains("dialog shown")));
    }

    [TestMethod]
    public void LogFault_AggregateWrappingTargetInvocation_NamesInnermostCause()
    {
        // The composed production shape: TWParallel wraps worker faults in AggregateException;
        // reflection init callbacks wrap theirs in TargetInvocationException.
        var composed = new AggregateException(
            new TargetInvocationException(new InvalidCastException("the real cause")));

        _sut.LogFault(SaveLoadPhase.GraphFault, "kind=object", composed);

        _logger.Received().LogError(Arg.Is<string>(s =>
            s.Contains("InvalidCastException") && s.Contains("the real cause")));
    }

    [TestMethod]
    public void FaultCount_TracksFaults_AndResetsOnNextAttempt()
    {
        _sut.BeginLoadAttempt("save001");
        Assert.AreEqual(0, _sut.FaultCount);
        _sut.LogFault(SaveLoadPhase.GraphFault, "x", null);
        _sut.LogFault(SaveLoadPhase.GraphFault, "y", null);
        Assert.AreEqual(2, _sut.FaultCount);

        _sut.BeginLoadAttempt("save002");
        Assert.AreEqual(0, _sut.FaultCount);
    }

    [TestMethod]
    public void MarkUnknownSaveId_BeyondCap_StopsLogging()
    {
        _sut.BeginLoadAttempt("save001");
        for (int i = 0; i < 60; i++)
            _sut.MarkUnknownSaveId("object", $"id-{i}");

        // Cap is 50 distinct ids per attempt.
        _logger.Received(50).LogWarning(Arg.Is<string>(s => s.Contains("phase=UnknownSaveId")));
    }

    [TestMethod]
    public void LogFault_BeyondThrottleCap_SuppressesFurtherFaults()
    {
        _sut.BeginLoadAttempt("save001");
        for (int i = 0; i < 25; i++)
            _sut.LogFault(SaveLoadPhase.GraphFault, $"i={i}", null);

        // Cap is 20; null exception => exactly one LogError line per fault.
        _logger.Received(20).LogError(Arg.Any<string>());
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("cap")));
    }

    [TestMethod]
    public void LogFault_ThrottleResets_OnNextAttempt()
    {
        _sut.BeginLoadAttempt("save001");
        for (int i = 0; i < 25; i++)
            _sut.LogFault(SaveLoadPhase.GraphFault, $"i={i}", null);
        _logger.ClearReceivedCalls();

        _sut.BeginLoadAttempt("save002");
        _sut.LogFault(SaveLoadPhase.GraphFault, "fresh", null);

        _logger.Received(1).LogError(Arg.Is<string>(s => s.Contains("fresh")));
    }

    // ---- unknown SaveId dedup ----

    [TestMethod]
    public void MarkUnknownSaveId_SameIdTwice_LogsOnce()
    {
        _sut.BeginLoadAttempt("save001");
        _sut.MarkUnknownSaveId("object", "726900801:101");
        _sut.MarkUnknownSaveId("object", "726900801:101");

        _logger.Received(1).LogWarning(Arg.Is<string>(s =>
            s.Contains("phase=UnknownSaveId") && s.Contains("kind=object") && s.Contains("726900801:101")));
    }

    [TestMethod]
    public void MarkUnknownSaveId_DistinctIds_LogsEach()
    {
        _sut.BeginLoadAttempt("save001");
        _sut.MarkUnknownSaveId("object", "id-A");
        _sut.MarkUnknownSaveId("container", "id-A");
        _sut.MarkUnknownSaveId("object", "id-B");

        _logger.Received(3).LogWarning(Arg.Is<string>(s => s.Contains("phase=UnknownSaveId")));
    }

    [TestMethod]
    public void MarkUnknownSaveId_AfterNextAttempt_LogsAgain()
    {
        _sut.BeginLoadAttempt("save001");
        _sut.MarkUnknownSaveId("object", "id-A");
        _logger.ClearReceivedCalls();

        _sut.BeginLoadAttempt("save001");
        _sut.MarkUnknownSaveId("object", "id-A");

        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("id-A")));
    }

    // ---- resilience ----

    [TestMethod]
    public void LogPhase_LoggerThrows_DoesNotPropagate()
    {
        _logger.When(l => l.LogInfo(Arg.Any<string>())).Throw(new InvalidOperationException("sink died"));
        _sut.LogPhase(SaveLoadPhase.LoadDataOk, "x");
        // Reaching here without an exception is the assertion.
    }

    [TestMethod]
    public void LogFault_LoggerThrows_DoesNotPropagate()
    {
        _logger.When(l => l.LogError(Arg.Any<string>())).Throw(new InvalidOperationException("sink died"));
        _sut.LogFault(SaveLoadPhase.GraphFault, "x", new Exception("e"));
    }

    [TestMethod]
    public void LogPhase_ParallelCalls_AllSequencesDistinct()
    {
        var lines = new ConcurrentBag<string>();
        _logger.When(l => l.LogInfo(Arg.Any<string>())).Do(ci => lines.Add(ci.Arg<string>()));

        _sut.BeginLoadAttempt("save001");
        Parallel.For(0, 100, i => _sut.LogPhase(SaveLoadPhase.GraphFault, $"i={i}"));

        var seqs = lines
            .Select(s => Regex.Match(s, @"seq=(\d+)"))
            .Where(m => m.Success)
            .Select(m => int.Parse(m.Groups[1].Value))
            .ToList();
        Assert.AreEqual(101, seqs.Count);           // Begin + 100 phases
        Assert.AreEqual(101, seqs.Distinct().Count());
    }

    private static Type[] HeaderAndContainerReaderPatchTypes()
    {
        Type[] all;
        try { all = typeof(HeaderLoadData_Readers_Patch).Assembly.GetTypes(); }
        catch (ReflectionTypeLoadException ex) { all = ex.Types.Where(t => t != null).ToArray()!; }
        return all
            .Where(t => t.Namespace == typeof(HeaderLoadData_Readers_Patch).Namespace)
            .Where(t => t.GetCustomAttributes<HarmonyPatchCategory>(inherit: false)
                .Any(a => a.info.category == "Patch61_SaveLoadDiagnostics_ContainerFill"
                    || (a.info.category == "Patch61_SaveLoadDiagnostics"
                        && t != typeof(ObjectHeaderLoadData_CreateObject_Patch)
                        && t != typeof(ContainerHeaderLoadData_GetObjectTypeDefinition_Patch)
                        && t.Name.Contains("HeaderLoadData"))))
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .ToArray();
    }

    [TestMethod]
    public void HeaderAndContainerFinalizers_TakeNoOriginalMethod_AndSkipNullException()
    {
        var patchTypes = HeaderAndContainerReaderPatchTypes();
        Assert.AreEqual(7, patchTypes.Length,
            "expected 3 header reader patches and 4 container reader patches, found: "
            + string.Join(", ", patchTypes.Select(t => t.Name)));

        var svc = Substitute.For<ISaveLoadDiagnosticsService>();
        var logger = Substitute.For<IModLogger>();
        HeaderLoadData_Readers_Patch.Initialize(svc);
        ContainerLoadData_Fill_Patch.Initialize(svc, logger);
        try
        {
            foreach (var type in patchTypes)
            {
                var finalizer = type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                    .Single(m => m.IsDefined(typeof(HarmonyFinalizer), inherit: false));
                Assert.AreEqual(typeof(void), finalizer.ReturnType, type.Name + " finalizer must stay void");
                Assert.IsFalse(finalizer.GetParameters().Any(p => typeof(MethodBase).IsAssignableFrom(p.ParameterType)),
                    type.Name + ".Finalizer must not take MethodBase __originalMethod");

                var args = new object?[finalizer.GetParameters().Length];
                finalizer.Invoke(null, args);
            }

            svc.DidNotReceiveWithAnyArgs().LogFault(default, default!, default);
        }
        finally
        {
            HeaderLoadData_Readers_Patch.Initialize(null!);
            ContainerLoadData_Fill_Patch.Initialize(null!, null!);
        }
    }

    [TestMethod]
    public void HeaderAndContainerFinalizers_OnException_PreserveExactDetailText()
    {
        var patchTypes = HeaderAndContainerReaderPatchTypes();
        Assert.AreEqual(7, patchTypes.Length);

        var svc = Substitute.For<ISaveLoadDiagnosticsService>();
        var logger = Substitute.For<IModLogger>();
        var ex = new InvalidOperationException("corrupt");
        // The real type, uninitialized: once another test has read the target methods, the header property is cached and refuses any other object.
        var containerType = ContainerLoadData_Fill_Patch.ResolveContainerLoadDataType();
        var container = containerType == null ? new object() : FormatterServices.GetUninitializedObject(containerType);
        HeaderLoadData_Readers_Patch.Initialize(svc);
        ContainerLoadData_Fill_Patch.Initialize(svc, logger);
        try
        {
            foreach (var type in patchTypes)
            {
                var finalizer = type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                    .Single(m => m.IsDefined(typeof(HarmonyFinalizer), inherit: false));
                var step = type.Name.Split('_')[1];
                object instance;
                string expected;
                if (type.Name.StartsWith("ContainerLoadData_", StringComparison.Ordinal))
                {
                    instance = container;
                    expected = $"kind=container step={step} saveId='<null>' type='<unresolved>' elements=-1";
                }
                else if (type.Name.StartsWith("ContainerHeaderLoadData_", StringComparison.Ordinal))
                {
                    var header = (ContainerHeaderLoadData)FormatterServices.GetUninitializedObject(typeof(ContainerHeaderLoadData));
                    instance = header;
                    expected = $"kind=containerHeader step={step} id=0 saveId='<null>' type='<unresolved>' containerType={header.ContainerType} elements=0";
                }
                else
                {
                    instance = FormatterServices.GetUninitializedObject(typeof(ObjectHeaderLoadData));
                    expected = $"kind=objectHeader step={step} id=0 saveId='<null>'";
                }

                svc.ClearReceivedCalls();
                finalizer.Invoke(null, new[] { ex, instance });
                svc.Received(1).LogFault(SaveLoadPhase.GraphFault, expected, ex);
            }
        }
        finally
        {
            HeaderLoadData_Readers_Patch.Initialize(null!);
            ContainerLoadData_Fill_Patch.Initialize(null!, null!);
        }
    }

    [TestMethod]
    public void ContainerPatchClass_WhoseMethodIsGone_StepsAside_AndTheOthersKeepTheirTarget()
    {
        Assert.AreEqual("TaleWorlds.SaveSystem", typeof(ContainerHeaderLoadData).Assembly.GetName().Name, "loads the assembly, so this test can run alone");
        Assert.IsNotNull(ContainerLoadData_Fill_Patch.ResolveContainerLoadDataType());
        Assert.IsFalse(ContainerLoadData_Fill_Patch.HasTarget("NoSuchMethod"), "Harmony throws on a class with no target and the category stops there");
        foreach (var name in ContainerLoadData_Fill_Patch.PatchedMethodNames)
            Assert.IsTrue(ContainerLoadData_Fill_Patch.HasTarget(name), name);
        foreach (var type in HeaderAndContainerReaderPatchTypes().Where(t => t.Name.StartsWith("ContainerLoadData_", StringComparison.Ordinal)))
        {
            Assert.IsTrue(type.GetMethods(BindingFlags.Static | BindingFlags.Public).Any(m => m.IsDefined(typeof(HarmonyPrepare), inherit: false)), type.Name + " needs a Prepare");
            var targets = (IEnumerable<MethodBase>)type.GetMethod("TargetMethods", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, null)!;
            Assert.AreEqual(type.Name.Split('_')[1], targets.Single().Name, type.Name + " patches the method whose name it logs");
        }
    }
}
