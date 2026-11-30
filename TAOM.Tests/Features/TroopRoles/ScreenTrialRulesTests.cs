using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// The pass rule, the times and the line of the roles_screen step (#1649): the AI side of the spear behaviour. It passes when the mission was live and the AI placed a screen or formed a brace
/// at least once; the other counts are reported, never required.
/// </summary>
[TestClass]
public class ScreenTrialRulesTests
{
    private static TroopRoleSnapshot Ran() => new TroopRoleSnapshot
    {
        Calls = 900,
        AiScreens = 12,
        AiBraces = 3,
        AiRings = 4,
        SetBlows = 7,
        Rears = 2,
        Bonus = 5,
        Seconds = 91.46,
    };

    private static readonly RolesFight Fight = new RolesFight(88.04f, true, 61, 40, 70, 17, 1);

    // ---- the constants ----

    [TestMethod]
    public void TheConstants_AreTheBriefsOwn()
    {
        Assert.AreEqual("hud_roles_screen.bmp", ScreenTrialRules.Picture);
        StringAssert.StartsWith(ScreenTrialRules.Picture, "hud_");
        Assert.AreEqual(100f, ScreenTrialRules.WatchLimitSeconds);
        Assert.AreEqual(25f, ScreenTrialRules.PictureAtSeconds);
        Assert.AreEqual(0.7f, ScreenTrialRules.LossLimit);
        Assert.AreEqual(1f, ScreenTrialRules.ReadEverySeconds);
        Assert.AreEqual(SpearsTrialRules.DeploySeconds, ScreenTrialRules.DeploySeconds);
        Assert.AreEqual(RolesTrialRules.BattleWaitSeconds, ScreenTrialRules.BattleWaitSeconds);
        Assert.IsTrue(ScreenTrialRules.BudgetSeconds >= ScreenTrialRules.BattleWaitSeconds + ScreenTrialRules.DeploySeconds + ScreenTrialRules.WatchLimitSeconds + 10f,
            "the budget covers the wait, the settling, the watch and ten seconds for the verdict");
        Assert.IsTrue(ScreenTrialRules.PictureAtSeconds < ScreenTrialRules.WatchLimitSeconds, "the picture comes inside the watch");
    }

    // ---- when the watch ends ----

    [TestMethod]
    public void WatchIsOver_AtTheLimit_OrWhenEitherSideLostSeventyPercent()
    {
        Assert.IsFalse(ScreenTrialRules.WatchIsOver(10f, 0.1f, 0.1f));
        Assert.IsTrue(ScreenTrialRules.WatchIsOver(100f, 0f, 0f));
        Assert.IsFalse(ScreenTrialRules.WatchIsOver(99.9f, 0f, 0f));
        Assert.IsTrue(ScreenTrialRules.WatchIsOver(10f, 0.7f, 0f));
        Assert.IsTrue(ScreenTrialRules.WatchIsOver(10f, 0f, 0.7f));
        Assert.IsFalse(ScreenTrialRules.WatchIsOver(10f, 0.69f, 0.69f));
    }

    [TestMethod]
    public void WatchIsOver_ALossThatIsNoNumberNeverEndsIt()
    {
        Assert.IsFalse(ScreenTrialRules.WatchIsOver(10f, float.NaN, float.NaN));
    }

    [TestMethod]
    public void WatchIsOver_ATimeThatIsNoNumberEndsIt()
    {
        Assert.IsTrue(ScreenTrialRules.WatchIsOver(float.NaN, 0f, 0f));
    }

    // ---- the picture ----

    [TestMethod]
    public void PictureDue_AtTwentyFiveSecondsAfterTheCharge_AndNotBefore()
    {
        Assert.IsFalse(ScreenTrialRules.PictureDue(0f));
        Assert.IsFalse(ScreenTrialRules.PictureDue(24.9f));
        Assert.IsTrue(ScreenTrialRules.PictureDue(25f));
        Assert.IsTrue(ScreenTrialRules.PictureDue(60f));
    }

    [TestMethod]
    public void PictureDue_ATimeThatIsNoNumber_IsDue()
    {
        Assert.IsTrue(ScreenTrialRules.PictureDue(float.NaN));
    }

    // ---- the pass rule ----

    [TestMethod]
    public void ABattleWithAScreenAndABrace_Passes()
    {
        var reading = new RolesReading(true, Ran());

        Assert.IsNull(ScreenTrialRules.FirstUnmet(reading));
        Assert.IsTrue(ScreenTrialRules.Passes(reading));
    }

    [TestMethod]
    public void AScreenAlone_Passes()
    {
        var snapshot = Ran();
        snapshot.AiBraces = 0;

        Assert.IsTrue(ScreenTrialRules.Passes(new RolesReading(true, snapshot)));
    }

    [TestMethod]
    public void ABraceAlone_Passes()
    {
        var snapshot = Ran();
        snapshot.AiScreens = 0;

        Assert.IsTrue(ScreenTrialRules.Passes(new RolesReading(true, snapshot)));
    }

    [TestMethod]
    public void NeitherAScreenNorABrace_FailsWithAiIdle()
    {
        var snapshot = Ran();
        snapshot.AiScreens = 0;
        snapshot.AiBraces = 0;
        var reading = new RolesReading(true, snapshot);

        Assert.AreEqual("ai_idle", ScreenTrialRules.FirstUnmet(reading));
        Assert.IsFalse(ScreenTrialRules.Passes(reading));
    }

    [TestMethod]
    public void NegativeCounts_FailWithAiIdle()
    {
        var snapshot = Ran();
        snapshot.AiScreens = -2;
        snapshot.AiBraces = -1;

        Assert.AreEqual("ai_idle", ScreenTrialRules.FirstUnmet(new RolesReading(true, snapshot)));
    }

    [TestMethod]
    public void OneNegativeCount_FailsWithAiIdle_WhateverTheOtherCounted()
    {
        var snapshot = Ran();
        snapshot.AiScreens = 5;
        snapshot.AiBraces = -1;
        Assert.AreEqual("ai_idle", ScreenTrialRules.FirstUnmet(new RolesReading(true, snapshot)), "five plus minus one is above zero; a negative count is still no count");

        snapshot.AiScreens = -1;
        snapshot.AiBraces = 5;
        Assert.AreEqual("ai_idle", ScreenTrialRules.FirstUnmet(new RolesReading(true, snapshot)));
    }

    [TestMethod]
    public void AMissionThatWasNotLive_FailsWithNotLive_EvenWithCounts()
    {
        var reading = new RolesReading(false, Ran());

        Assert.AreEqual("not_live", ScreenTrialRules.FirstUnmet(reading));
        Assert.IsFalse(ScreenTrialRules.Passes(reading));
    }

    [TestMethod]
    public void TheFirstUnmet_IsTheGateBeforeTheCounts()
    {
        Assert.AreEqual("not_live", ScreenTrialRules.FirstUnmet(new RolesReading(false, new TroopRoleSnapshot())));
        Assert.AreEqual("ai_idle", ScreenTrialRules.FirstUnmet(new RolesReading(true, new TroopRoleSnapshot())));
    }

    // ---- the line ----

    [TestMethod]
    public void Facts_OnAPass_AreTheBriefsFieldsInTheBriefsOrder()
    {
        var facts = ScreenTrialRules.Facts(new RolesReading(true, Ran()), Fight, 30, 11);

        Assert.AreEqual("live=true calls=900 ai_screens=12 ai_braces=3 ai_rings=4 set_blows=7 rears=2 bonus=5 seconds=91.5 watched=88.0 ended=loss allies_start=61 allies_left=40 enemies_start=70 enemies_left=17 archers_start=30 archers_left=11 pictures=1", facts);
    }

    [TestMethod]
    public void Facts_OnAnIdleAi_StartWithWhyAiIdle_AndKeepEveryCount()
    {
        var snapshot = Ran();
        snapshot.AiScreens = 0;
        snapshot.AiBraces = 0;

        var facts = ScreenTrialRules.Facts(new RolesReading(true, snapshot), new RolesFight(100f, false, 60, 60, 70, 70, 0), 30, 30);

        StringAssert.StartsWith(facts, "why=ai_idle live=true calls=900 ai_screens=0 ai_braces=0 ai_rings=4 set_blows=7 rears=2 bonus=5 ");
        StringAssert.EndsWith(facts, " ended=budget allies_start=60 allies_left=60 enemies_start=70 enemies_left=70 archers_start=30 archers_left=30 pictures=0");
    }

    [TestMethod]
    public void Facts_ANotLiveReading_StartsWithWhyNotLive()
    {
        var facts = ScreenTrialRules.Facts(new RolesReading(false, new TroopRoleSnapshot()), Fight, 30, 11);

        StringAssert.StartsWith(facts, "why=not_live live=false calls=0 ");
        Assert.AreEqual(1, facts.Split(' ').Count(w => w.StartsWith("why=")));
    }
}
