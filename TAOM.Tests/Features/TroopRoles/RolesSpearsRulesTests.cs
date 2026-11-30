using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// The pass rule and the line of the roles_spears step (#1652 slice 10): a measurement of the reach trait. It passes when it ran, which is the gate open, blows at the damage hook and
/// at least one polearm thrust of a reach troop on a man on foot; the knock-back count is reported, never required.
/// </summary>
[TestClass]
public class RolesSpearsRulesTests
{
    private static TroopRoleSnapshot Ran() => new TroopRoleSnapshot
    {
        Calls = 900,
        ReachThrusts = 120,
        ReachAsks = 70,
        ReachKnockbacks = 0,
        NonTipBlows = 14,
        SetBlows = 0,
        Seconds = 91.46,
    };

    private static readonly RolesFight Fight = new RolesFight(88.04f, true, 61, 40, 60, 17, 1);

    // ---- the constants ----

    [TestMethod]
    public void TheConstants_AreTheBriefsOwn()
    {
        Assert.AreEqual("hud_roles_spears.bmp", SpearsTrialRules.Picture);
        StringAssert.StartsWith(SpearsTrialRules.Picture, "hud_");
        Assert.AreEqual(90f, SpearsTrialRules.WatchLimitSeconds);
        Assert.AreEqual(0.7f, SpearsTrialRules.LossLimit);
        Assert.AreEqual(1f, SpearsTrialRules.ReadEverySeconds);
        Assert.AreEqual(RolesTrialRules.BattleWaitSeconds, SpearsTrialRules.BattleWaitSeconds);
        Assert.IsTrue(SpearsTrialRules.BudgetSeconds >= SpearsTrialRules.BattleWaitSeconds + SpearsTrialRules.DeploySeconds + SpearsTrialRules.WatchLimitSeconds + 10f,
            "the budget covers the wait, the settling, the watch and ten seconds for the verdict");
    }

    // ---- when the watch ends ----

    [TestMethod]
    public void WatchIsOver_AtTheLimit_OrWhenEitherSideLostSeventyPercent()
    {
        Assert.IsFalse(SpearsTrialRules.WatchIsOver(10f, 0.1f, 0.1f));
        Assert.IsTrue(SpearsTrialRules.WatchIsOver(90f, 0f, 0f));
        Assert.IsTrue(SpearsTrialRules.WatchIsOver(10f, 0.7f, 0f));
        Assert.IsTrue(SpearsTrialRules.WatchIsOver(10f, 0f, 0.7f));
        Assert.IsFalse(SpearsTrialRules.WatchIsOver(10f, 0.69f, 0.69f));
    }

    [TestMethod]
    public void WatchIsOver_ALossThatIsNoNumberNeverEndsIt_ATimeThatIsNoNumberDoes()
    {
        Assert.IsFalse(SpearsTrialRules.WatchIsOver(10f, float.NaN, float.NaN));
        Assert.IsTrue(SpearsTrialRules.WatchIsOver(float.NaN, 0f, 0f));
    }

    [TestMethod]
    public void PictureDue_WhenTheMeleeIsOn_OrAtTheLatestTime()
    {
        Assert.IsFalse(SpearsTrialRules.PictureDue(5f, SpearsTrialRules.PictureCalls - 1));
        Assert.IsTrue(SpearsTrialRules.PictureDue(5f, SpearsTrialRules.PictureCalls));
        Assert.IsTrue(SpearsTrialRules.PictureDue(SpearsTrialRules.PictureLatestSeconds, 0));
        Assert.IsTrue(SpearsTrialRules.PictureDue(float.NaN, 0));
        Assert.IsTrue(SpearsTrialRules.PictureLatestSeconds < SpearsTrialRules.WatchLimitSeconds, "the picture comes inside the watch");
    }

    // ---- the pass rule ----

    [TestMethod]
    public void ABattleThatRan_Passes_WithNoKnockbacks()
    {
        var reading = new RolesReading(true, Ran());

        Assert.IsNull(SpearsTrialRules.FirstUnmet(reading));
        Assert.IsTrue(SpearsTrialRules.Passes(reading));
    }

    [TestMethod]
    public void TheKnockbackCount_IsReported_AndNotRequired()
    {
        var snapshot = Ran();
        snapshot.ReachKnockbacks = 0;
        snapshot.ReachAsks = 0;
        snapshot.SetBlows = 0;

        Assert.IsTrue(SpearsTrialRules.Passes(new RolesReading(true, snapshot)));
    }

    [DataTestMethod]
    [DataRow("live", "not-live")]
    [DataRow("calls", "none")]
    [DataRow("calls", "negative")]
    [DataRow("reach_thrusts", "none")]
    [DataRow("reach_thrusts", "negative")]
    public void ARequirementBrokenAlone_FailsAndNamesItself(string why, string broken)
    {
        var snapshot = Ran();
        var live = true;
        switch (why + ":" + broken)
        {
            case "live:not-live": live = false; break;
            case "calls:none": snapshot.Calls = 0; break;
            case "calls:negative": snapshot.Calls = -3; break;
            case "reach_thrusts:none": snapshot.ReachThrusts = 0; break;
            default: snapshot.ReachThrusts = -1; break;
        }

        var reading = new RolesReading(live, snapshot);

        Assert.AreEqual(why, SpearsTrialRules.FirstUnmet(reading));
        Assert.IsFalse(SpearsTrialRules.Passes(reading));
    }

    [TestMethod]
    public void TheFirstUnmet_IsTheFirstInTheOrderGateCallsThrusts()
    {
        Assert.AreEqual("live", SpearsTrialRules.FirstUnmet(new RolesReading(false, new TroopRoleSnapshot())));
        Assert.AreEqual("calls", SpearsTrialRules.FirstUnmet(new RolesReading(true, new TroopRoleSnapshot())));
        Assert.AreEqual("reach_thrusts", SpearsTrialRules.FirstUnmet(new RolesReading(true, new TroopRoleSnapshot { Calls = 5 })));
    }

    // ---- the line ----

    [TestMethod]
    public void Facts_OnAPass_AreTheBriefsFieldsInTheBriefsOrder()
    {
        var facts = SpearsTrialRules.Facts(new RolesReading(true, Ran()), Fight);

        Assert.AreEqual("live=true calls=900 reach_thrusts=120 reach_asks=70 reach_knockbacks=0 nontip_blows=14 set_blows=0 seconds=91.5 watched=88.0 ended=loss allies_start=61 allies_left=40 enemies_start=60 enemies_left=17 pictures=1", facts);
    }

    [TestMethod]
    public void Facts_OnAFailure_StartWithWhy_AndKeepEveryCount()
    {
        var snapshot = Ran();
        snapshot.ReachThrusts = 0;

        var facts = SpearsTrialRules.Facts(new RolesReading(true, snapshot), new RolesFight(90f, false, 60, 60, 60, 60, 0));

        StringAssert.StartsWith(facts, "why=reach_thrusts live=true calls=900 reach_thrusts=0 reach_asks=70 reach_knockbacks=0 nontip_blows=14 set_blows=0 ");
        StringAssert.EndsWith(facts, " ended=budget allies_start=60 allies_left=60 enemies_start=60 enemies_left=60 pictures=0");
    }

    [TestMethod]
    public void Facts_ANotLiveReading_WritesLiveFalse()
    {
        var facts = SpearsTrialRules.Facts(new RolesReading(false, new TroopRoleSnapshot()), Fight);

        StringAssert.StartsWith(facts, "why=live live=false calls=0 ");
        Assert.AreEqual(1, facts.Split(' ').Count(w => w.StartsWith("why=")));
    }
}
