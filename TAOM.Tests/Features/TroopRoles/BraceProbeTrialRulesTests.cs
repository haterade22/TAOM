using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// The pass rule, the facts text and the times of the brace probe (#1652 slice 10). The step reports an experiment: it passes when the probe ran, whatever the brace
/// counts are, and fails only with the reason it could not run.
/// </summary>
[TestClass]
public class BraceProbeTrialRulesTests
{
    private static BraceCounts Counts(int probes = 12, int canBrace = 12, int toggled = 12, int usage = 5, int passive = 3, int action = 2, int mountHits = 4) =>
        new(probes, canBrace, toggled, usage, passive, action, mountHits);

    private static BraceWatch Watch(float armed = 6.1f, float nearest = 7.4f, int pictures = 1, int preUsage = 1, int prePassive = 2, int preAction = 0, int endUsage = 4) =>
        new(armed, nearest, pictures, new BracePre(preUsage, prePassive, preAction), endUsage);

    // ---- the pass rule ----

    [TestMethod]
    public void FirstUnmet_AProbeThatRan_IsNull_WhateverTheBraceCountsAre()
    {
        Assert.IsNull(BraceProbeTrialRules.FirstUnmet(Counts(), Watch()));
        Assert.IsNull(BraceProbeTrialRules.FirstUnmet(Counts(canBrace: 0, toggled: 0, usage: 0, passive: 0, action: 0, mountHits: 0), Watch()), "an AI that never braces is a result");
        Assert.IsNull(BraceProbeTrialRules.FirstUnmet(Counts(canBrace: 12, toggled: 12, usage: 12, passive: 12, action: 12, mountHits: 400), Watch()));
    }

    [TestMethod]
    public void FirstUnmet_NoProbes_NamesNoProbes()
    {
        Assert.AreEqual("no_probes", BraceProbeTrialRules.FirstUnmet(Counts(probes: 0, canBrace: 0, toggled: 0, usage: 0, passive: 0, action: 0), Watch()));
        Assert.AreEqual("no_probes", BraceProbeTrialRules.FirstUnmet(Counts(probes: -3, canBrace: 0, toggled: 0, usage: 0, passive: 0, action: 0), Watch()));
    }

    [DataTestMethod]
    [DataRow(0f)]
    [DataRow(-1f)]
    [DataRow(float.NaN)]
    public void FirstUnmet_NeverArmed_NamesNeverArmed(float armed)
    {
        Assert.AreEqual("never_armed", BraceProbeTrialRules.FirstUnmet(Counts(), Watch(armed: armed)));
    }

    [DataTestMethod]
    [DataRow(0.5f)]
    [DataRow(2.9f)]
    public void FirstUnmet_ArmedForLessThanThreeSeconds_NamesArmedShort(float armed)
    {
        Assert.AreEqual("armed_short", BraceProbeTrialRules.FirstUnmet(Counts(), Watch(armed: armed)));
    }

    [TestMethod]
    public void FirstUnmet_ArmedForExactlyThreeSeconds_Passes()
    {
        Assert.IsNull(BraceProbeTrialRules.FirstUnmet(Counts(), Watch(armed: 3f)));
    }

    [DataTestMethod]
    [DataRow(12, 13, 12, 12, 12, 12, 0)]
    [DataRow(12, 12, 37, 12, 12, 12, 0)]
    [DataRow(12, 12, 12, 13, 12, 12, 0)]
    [DataRow(12, 12, 12, 12, 13, 12, 0)]
    [DataRow(12, 12, 12, 12, 12, 13, 0)]
    [DataRow(12, -1, 12, 12, 12, 12, 0)]
    [DataRow(12, 12, 12, 12, 12, 12, -1)]
    public void FirstUnmet_ACountOutsideItsRange_NamesCounts(int probes, int canBrace, int toggled, int usage, int passive, int action, int mountHits)
    {
        Assert.AreEqual("counts", BraceProbeTrialRules.FirstUnmet(new BraceCounts(probes, canBrace, toggled, usage, passive, action, mountHits), Watch()));
    }

    [TestMethod]
    public void FirstUnmet_TogglesCountEveryOneSent_SoUpToThreeAProbeIsInRange()
    {
        Assert.IsNull(BraceProbeTrialRules.FirstUnmet(Counts(toggled: 36), Watch()), "three toggles from each of twelve probes");
        Assert.AreEqual("counts", BraceProbeTrialRules.FirstUnmet(Counts(toggled: -1), Watch()));
    }

    [DataTestMethod]
    [DataRow(13, 0, 0, 0)]
    [DataRow(0, 13, 0, 0)]
    [DataRow(0, 0, 13, 0)]
    [DataRow(0, 0, 0, 13)]
    [DataRow(-1, 0, 0, 0)]
    [DataRow(0, 0, 0, -1)]
    public void FirstUnmet_APreCountOrTheEndCountOutsideItsRange_NamesCounts(int preUsage, int prePassive, int preAction, int endUsage)
    {
        Assert.AreEqual("counts", BraceProbeTrialRules.FirstUnmet(Counts(), Watch(preUsage: preUsage, prePassive: prePassive, preAction: preAction, endUsage: endUsage)));
    }

    [TestMethod]
    public void FirstUnmet_NearestThatIsNoNumber_DoesNotFailTheProbe()
    {
        Assert.IsNull(BraceProbeTrialRules.FirstUnmet(Counts(), Watch(nearest: float.NaN)), "the distance is reported, and the probe ran");
    }

    // ---- the arming and the hold ----

    [TestMethod]
    public void ShouldArm_WithinFortyMetres_IsTrue_AndAnythingElseIsFalse()
    {
        Assert.IsTrue(BraceProbeTrialRules.ShouldArm(40f));
        Assert.IsTrue(BraceProbeTrialRules.ShouldArm(12.5f));
        Assert.IsFalse(BraceProbeTrialRules.ShouldArm(40.01f));
        Assert.IsFalse(BraceProbeTrialRules.ShouldArm(float.NaN), "a distance that is no number never arms");
        Assert.IsFalse(BraceProbeTrialRules.ShouldArm(float.PositiveInfinity));
        Assert.AreEqual(40f, BraceProbeTrialRules.ArmDistance);
    }

    [TestMethod]
    public void HoldIsOver_AtSixSeconds_AndForATimeThatIsNoNumber()
    {
        Assert.IsFalse(BraceProbeTrialRules.HoldIsOver(5.99f));
        Assert.IsTrue(BraceProbeTrialRules.HoldIsOver(6f));
        Assert.IsTrue(BraceProbeTrialRules.HoldIsOver(float.NaN), "a clock that fails ends the hold");
        Assert.AreEqual(6f, BraceProbeTrialRules.HoldSeconds);
    }

    [TestMethod]
    public void PictureDue_TwoSecondsAfterArming_OnceOnly()
    {
        Assert.IsFalse(BraceProbeTrialRules.PictureDue(1.99f, 0));
        Assert.IsTrue(BraceProbeTrialRules.PictureDue(2f, 0));
        Assert.IsFalse(BraceProbeTrialRules.PictureDue(4f, 1));
        Assert.IsFalse(BraceProbeTrialRules.PictureDue(float.NaN, 0));
        Assert.AreEqual("hud_brace_probe.bmp", BraceProbeTrialRules.Picture);
    }

    [TestMethod]
    public void Lowest_KeepsTheSmallestDistance_AndLeavesOutANumberThatIsNoNumber()
    {
        Assert.AreEqual(12f, BraceProbeTrialRules.Lowest(30f, 12f));
        Assert.AreEqual(12f, BraceProbeTrialRules.Lowest(12f, 30f));
        Assert.AreEqual(30f, BraceProbeTrialRules.Lowest(30f, float.NaN));
        Assert.AreEqual(30f, BraceProbeTrialRules.Lowest(float.NaN, 30f));
        Assert.IsTrue(float.IsNaN(BraceProbeTrialRules.Lowest(float.NaN, float.NaN)));
    }

    [TestMethod]
    public void Highest_KeepsTheLargestCountSeen_SoASoldierWhoBracedAndThenFellStillCounts()
    {
        Assert.AreEqual(7, BraceProbeTrialRules.Highest(7, 3));
        Assert.AreEqual(9, BraceProbeTrialRules.Highest(7, 9));
        Assert.AreEqual(0, BraceProbeTrialRules.Highest(0, 0));
    }

    [TestMethod]
    public void TheBudget_CoversEveryWaitOfTheStep_AndStaysNearNinetySeconds()
    {
        var longest = BraceProbeTrialRules.BattleWaitSeconds + BraceProbeTrialRules.DeploySeconds + BraceProbeTrialRules.SettleSeconds
            + BraceProbeTrialRules.ArmWaitSeconds + BraceProbeTrialRules.HoldSeconds + BraceProbeTrialRules.VerdictSeconds;

        Assert.IsTrue(BraceProbeTrialRules.BudgetSeconds >= longest, "budget " + BraceProbeTrialRules.BudgetSeconds + " against " + longest);
        Assert.IsTrue(BraceProbeTrialRules.BudgetSeconds <= 100f);
        Assert.AreEqual(12, BraceProbeTrialRules.ProbeLimit);
        Assert.AreEqual(1f, BraceProbeTrialRules.ReadEverySeconds);
        Assert.IsTrue(BraceProbeTrialRules.MinArmedSeconds <= BraceProbeTrialRules.HoldSeconds);
    }

    // ---- the facts ----

    [TestMethod]
    public void Facts_APass_CarriesEveryKeyOfTheBrief_InItsOrder()
    {
        var facts = BraceProbeTrialRules.Facts(Counts(), Watch(armed: 6.04f, nearest: 7.44f, pictures: 1), null);

        Assert.AreEqual("probes=12 can_brace=12 toggled=12 pre_usage_is_brace=1 pre_passive_met=2 pre_action_passive=0 usage_is_brace=5 end_usage_is_brace=4 passive_met=3 action_passive=2 mount_hits=4 armed_seconds=6.0 nearest=7.4 pictures=1", facts);
    }

    [TestMethod]
    public void Facts_AFailure_PutsTheReasonFirst()
    {
        var facts = BraceProbeTrialRules.Facts(Counts(probes: 0, canBrace: 0, toggled: 0, usage: 0, passive: 0, action: 0, mountHits: 0), Watch(armed: 0f, nearest: 88.2f, pictures: 0, preUsage: 0, prePassive: 0, preAction: 0, endUsage: 0), "no_probes");

        Assert.AreEqual("why=no_probes probes=0 can_brace=0 toggled=0 pre_usage_is_brace=0 pre_passive_met=0 pre_action_passive=0 usage_is_brace=0 end_usage_is_brace=0 passive_met=0 action_passive=0 mount_hits=0 armed_seconds=0.0 nearest=88.2 pictures=0", facts);
    }

    [TestMethod]
    public void Facts_ANearestThatIsNoNumber_ReadsNan()
    {
        StringAssert.Contains(BraceProbeTrialRules.Facts(Counts(), Watch(nearest: float.NaN), null), "nearest=nan ");
    }

    [TestMethod]
    public void Facts_UsesTheInvariantCulture()
    {
        var before = System.Threading.Thread.CurrentThread.CurrentCulture;
        System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
        try
        {
            StringAssert.Contains(BraceProbeTrialRules.Facts(Counts(), Watch(armed: 6.04f, nearest: 7.44f), null), "armed_seconds=6.0 nearest=7.4 ");
        }
        finally
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = before;
        }
    }

    [TestMethod]
    public void LogLine_CarriesTheTagTheTimeAndEveryCountOfTheLook()
    {
        var line = BraceProbeTrialRules.LogLine(3.04f, new BraceLook(Counts(), ActionPassiveLower: 11, Called: 10, MountBlows: 9, UsageNames: "polearm_bracing,polearm_couch"));

        Assert.AreEqual("[BraceProbe] t=3.0 probes=12 can_brace=12 usage_is_brace=5 passive_met=3 action_passive=2 action_passive_ch0=11 toggled=12 called=10 mount_hits=4 mount_blows=9 usage_names=polearm_bracing,polearm_couch", line);
    }

    [TestMethod]
    public void Facts_PutThePreCountsRightAfterToggled_AndTheEndCountRightAfterTheHighestUsage()
    {
        var keys = BraceProbeTrialRules.Facts(Counts(), Watch(), null).Split(' ').Select(f => f.Split('=')[0]).ToArray();

        CollectionAssert.AreEqual(new[] { "probes", "can_brace", "toggled", "pre_usage_is_brace", "pre_passive_met", "pre_action_passive", "usage_is_brace", "end_usage_is_brace", "passive_met", "action_passive", "mount_hits", "armed_seconds", "nearest", "pictures" }, keys);
    }

    [TestMethod]
    public void TheWatchDefaults_AreZero_SoAWatchWithoutThePreReadsStillCompiles()
    {
        var watch = new BraceWatch(6f, 8f, 1);

        Assert.AreEqual(default(BracePre), watch.Pre);
        Assert.AreEqual(0, watch.EndUsageIsBrace);
    }

    [TestMethod]
    public void LogLine_WithNoUsageNames_EndsWithAnEmptyList()
    {
        StringAssert.EndsWith(BraceProbeTrialRules.LogLine(1f, new BraceLook(Counts(), 0, 0, 0)), " mount_blows=0 usage_names=");
    }

    // ---- the usage names of the log ----

    [TestMethod]
    public void DistinctNames_KeepsTheFirstSeenOrder_DropsRepeatsAndEmptyNames()
    {
        Assert.AreEqual("a,b,c", BraceProbeTrialRules.DistinctNames(new[] { "a", "b", "a", "", "c", "b" }));
        Assert.AreEqual("", BraceProbeTrialRules.DistinctNames(new string[0]));
        Assert.AreEqual("", BraceProbeTrialRules.DistinctNames(new string?[] { null, "" }!));
    }

    [TestMethod]
    public void DistinctNames_StopsAtFour()
    {
        Assert.AreEqual("a,b,c,d", BraceProbeTrialRules.DistinctNames(new[] { "a", "b", "c", "d", "e", "f" }));
        Assert.AreEqual(4, BraceProbeTrialRules.MaxUsageNames);
    }

    [TestMethod]
    public void TheKeysOfTheVerdictLine_AreTheOnesTheBriefNames()
    {
        var facts = BraceProbeTrialRules.Facts(Counts(), Watch(), null);

        foreach (var key in new[] { "probes", "can_brace", "toggled", "pre_usage_is_brace", "pre_passive_met", "pre_action_passive", "usage_is_brace", "end_usage_is_brace", "passive_met", "action_passive", "mount_hits", "armed_seconds", "nearest", "pictures" })
            StringAssert.Contains(facts, key + "=");
        Assert.IsFalse(facts.Contains("why="));
        Assert.IsTrue(Array.IndexOf(facts.Split(' '), "probes=12") == 0);
    }
}
