using System;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.MissionPerf;
using TAOM.Features.SkeletonBuffer;
using TAOM.Features.SkeletonBuffer.Hooks;

namespace TAOM.Tests.Features.SkeletonBuffer;

/// <summary>Pure tests for the 2,100-mesh helmet facegen scaling budget (#1728).</summary>
[TestClass]
public class HelmetFitBudgetTests
{
    [TestMethod]
    public void TryFit_WithinBudget_AllowsAndCountsMeshes()
    {
        var budget = new HelmetFitBudget();
        budget.BeginMission(enabled: true);

        Assert.IsTrue(budget.TryFit(1, alwaysFit: false, "helm_a", () => 2));
        Assert.IsTrue(budget.TryFit(2, alwaysFit: false, "helm_b", () => 3));

        Assert.AreEqual(5, budget.UsedMeshes);
        Assert.AreEqual(2, budget.FittedCount);
        Assert.AreEqual(0, budget.RefusedCount);
    }

    [TestMethod]
    public void TryFit_AtExactCap2100_AllowsThenRefusesNextSoldier()
    {
        var budget = new HelmetFitBudget();
        budget.BeginMission(enabled: true);

        for (var i = 0; i < HelmetFitBudget.MaxFittedMeshes; i++)
            Assert.IsTrue(budget.TryFit(i, alwaysFit: false, "helm_1", () => 1));

        Assert.AreEqual(2100, budget.UsedMeshes);
        Assert.IsFalse(budget.TryFit(2100, alwaysFit: false, "helm_1", () => 1));
        Assert.AreEqual(2100, budget.UsedMeshes);
        Assert.AreEqual(2100, budget.FittedCount);
        Assert.AreEqual(1, budget.RefusedCount);
    }

    [TestMethod]
    public void TryFit_MultiMeshHelmetPastRemainingCap_RefusesAndLeavesRoomForSmallerOne()
    {
        var budget = new HelmetFitBudget();
        budget.BeginMission(enabled: true);
        for (var i = 0; i < 2099; i++)
            Assert.IsTrue(budget.TryFit(i, alwaysFit: false, "helm_1", () => 1));

        Assert.IsFalse(budget.TryFit(2099, alwaysFit: false, "helm_2", () => 2));
        Assert.AreEqual(2099, budget.UsedMeshes);
        Assert.IsTrue(budget.TryFit(2100, alwaysFit: false, "helm_1", () => 1));
        Assert.AreEqual(2100, budget.UsedMeshes);
        Assert.AreEqual(2100, budget.FittedCount);
        Assert.AreEqual(1, budget.RefusedCount);
    }

    [TestMethod]
    public void TryFit_HeroOrPlayer_AlwaysFitsEvenPastCap_AndCountsTowardBudget()
    {
        var budget = new HelmetFitBudget();
        budget.BeginMission(enabled: true);
        for (var i = 0; i < 2100; i++)
            Assert.IsTrue(budget.TryFit(i, alwaysFit: false, "helm_1", () => 1));

        Assert.IsTrue(budget.TryFit(5000, alwaysFit: true, "hero_helm", () => 3));

        Assert.AreEqual(2103, budget.UsedMeshes);
        Assert.AreEqual(2101, budget.FittedCount);
        Assert.AreEqual(0, budget.RefusedCount);

        budget.OnAgentDeleted(0);
        budget.OnAgentDeleted(1);
        budget.OnAgentDeleted(2);
        Assert.AreEqual(2100, budget.UsedMeshes);
        Assert.IsFalse(budget.TryFit(6000, alwaysFit: false, "helm_1", () => 1), "hero's 3 meshes still occupy budget");
        budget.OnAgentDeleted(3);
        Assert.IsTrue(budget.TryFit(6001, alwaysFit: false, "helm_1", () => 1));
    }

    [TestMethod]
    public void TryFit_EquipmentRefresh_ReplacesSoldiersOwnCountInsteadOfAdding()
    {
        var budget = new HelmetFitBudget();
        budget.BeginMission(enabled: true);
        Assert.IsTrue(budget.TryFit(7, alwaysFit: false, "helm_2", () => 2));

        Assert.IsTrue(budget.TryFit(7, alwaysFit: false, "helm_3", () => 3));

        Assert.AreEqual(3, budget.UsedMeshes);
        Assert.AreEqual(2, budget.FittedCount);
    }

    [TestMethod]
    public void TryFit_EquipmentRefreshRefused_FreesPreviousFittedCount()
    {
        var budget = new HelmetFitBudget();
        budget.BeginMission(enabled: true);
        for (var i = 0; i < 2099; i++)
            Assert.IsTrue(budget.TryFit(i, alwaysFit: false, "helm_1", () => 1));
        Assert.IsTrue(budget.TryFit(2099, alwaysFit: false, "helm_1", () => 1));
        Assert.AreEqual(2100, budget.UsedMeshes);

        Assert.IsFalse(budget.TryFit(2099, alwaysFit: false, "helm_3", () => 3));

        Assert.AreEqual(2099, budget.UsedMeshes);
        Assert.AreEqual(1, budget.RefusedCount);
    }

    [TestMethod]
    public void OnAgentDeleted_ReturnsCountSoLaterSoldiersFit()
    {
        var budget = new HelmetFitBudget();
        budget.BeginMission(enabled: true);
        for (var i = 0; i < 1050; i++)
            Assert.IsTrue(budget.TryFit(i, alwaysFit: false, "helm_2", () => 2));
        Assert.IsFalse(budget.TryFit(1050, alwaysFit: false, "helm_2", () => 2));

        budget.OnAgentDeleted(10);

        Assert.AreEqual(2098, budget.UsedMeshes);
        Assert.IsTrue(budget.TryFit(10, alwaysFit: false, "helm_2", () => 2), "reused agent index fits after delete");
        Assert.AreEqual(2100, budget.UsedMeshes);
    }

    [TestMethod]
    public void OnAgentDeleted_UnknownOrAlreadyDeletedAgent_IsNoOp()
    {
        var budget = new HelmetFitBudget();
        budget.BeginMission(enabled: true);
        budget.TryFit(1, alwaysFit: false, "helm_2", () => 2);

        budget.OnAgentDeleted(999);
        budget.OnAgentDeleted(1);
        budget.OnAgentDeleted(1);

        Assert.AreEqual(0, budget.UsedMeshes);
    }

    [TestMethod]
    public void BeginMission_StartsAtZero()
    {
        var budget = new HelmetFitBudget();
        budget.BeginMission(enabled: true);
        for (var i = 0; i < 2101; i++)
            budget.TryFit(i, alwaysFit: false, "helm_1", () => 1);
        Assert.AreEqual(2100, budget.UsedMeshes);
        Assert.AreEqual(1, budget.RefusedCount);

        budget.BeginMission(enabled: true);

        Assert.AreEqual(0, budget.UsedMeshes);
        Assert.AreEqual(0, budget.FittedCount);
        Assert.AreEqual(0, budget.RefusedCount);
    }

    [TestMethod]
    public void TryFit_CachesMeshCountPerItem_SoEngineCallbackRunsOnce()
    {
        var budget = new HelmetFitBudget();
        budget.BeginMission(enabled: true);
        var calls = 0;

        Assert.IsTrue(budget.TryFit(1, alwaysFit: false, "gondor_helm", () => { calls++; return 2; }));
        Assert.IsTrue(budget.TryFit(2, alwaysFit: false, "gondor_helm", () => { calls++; return 99; }));

        Assert.AreEqual(1, calls);
        Assert.AreEqual(4, budget.UsedMeshes);
    }

    [TestMethod]
    public void TryFit_ZeroOrNegativeEngineMeshCount_ClampsToAtLeastOne()
    {
        var budget = new HelmetFitBudget();
        budget.BeginMission(enabled: true);

        Assert.IsTrue(budget.TryFit(1, alwaysFit: false, "zero_helm", () => 0));
        Assert.IsTrue(budget.TryFit(2, alwaysFit: false, "neg_helm", () => -3));
        Assert.IsTrue(budget.TryFit(3, alwaysFit: false, null, () => 0));

        Assert.AreEqual(3, budget.UsedMeshes);
    }

    [TestMethod]
    public void TryFit_WhenDisabled_AllowsEverythingWithoutCountingOrQueryingEngine()
    {
        var budget = new HelmetFitBudget();
        budget.BeginMission(enabled: false);
        var calls = 0;

        for (var i = 0; i < 2200; i++)
            Assert.IsTrue(budget.TryFit(i, alwaysFit: false, "helm_1", () => { calls++; return 1; }));

        Assert.AreEqual(0, calls);
        Assert.AreEqual(0, budget.UsedMeshes);
        Assert.AreEqual(0, budget.FittedCount);
        Assert.AreEqual(0, budget.RefusedCount);
    }

    [TestMethod]
    public void OnAgentDeleted_WhenDisabled_IsNoOp()
    {
        var budget = new HelmetFitBudget();
        budget.BeginMission(enabled: false);

        budget.OnAgentDeleted(1);
        budget.OnAgentDeleted(2);

        Assert.AreEqual(0, budget.UsedMeshes);
        Assert.AreEqual(0, budget.FittedCount);
        Assert.AreEqual(0, budget.RefusedCount);
    }

    [TestMethod]
    public void PeakUsedMeshes_KeepsHighestSumAfterDeaths_AndResetsAtNewMission()
    {
        var budget = new HelmetFitBudget();
        budget.BeginMission(enabled: true);
        for (var i = 0; i < 2100; i++)
            Assert.IsTrue(budget.TryFit(i, alwaysFit: false, "helm_1", () => 1));
        Assert.IsTrue(budget.TryFit(5000, alwaysFit: true, "hero_helm", () => 3));

        for (var i = 0; i < 600; i++)
            budget.OnAgentDeleted(i);

        Assert.AreEqual(1503, budget.UsedMeshes);
        Assert.AreEqual(2103, budget.PeakUsedMeshes);

        budget.BeginMission(enabled: true);
        Assert.AreEqual(0, budget.PeakUsedMeshes);
    }

    [TestMethod]
    public void TryFitAndOnAgentDeleted_ConcurrentThreads_DoNotCorruptState()
    {
        var budget = new HelmetFitBudget();
        budget.BeginMission(enabled: true);
        Exception? failure = null;
        using var start = new ManualResetEventSlim(false);

        var spawner = new Thread(() =>
        {
            try
            {
                start.Wait();
                for (var i = 0; i < 4000; i++)
                    budget.TryFit(i % 512, alwaysFit: false, "helm_2", () => 2);
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        var deleter = new Thread(() =>
        {
            try
            {
                start.Wait();
                for (var i = 0; i < 4000; i++)
                    budget.OnAgentDeleted(i % 512);
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });

        spawner.Start();
        deleter.Start();
        start.Set();
        spawner.Join();
        deleter.Join();

        Assert.IsNull(failure, failure?.ToString());
        Assert.IsTrue(budget.UsedMeshes >= 0);
        Assert.IsTrue(budget.PeakUsedMeshes >= budget.UsedMeshes);
        for (var i = 0; i < 512; i++)
            budget.OnAgentDeleted(i);
        Assert.AreEqual(0, budget.UsedMeshes);
    }

    [TestMethod]
    public void HelmetFitGate_ShouldFit_OrdinarySoldier_FitsWithinCapAndRefusesPastCap()
    {
        var budget = new HelmetFitBudget();
        budget.BeginMission(enabled: true);

        Assert.IsTrue(HelmetFitGate.ShouldFit(budget, 1, isHero: false, isMainAgent: false, isPlayerControlled: false, "helm_2", 2, n => n));
        Assert.AreEqual(2, budget.UsedMeshes);

        for (var i = 2; i < 2100; i++)
            Assert.IsTrue(HelmetFitGate.ShouldFit(budget, i, isHero: false, isMainAgent: false, isPlayerControlled: false, "helm_1", 1, n => n));

        Assert.IsFalse(HelmetFitGate.ShouldFit(budget, 9000, isHero: false, isMainAgent: false, isPlayerControlled: false, "helm_1", 1, n => n));
        Assert.AreEqual(1, budget.RefusedCount);
    }

    [TestMethod]
    public void HelmetFitGate_ShouldFit_Hero_FitsPastCap()
    {
        var budget = new HelmetFitBudget();
        budget.BeginMission(enabled: true);
        for (var i = 0; i < HelmetFitBudget.MaxFittedMeshes; i++)
            Assert.IsTrue(budget.TryFit(i, alwaysFit: false, "helm_1", () => 1));

        Assert.IsTrue(HelmetFitGate.ShouldFit(budget, 9001, isHero: true, isMainAgent: false, isPlayerControlled: false, "hero_helm", 2, n => n));
        Assert.AreEqual(2102, budget.UsedMeshes);
    }

    [TestMethod]
    public void HelmetFitGate_ShouldFit_Player_FitsPastCap()
    {
        var budget = new HelmetFitBudget();
        budget.BeginMission(enabled: true);
        for (var i = 0; i < HelmetFitBudget.MaxFittedMeshes; i++)
            Assert.IsTrue(budget.TryFit(i, alwaysFit: false, "helm_1", () => 1));

        Assert.IsTrue(HelmetFitGate.ShouldFit(budget, 9002, isHero: false, isMainAgent: true, isPlayerControlled: false, "main_helm", 2, n => n));
        Assert.IsTrue(HelmetFitGate.ShouldFit(budget, 9003, isHero: false, isMainAgent: false, isPlayerControlled: true, "player_helm", 2, n => n));
        Assert.AreEqual(2104, budget.UsedMeshes);
    }

    [TestMethod]
    public void HelmetFitGate_ShouldFit_BudgetOffOrNull_AllowsWithoutQueryingMeshes()
    {
        var calls = 0;
        var budget = new HelmetFitBudget();
        budget.BeginMission(enabled: false);

        Assert.IsTrue(HelmetFitGate.ShouldFit(budget, 1, isHero: false, isMainAgent: false, isPlayerControlled: false, "helm_1", 1, _ => { calls++; return 1; }));
        Assert.IsTrue(HelmetFitGate.ShouldFit(null, 2, isHero: false, isMainAgent: false, isPlayerControlled: false, "helm_1", 1, _ => { calls++; return 1; }));
        Assert.AreEqual(0, calls);
    }

    [TestMethod]
    public void HelmetFitGate_ShouldFit_MeshCounterThrows_ReturnsTrueWithoutCounting()
    {
        var budget = new HelmetFitBudget();
        budget.BeginMission(enabled: true);

        var fit = HelmetFitGate.ShouldFit(
            budget, 1, isHero: false, isMainAgent: false, isPlayerControlled: false, "throwing_helm", 0,
            _ => throw new InvalidOperationException("mesh count failed"));

        Assert.IsTrue(fit);
        Assert.AreEqual(0, budget.UsedMeshes);
    }

    [TestMethod]
    public void TryFitAndShouldFit_SeenItem_AllocateNothing()
    {
        Assert.IsTrue(AllocationCounter.Available, "without the counter this test proves nothing");
        var budget = new HelmetFitBudget();
        budget.BeginMission(enabled: true);
        Func<int, int> count = n => n;
        const int batch = 200;
        for (var i = 0; i < batch; i++)
        {
            Assert.IsTrue(budget.TryFit(i, alwaysFit: false, "helm_1", 1, count));
            Assert.IsTrue(HelmetFitGate.ShouldFit(budget, i, isHero: false, isMainAgent: false, isPlayerControlled: false, "helm_1", 1, count));
        }

        var tryFitAllocated = long.MaxValue;
        for (var run = 0; run < 5 && tryFitAllocated != 0; run++)
        {
            budget.BeginMission(enabled: true);
            var before = AllocationCounter.ReadOrZero();
            for (var i = 0; i < batch; i++)
                budget.TryFit(i, alwaysFit: false, "helm_1", 1, count);
            tryFitAllocated = Math.Min(tryFitAllocated, AllocationCounter.ReadOrZero() - before);
        }

        var shouldFitAllocated = long.MaxValue;
        for (var run = 0; run < 5 && shouldFitAllocated != 0; run++)
        {
            budget.BeginMission(enabled: true);
            var before = AllocationCounter.ReadOrZero();
            for (var i = 0; i < batch; i++)
                HelmetFitGate.ShouldFit(budget, i, isHero: false, isMainAgent: false, isPlayerControlled: false, "helm_1", 1, count);
            shouldFitAllocated = Math.Min(shouldFitAllocated, AllocationCounter.ReadOrZero() - before);
        }

        Assert.AreEqual(0L, tryFitAllocated, "TryFit must allocate nothing for an item already seen");
        Assert.AreEqual(0L, shouldFitAllocated, "HelmetFitGate.ShouldFit must allocate nothing for an item already seen");
        Assert.AreEqual(batch, budget.UsedMeshes, "the calls took budget rather than short-circuiting");
    }
}
