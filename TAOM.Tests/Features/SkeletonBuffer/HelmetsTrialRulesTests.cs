using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BattleLoadDiagnostics;
using TAOM.Features.FordsOfWar.Domain;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.SkeletonBuffer;

namespace TAOM.Tests.Features.SkeletonBuffer;

[TestClass]
public class HelmetsTrialRulesTests
{
    [TestMethod]
    public void HelmetFitTrial_DefaultsNullAndForcesBothWays()
    {
        Assert.IsNull(HelmetFitTrial.Override);
        try
        {
            HelmetFitTrial.Override = true;
            Assert.AreEqual(true, HelmetFitTrial.Override);
            HelmetFitTrial.Override = false;
            Assert.AreEqual(false, HelmetFitTrial.Override);
        }
        finally
        {
            HelmetFitTrial.Override = null;
        }
        Assert.IsNull(HelmetFitTrial.Override);
    }

    [TestMethod]
    public void Rows_HaveOffThenOn_WithNoPrerequisiteAndPositiveBudget()
    {
        CollectionAssert.AreEqual(new[] { "helmets_full_off", "helmets_full" }, HelmetsTrialRows.Rows.Select(r => r.Name).ToArray());
        foreach (var row in HelmetsTrialRows.Rows)
        {
            Assert.AreEqual(0, row.Requires.Count, row.Name);
            Assert.IsTrue(row.BudgetSeconds > 0f, row.Name);
        }

        CollectionAssert.AreEqual(new[] { "helmets_full_off", "helmets_full" },
            HelmetsTrialRows.OrderedNamedIn(" helmets_full , HELMETS_FULL_OFF ").ToArray());
        Assert.IsNull(HelmetsTrialRows.StepThatCannotShareAHelmetsBattle(new[] { "enter", "helmets_full_off", "helmets_full" }));
        Assert.AreEqual("fly", HelmetsTrialRows.StepThatCannotShareAHelmetsBattle(new[] { "enter", "fly", "helmets_full" }));
    }

    [TestMethod]
    public void SummarizeAndPoses_PlaceFrontTwelveMetresAheadAtHeadHeight_AndHighFortyMetresUp()
    {
        var allies = new[]
        {
            new Vec3f(80f, 110f, 100f),
            new Vec3f(120f, 110f, 100f),
            new Vec3f(80f, 90f, 100f),
            new Vec3f(120f, 90f, 100f),
        };
        var enemies = new[]
        {
            new Vec3f(80f, 250f, 100f),
            new Vec3f(120f, 250f, 100f),
            new Vec3f(80f, 270f, 100f),
            new Vec3f(120f, 270f, 100f),
        };

        var field = HelmetsTrialRules.Summarize(allies, enemies, 1501, 1500);
        Assert.IsTrue(field.HasArmies);
        Assert.AreEqual(3001, field.Soldiers);
        Assert.AreEqual(100f, field.FrontX, 0.01f);
        Assert.AreEqual(110f, field.FrontY, 0.01f);
        Assert.AreEqual(0f, field.DirX, 0.01f);
        Assert.AreEqual(1f, field.DirY, 0.01f);

        var frontPlan = HelmetsTrialRules.FrontPlan(field);
        var frontPose = HelmetsTrialRules.FrontPose(frontPlan, 100f, field.FrontZ);
        Assert.AreEqual(100f, frontPose.X, 0.01f);
        Assert.AreEqual(122f, frontPose.Y, 0.01f, "12 m in front of the front row");
        Assert.AreEqual(101.5f, frontPose.Z, 0.01f, "head height above ground");
        Assert.AreEqual((float)Math.PI, Math.Abs(frontPose.Yaw), 0.01f, "looking back toward the player front row");

        var highPlan = HelmetsTrialRules.HighPlan(field);
        var highPose = HelmetsTrialRules.HighPose(highPlan, 100f, field.MidZ);
        Assert.AreEqual(100f, highPose.X, 0.01f);
        Assert.IsTrue(highPose.Y < 90f, "placed behind the rear edge of the field to view both armies");
        Assert.AreEqual(140f, highPose.Z, 0.01f, "40 m above ground");
        Assert.AreEqual(0f, highPose.Yaw, 0.01f, "looking along +Y toward the field centre");
        Assert.IsTrue(highPose.Pitch > 0.1f && highPose.Pitch < 1.2f, "angled downward onto the field");
    }

    [TestMethod]
    public void Summarize_EmptySide_HasNoArmies()
    {
        var empty = HelmetsTrialRules.Summarize(Array.Empty<Vec3f>(), new[] { new Vec3f(10f, 20f, 0f) }, 0, 1500);
        Assert.IsFalse(empty.HasArmies);
    }

    [TestMethod]
    public void Passes_EnforcesTheTwoThousandNineHundredStartFloor_AndFrames()
    {
        var frames = new FrameTally();
        frames.Add(1f / 30f);
        frames.Add(1f / 30f);

        var low = new HelmetsWatch(frames, 2899, 2899, 2800f, 1400, 1400, 90f, false, 4);
        Assert.AreEqual("field", HelmetsTrialRules.FirstUnmet(low));
        Assert.IsFalse(HelmetsTrialRules.Passes(low));

        var atFloor = new HelmetsWatch(frames, 2900, 2900, 2850f, 1400, 1400, 90f, false, 4);
        Assert.IsNull(HelmetsTrialRules.FirstUnmet(atFloor));
        Assert.IsTrue(HelmetsTrialRules.Passes(atFloor));

        var noFrames = new HelmetsWatch(new FrameTally(), 3001, 3001, 3001f, 1500, 1500, 90f, false, 4);
        Assert.AreEqual("frames", HelmetsTrialRules.FirstUnmet(noFrames));
        Assert.IsFalse(HelmetsTrialRules.Passes(noFrames));

        var facts = HelmetsTrialRules.Facts(budgetEnabled: false, stallSamplerEnabled: true, atFloor);
        StringAssert.Contains(facts, "helmet_fit=off");
        StringAssert.Contains(facts, "soldiers_start=2900");
        StringAssert.Contains(facts, "fps=30.0");
        StringAssert.Contains(facts, "ended=time");
        StringAssert.Contains(facts, "pictures=4");
        StringAssert.Contains(facts, "pause_seconds=0");
        StringAssert.Contains(facts, "stall_sampler=on");

        var failedFacts = HelmetsTrialRules.Facts(budgetEnabled: true, stallSamplerEnabled: false, low);
        StringAssert.StartsWith(failedFacts, "why=field helmet_fit=on soldiers_start=2899");
        StringAssert.Contains(failedFacts, "stall_sampler=off");
    }

    [TestMethod]
    public void PauseSeconds_ExceedsLastStallThreshold_AndWholePauseSecondsGuardsNonFinite()
    {
        var lastStallThreshold = MissionTickStallWatchdog.SampleThresholdsSeconds.Max();
        Assert.AreEqual(65f, HelmetsTrialRules.PauseSeconds);
        Assert.IsTrue(HelmetsTrialRules.PauseSeconds > lastStallThreshold,
            "pause must outlast the watchdog's last stall threshold (" + lastStallThreshold + " s)");
        Assert.IsTrue(HelmetsTrialRules.BudgetSeconds > HelmetsTrialRules.PauseSeconds + HelmetsTrialRules.WatchLimitSeconds);

        Assert.AreEqual(65, HelmetsTrialRules.WholePauseSeconds(65f));
        Assert.AreEqual(65, HelmetsTrialRules.WholePauseSeconds(65.9f));
        Assert.AreEqual(0, HelmetsTrialRules.WholePauseSeconds(0f));
        Assert.AreEqual(0, HelmetsTrialRules.WholePauseSeconds(-5f));
        Assert.AreEqual(0, HelmetsTrialRules.WholePauseSeconds(float.NaN));
        Assert.AreEqual(0, HelmetsTrialRules.WholePauseSeconds(float.PositiveInfinity));
        Assert.AreEqual(0, HelmetsTrialRules.WholePauseSeconds(float.NegativeInfinity));

        var frames = new FrameTally();
        frames.Add(1f / 30f);
        var paused = new HelmetsWatch(frames, 3001, 3001, 2950f, 1400, 1400, 90f, false, 4, PauseSeconds: 65);
        var facts = HelmetsTrialRules.Facts(budgetEnabled: true, stallSamplerEnabled: true, paused);
        StringAssert.Contains(facts, "pause_seconds=65");
        StringAssert.Contains(facts, "stall_sampler=on");
    }
}
