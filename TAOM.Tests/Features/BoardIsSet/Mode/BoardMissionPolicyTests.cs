using System;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Composition;
using TAOM.Features.BoardIsSet.Hooks;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.BoardIsSet.Mode;

/// <summary>No behavior that acts on soldiers in real time joins a board match, and every behavior joins any other mission as before.</summary>
[TestClass]
public class BoardMissionPolicyTests
{
    [DataTestMethod]
    [DataRow(typeof(TAOM.Features.DreadAura.Hooks.DreadAuraMissionLogic))]
    [DataRow(typeof(TAOM.Features.SignatureStrikes.Hooks.SignatureStrikesMissionLogic))]
    [DataRow(typeof(TAOM.Features.TroopRoles.Hooks.TroopRolesMissionLogic))]
    [DataRow(typeof(TAOM.Features.Stamina.Hooks.StaminaMissionLogic))]
    public void ShouldAdd_ARealTimeBehavior_OnlyOutsideTheBoard(Type behavior)
    {
        Assert.IsFalse(BoardMissionPolicy.ShouldAdd(behavior, isBoard: true));
        Assert.IsTrue(BoardMissionPolicy.ShouldAdd(behavior, isBoard: false));
    }

    [DataTestMethod]
    [DataRow(typeof(TAOM.Features.MissionPerf.Hooks.MissionPerfHeartbeatBehavior))]
    [DataRow(typeof(TAOM.Features.MissionPerf.Hooks.MissionTickProfilerBehavior))]
    [DataRow(typeof(TAOM.Features.MissionDiagnostic.Hooks.MissionDiagnosticBehavior))]
    [DataRow(typeof(TAOM.Features.CrashReport.DevTriggers.CrashReportDevTriggerMissionBehavior))]
    [DataRow(typeof(TAOM.Features.DeadTargetReset.Hooks.DeadTargetResetMissionBehavior))]
    [DataRow(typeof(TAOM.Features.SkeletonBuffer.Hooks.SkeletonBufferWatchMissionBehavior))]
    [DataRow(typeof(TAOM.Features.MissionPerf.AnimMemory.Hooks.AnimMemoryProbeMissionBehavior))]
    public void ShouldAdd_ABehaviorThatMeasuresOrGuards_OnTheBoardToo(Type behavior)
    {
        Assert.IsTrue(BoardMissionPolicy.ShouldAdd(behavior, isBoard: true));
    }

    /// <summary>A feature module's behavior reaches the mission by another road than SubModule's own list, and the policy answers for it too.</summary>
    [TestMethod]
    public void ShouldAdd_TheFeatureModulesBehaviors_OnlyTheGuardAndTheMeasurersOnTheBoard()
    {
        var joined = FeatureModules.All.SelectMany(m => m.MissionBehaviors).Select(d => d.BehaviorType)
            .Where(t => BoardMissionPolicy.ShouldAdd(t, isBoard: true)).Select(t => t.Name).OrderBy(n => n, StringComparer.Ordinal);

        CollectionAssert.AreEqual(new[] { "AnimMemoryProbeMissionBehavior", "DeadTargetResetMissionBehavior", "SkeletonBufferWatchMissionBehavior" }, joined.ToArray());
    }

    /// <summary>
    /// Every behavior SubModule adds, its own and the feature modules', goes through the one method that asks the policy first. The one other engine add is the battle-load
    /// closer, which the board needs to end its load; any further add would pass the policy by.
    /// </summary>
    [TestMethod]
    public void SubModule_AsksThePolicy_BeforeItAddsAnyBehavior()
    {
        var source = RepoPaths.StripComments(RepoPaths.Text(RepoPaths.RepoPath("Main", "SubModule.cs")));
        var method = source.IndexOf("void AddBuiltTaomBehavior(MissionBehavior behavior)", StringComparison.Ordinal);
        var ask = source.IndexOf("if (!Features.BoardIsSet.Hooks.BoardMissionPolicy.ShouldAdd(behavior.GetType(), isBoardMission))", StringComparison.Ordinal);
        var add = source.IndexOf("mission.AddMissionBehavior(behavior);", StringComparison.Ordinal);
        var adds = Regex.Matches(source, @"\bAddMissionBehavior\(").Cast<Match>().Select(m => source.Substring(m.Index, Math.Min(120, source.Length - m.Index))).ToList();

        StringAssert.Contains(source, "var isBoardMission = Features.BoardIsSet.Hooks.BoardMissionPolicy.IsBoard(mission);");
        Assert.IsTrue(method >= 0 && method < ask && ask < add, "the policy is asked inside AddBuiltTaomBehavior, before the engine add");
        Assert.AreEqual(2, adds.Count, "an engine add outside AddBuiltTaomBehavior passes the policy by: " + string.Join(" | ", adds));
        Assert.IsTrue(adds.Any(a => a.StartsWith("AddMissionBehavior(behavior);", StringComparison.Ordinal)), string.Join(" | ", adds));
        Assert.IsTrue(adds.Any(a => a.StartsWith("AddMissionBehavior(new Features.BattleLoadDiagnostics.Hooks.BattleLoadPhaseBehavior(", StringComparison.Ordinal)), string.Join(" | ", adds));
        StringAssert.Contains(source, "FeatureModuleHooks.AddMissionBehaviors(mission, AddBuiltTaomBehavior);");
    }
}
