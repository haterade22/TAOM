using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Client;
using TAOM.Core.Diagnostics;
using TAOM.Core.Logging;
using TAOM.Features.SkeletonBuffer;
using TAOM.Features.SkeletonBuffer.Hooks;
using TAOM.Tests.Migration;
using TestContext = Microsoft.VisualStudio.TestTools.UnitTesting.TestContext;

namespace TAOM.Tests.Features.SkeletonBuffer;

/// <summary>Binding, IL rewrite and fail-safe tests for Patch191 (#1728).</summary>
[TestClass]
[TestCategory("RequiresGame")]
public class HelmetFitPatchTests
{
    private static bool _gameLoaded;

    [ClassInitialize]
    public static void Init(TestContext _) => _gameLoaded = GameAssemblies.EnsureLoaded();

    private static MethodInfo ResolveTarget()
    {
        if (!_gameLoaded)
            Assert.Inconclusive("Game assemblies not loaded: " + string.Join("; ", GameAssemblies.Diagnostics));
        var info = typeof(Patch191_HelmetFitBudget).GetCustomAttributes<HarmonyPatch>(inherit: false).Single().info;
        Assert.AreEqual("TaleWorlds.MountAndBlade.View.Screens.MissionScreen", info.declaringType.FullName);
        Assert.AreEqual("TaleWorlds.MountAndBlade.IMissionListener.OnEquipItemsFromSpawnEquipment", info.methodName);
        var method = AccessTools.DeclaredMethod(info.declaringType, info.methodName, info.argumentTypes);
        Assert.IsNotNull(method, "MissionScreen.IMissionListener.OnEquipItemsFromSpawnEquipment did not resolve");
        return method!;
    }

    private static MethodInfo EngineCall() =>
        AccessTools.Method(typeof(MetaMesh), nameof(MetaMesh.UseHeadBoneFaceGenScaling),
            new[] { typeof(Skeleton), typeof(sbyte), typeof(MatrixFrame) })!;

    private static MethodInfo GateCall() =>
        AccessTools.Method(typeof(HelmetFitGate), nameof(HelmetFitGate.ApplyHelmetScaling),
            new[] { typeof(MetaMesh), typeof(Skeleton), typeof(sbyte), typeof(MatrixFrame), typeof(Agent) })!;

    private static bool IsEngineCall(CodeInstruction ci) =>
        (ci.opcode == OpCodes.Call || ci.opcode == OpCodes.Callvirt) && ci.operand is MethodInfo mi && mi == EngineCall();

    private static bool IsGateCall(CodeInstruction ci) =>
        ci.opcode == OpCodes.Call && ci.operand is MethodInfo mi && mi == GateCall();

    [TestMethod]
    public void Patch191_HasOneTargetAndCategory_AndLivesInTheClient()
    {
        var patch = typeof(Patch191_HelmetFitBudget);
        Assert.AreEqual(1, patch.GetCustomAttributes(typeof(HarmonyPatch), inherit: false).Length);
        var categories = patch.GetCustomAttributes(typeof(HarmonyPatchCategory), inherit: false)
            .Cast<HarmonyPatchCategory>().Select(c => c.info.category).ToList();
        CollectionAssert.Contains(categories, SkeletonBufferModule.PatchCategory);
        Assert.AreEqual(typeof(TaomClientComposition).Assembly, patch.Assembly);
        Assert.AreEqual("TAOM.Features.SkeletonBuffer.Hooks", patch.Namespace);
    }

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void Transpiler_SwapsTheOneScalingCall_InInstalledEngine_AndInsertsLdarg1()
    {
        var il = PatchProcessor.GetOriginalInstructions(ResolveTarget()).ToList();
        var logger = Substitute.For<IModLogger>();
        var originalLabels = il.Single(IsEngineCall).labels.ToList();
        var saved = SelfDisables.Ledger;
        SelfDisables.Ledger = new SelfDisableLedger();
        try
        {
            var rewritten = HelmetFitTranspiler.GateHelmetScaling(il, logger).ToList();

            logger.DidNotReceive().LogWarning(Arg.Any<string>());
            Assert.AreEqual(0, SelfDisables.Ledger.Take().Count);
            Assert.AreEqual(il.Count + 1, rewritten.Count, "inserts one ldarg.1 before replacing the call");
            Assert.AreEqual(0, rewritten.Count(IsEngineCall));
            Assert.AreEqual(1, rewritten.Count(IsGateCall));
            var gateIndex = rewritten.FindIndex(IsGateCall);
            Assert.AreEqual(OpCodes.Ldarg_1, rewritten[gateIndex - 1].opcode);
            CollectionAssert.AreEqual(originalLabels, rewritten[gateIndex - 1].labels, "branch labels move to ldarg.1");
            Assert.AreEqual(0, rewritten[gateIndex].labels.Count);
        }
        finally
        {
            SelfDisables.Ledger = saved;
        }
    }

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void PatchedMethod_BuildsAReplacementTheJitAccepts()
    {
        var target = ResolveTarget();
        var harmony = new Harmony("taom.test.skeleton-buffer-helmet-fit");
        try
        {
            harmony.Patch(target, transpiler: new HarmonyMethod(typeof(Patch191_HelmetFitBudget).GetMethod(nameof(Patch191_HelmetFitBudget.Transpiler))));
            var info = Harmony.GetPatchInfo(target);
            Assert.IsTrue(info.Transpilers.Any(p => p.owner == harmony.Id));
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
        }
    }

    [DataTestMethod]
    [DataRow(0)]
    [DataRow(2)]
    public void Transpiler_NotExactlyOneCall_LeavesOriginalLogsOnceAndReportsSelfDisable(int callCount)
    {
        if (!_gameLoaded)
            Assert.Inconclusive("Game assemblies not loaded: " + string.Join("; ", GameAssemblies.Diagnostics));
        var original = new List<CodeInstruction> { new(OpCodes.Ldarg_0) };
        for (var i = 0; i < callCount; i++)
            original.Add(new CodeInstruction(OpCodes.Callvirt, EngineCall()));
        original.Add(new CodeInstruction(OpCodes.Ret));
        var beforeOpcodes = original.Select(c => c.opcode).ToList();
        var logger = Substitute.For<IModLogger>();
        var saved = SelfDisables.Ledger;
        SelfDisables.Ledger = new SelfDisableLedger();
        try
        {
            var result = HelmetFitTranspiler.GateHelmetScaling(original, logger).ToList();

            CollectionAssert.AreEqual(beforeOpcodes, result.Select(c => c.opcode).ToList());
            Assert.AreEqual(callCount, result.Count(IsEngineCall));
            Assert.AreEqual(0, result.Count(IsGateCall));
            logger.Received(1).LogWarning(Arg.Is<string>(m => m.StartsWith("[SkeletonBuffer]") && m.Contains($"found {callCount}")));
            var taken = SelfDisables.Ledger.Take();
            Assert.AreEqual(1, taken.Count);
            Assert.AreEqual(SkeletonBufferModule.PatchCategory, taken[0].Id);
        }
        finally
        {
            SelfDisables.Ledger = saved;
        }
    }

    [TestMethod]
    public void Transpiler_SyntheticStreamWithLabelOnCall_MovesLabelToInsertedLdarg1()
    {
        if (!_gameLoaded)
            Assert.Inconclusive("Game assemblies not loaded: " + string.Join("; ", GameAssemblies.Diagnostics));
        var label = new Label();
        var call = new CodeInstruction(OpCodes.Callvirt, EngineCall());
        call.labels.Add(label);
        var stream = new List<CodeInstruction> { new(OpCodes.Nop), call, new(OpCodes.Ret) };
        var logger = Substitute.For<IModLogger>();

        var result = HelmetFitTranspiler.GateHelmetScaling(stream, logger).ToList();

        logger.DidNotReceive().LogWarning(Arg.Any<string>());
        Assert.AreEqual(4, result.Count);
        Assert.AreEqual(OpCodes.Ldarg_1, result[1].opcode);
        CollectionAssert.AreEqual(new[] { label }, result[1].labels);
        Assert.AreEqual(OpCodes.Call, result[2].opcode);
        Assert.AreEqual(GateCall(), result[2].operand);
        Assert.AreEqual(0, result[2].labels.Count);
    }

    [TestMethod]
    public void Transpiler_SyntheticStreamWithTryStartOnCall_MovesTheBlockToInsertedLdarg1()
    {
        if (!_gameLoaded)
            Assert.Inconclusive("Game assemblies not loaded: " + string.Join("; ", GameAssemblies.Diagnostics));
        var block = new ExceptionBlock(ExceptionBlockType.BeginExceptionBlock);
        var call = new CodeInstruction(OpCodes.Callvirt, EngineCall());
        call.blocks.Add(block);
        var stream = new List<CodeInstruction> { new(OpCodes.Nop), call, new(OpCodes.Ret) };

        var result = HelmetFitTranspiler.GateHelmetScaling(stream, Substitute.For<IModLogger>()).ToList();

        Assert.AreEqual(OpCodes.Ldarg_1, result[1].opcode);
        CollectionAssert.AreEqual(new[] { block }, result[1].blocks, "the try starts at the inserted ldarg.1, so the gate call stays inside it");
        Assert.AreEqual(0, result[2].blocks.Count);
    }
}
