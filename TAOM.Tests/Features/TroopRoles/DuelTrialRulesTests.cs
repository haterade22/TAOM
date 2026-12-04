using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// The pure rules of the roles_duel step (#1670): the arm keys and their refusals, the end of the watch, the winner, the hero's place out of the fight and the one result line a Python runner reads.
/// </summary>
[TestClass]
public class DuelTrialRulesTests
{
    private static readonly DuelArmies Armies = new("rohan_edoras_veteran_swordsman", 30, "gundabad_grunt", 25, true);

    private static DuelSideReading Side(int men, int fleeing = 0, int mounted = 0, float health = 100f, float limit = 120f, float x = float.NaN, float y = float.NaN) =>
        new(men, fleeing, mounted, health, limit, x, y);

    // ---- one battle of the arm file's list: the arm keys and their refusals (#1678) ----

    [DataTestMethod]
    [DataRow("player", true)]
    [DataRow("enemy", false)]
    [DataRow("Enemy", false)]
    [DataRow("", true)]
    public void Row_TheSideKey_PutsAOnThatSide(string side, bool onPlayer)
    {
        var row = DuelTrialRules.Row("a,1,b,1," + side);

        Assert.IsNull(row.Problem);
        Assert.AreEqual(onPlayer, row.Armies!.AOnPlayerSide);
    }

    [DataTestMethod]
    [DataRow("", "30", "b", "30", "", "a")]
    [DataRow("  ", "30", "b", "30", "", "a")]
    [DataRow("a b", "30", "b", "30", "", "a")]
    [DataRow("a=b", "30", "b", "30", "", "a")]
    [DataRow("caf\u00e9", "30", "b", "30", "", "a")]
    [DataRow("a", "30", "b\u0661", "30", "", "b")]
    [DataRow("a", "", "b", "30", "", "count_a")]
    [DataRow("a", "0", "b", "30", "", "count_a")]
    [DataRow("a", "-3", "b", "30", "", "count_a")]
    [DataRow("a", "100", "b", "30", "", "count_a")]
    [DataRow("a", "2.5", "b", "30", "", "count_a")]
    [DataRow("a", "abc", "b", "30", "", "count_a")]
    [DataRow("a", "NaN", "b", "30", "", "count_a")]
    [DataRow("a", "30", "", "30", "", "b")]
    [DataRow("a", "30", "b", "", "", "count_b")]
    [DataRow("a", "30", "b", "99999999999", "", "count_b")]
    [DataRow("a", "30", "b", "30", "left", "a_side")]
    public void Row_AValueBrokenAlone_HasNoArmies_NamingItsKey(string a, string countA, string b, string countB, string side, string key)
    {
        var row = DuelTrialRules.Row($"{a},{countA},{b},{countB}" + (side.Length > 0 ? "," + side : ""));

        Assert.IsNull(row.Armies);
        Assert.IsNotNull(row.Problem);
        Assert.AreEqual(key, DuelTrialRules.KeyOf(row.Problem!), row.Problem);
    }

    [TestMethod]
    public void Row_TheCapItself_IsAccepted()
    {
        var row = DuelTrialRules.Row("a," + DuelTrialRules.MaxCount + ",b,1");

        Assert.IsNull(row.Problem);
        Assert.AreEqual(DuelTrialRules.MaxCount, row.Armies!.CountA);
    }

    [TestMethod]
    public void Row_TheIdsAreRefusedBeforeTheCounts_AndTheCountsBeforeTheSide()
    {
        Assert.AreEqual("a", DuelTrialRules.KeyOf(DuelTrialRules.Row("a b,0,b,0,left").Problem!));
        Assert.AreEqual("count_a", DuelTrialRules.KeyOf(DuelTrialRules.Row("a,0,b b,0,left").Problem!), "count_a comes before the id b");
        Assert.AreEqual("b", DuelTrialRules.KeyOf(DuelTrialRules.Row("a,1,b b,0,left").Problem!));
        Assert.AreEqual("count_b", DuelTrialRules.KeyOf(DuelTrialRules.Row("a,1,b,0,left").Problem!));
    }

    [TestMethod]
    public void Row_AGoodLine_GivesTheArmies_AndKeepsTheIds()
    {
        var row = DuelTrialRules.Row(" rohan_a , 30 ,gundabad_b, 25,enemy ");

        Assert.AreEqual(new DuelArmies("rohan_a", 30, "gundabad_b", 25, false), row.Armies);
        Assert.IsNull(row.Problem);
        Assert.AreEqual("rohan_a", row.A);
        Assert.AreEqual("gundabad_b", row.B);
    }

    [TestMethod]
    public void Row_WithNoSide_PutsAOnThePlayersSide()
    {
        Assert.IsTrue(DuelTrialRules.Row("a,1,b,2").Armies!.AOnPlayerSide);
    }

    [DataTestMethod]
    [DataRow("a,1,b,2", false)]
    [DataRow("a,1,b,2,enemy", false)]
    [DataRow("a,1,b,2,player,charge", false)]
    [DataRow("a,1,b,2,player,wall", true)]
    [DataRow("a,1,b,2,enemy, Wall ", true)]
    [DataRow("a,1,b,2,,wall", true)]
    public void Row_TheOrderKey_PutsAInShieldWall_OnlyForWall(string text, bool wall)
    {
        var armies = DuelTrialRules.Row(text).Armies!;

        Assert.AreEqual(wall, armies.AWall);
        Assert.AreEqual(wall ? "wall" : "charge", armies.AOrder);
    }

    [TestMethod]
    public void Row_AnEmptySideBeforeTheWall_StillPutsAOnThePlayersSide()
    {
        Assert.IsTrue(DuelTrialRules.Row("a,1,b,2,,wall").Armies!.AOnPlayerSide);
    }

    [DataTestMethod]
    [DataRow(false, true, true, false)]
    [DataRow(false, true, false, false)]
    [DataRow(true, true, true, true)]
    [DataRow(true, true, false, false)]
    [DataRow(true, false, true, false)]
    [DataRow(true, false, false, true)]
    public void WallsSide_IsASideOnly_AndOnlyWhenTheRowAsksForTheWall(bool wall, bool aOnPlayerSide, bool playerSide, bool walled)
    {
        var duel = new DuelArmies("a", 1, "b", 1, aOnPlayerSide, wall);

        Assert.AreEqual(walled, DuelTrialRules.WallsSide(duel, playerSide));
    }

    [DataTestMethod]
    [DataRow("a,0,b,2,player", "count_a")]
    [DataRow("a,1,,2,player", "b")]
    [DataRow("a,1,b,2,left", "a_side")]
    [DataRow("a,1,b", "row")]
    [DataRow("a,1,b,2,player,x", "a_order")]
    [DataRow("a,1,b,2,left,x", "a_side")]
    [DataRow("a,1,b,2,player,wall,x", "row")]
    [DataRow("", "row")]
    public void Row_ABrokenLine_HasNoArmies_AndNamesWhatIsWrong(string text, string key)
    {
        var row = DuelTrialRules.Row(text);

        Assert.IsNull(row.Armies);
        Assert.AreEqual(key, DuelTrialRules.KeyOf(row.Problem!), row.Problem);
    }

    [TestMethod]
    public void Row_ABrokenCount_KeepsTheIds_ForTheRefusalLine()
    {
        var row = DuelTrialRules.Row("a,0,b,2,player");

        Assert.AreEqual("a", row.A);
        Assert.AreEqual("b", row.B);
    }

    [TestMethod]
    public void TheArmies_PutEachTroopOnItsSide()
    {
        Assert.AreEqual("rohan_edoras_veteran_swordsman", Armies.PlayerGroup.Id);
        Assert.AreEqual(30, Armies.PlayerGroup.Count);
        Assert.AreEqual("gundabad_grunt", Armies.EnemyGroup.Id);
        Assert.AreEqual(25, Armies.EnemyGroup.Count);
        Assert.AreEqual("player", Armies.ASide);

        var swapped = Armies with { AOnPlayerSide = false };
        Assert.AreEqual("gundabad_grunt", swapped.PlayerGroup.Id);
        Assert.AreEqual(25, swapped.PlayerGroup.Count);
        Assert.AreEqual("rohan_edoras_veteran_swordsman", swapped.EnemyGroup.Id);
        Assert.AreEqual("enemy", swapped.ASide);
    }

    // ---- the end of the watch ----

    [TestMethod]
    public void WatchIsOver_WhenEitherSideHasNoFightingManLeft()
    {
        Assert.IsTrue(DuelTrialRules.WatchIsOver(10f, Side(0), Side(5)));
        Assert.IsTrue(DuelTrialRules.WatchIsOver(10f, Side(5), Side(0)));
        Assert.IsTrue(DuelTrialRules.WatchIsOver(10f, Side(4, fleeing: 4), Side(5)), "a side whose every man runs is out of the fight");
        Assert.IsFalse(DuelTrialRules.WatchIsOver(10f, Side(4, fleeing: 3), Side(5)));
    }

    [TestMethod]
    public void WatchIsOver_AtTheLimit_AndNotBefore()
    {
        Assert.IsFalse(DuelTrialRules.WatchIsOver(DuelTrialRules.WatchLimitSeconds - 0.1f, Side(5), Side(5)));
        Assert.IsTrue(DuelTrialRules.WatchIsOver(DuelTrialRules.WatchLimitSeconds, Side(5), Side(5)));
    }

    [TestMethod]
    public void WatchIsOver_ATimeThatIsNoNumber_EndsIt()
    {
        Assert.IsTrue(DuelTrialRules.WatchIsOver(float.NaN, Side(5), Side(5)));
    }

    [TestMethod]
    public void Winner_IsTheSideThatStillFights_ADrawWhenNeither_AndNoneWhileBoth()
    {
        Assert.AreEqual("a", DuelTrialRules.Winner(Side(3), Side(0)));
        Assert.AreEqual("b", DuelTrialRules.Winner(Side(2, fleeing: 2), Side(1)));
        Assert.AreEqual("draw", DuelTrialRules.Winner(Side(0), Side(0)));
        Assert.AreEqual("none", DuelTrialRules.Winner(Side(3), Side(4)));
    }

    [TestMethod]
    public void Ended_NamesAWipeARoutOrTheLimit()
    {
        Assert.AreEqual("wipe", DuelTrialRules.Ended(Side(3), Side(0)));
        Assert.AreEqual("rout", DuelTrialRules.Ended(Side(3), Side(2, fleeing: 2)));
        Assert.AreEqual("limit", DuelTrialRules.Ended(Side(3), Side(2)));
    }

    [TestMethod]
    public void Ended_ADraw_ReadsBothSides_InEitherOrder()
    {
        Assert.AreEqual("wipe", DuelTrialRules.Ended(Side(0), Side(0)), "both sides have no live man");
        Assert.AreEqual("rout", DuelTrialRules.Ended(Side(0), Side(2, fleeing: 2)), "a wiped A and a routed B");
        Assert.AreEqual("rout", DuelTrialRules.Ended(Side(2, fleeing: 2), Side(0)), "the same, the sides swapped");
    }

    // ---- where the sides stood ----

    [TestMethod]
    public void Distance_IsBetweenTheTwoCentres()
    {
        Assert.AreEqual(5f, DuelTrialRules.Distance(Side(3, x: 0f, y: 0f), Side(4, x: 3f, y: 4f)), 0.001f);
    }

    [TestMethod]
    public void Distance_ToOrFromASideWithNobody_IsNoNumber()
    {
        Assert.IsTrue(float.IsNaN(DuelTrialRules.Distance(Side(0, x: 0f, y: 0f), Side(4, x: 3f, y: 4f))));
        Assert.IsTrue(float.IsNaN(DuelTrialRules.Distance(Side(3, x: 0f, y: 0f), default)));
    }

    // ---- the hero, out of the fight ----

    [TestMethod]
    public void AsidePoints_LieBehindTheOwnSide_AwayFromTheFoe_FarthestFirst()
    {
        var points = DuelTrialRules.AsidePoints(0f, 0f, 0f, 100f);

        Assert.AreEqual(DuelTrialRules.AsideDistances.Count, points.Count);
        for (var i = 0; i < points.Count; i++)
        {
            Assert.AreEqual(0f, points[i].X, 0.001f);
            Assert.AreEqual(-DuelTrialRules.AsideDistances[i], points[i].Y, 0.001f, "behind the own centre, on the far side from the foe");
        }

        Assert.IsTrue(DuelTrialRules.AsideDistances.SequenceEqual(DuelTrialRules.AsideDistances.OrderByDescending(d => d)));
    }

    [TestMethod]
    public void AsidePoints_NoNumberOrTheSameCentre_GiveNoPoint()
    {
        Assert.AreEqual(0, DuelTrialRules.AsidePoints(float.NaN, 0f, 0f, 100f).Count);
        Assert.AreEqual(0, DuelTrialRules.AsidePoints(0f, 0f, 0f, float.NaN).Count);
        Assert.AreEqual(0, DuelTrialRules.AsidePoints(5f, 5f, 5f, 5.5f).Count, "centres closer than a metre give no direction");
    }

    // ---- the pass rule ----

    [TestMethod]
    public void FirstUnmet_IsNull_WhenTheRolesWereLive_AndNamesLiveWhenNot()
    {
        Assert.IsNull(DuelTrialRules.FirstUnmet(new RolesReading(true, new TroopRoleSnapshot { Seconds = 3d })));
        Assert.AreEqual("live", DuelTrialRules.FirstUnmet(new RolesReading(false, new TroopRoleSnapshot { Seconds = 3d })));
    }

    [TestMethod]
    public void FirstUnmet_NoBlowAtAll_StillPasses_BecauseAFightWithNoBlowIsAMeasurement()
    {
        Assert.IsNull(DuelTrialRules.FirstUnmet(new RolesReading(true, new TroopRoleSnapshot { Calls = 0, Seconds = 3d })));
    }

    // ---- the result line ----

    private static DuelFight Fight(DuelArmies? armies = null) => new(armies ?? Armies, "vlandia", "gundabad",
        Side(30, 0, 0, 3600f, 3600f, 0f, 0f), Side(30, 0, 0, 3600f, 3600f, 0f, 2f), Side(12, 1, 0, 800.5f, 1440f),
        Side(25, 0, 3, 2500f, 2500f, 0f, 100f), Side(25, 0, 3, 2500f, 2500f, 0f, 92f), Side(0, 0, 0, 0f, 0f), 61.26f, 60.04f, 80f, new DuelPace(0.0167f, false));

    private static DuelTallyReading Tally()
    {
        var tally = new DuelTally();
        tally.NoteHit(DuelParty.A, DuelParty.B, false, false, false, 40.4f);
        tally.NoteHit(DuelParty.A, DuelParty.B, false, true, false, 0f);
        tally.NoteHit(DuelParty.B, DuelParty.A, false, false, true, 12f);
        tally.NoteHit(DuelParty.B, DuelParty.A, true, false, false, 7f);
        tally.NoteHit(DuelParty.Hero, DuelParty.B, false, false, false, 9f);
        tally.NoteHit(DuelParty.B, DuelParty.Hero, false, false, false, 9f);
        tally.NoteHit(DuelParty.A, DuelParty.Hero, false, true, false, 0f);
        tally.NoteShot(DuelParty.A, 0f);
        tally.NoteShot(DuelParty.B, 2f);
        tally.NoteShot(DuelParty.B, 2f);
        tally.NoteShot(DuelParty.B, 0f);
        tally.NoteRemoved(DuelParty.B, DuelParty.A, DuelLoss.Killed);
        tally.NoteRemoved(DuelParty.B, DuelParty.Hero, DuelLoss.Killed);
        return tally.Read();
    }

    [TestMethod]
    public void Facts_HoldEveryKeyTheRunnerReads_InTheirOrder()
    {
        var text = DuelTrialRules.Facts(Fight(), Tally(), new RolesReading(true, new TroopRoleSnapshot { Calls = 12, Scaled = 4, Seconds = 61.5d }));

        var side = @"_count=\d+ {0}_start=\d+ {0}_moved=\S+ {0}_left=\d+ {0}_fleeing=\d+ {0}_mounted=\d+ {0}_hp=\S+ {0}_hp_full=\S+ {0}_hp_start=\S+ {0}_kills=\d+ {0}_dead=\d+ {0}_wounded=\d+ {0}_routed=\d+ {0}_hits=\d+ {0}_blocked=\d+ {0}_dmg=\S+ {0}_taken=\S+ {0}_mount_hits=\d+ {0}_mount_dmg=\S+ {0}_mhits=\d+ {0}_shots=\d+ {0}_walk_shots=\d+ {0}_ff=\S+";
        var pattern = "^a=rohan_edoras_veteran_swordsman b=gundabad_grunt a_side=player a_order=charge a_culture=vlandia b_culture=gundabad winner=a ended=wipe real_s=61.3 mission_s=60.0 step_ms=16.7 drawn=false gap=90.0 "
            + "a" + string.Format(side, "a") + " b" + string.Format(side, "b")
            + @" hero_gave=1 hero_took=2 hero_kills=1 hero_moved=80.0 live=true calls=12 scaled=4 charge=\d+ bonus=\d+ weak=\d+ might=\d+ resist=\d+ dynamic=\d+ bane=\d+ kd_rolls=\d+ knockdowns=\d+ ward_rolls=\d+ warded=\d+ pierced=\d+ reach_knockbacks=\d+ set_blows=\d+ rears=\d+ seconds=61.5$";
        StringAssert.Matches(text, new Regex(pattern));
    }

    [TestMethod]
    public void Facts_GiveEachSidesNumbers_AndTheDamageTakenIsTheOtherSidesDealt()
    {
        var text = DuelTrialRules.Facts(Fight(), Tally(), new RolesReading(true, new TroopRoleSnapshot { Seconds = 1d }));

        StringAssert.Contains(text, " a_count=30 a_start=30 a_moved=2.0 a_left=12 a_fleeing=1 a_mounted=0 a_hp=800.5 a_hp_full=1440.0 a_hp_start=3600.0 a_kills=1 a_dead=0 ");
        StringAssert.Contains(text, " a_hits=1 a_blocked=1 a_dmg=40.4 a_taken=12.0 a_mount_hits=0 a_mount_dmg=0.0 a_mhits=0 a_shots=1 a_walk_shots=0 ");
        StringAssert.Contains(text, " b_count=25 b_start=25 b_moved=8.0 b_left=0 b_fleeing=0 b_mounted=0 ");
        StringAssert.Contains(text, " b_dead=2 b_wounded=0 b_routed=0 b_hits=1 b_blocked=0 b_dmg=12.0 b_taken=40.4 b_mount_hits=1 b_mount_dmg=7.0 b_mhits=1 b_shots=3 b_walk_shots=2 ");
    }

    [TestMethod]
    public void Facts_ASwappedDuel_KeepsAAndBAsNamed_AndSaysASide()
    {
        var text = DuelTrialRules.Facts(Fight(Armies with { AOnPlayerSide = false }), Tally(), new RolesReading(true, new TroopRoleSnapshot()));

        StringAssert.StartsWith(text, "a=rohan_edoras_veteran_swordsman b=gundabad_grunt a_side=enemy ");
    }

    [TestMethod]
    public void Facts_AWalledDuel_SaysTheOrderOfA()
    {
        var text = DuelTrialRules.Facts(Fight(Armies with { AWall = true }), Tally(), new RolesReading(true, new TroopRoleSnapshot()));

        StringAssert.StartsWith(text, "a=rohan_edoras_veteran_swordsman b=gundabad_grunt a_side=player a_order=wall ");
    }

    [TestMethod]
    public void Facts_AFailedReading_StartsWithWhy()
    {
        var text = DuelTrialRules.Facts(Fight(), Tally(), new RolesReading(false, new TroopRoleSnapshot()));

        StringAssert.StartsWith(text, "why=live a=");
    }

    [TestMethod]
    public void Facts_ATimeThatIsNoNumber_IsWrittenNan_AndHoldsNoBlank()
    {
        var fight = Fight() with { MissionSeconds = float.NaN, HeroMoved = float.NaN, AFirst = Side(0) };

        var text = DuelTrialRules.Facts(fight, Tally(), new RolesReading(true, new TroopRoleSnapshot()));

        StringAssert.Contains(text, " mission_s=nan ");
        StringAssert.Contains(text, " a_moved=nan ");
        StringAssert.Contains(text, " hero_moved=nan ");
        Assert.IsFalse(text.Contains("  "));
    }

    [TestMethod]
    public void RefusedFacts_NameTheIds_TheBadKey_AndWhatTheGameLacks_AsOneTokenEach()
    {
        var text = DuelTrialRules.RefusedFacts(new DuelRow("rohan a", null, null, "count_b=0 is not a whole number from 1 to 99"), new[] { "character:x", "duel:armies" });

        Assert.AreEqual("why=refused a=rohan_a b=none bad_key=count_b missing=character:x,duel:armies", text);
        Assert.AreEqual("why=refused a=a b=b bad_key=none missing=none", DuelTrialRules.RefusedFacts(DuelTrialRules.Row("a,1,b,1"), new string[0]));
    }

    [TestMethod]
    public void RefusedFacts_ADuelStepWithNoRowForTheBattle_NamesTheRowAsTheBadKey()
    {
        Assert.AreEqual("why=refused a=none b=none bad_key=row missing=character:x", DuelTrialRules.RefusedFacts(null, new[] { "character:x" }));
    }
}
