using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Tests.Features.MarshalsWord;

[TestClass]
public class MarshalStanceRulesTests
{
    private const float Radius = 40f;

    private static StanceCompanyRead Foot(float x = 0f, float y = 0f, bool arrived = false) => new(x, y, arrived, StanceClass.Foot, 0f);

    private static EnemyRead Enemy(int key, float x, float y, int units = 50, float half = 0f) => new(key, x, y, half, units);

    private static StanceOutcome Step(StanceEntry entry, StanceCompanyRead company, double now, float radius, params EnemyRead[] enemies) =>
        MarshalStanceRules.Transition(entry, company, enemies, now, radius);

    private static StanceEntry March() => StanceEntry.Begin(StanceKind.MarchAndFight, 200f, 0f);

    private static StanceEntry Guard() => StanceEntry.Begin(StanceKind.Guard, 100f, 0f);

    private static StanceEntry Engaged(StanceKind kind, int target, float pointX = 200f, float leftX = 0f) =>
        new(kind, StanceState.Engaging, pointX, 0f, float.NaN, target, double.NaN, leftX, 0f);

    [TestMethod]
    public void EngageRange_FootRidersAndRanged_FollowTheirOwnRules()
    {
        Assert.AreEqual(35f, MarshalStanceRules.EngageRange(Foot()));
        Assert.AreEqual(60f, MarshalStanceRules.EngageRange(new StanceCompanyRead(0f, 0f, false, StanceClass.Riders, 0f)));
        Assert.AreEqual(40f, MarshalStanceRules.EngageRange(new StanceCompanyRead(0f, 0f, false, StanceClass.Ranged, 50f)), 0.001f);
        Assert.AreEqual(80f, MarshalStanceRules.EngageRange(new StanceCompanyRead(0f, 0f, false, StanceClass.Ranged, 300f)));
        Assert.IsTrue(float.IsNaN(MarshalStanceRules.EngageRange(new StanceCompanyRead(0f, 0f, false, StanceClass.Ranged, float.NaN))));
    }

    [TestMethod]
    public void March_EnemyWithinRange_EngagesAndCharges()
    {
        var outcome = Step(March(), Foot(), 10.0, Radius, Enemy(17, 30f, 0f));

        Assert.AreEqual(StanceState.Engaging, outcome.Entry.State);
        Assert.AreEqual(17, outcome.Entry.Target);
        Assert.AreEqual(new StanceStep(StanceAct.Charge, 17, 0f, 0f), outcome.Step);
        Assert.AreEqual(StanceEvent.Engaged, outcome.Event);
    }

    [TestMethod]
    public void March_RangeIsMeasuredLessTheEnemyHalfDepth()
    {
        Assert.AreEqual(StanceState.Engaging, Step(March(), Foot(), 1.0, Radius, Enemy(1, 40f, 0f, half: 6f)).Entry.State, "34 m of gap is in reach");
        Assert.AreEqual(StanceState.Marching, Step(March(), Foot(), 1.0, Radius, Enemy(1, 42f, 0f, half: 6f)).Entry.State, "36 m of gap is not");
        Assert.AreEqual(StanceState.Engaging, Step(March(), Foot(), 1.0, Radius, Enemy(1, 3f, 0f, half: 9f)).Entry.State, "an enemy whose depth covers us is at gap 0, not negative");
    }

    [TestMethod]
    public void March_RidersEngageFartherThanFoot()
    {
        var riders = new StanceCompanyRead(0f, 0f, false, StanceClass.Riders, 0f);
        Assert.AreEqual(StanceState.Engaging, Step(March(), riders, 1.0, Radius, Enemy(1, 55f, 0f)).Entry.State);
        Assert.AreEqual(StanceState.Marching, Step(March(), Foot(), 1.0, Radius, Enemy(1, 55f, 0f)).Entry.State);
    }

    [TestMethod]
    public void March_RangedCompanyHaltsOnItsOwnSpotAndShoots()
    {
        var archers = new StanceCompanyRead(12f, 7f, false, StanceClass.Ranged, 100f);
        var outcome = Step(March(), archers, 1.0, Radius, Enemy(4, 70f, 7f));

        Assert.AreEqual(StanceState.Engaging, outcome.Entry.State);
        Assert.AreEqual(new StanceStep(StanceAct.MoveTo, -1, 12f, 7f), outcome.Step);
        Assert.AreEqual(StanceState.Marching, Step(March(), archers, 1.0, Radius, Enemy(4, 100f, 7f)).Entry.State, "88 m is past 80");
    }

    [TestMethod]
    public void March_ArrivalEndsTheStance_BeforeAnyEnemyIsLooked_At()
    {
        var outcome = Step(March(), Foot(arrived: true), 1.0, Radius, Enemy(1, 10f, 0f));

        Assert.AreEqual(StanceState.Done, outcome.Entry.State);
        Assert.AreEqual(StanceAct.None, outcome.Step.Act);
    }

    [TestMethod]
    public void March_NearestEnemyWins_ThenMoreUnits_ThenLowerKey()
    {
        Assert.AreEqual(2, Step(March(), Foot(), 1.0, Radius, Enemy(1, 30f, 0f), Enemy(2, 20f, 0f)).Entry.Target);
        Assert.AreEqual(5, Step(March(), Foot(), 1.0, Radius, Enemy(3, 20f, 0f, units: 10), Enemy(5, 0f, 20f, units: 90)).Entry.Target);
        Assert.AreEqual(3, Step(March(), Foot(), 1.0, Radius, Enemy(5, 20f, 0f, units: 10), Enemy(3, 0f, 20f, units: 10)).Entry.Target);
    }

    [TestMethod]
    public void March_AnEnemyWithNoPositionIsNeverEngaged()
    {
        Assert.AreEqual(StanceState.Marching, Step(March(), Foot(), 1.0, Radius, Enemy(1, float.NaN, 0f)).Entry.State);
        Assert.AreEqual(StanceState.Marching, Step(March(), Foot(float.NaN, 0f), 1.0, Radius, Enemy(1, 10f, 0f)).Entry.State);
    }

    [TestMethod]
    public void March_TargetGoneAndNoneInReach_WalksOnAtOnce()
    {
        var outcome = Step(Engaged(StanceKind.MarchAndFight, 9), Foot(), 5.0, Radius, Enemy(1, 300f, 0f));

        Assert.AreEqual(StanceState.Marching, outcome.Entry.State);
        Assert.AreEqual(new StanceStep(StanceAct.MoveTo, -1, 200f, 0f), outcome.Step);
        Assert.AreEqual(StanceEvent.Resumed, outcome.Event);
    }

    [TestMethod]
    public void March_TargetGoneButAnotherInReach_ChargesTheNextOne()
    {
        var outcome = Step(Engaged(StanceKind.MarchAndFight, 9), Foot(), 5.0, Radius, Enemy(4, 20f, 0f));

        Assert.AreEqual(StanceState.Engaging, outcome.Entry.State);
        Assert.AreEqual(4, outcome.Entry.Target);
        Assert.AreEqual(new StanceStep(StanceAct.Charge, 4, 0f, 0f), outcome.Step);
    }

    [TestMethod]
    public void March_TargetBeyondTheLeash_WalksOnOnlyAfterTwoSeconds()
    {
        var far = Enemy(9, 60f, 0f);
        var first = Step(Engaged(StanceKind.MarchAndFight, 9), Foot(), 10.0, Radius, far);
        Assert.AreEqual(StanceState.Engaging, first.Entry.State, "52.5 m is the edge: 60 m is past it");
        Assert.AreEqual(10.0, first.Entry.ClearSince);
        Assert.AreEqual(StanceAct.None, first.Step.Act);

        var later = Step(first.Entry, Foot(), 11.9, Radius, far);
        Assert.AreEqual(StanceState.Engaging, later.Entry.State);

        var done = Step(later.Entry, Foot(), 12.0, Radius, far);
        Assert.AreEqual(StanceState.Marching, done.Entry.State);
        Assert.AreEqual(new StanceStep(StanceAct.MoveTo, -1, 200f, 0f), done.Step);
        Assert.IsTrue(double.IsNaN(done.Entry.ClearSince));
    }

    [TestMethod]
    public void March_TargetBackInsideTheLeash_ClearsTheTimer()
    {
        var timed = Engaged(StanceKind.MarchAndFight, 9) with { ClearSince = 10.0 };

        var outcome = Step(timed, Foot(), 11.0, Radius, Enemy(9, 50f, 0f));

        Assert.IsTrue(double.IsNaN(outcome.Entry.ClearSince));
        Assert.AreEqual(StanceState.Engaging, outcome.Entry.State);
    }

    [TestMethod]
    public void March_TargetFarButAnotherInReach_SwitchesToTheNearestAndCharges()
    {
        var outcome = Step(Engaged(StanceKind.MarchAndFight, 9) with { ClearSince = 9.0 }, Foot(), 10.0, Radius, Enemy(9, 90f, 0f), Enemy(2, 0f, 30f));

        Assert.AreEqual(StanceState.Engaging, outcome.Entry.State);
        Assert.AreEqual(2, outcome.Entry.Target);
        Assert.IsTrue(double.IsNaN(outcome.Entry.ClearSince));
        Assert.AreEqual(new StanceStep(StanceAct.Charge, 2, 0f, 0f), outcome.Step, "the charge names the near company, not the far one");
        Assert.AreEqual(StanceEvent.None, outcome.Event);
    }

    [TestMethod]
    public void March_RangedCompany_TargetFarButAnotherInReach_SwitchesWithNoOrder()
    {
        var archers = new StanceCompanyRead(0f, 0f, false, StanceClass.Ranged, 50f);

        var outcome = Step(Engaged(StanceKind.MarchAndFight, 9), archers, 10.0, Radius, Enemy(9, 90f, 0f), Enemy(2, 0f, 30f));

        Assert.AreEqual(2, outcome.Entry.Target);
        Assert.AreEqual(StanceAct.None, outcome.Step.Act, "a ranged company shoots what is in range; it is not sent anywhere");
    }

    [TestMethod]
    public void March_TargetFarAndNoOtherInReach_StillCountsDownToWalkingOn()
    {
        var outcome = Step(Engaged(StanceKind.MarchAndFight, 9), Foot(), 10.0, Radius, Enemy(9, 90f, 0f), Enemy(2, 0f, 40f));

        Assert.AreEqual(9, outcome.Entry.Target);
        Assert.AreEqual(10.0, outcome.Entry.ClearSince);
    }

    [TestMethod]
    public void March_TargetInsideTheLeash_IsKept_EvenWithANearerEnemy()
    {
        var outcome = Step(Engaged(StanceKind.MarchAndFight, 9), Foot(), 10.0, Radius, Enemy(9, 45f, 0f), Enemy(2, 0f, 10f));

        Assert.AreEqual(9, outcome.Entry.Target, "the old target is still in reach: no switch");
        Assert.AreEqual(StanceAct.None, outcome.Step.Act);
    }

    [TestMethod]
    public void March_TwoEnemiesNearTheEdge_DoNotFlipTheTargetEveryPass()
    {
        // Target 9 sits just past the leash (52.5 m) and enemy 2 just inside the reach (35 m): one switch to 2, then 2 is kept while 9 stays out.
        var entry = Engaged(StanceKind.MarchAndFight, 9);
        for (var pass = 0; pass < 6; pass++)
        {
            var outcome = Step(entry, Foot(), 10.0 + pass, Radius, Enemy(9, 53f, 0f), Enemy(2, 0f, 34f));
            entry = outcome.Entry;
            Assert.AreEqual(2, entry.Target, "pass " + pass);
            Assert.AreEqual(pass == 0 ? StanceAct.Charge : StanceAct.None, outcome.Step.Act, "one charge order, then none: pass " + pass);
        }
    }

    [TestMethod]
    public void March_ChaseLeash_CompanyFarFromWhereItLeftTheRoad_WalksOn()
    {
        var chasing = Foot(x: 60f);
        var outcome = Step(Engaged(StanceKind.MarchAndFight, 9), chasing, 10.0, Radius, Enemy(9, 70f, 0f));

        Assert.AreEqual(StanceState.Marching, outcome.Entry.State);
        Assert.AreEqual(StanceAct.MoveTo, outcome.Step.Act);
        Assert.AreEqual(StanceState.Engaging, Step(Engaged(StanceKind.MarchAndFight, 9), Foot(x: 50f), 10.0, Radius, Enemy(9, 60f, 0f)).Entry.State, "50 m is inside 52.5");
    }

    [TestMethod]
    public void March_CompanyWithNoPosition_WalksOnRatherThanChaseForever()
    {
        var outcome = Step(Engaged(StanceKind.MarchAndFight, 9), Foot(float.NaN, 0f), 10.0, Radius, Enemy(9, 10f, 0f));

        Assert.AreEqual(StanceState.Marching, outcome.Entry.State);
    }

    [TestMethod]
    public void NoStance_And_Done_ChangeNothing()
    {
        var none = new StanceEntry(StanceKind.None, StanceState.Marching, 0f, 0f, float.NaN, -1, double.NaN, float.NaN, float.NaN);
        var done = March() with { State = StanceState.Done };

        Assert.AreEqual(none, Step(none, Foot(), 1.0, Radius, Enemy(1, 5f, 0f)).Entry);
        Assert.AreEqual(done, Step(done, Foot(), 1.0, Radius, Enemy(1, 5f, 0f)).Entry);
        Assert.AreEqual(StanceAct.None, Step(done, Foot(), 1.0, Radius, Enemy(1, 5f, 0f)).Step.Act);
    }

    [TestMethod]
    public void Guard_WalksToThePointFirst_ThenHolds_AndNeverEnds()
    {
        var walking = Step(Guard(), Foot(), 1.0, Radius, Enemy(1, 100f, 10f));
        Assert.AreEqual(StanceState.Marching, walking.Entry.State, "an enemy at the point does not stop the walk to it");

        var arrived = Step(Guard(), Foot(100f, 0f, arrived: true), 2.0, Radius);
        Assert.AreEqual(StanceState.Holding, arrived.Entry.State);
        Assert.AreEqual(StanceAct.None, arrived.Step.Act);

        var later = Step(arrived.Entry, Foot(100f, 0f, arrived: true), 900.0, Radius);
        Assert.AreEqual(StanceState.Holding, later.Entry.State);
    }

    [TestMethod]
    public void Guard_EnemyEntersTheCircleOfThePoint_IsCharged()
    {
        var holding = Guard() with { State = StanceState.Holding };

        var outcome = Step(holding, Foot(100f, 0f), 3.0, Radius, Enemy(8, 100f, 45f, half: 6f));

        Assert.AreEqual(StanceState.Engaging, outcome.Entry.State);
        Assert.AreEqual(StanceStep.ChargeAt(8), outcome.Step);
        Assert.AreEqual(StanceEvent.Engaged, outcome.Event);
        Assert.AreEqual(StanceState.Holding, Step(holding, Foot(100f, 0f), 3.0, Radius, Enemy(8, 100f, 47f, half: 6f)).Entry.State, "41 m is outside 40");
    }

    [TestMethod]
    public void Guard_TheCircleIsMeasuredFromThePoint_NotFromTheCompany()
    {
        var holding = Guard() with { State = StanceState.Holding };

        Assert.AreEqual(StanceState.Holding, Step(holding, Foot(100f, 0f), 3.0, Radius, Enemy(8, 100f, 50f)).Entry.State);
        Assert.AreEqual(StanceState.Engaging, Step(holding, Foot(130f, 0f), 3.0, Radius, Enemy(8, 100f, 30f)).Entry.State);
    }

    [TestMethod]
    public void Guard_RangedCompanyHoldsAndShoots_WithNoOrder()
    {
        var holding = Guard() with { State = StanceState.Holding };
        var archers = new StanceCompanyRead(100f, 0f, false, StanceClass.Ranged, 100f);

        var outcome = Step(holding, archers, 3.0, Radius, Enemy(8, 100f, 20f));

        Assert.AreEqual(StanceState.Engaging, outcome.Entry.State);
        Assert.AreEqual(StanceAct.None, outcome.Step.Act);
    }

    [TestMethod]
    public void Guard_TargetGone_WalksBackToThePoint()
    {
        var outcome = Step(Engaged(StanceKind.Guard, 8, pointX: 100f), Foot(120f, 0f), 5.0, Radius, Enemy(1, 400f, 0f));

        Assert.AreEqual(StanceState.Returning, outcome.Entry.State);
        Assert.AreEqual(new StanceStep(StanceAct.MoveTo, -1, 100f, 0f), outcome.Step);
    }

    [TestMethod]
    public void Guard_TargetGoneButAnotherStandsInTheCircle_ChargesIt()
    {
        var outcome = Step(Engaged(StanceKind.Guard, 8, pointX: 100f), Foot(120f, 0f), 5.0, Radius, Enemy(3, 100f, 20f));

        Assert.AreEqual(StanceState.Engaging, outcome.Entry.State);
        Assert.AreEqual(3, outcome.Entry.Target);
        Assert.AreEqual(StanceAct.Charge, outcome.Step.Act);
    }

    [TestMethod]
    public void Guard_TargetLeavesByHalfTheRadius_BringsTheCompanyBack()
    {
        var engaged = Engaged(StanceKind.Guard, 8, pointX: 100f);

        Assert.AreEqual(StanceState.Engaging, Step(engaged, Foot(120f, 0f), 5.0, Radius, Enemy(8, 100f, 60f)).Entry.State, "60 m is exactly 1.5 radii");
        Assert.AreEqual(StanceState.Returning, Step(engaged, Foot(120f, 0f), 5.0, Radius, Enemy(8, 100f, 61f)).Entry.State);
    }

    [TestMethod]
    public void Guard_TargetLeavesTheCircleButAnotherStandsInIt_ChargesTheOther()
    {
        var outcome = Step(Engaged(StanceKind.Guard, 8, pointX: 100f), Foot(120f, 0f), 5.0, Radius, Enemy(8, 100f, 80f), Enemy(3, 100f, 30f));

        Assert.AreEqual(StanceState.Engaging, outcome.Entry.State);
        Assert.AreEqual(3, outcome.Entry.Target);
        Assert.AreEqual(new StanceStep(StanceAct.Charge, 3, 0f, 0f), outcome.Step);
    }

    [TestMethod]
    public void Guard_RangedCompany_TargetLeavesButAnotherStandsInTheCircle_SwitchesWithNoOrder()
    {
        var archers = new StanceCompanyRead(120f, 0f, false, StanceClass.Ranged, 100f);

        var outcome = Step(Engaged(StanceKind.Guard, 8, pointX: 100f), archers, 5.0, Radius, Enemy(8, 100f, 80f), Enemy(3, 100f, 30f));

        Assert.AreEqual(3, outcome.Entry.Target);
        Assert.AreEqual(StanceAct.None, outcome.Step.Act);
    }

    [TestMethod]
    public void Guard_TargetStillInsideOneAndAHalfRadii_IsKept_EvenWithANearerEnemy()
    {
        var outcome = Step(Engaged(StanceKind.Guard, 8, pointX: 100f), Foot(120f, 0f), 5.0, Radius, Enemy(8, 100f, 55f), Enemy(3, 100f, 10f));

        Assert.AreEqual(8, outcome.Entry.Target);
        Assert.AreEqual(StanceAct.None, outcome.Step.Act);
    }

    [TestMethod]
    public void Guard_TwoEnemiesAroundTheEdge_DoNotFlipTheTargetEveryPass()
    {
        var entry = Engaged(StanceKind.Guard, 8, pointX: 100f);
        for (var pass = 0; pass < 6; pass++)
        {
            var outcome = Step(entry, Foot(120f, 0f), 5.0 + pass, Radius, Enemy(8, 100f, 61f), Enemy(3, 100f, 39f));
            entry = outcome.Entry;
            Assert.AreEqual(3, entry.Target, "pass " + pass);
            Assert.AreEqual(pass == 0 ? StanceAct.Charge : StanceAct.None, outcome.Step.Act, "one charge order, then none: pass " + pass);
        }
    }

    [TestMethod]
    public void Guard_CompanyStraysPastTwiceTheRadius_WalksBackEvenWithTheTargetInTheCircle()
    {
        var engaged = Engaged(StanceKind.Guard, 8, pointX: 100f);

        Assert.AreEqual(StanceState.Engaging, Step(engaged, Foot(180f, 0f), 5.0, Radius, Enemy(8, 100f, 20f)).Entry.State, "80 m is exactly twice the radius");
        Assert.AreEqual(StanceState.Returning, Step(engaged, Foot(181f, 0f), 5.0, Radius, Enemy(8, 100f, 20f)).Entry.State);
    }

    [TestMethod]
    public void Guard_Returning_HoldsAgainOnArrival_AndSaysSo()
    {
        var returning = Guard() with { State = StanceState.Returning };

        var walking = Step(returning, Foot(130f, 0f), 6.0, Radius);
        Assert.AreEqual(StanceState.Returning, walking.Entry.State);
        Assert.AreEqual(StanceAct.None, walking.Step.Act);

        var back = Step(returning, Foot(100f, 0f, arrived: true), 7.0, Radius);
        Assert.AreEqual(StanceState.Holding, back.Entry.State);
        Assert.AreEqual(StanceEvent.Returned, back.Event);
    }

    [TestMethod]
    public void Guard_RadiusWithNoValue_EngagesNothing()
    {
        var holding = Guard() with { State = StanceState.Holding };

        Assert.AreEqual(StanceState.Holding, Step(holding, Foot(100f, 0f), 3.0, float.NaN, Enemy(8, 100f, 1f)).Entry.State);
    }

    [TestMethod]
    public void Nearest_EmptyList_FindsNothing()
    {
        Assert.IsFalse(MarshalStanceRules.TryNearest(new List<EnemyRead>(), 0f, 0f, 100f, out _));
    }
}
