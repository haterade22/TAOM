using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;

// The states of the set-spears behaviour (#1652, the AI part of slice 10): which orders and counts each change of mode asks of the behaviour, when a ring forms,
// is sized again or ends, and what an activation and a cancel leave behind. Spacings of 0.5 throughout: 24 spearmen close a ring round 30 friends, 23 do not.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SpearBraceMachineTests
{
    private const SpearBraceActs None = SpearBraceActs.None;

    private static SpearBraceActs Offer(SpearBraceMachine machine, int spears, int friends) => machine.OfferRing(spears, friends, 0.5f, 0.5f, 0.5f, 0.5f);

    private static SpearBraceActs Keep(SpearBraceMachine machine, int spears, int friends) => machine.Keep(spears, friends, 0.5f, 0.5f, 0.5f, 0.5f);

    private static SpearBraceMachine Ringed(SpearBraceMode mode = SpearBraceMode.Screen)
    {
        var machine = new SpearBraceMachine();
        machine.Enter(SpearBraceMode.Screen, true);
        Offer(machine, 40, 30);
        machine.Enter(mode, true);
        return machine;
    }

    [TestMethod]
    public void Enter_SetWithNoRing_HoldsTheGroundInASquare_AndCountsTheBrace()
    {
        var machine = new SpearBraceMachine();

        var acts = machine.Enter(SpearBraceMode.Set, false);

        Assert.AreEqual(SpearBraceActs.CountBrace | SpearBraceActs.HoldGround | SpearBraceActs.Square, acts);
        Assert.AreEqual(SpearBraceMode.Set, machine.Applied);
        Assert.AreEqual("SpearsSet", machine.Status);
    }

    [TestMethod]
    public void Enter_TheModeThatRuns_AsksNothing()
    {
        var machine = new SpearBraceMachine();
        machine.Enter(SpearBraceMode.Set, false);

        Assert.AreEqual(None, machine.Enter(SpearBraceMode.Set, false));
    }

    [TestMethod]
    public void Enter_NoMode_AsksNothing_AndKeepsTheModeThatRuns()
    {
        var machine = new SpearBraceMachine();
        machine.Enter(SpearBraceMode.Set, false);

        Assert.AreEqual(None, machine.Enter(SpearBraceMode.None, false));
        Assert.AreEqual(SpearBraceMode.Set, machine.Applied, "the weight ends the behaviour, not the machine");
    }

    [TestMethod]
    public void Enter_ScreenWithFriendsToGuard_ForgetsTheOldGround_CountsTheScreen_AndTriesARing()
    {
        var machine = new SpearBraceMachine();

        var acts = machine.Enter(SpearBraceMode.Screen, true);

        Assert.AreEqual(SpearBraceActs.ForgetGround | SpearBraceActs.CountScreen | SpearBraceActs.TryRing, acts);
        Assert.AreEqual("Screening", machine.Status);
    }

    [TestMethod]
    public void Enter_ScreenWithNoFriendsKnown_StandsInALine()
    {
        var machine = new SpearBraceMachine();

        Assert.AreEqual(SpearBraceActs.ForgetGround | SpearBraceActs.CountScreen | SpearBraceActs.Line, machine.Enter(SpearBraceMode.Screen, false));
    }

    [TestMethod]
    public void Enter_ScreenASecondTimeInOneActivation_IsNotCountedAgain()
    {
        var machine = new SpearBraceMachine();
        machine.Enter(SpearBraceMode.Screen, false);
        machine.Enter(SpearBraceMode.Set, false);

        Assert.AreEqual(SpearBraceActs.ForgetGround | SpearBraceActs.Line, machine.Enter(SpearBraceMode.Screen, false));
    }

    [TestMethod]
    public void Enter_ScreenAfterASquareCameFirst_IsStillCounted()
    {
        var machine = new SpearBraceMachine();
        machine.Enter(SpearBraceMode.Set, false);

        Assert.AreEqual(SpearBraceActs.ForgetGround | SpearBraceActs.CountScreen | SpearBraceActs.Line, machine.Enter(SpearBraceMode.Screen, false));
    }

    [TestMethod]
    public void OfferRing_EnoughSpearmen_FormsTheRing_AndSizesIt()
    {
        var machine = new SpearBraceMachine();
        machine.Enter(SpearBraceMode.Screen, true);

        var acts = Offer(machine, 40, 30);

        Assert.AreEqual(SpearBraceActs.CountRing | SpearBraceActs.FixRing | SpearBraceActs.SizeRing, acts);
        Assert.IsTrue(machine.Ring);
        Assert.AreEqual(4.68198f, machine.RingRadius, 0.0001f);
    }

    [TestMethod]
    public void OfferRing_TooFewSpearmen_StandsInALine_AndFormsNoRing()
    {
        var machine = new SpearBraceMachine();
        machine.Enter(SpearBraceMode.Screen, true);

        Assert.AreEqual(SpearBraceActs.Line, Offer(machine, 23, 30));
        Assert.IsFalse(machine.Ring);
    }

    [TestMethod]
    public void Enter_SetWhileTheRingStands_OnlyCountsTheBrace()
    {
        var machine = Ringed();

        Assert.AreEqual(SpearBraceActs.CountBrace, machine.Enter(SpearBraceMode.Set, true), "the ring holds as it stands: no square, no new ground");
        Assert.IsTrue(machine.Ring);
    }

    [TestMethod]
    public void Enter_ScreenAgainWhileTheRingStands_KeepsTheRing()
    {
        var machine = Ringed(SpearBraceMode.Set);

        Assert.AreEqual(SpearBraceActs.ForgetGround, machine.Enter(SpearBraceMode.Screen, true), "no second ring, no line, no second count");
    }

    [TestMethod]
    public void Keep_NoRing_AsksNothing() => Assert.AreEqual(None, Keep(new SpearBraceMachine(), 40, 30));

    [TestMethod]
    public void Keep_BothCountsAsTheyWere_AsksNothing() => Assert.AreEqual(None, Keep(Ringed(), 40, 30));

    [TestMethod]
    public void Keep_ASpearmanFell_SizesTheRingAgain()
    {
        var machine = Ringed();

        Assert.AreEqual(SpearBraceActs.SizeRing, Keep(machine, 24, 30));
        Assert.AreEqual(3.68198f, machine.RingRadius, 0.0001f);
        Assert.AreEqual(None, Keep(machine, 24, 30), "the new counts are kept");
    }

    [TestMethod]
    public void Keep_AFriendFell_SizesTheRingAgain()
    {
        var machine = Ringed();

        Assert.AreEqual(SpearBraceActs.SizeRing, Keep(machine, 40, 29));
        Assert.AreEqual(None, Keep(machine, 40, 29), "the new count is kept: no order on every tick after one archer falls");
    }

    [TestMethod]
    public void Keep_TheRingCanNoLongerClose_EndsItInALine()
    {
        var machine = Ringed();

        Assert.AreEqual(SpearBraceActs.Wide | SpearBraceActs.DropRing | SpearBraceActs.Line, Keep(machine, 23, 30));
        Assert.IsFalse(machine.Ring);
        Assert.AreEqual(0f, machine.RingRadius);
    }

    [TestMethod]
    public void Keep_TheRingCanNoLongerCloseUnderACharge_EndsItInASquareWhereItStands()
    {
        var machine = Ringed(SpearBraceMode.Set);

        Assert.AreEqual(SpearBraceActs.Wide | SpearBraceActs.DropRing | SpearBraceActs.HoldGround | SpearBraceActs.Square, Keep(machine, 23, 30));
    }

    [TestMethod]
    public void Keep_TheFriendsAreGone_EndsTheRing()
    {
        var machine = Ringed();

        Assert.AreEqual(SpearBraceActs.Wide | SpearBraceActs.DropRing | SpearBraceActs.Line, Keep(machine, 40, 0));
    }

    [TestMethod]
    public void Stop_ARingOfTheAi_GivesANormalLineBack_AndClearsEverything()
    {
        var machine = Ringed();

        Assert.AreEqual(SpearBraceActs.DropRing | SpearBraceActs.ForgetGround | SpearBraceActs.Wide | SpearBraceActs.Line, machine.Stop(true));
        Assert.IsFalse(machine.Ring);
        Assert.AreEqual(SpearBraceMode.None, machine.Applied);
        Assert.AreEqual("", machine.Status);
        Assert.AreEqual(0f, machine.RingRadius);
    }

    [TestMethod]
    public void Stop_AFormationThePlayerTookBack_GetsNoOrder_ButTheStateIsCleared()
    {
        var machine = Ringed();

        Assert.AreEqual(SpearBraceActs.DropRing | SpearBraceActs.ForgetGround, machine.Stop(false), "the player's own orders stand");
        Assert.IsFalse(machine.Ring);
        Assert.AreEqual(SpearBraceMode.None, machine.Applied);
    }

    [TestMethod]
    public void Stop_NoRing_GivesNoArrangementOrder()
    {
        var machine = new SpearBraceMachine();
        machine.Enter(SpearBraceMode.Set, false);

        Assert.AreEqual(SpearBraceActs.DropRing | SpearBraceActs.ForgetGround, machine.Stop(true));
    }

    [TestMethod]
    public void Stop_ThenScreen_CountsTheScreenAgain()
    {
        var machine = new SpearBraceMachine();
        machine.Enter(SpearBraceMode.Screen, false);
        machine.Stop(true);

        Assert.AreEqual(SpearBraceActs.ForgetGround | SpearBraceActs.CountScreen | SpearBraceActs.Line, machine.Enter(SpearBraceMode.Screen, false));
    }

    [TestMethod]
    public void Start_ARingLeftByAnActivationThatWasNeverCanceled_GoesWide_AndIsForgotten()
    {
        var machine = Ringed();

        Assert.AreEqual(SpearBraceActs.Wide | SpearBraceActs.DropRing, machine.Start(), "a formation taken by the player and handed back may never have seen a cancel");
        Assert.IsFalse(machine.Ring);
        Assert.AreEqual(SpearBraceMode.None, machine.Applied);
        Assert.AreEqual(SpearBraceActs.ForgetGround | SpearBraceActs.CountScreen | SpearBraceActs.Line, machine.Enter(SpearBraceMode.Screen, false), "a new activation counts its screen");
    }

    [TestMethod]
    public void Start_NoRing_OnlyForgetsTheRingCentre_AndClearsTheModeAndTheCount()
    {
        var machine = new SpearBraceMachine();
        machine.Enter(SpearBraceMode.Screen, false);

        Assert.AreEqual(SpearBraceActs.DropRing, machine.Start());
        Assert.AreEqual(SpearBraceMode.None, machine.Applied);
        Assert.AreEqual(SpearBraceActs.ForgetGround | SpearBraceActs.CountScreen | SpearBraceActs.Line, machine.Enter(SpearBraceMode.Screen, false));
    }
}
