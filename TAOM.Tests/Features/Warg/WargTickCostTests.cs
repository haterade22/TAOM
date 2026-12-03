using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.MountAndBlade;
using TAOM.Core.Logging;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.Warg;
using TAOM.Features.Warg.BehaviorTreeElements;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.Warg;

/// <summary>
/// A warg tree's root runs on every mission tick (the tree is built with a 10 ms delay and
/// BehaviorTreeAgentComponent compares it in whole seconds), so whatever a node's Evaluate or
/// Execute calls, it calls per frame per engaged warg. Five rules, pinned in the IL and by
/// reflection (plan 015, #659): a per-tick method never reaches IoC.Resolve or IoC.ResolveAll,
/// directly or through a method of its own type; no body of the five nodes in TreeNodes reaches
/// either at all (constructors and field initializers included); WargBehaviorTree.BuildTree resolves each
/// node service exactly once per tree; a grid scan asks the yes-or-no SpatialGrid.AnyAgentInRadius
/// and neither builds a List&lt;Agent&gt; nor reads the grid into one (#1717); and a node keeps its
/// services in instance fields, never static ones.
/// </summary>
[TestClass]
public class WargTickCostTests
{
    private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic |
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static bool _gameLoaded;

    /// <summary>A same-type helper whose locals name a type from a game assembly outside the test bin (since
    /// ADR-013 B4c the Warg code names no View type: the controller sits behind IAutonomousMovementController)
    /// can only have its body read once that assembly
    /// resolves. It lives in the game's Modules\Native\bin folder, which GameAssemblies adds.</summary>
    [ClassInitialize]
    public static void Init(TestContext _) => _gameLoaded = GameAssemblies.EnsureLoaded();

    private static IEnumerable<MethodBase> CallsIn(MethodBase method)
    {
        byte[] il = method.GetMethodBody()?.GetILAsByteArray();
        return il == null ? Enumerable.Empty<MethodBase>() : IlCallScanner.ExtractCalledMethods(method, il);
    }

    /// <summary>The method's own calls plus the calls of each same-type method it calls: a static
    /// getter such as the old AdapterFactory property hides its Resolve one level down. A body that
    /// cannot be read fails the test (or is inconclusive with no game install), never passes it.</summary>
    private static List<MethodBase> CallsReachedFrom(Type type, string methodName)
    {
        MethodInfo method = type.GetMethod(methodName, Declared);
        Assert.IsNotNull(method, $"{type.Name}.{methodName} not found");
        List<MethodBase> direct = ReadCalls(method);
        IEnumerable<MethodBase> oneDown = direct.Where(m => m.DeclaringType == type).SelectMany(ReadCalls);
        return direct.Concat(oneDown).ToList();
    }

    private static List<MethodBase> ReadCalls(MethodBase method)
    {
        try
        {
            return CallsIn(method).ToList();
        }
        catch (System.IO.FileNotFoundException ex) when (!_gameLoaded)
        {
            Assert.Inconclusive($"{method.DeclaringType?.Name}.{method.Name} needs a game assembly to read its IL ({ex.FileName}); no game install resolved.");
            throw;
        }
    }

    private static List<string> ResolvesReachedFrom(Type type, string methodName) =>
        CallsReachedFrom(type, methodName)
            .Where(IsResolve)
            .Select(m => m.ToString())
            .ToList();

    private static void AssertNeverResolves(Type type, string methodName)
    {
        List<string> resolves = ResolvesReachedFrom(type, methodName);
        Assert.AreEqual(0, resolves.Count,
            $"{type.Name}.{methodName} runs every tick; use a service resolved once, not IoC.Resolve: {string.Join(", ", resolves)}");
    }

    private static bool ConstructsAnAgentList(IEnumerable<MethodBase> calls) =>
        calls.Any(m => m is ConstructorInfo && m.DeclaringType == typeof(List<Agent>));

    private static bool IsGridCall(MethodBase m, string name) => m.DeclaringType == typeof(SpatialGrid) && m.Name == name;

    /// <summary>Why the method does not scan the grid with a yes-or-no question and no list, or null when it does: it must call
    /// AnyAgentInRadius, call neither of the grid's list-filling queries, and construct no List&lt;Agent&gt;.</summary>
    private static string ListFreeScanProblem(Type type, string methodName)
    {
        List<MethodBase> calls = CallsReachedFrom(type, methodName);
        if (!calls.Any(m => IsGridCall(m, nameof(SpatialGrid.AnyAgentInRadius))))
            return $"{type.Name}.{methodName} does not call SpatialGrid.AnyAgentInRadius";
        if (calls.Any(m => IsGridCall(m, nameof(SpatialGrid.GetNearAliveAgentsInRange)) || IsGridCall(m, nameof(SpatialGrid.GetAgentsInRadius))))
            return $"{type.Name}.{methodName} still collects the agents of a radius into a list";
        if (ConstructsAnAgentList(calls))
            return $"{type.Name}.{methodName} constructs a List<Agent>";
        return null;
    }

    private static void AssertScansWithoutAList(Type type, string methodName) =>
        Assert.IsNull(ListFreeScanProblem(type, methodName), $"{type.Name}.{methodName} runs every tick of every ridden warg's tree; ask the grid a yes-or-no question, never for a list");

    private static bool PassesTeamMask(Type type, string methodName) =>
        CallsReachedFrom(type, methodName).Any(m => IsGridCall(m, nameof(SpatialGrid.TeamsOtherThan)));

    private static void AssertCalls(Type caller, string methodName, Type callee, string calleeName) =>
        Assert.IsTrue(CallsReachedFrom(caller, methodName).Any(m => m.DeclaringType == callee && m.Name == calleeName),
            $"{caller.Name}.{methodName} no longer calls {callee.Name}.{calleeName}; the scan moved and this test needs re-planning");

    private static readonly Type[] TreeNodes =
    {
        typeof(PeriodicallyCheckIfCanAttackAnyone), typeof(CheckOnceIfCanAttackEnemy),
        typeof(WargAiControlledIsNotFacingEnemy), typeof(WargAttackTask), typeof(NoEnemyCloseDecorator),
    };

    /// <summary>Every body a type declares: methods, accessors, instance constructors (where field
    /// initializers compile), the type initializer, and the same for its nested types (lambdas).</summary>
    private static IEnumerable<MethodBase> DeclaredBodies(Type type) =>
        type.GetMethods(Declared).Cast<MethodBase>()
            .Concat(type.GetConstructors(Declared))
            .Concat(type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic).SelectMany(DeclaredBodies))
            .Distinct();

    /// <summary>A container lookup: IoC.Resolve or IoC.ResolveAll.</summary>
    private static bool IsResolve(MethodBase m) =>
        m.DeclaringType == typeof(global::TAOM.IoC) && (m.Name == "Resolve" || m.Name == "ResolveAll");

    private static List<string> ResolvesAnywhereIn(Type type) =>
        DeclaredBodies(type)
            .SelectMany(body => ReadCalls(body).Where(IsResolve).Select(m => $"{type.Name}.{body.Name}: {m}"))
            .ToList();

    // The nodes that need a service take it from WargBehaviorTree.BuildTree, which resolves each
    // service once per tree (maintainer decision 2026-09-24, #659), so none of these five nodes is
    // a service locator. (LogTask, shared from BaseBehaviorTree, still resolves its logger per
    // Execute; it is not a warg node and is not scanned here.)
    [TestMethod]
    public void TreeNodes_ConstructorsAndMembers_NeverResolveFromIoC()
    {
        List<string> resolves = TreeNodes.SelectMany(ResolvesAnywhereIn).ToList();
        Assert.AreEqual(0, resolves.Count,
            $"a warg tree node takes its services through its constructor from WargBehaviorTree, never from IoC: {string.Join("; ", resolves)}");
    }

    [TestMethod]
    public void WargBehaviorTree_BuildTree_ResolvesEachServiceOncePerTree()
    {
        List<string> resolved = ReadCalls(typeof(WargBehaviorTree).GetMethod(nameof(WargBehaviorTree.BuildTree), Declared))
            .Where(IsResolve)
            .Select(m => ((MethodInfo)m).GetGenericArguments()[0].Name)
            .OrderBy(n => n)
            .ToList();
        CollectionAssert.AreEqual(new[] { "IMissionAdapterFactory", "IWargAttackService" }, resolved,
            $"BuildTree resolves: {string.Join(", ", resolved)}");
    }

    [TestMethod]
    public void PeriodicallyCheckIfCanAttackAnyone_Evaluate_NeverResolvesFromIoC()
        => AssertNeverResolves(typeof(PeriodicallyCheckIfCanAttackAnyone), "Evaluate");

    [TestMethod]
    public void CheckOnceIfCanAttackEnemy_Evaluate_NeverResolvesFromIoC()
        => AssertNeverResolves(typeof(CheckOnceIfCanAttackEnemy), "Evaluate");

    [TestMethod]
    public void WargAiControlledIsNotFacingEnemy_Evaluate_NeverResolvesFromIoC()
        => AssertNeverResolves(typeof(WargAiControlledIsNotFacingEnemy), "Evaluate");

    [TestMethod]
    public void WargAttackTask_Execute_NeverResolvesFromIoC()
        => AssertNeverResolves(typeof(WargAttackTask), "Execute");

    [TestMethod]
    public void WargRiderHandManager_Tick_NeverResolvesFromIoC()
        => AssertNeverResolves(typeof(WargRiderHandManager), "Tick");

    [TestMethod]
    public void NoEnemyCloseDecorator_Evaluate_NeverResolvesFromIoC()
        => AssertNeverResolves(typeof(NoEnemyCloseDecorator), "Evaluate");

    [TestMethod]
    public void NoEnemyCloseDecorator_Evaluate_AsksTheGridYesOrNoAndBuildsNoList()
        => AssertScansWithoutAList(typeof(NoEnemyCloseDecorator), "Evaluate");

    [TestMethod]
    public void NoEnemyCloseDecorator_Evaluate_AsksForATeamMask()
        => Assert.IsTrue(PassesTeamMask(typeof(NoEnemyCloseDecorator), "Evaluate"),
            "NoEnemyCloseDecorator.Evaluate must pass a team mask from SpatialGrid.TeamsOtherThan so cells with no enemy team are skipped");

    // The two bite decorators share one question, so the scan is pinned in WargBiteScan and each decorator is pinned to it.
    [TestMethod]
    public void WargBiteScan_AnyLikelyBite_AsksTheGridYesOrNoAndBuildsNoList()
        => AssertScansWithoutAList(typeof(WargBiteScan), "AnyLikelyBite");

    [TestMethod]
    public void WargBiteScan_AnyLikelyBite_AsksForATeamMask()
        => Assert.IsTrue(PassesTeamMask(typeof(WargBiteScan), "AnyLikelyBite"),
            "WargBiteScan.AnyLikelyBite must pass a team mask from SpatialGrid.TeamsOtherThan so cells holding only the own team are skipped");

    [TestMethod]
    public void PeriodicallyCheckIfCanAttackAnyone_Evaluate_AsksWargBiteScan()
        => AssertCalls(typeof(PeriodicallyCheckIfCanAttackAnyone), "Evaluate", typeof(WargBiteScan), nameof(WargBiteScan.AnyLikelyBite));

    [TestMethod]
    public void CheckOnceIfCanAttackEnemy_Evaluate_AsksWargBiteScan()
        => AssertCalls(typeof(CheckOnceIfCanAttackEnemy), "Evaluate", typeof(WargBiteScan), nameof(WargBiteScan.AnyLikelyBite));

    [TestMethod]
    public void WargBiteScan_Bodies_NeverResolveFromIoC()
    {
        Assert.AreEqual(0, ResolvesAnywhereIn(typeof(WargBiteScan)).Count, "the scan runs per warg per tick; its services come from the decorator's constructor");
        AssertNeverResolves(typeof(WargBiteScan), "AnyLikelyBite");
    }

    [TestMethod]
    public void TreeNodes_StaticFields_HoldNoServiceOrScanBuffer()
    {
        // A static service would outlive IoC.Dispose on a module reload; a static buffer would be
        // shared by every warg's tree. The IL rules above scan the type initializer for a resolve,
        // but not for what it stores, so the static fields themselves are checked by reflection.
        List<string> offenders = TreeNodes
            .SelectMany(t => t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .Where(f => f.FieldType.IsInterface || f.FieldType == typeof(List<Agent>))
            .Select(f => $"{f.DeclaringType.Name}.{f.Name}")
            .ToList();
        Assert.AreEqual(0, offenders.Count, $"static service or buffer fields: {string.Join(", ", offenders)}");
    }

    // Controls: fixtures whose IL the rules above must reject, so a scanner that stops seeing a
    // call cannot turn every rule into a vacuous pass. Their methods are never executed.
    private sealed class ResolvesInAHelper
    {
        public void Tick() => Helper();
        private void Helper() => global::TAOM.IoC.Resolve<IModLogger>();
    }

    private sealed class ScansIntoAFreshList
    {
        public bool Evaluate()
        {
            SpatialGrid.Instance.GetNearAliveAgentsInRange(60, null, new List<Agent>());
            return false;
        }
    }

    private sealed class ScansIntoAReusedBuffer
    {
        private readonly List<Agent> _scratch = new();

        public bool Evaluate()
        {
            SpatialGrid.Instance.GetNearAliveAgentsInRange(60, null, _scratch);
            return _scratch.Count == 0;
        }
    }

    private sealed class AsksYesOrNo
    {
        private int _state;

        public bool Evaluate() => SpatialGrid.Instance.AnyAgentInRadius(default, 60f, static (Agent _, ref int _) => true, ref _state);
    }

    [TestMethod]
    public void ResolveCheck_ResolveInASameTypeHelper_IsFound()
        => Assert.AreEqual(1, ResolvesReachedFrom(typeof(ResolvesInAHelper), "Tick").Count);

    private sealed class ResolvesInAFieldInitializer
    {
        private readonly IModLogger _logger = global::TAOM.IoC.Resolve<IModLogger>();
        public IModLogger Logger => _logger;
    }

    [TestMethod]
    public void ResolveCheck_ResolveInAFieldInitializer_IsFound()
        => Assert.AreEqual(1, ResolvesAnywhereIn(typeof(ResolvesInAFieldInitializer)).Count);

    private sealed class ResolvesAllInAMethod
    {
        public void Tick() => global::TAOM.IoC.ResolveAll<IModLogger>();
    }

    [TestMethod]
    public void ResolveCheck_ResolveAllInAPerTickMethod_IsFound()
        => Assert.AreEqual(1, ResolvesReachedFrom(typeof(ResolvesAllInAMethod), "Tick").Count);

    [TestMethod]
    public void ResolveCheck_ResolveAllInAConstructorOrMember_IsFound()
        => Assert.AreEqual(1, ResolvesAnywhereIn(typeof(ResolvesAllInAMethod)).Count);

    [TestMethod]
    public void BufferCheck_ThreeArgumentScanIntoAFreshList_IsFound()
        => Assert.IsTrue(ConstructsAnAgentList(CallsReachedFrom(typeof(ScansIntoAFreshList), "Evaluate")));

    [TestMethod]
    public void ListFreeScanCheck_AScanIntoAFreshList_IsRejected()
        => Assert.IsNotNull(ListFreeScanProblem(typeof(ScansIntoAFreshList), "Evaluate"));

    [TestMethod]
    public void ListFreeScanCheck_AScanIntoAReusedBuffer_IsRejected()
        => StringAssert.Contains(ListFreeScanProblem(typeof(ScansIntoAReusedBuffer), "Evaluate"), "does not call SpatialGrid.AnyAgentInRadius");

    [TestMethod]
    public void ListFreeScanCheck_AYesOrNoQuestion_IsAccepted()
        => Assert.IsNull(ListFreeScanProblem(typeof(AsksYesOrNo), "Evaluate"));

    [TestMethod]
    public void TeamMaskCheck_AnUnmaskedYesOrNoQuestion_IsRejected()
        => Assert.IsFalse(PassesTeamMask(typeof(AsksYesOrNo), "Evaluate"));
}
