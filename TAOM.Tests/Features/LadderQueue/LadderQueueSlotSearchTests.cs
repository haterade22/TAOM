using System;
using System.Linq;
using System.Runtime.CompilerServices;
using DryIoc;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.Library;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.LadderQueue;
using TAOM.Features.LadderQueue.Hooks;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.LadderQueue;

/// <summary>
/// #1693: the engine's slot search scores an empty slot again for every path that reaches it. These tests run the engine's
/// own methods, with and without the patches, on queues without a scene.
/// </summary>
[TestClass]
[TestCategory("RequiresGame")]
[DoNotParallelize]
public class LadderQueueSlotSearchTests
{
    private const string HarmonyId = "taom.tests.ladder-queue";
    private Harmony _harmony = null!;
    private IModLogger _logger = null!;

    [ClassInitialize]
    public static void Init(Microsoft.VisualStudio.TestTools.UnitTesting.TestContext _) => GameAssemblies.EnsureLoaded();

    [TestInitialize]
    public void Setup()
    {
        _harmony = new Harmony(HarmonyId);
        _logger = Substitute.For<IModLogger>();
        LadderQueueAddPatch.Initialize(new SlotSearchReport(_logger));
    }

    [TestCleanup]
    public void Cleanup()
    {
        _harmony.UnpatchAll(HarmonyId);
        SlotSearchMemo.EndSearch();
        LadderQueueAddPatch.Initialize(null);
    }

    private void ApplyPatches()
    {
        _harmony.CreateClassProcessor(typeof(LadderQueueScorePatch)).Patch();
        _harmony.CreateClassProcessor(typeof(LadderQueueAddPatch)).Patch();
    }

    private static (int slot, float score) SearchWithMemo(EngineLadderQueue queue, Vec3 position, out SlotSearchMemo memo)
    {
        SlotSearchMemo.BeginSearch();
        try
        {
            return queue.Search(position);
        }
        finally
        {
            memo = SlotSearchMemo.EndSearch()!;
        }
    }

    [TestMethod]
    public void Search_PatchedAndUnpatched_ChooseTheSameSlotWithTheSameScore()
    {
        var random = new Random(1693);
        var cases = (
            from shape in new[] { EngineLadderQueue.Tower, EngineLadderQueue.Ladder, EngineLadderQueue.Gate }
            from slots in new[] { 1, 2, 7, 23, 60, 110 }
            from keep in new[] { 0.0, 0.1, 0.4, 0.8, 1.0 }
            select (label: $"{shape.Name} slots={slots} keep={keep}",
                queue: new EngineLadderQueue(shape, slots, _ => random.NextDouble() < keep),
                position: new Vec3((float)random.NextDouble() * 40f - 20f, (float)random.NextDouble() * 40f - 20f))).ToList();
        var engine = cases.Select(c => c.queue.Search(c.position)).ToList();

        ApplyPatches();

        for (int i = 0; i < cases.Count; i++)
            Assert.AreEqual(engine[i], SearchWithMemo(cases[i].queue, cases[i].position, out _), cases[i].label);
    }

    [TestMethod]
    public void Search_DeepEmptyQueue_ScoresEachSlotOnce()
    {
        ApplyPatches();
        var queue = new EngineLadderQueue(EngineLadderQueue.Tower, 400, _ => false);

        SearchWithMemo(queue, new Vec3(10f, 10f), out var memo);

        double engineCalls = queue.CountEngineCalls(out int distinctSlots);
        Assert.AreEqual(distinctSlots, memo.SlotsScored);
        Assert.AreEqual(engineCalls, memo.EngineCalls);
    }

    [TestMethod]
    public void EngineCalls_IsTheCountTheEngineMakesWithoutThePatch()
    {
        var queue = new EngineLadderQueue(EngineLadderQueue.Tower, 100, i => i % 9 == 0);
        _harmony.Patch(EngineLadderQueue.Score, prefix: new HarmonyMethod(typeof(LadderQueueSlotSearchTests), nameof(CountCall)));
        _calls = 0;
        queue.Search(new Vec3(10f, 10f));
        int engineCalls = _calls;
        _harmony.UnpatchAll(HarmonyId);
        ApplyPatches();

        SearchWithMemo(queue, new Vec3(10f, 10f), out var memo);

        Assert.AreEqual(engineCalls, memo.EngineCalls);
        Assert.IsTrue(memo.SlotsScored < engineCalls, $"{memo.SlotsScored} of {engineCalls}");
    }

    private static int _calls;

    private static void CountCall() => _calls++;

    [TestMethod]
    public void Search_AfterTheQueueChanged_DoesNotReuseTheLastSearch()
    {
        ApplyPatches();
        var position = new Vec3(10f, 10f);
        SearchWithMemo(new EngineLadderQueue(EngineLadderQueue.Ladder, 60, _ => false), position, out _);
        var full = new EngineLadderQueue(EngineLadderQueue.Ladder, 60, _ => true);

        var second = SearchWithMemo(full, position, out _);

        Assert.IsTrue(second.slot >= 60, $"slot {second.slot} was free only in the first queue");
    }

    [TestMethod]
    public void Score_WithNoSearchOpen_RunsTheEngineMethodAndOpensNoSearch()
    {
        var queue = new EngineLadderQueue(EngineLadderQueue.Ladder, 60, i => i % 3 == 0);
        var engine = queue.Search(new Vec3(5f, -8f));
        ApplyPatches();

        Assert.AreEqual(engine, queue.Search(new Vec3(5f, -8f)));
        Assert.IsNull(SlotSearchMemo.Open);
    }

    [TestMethod]
    public void AddAgentToQueue_ThatThrows_StillClosesItsSearch()
    {
        ApplyPatches();
        long before = SlotSearchMemo.SearchesOnThisThread;

        Assert.ThrowsException<NullReferenceException>(() => new EngineLadderQueue(EngineLadderQueue.Ladder, 20, _ => true).AddNobody());

        Assert.AreEqual(before + 1, SlotSearchMemo.SearchesOnThisThread);
        Assert.IsNull(SlotSearchMemo.Open);
    }

    [TestMethod]
    public void AddPatch_SlowSearch_IsReportedOnceThoughTheFinalizerRunsTwice()
    {
        ApplyPatches();
        var queue = new EngineLadderQueue(EngineLadderQueue.Tower, 300, _ => false);

        LadderQueueAddPatch.Prefix(out bool state);
        queue.Search(new Vec3(10f, 10f));
        LadderQueueAddPatch.Finalizer(state);
        LadderQueueAddPatch.Finalizer(state);

        _logger.Received(1).LogInfo("[LadderQueue] slow slot search avoided: engine_calls=42841431 slots_scored=305");
    }

    [TestMethod]
    public void AddPatch_WithItsPrefixStripped_LeavesAnOpenSearchAlone()
    {
        ApplyPatches();
        _harmony.Unpatch(EngineLadderQueue.Add, AccessTools.Method(typeof(LadderQueueAddPatch), nameof(LadderQueueAddPatch.Prefix)));
        SlotSearchMemo.BeginSearch();

        Assert.ThrowsException<NullReferenceException>(() => new EngineLadderQueue(EngineLadderQueue.Ladder, 20, _ => true).AddNobody());

        Assert.IsNotNull(SlotSearchMemo.Open);
    }

    // Harmony runs every finalizer again when a later one throws after a normal return. The engine's AddAgentToQueue cannot
    // return without a live agent, so a method that runs the same search stands in for it.
    [TestMethod]
    public void AddPatch_WhenALaterFinalizerThrows_ClosesItsSearchAndReportsOnce()
    {
        ApplyPatches();
        _harmony.Patch(
            AccessTools.Method(typeof(LadderQueueSlotSearchTests), nameof(SlowSearch)),
            prefix: new HarmonyMethod(typeof(LadderQueueAddPatch), nameof(LadderQueueAddPatch.Prefix)),
            finalizer: new HarmonyMethod(typeof(LadderQueueAddPatch), nameof(LadderQueueAddPatch.Finalizer)));
        _harmony.Patch(
            AccessTools.Method(typeof(LadderQueueSlotSearchTests), nameof(SlowSearch)),
            finalizer: new HarmonyMethod(typeof(LadderQueueSlotSearchTests), nameof(ThrowingFinalizer)) { priority = Priority.Last });
        _finalizerThrows = 0;

        Assert.ThrowsException<InvalidOperationException>(() => SlowSearch());

        Assert.AreEqual(2, _finalizerThrows, "Harmony did not run the finalizers again");
        Assert.IsNull(SlotSearchMemo.Open);
        _logger.Received(1).LogInfo(NSubstitute.Arg.Any<string>());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void SlowSearch() =>
        new EngineLadderQueue(EngineLadderQueue.Tower, 300, _ => false).Search(new Vec3(10f, 10f));

    private static int _finalizerThrows;

    private static void ThrowingFinalizer()
    {
        _finalizerThrows++;
        throw new InvalidOperationException("a later finalizer");
    }

    [TestMethod]
    public void ScorePostfix_AfterAnotherModSkippedThePrefix_KeepsNothing()
    {
        SlotSearchMemo.BeginSearch();

        LadderQueueScorePatch.Postfix(3, 1, 5f, default);

        Assert.IsFalse(SlotSearchMemo.Open!.TryGet(3, out _, out _));
    }

    [TestMethod]
    public void Module_InitializesTheReportFromTheContainer()
    {
        using var container = new Container();
        container.RegisterInstance(_logger);
        var module = FeatureModules.All.OfType<LadderQueueModule>().Single();
        module.RegisterServices(container);
        LadderQueueAddPatch.Initialize(null);

        module.InitializeStatics(container);

        Assert.AreSame(container.Resolve<SlotSearchReport>(), AccessTools.Field(typeof(LadderQueueAddPatch), "_report").GetValue(null));
        Assert.AreEqual(1, module.PatchCategories.Count);
        Assert.AreEqual(LadderQueueModule.PatchCategory, module.PatchCategories[0].Category);
        Assert.AreEqual(ApplyPhase.GameInit, module.PatchCategories[0].Phase);
        foreach (var patch in new[] { typeof(LadderQueueAddPatch), typeof(LadderQueueScorePatch) })
        {
            Assert.AreEqual(
                LadderQueueModule.PatchCategory,
                patch.GetCustomAttributes(typeof(HarmonyPatchCategory), false).Cast<HarmonyPatchCategory>().Single().info.category,
                patch.Name);
        }
    }
}
