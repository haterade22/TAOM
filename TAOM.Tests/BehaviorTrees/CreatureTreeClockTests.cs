using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Migration;

namespace TAOM.Tests.BehaviorTrees;

/// <summary>
/// The creature trees' sleep, wait, cooldown and rage timers read <c>TreeClock.Now</c>, which is mission time, so a
/// wait follows a pause and the mission's speed. A stamp is written by one node and compared by another, so both
/// sides of a pair must read the same clock (plan 033). No tree code reads <see cref="DateTime.Now"/>,
/// <see cref="DateTime.UtcNow"/>, <see cref="DateTime.Today"/>, <see cref="DateTimeOffset"/>, <see cref="Environment.TickCount"/>, a <see cref="Stopwatch"/> or the engine's
/// application time. Tree code is every type that derives from a tree, node, decorator or listener base, and
/// every type of the creature folders below.
/// </summary>
[TestClass]
public class CreatureTreeClockTests
{
    private static readonly string[] CreatureTreePrefixes =
    {
        "BehaviorTreeWrapper.",
        "BehaviorTrees.",
        "TAOM.Features.AdvancedCombat.BaseBehaviorTree.",
        "TAOM.Features.Animalia.",
        "TAOM.Features.CreatureBandits.BehaviorTreeElements.",
        // The tree classes outside their elements namespace; no trailing dot, so nested closures match too.
        "TAOM.Features.CreatureBandits.CreatureBanditBehaviorTree",
        "TAOM.Features.DwarfAttacks.",
        "TAOM.Features.Elephant.",
        "TAOM.Features.ElephantLike.",
        "TAOM.Features.Elk.",
        "TAOM.Features.Mumakil.",
        "TAOM.Features.Spider.",
        "TAOM.Features.TrollBruteForce.BehaviorTreeElements.",
        "TAOM.Features.TrollBruteForce.TrollBruteForceBehaviorTree",
        "TAOM.Features.Warg.",
        "TAOM.Features.WarRam.",
    };

    private static readonly Type[] TreeBases =
    {
        typeof(global::BehaviorTrees.BehaviorTree),
        typeof(global::BehaviorTrees.Nodes.BTNode),
        typeof(global::BehaviorTrees.AbstractDecorator),
        typeof(global::BehaviorTrees.BTListener),
        typeof(global::BehaviorTrees.ConstantEventListener),
    };

    // Every method that stamps or compares a timer of a tree. A node that takes its time from elsewhere drops out of the callers.
    private static readonly string[] TimerMethods =
    {
        "BehaviorTreeWrapper.Decorators.WaitNSecondsTickDecorator.Evaluate",
        "BehaviorTreeWrapper.Tasks.SleepTask.Execute",
        "TAOM.Features.ElephantLike.BehaviorTreeElements.ElephantLikeAttackOffCooldownDecorator.Evaluate",
        "TAOM.Features.ElephantLike.BehaviorTreeElements.ElephantLikeAttackTaskBase.Execute",
        "TAOM.Features.Spider.BehaviorTreeElements.SpiderAttackOffCooldownDecorator.Evaluate",
        "TAOM.Features.Spider.BehaviorTreeElements.SpiderAttackTaskBase.Execute",
        "TAOM.Features.Warg.BehaviorTreeElements.SetRageAttackTimer.Execute",
        "TAOM.Features.Warg.BehaviorTreeElements.WargAttackTask.Execute",
        "TAOM.Features.Warg.BehaviorTreeElements.WargCanNotFindEnemyDecorator.Evaluate",
    };

    private static HashSet<string> _treeTypes;

    private static bool _gameLoaded;

    [ClassInitialize]
    public static void Init(TestContext _) => _gameLoaded = GameAssemblies.EnsureLoaded();

    [TestMethod]
    public void CreatureTreeCode_NeverReadsAWallClock()
    {
        if (!_gameLoaded)
            Assert.Inconclusive("Game assemblies not loaded: " + string.Join("; ", GameAssemblies.Diagnostics));

        List<string> violations = IlCallScanner.FindCallers(
            typeof(global::BehaviorTreeWrapper.Tasks.SleepTask).Assembly,
            IsWallClockRead,
            out List<string> unreadable,
            out int scanned);

        Assert.IsTrue(scanned > 0, "No method bodies scanned: the scan failed rather than passed.");
        List<string> unreadableTrees = unreadable.Where(IsCreatureTreeCode).ToList();
        Assert.AreEqual(0, unreadableTrees.Count,
            "Unreadable creature-tree method bodies, so the rule cannot vouch: " + string.Join("; ", unreadableTrees));
        List<string> treeViolations = violations.Where(IsCreatureTreeCode).ToList();
        Assert.AreEqual(0, treeViolations.Count,
            "a creature tree's timer must use TreeClock.Now (mission time: it follows a pause and the mission's speed), " +
            "and a stamp's writer and reader must use the same clock: " + string.Join("; ", treeViolations));
    }

    [TestMethod]
    public void EveryTimerOfTheTrees_ReadsTheTreeClock()
    {
        if (!_gameLoaded)
            Assert.Inconclusive("Game assemblies not loaded: " + string.Join("; ", GameAssemblies.Diagnostics));

        List<string> callers = IlCallScanner.FindCallers(
            typeof(global::BehaviorTreeWrapper.Tasks.SleepTask).Assembly,
            m => m.DeclaringType == typeof(global::BehaviorTreeWrapper.TreeClock) && m.Name == "get_Now",
            out _, out _);

        CollectionAssert.AreEquivalent(TimerMethods, callers.Distinct().ToArray(),
            "the methods that read TreeClock.Now changed: " + string.Join("; ", callers));
    }

    [TestMethod]
    public void TheRule_DiscoversTreeTypesByInheritanceAndExcludesServices()
    {
        if (!_gameLoaded)
            Assert.Inconclusive("Game assemblies not loaded: " + string.Join("; ", GameAssemblies.Diagnostics));

        var treeTypes = TreeTypes();
        Assert.IsTrue(treeTypes.Contains("TAOM.Features.DwarfAttacks.BehaviorTreeElements.DwarfAttackTask"));
        Assert.IsTrue(treeTypes.Contains("TAOM.Features.DwarfAttacks.DwarfAttacksBehaviorTree"));
        Assert.IsFalse(IsCreatureTreeCode("TAOM.Features.RaceAbilities.RaceAbilityService.Scale"));
    }

    [TestMethod]
    public void TreeClock_WithNoTestClock_ReadsTheRunningMissionsTime()
    {
        if (!_gameLoaded)
            Assert.Inconclusive("Game assemblies not loaded: " + string.Join("; ", GameAssemblies.Diagnostics));

        MethodInfo now = typeof(global::BehaviorTreeWrapper.TreeClock).GetProperty("Now").GetGetMethod();
        string[] calls = IlCallScanner.ExtractCalledMethods(now, now.GetMethodBody().GetILAsByteArray())
            .Where(m => m.DeclaringType == typeof(TaleWorlds.MountAndBlade.Mission)).Select(m => m.Name).ToArray();

        CollectionAssert.AreEqual(new[] { "get_Current", "get_CurrentTime" }, calls);
    }

    [TestMethod]
    public void ClockRule_AnOffsetRead_IsFound() => AssertFound(nameof(ReadsLocalClock.ReadOffset));

    [TestMethod]
    public void ClockRule_ATodayRead_IsFound() => AssertFound(nameof(ReadsLocalClock.ReadToday));

    [TestMethod]
    public void ClockRule_AnApplicationTimeRead_IsFound() => AssertFound(nameof(ReadsLocalClock.ReadApplicationTime));

    [TestMethod]
    public void ClockRule_ADirectNowRead_IsFound() => AssertFound(nameof(ReadsLocalClock.Read));

    [TestMethod]
    public void ClockRule_ADirectUtcNowRead_IsFound() => AssertFound(nameof(ReadsLocalClock.ReadUtc));

    [TestMethod]
    public void ClockRule_ATickCountRead_IsFound() => AssertFound(nameof(ReadsLocalClock.ReadTicks));

    [TestMethod]
    public void ClockRule_AStopwatchRead_IsFound() => AssertFound(nameof(ReadsLocalClock.ReadStopwatch));

    private static void AssertFound(string methodName)
    {
        MethodInfo method = typeof(ReadsLocalClock).GetMethod(methodName);

        IEnumerable<MethodBase> calls = IlCallScanner.ExtractCalledMethods(method, method.GetMethodBody().GetILAsByteArray());

        Assert.IsTrue(calls.Any(IsWallClockRead),
            "The scanner did not see a direct " + methodName + " wall-clock read, so the creature-tree rule would pass vacuously.");
    }

    private static bool IsWallClockRead(MethodBase m) =>
        ((m.DeclaringType == typeof(DateTime) || m.DeclaringType == typeof(DateTimeOffset))
            && (m.Name == "get_Now" || m.Name == "get_UtcNow" || m.Name == "get_Today"))
        || (m.DeclaringType == typeof(Environment) && m.Name == "get_TickCount")
        || m.DeclaringType == typeof(Stopwatch)
        || (m.DeclaringType == typeof(TaleWorlds.Engine.Time) && m.Name == "get_ApplicationTime");

    private static bool IsCreatureTreeCode(string name) =>
        CreatureTreePrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal))
        || TreeTypes().Contains(name.Substring(0, Math.Max(0, name.LastIndexOf('.'))).Split('+')[0].TrimEnd('.'));

    private static HashSet<string> TreeTypes() =>
        _treeTypes ??= new HashSet<string>(typeof(global::BehaviorTreeWrapper.Tasks.SleepTask).Assembly.GetTypes()
            .Where(type => TreeBases.Any(tree => tree.IsAssignableFrom(type)))
            .Select(type => type.FullName.Split('+')[0]));

    private sealed class ReadsLocalClock
    {
        public DateTime Read() => DateTime.Now;

        public DateTime ReadUtc() => DateTime.UtcNow;

        public int ReadTicks() => Environment.TickCount;

        public long ReadStopwatch() => Stopwatch.GetTimestamp();

        public DateTimeOffset ReadOffset() => DateTimeOffset.UtcNow;

        public DateTime ReadToday() => DateTime.Today;

        public float ReadApplicationTime() => TaleWorlds.Engine.Time.ApplicationTime;
    }
}
