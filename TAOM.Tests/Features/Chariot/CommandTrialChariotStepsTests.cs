using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.SeatOfSeeing.Trial;
using TAOM.Features.Chariot;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Tests.Features.SeatOfSeeing;

namespace TAOM.Tests.Features.Chariot;

/// <summary>
/// The chariot gait step of the command trial against the stand-in: it passes on a team that stands while held and runs when charged,
/// reports the mount's identity, and fails with its own facts when one of those is broken. The game is the only proof of the speeds themselves.
/// </summary>
[TestClass]
public class CommandTrialChariotStepsTests
{
    private const float Frame = 1f / 30f;

    private CommandTrialWorld _world = null!;
    private ListLogger _log = null!;
    private List<string> _finished = null!;

    [TestInitialize]
    public void Setup()
    {
        _world = new CommandTrialWorld();
        _log = new ListLogger();
        _finished = new List<string>();
    }

    private void Run(float frame = Frame)
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose("enter,chariot_gaits", out var chosen, out var error), error);
        var script = new CommandTrialScript(_world, chosen, _log, _finished.Add);
        _world.Run(script, 600f, frame);
        Assert.IsTrue(script.IsDone, "the run ended");
    }

    private string Line() => _log.Lines.Single(l => l.StartsWith("[SeatTrial] step=chariot_gaits ", StringComparison.Ordinal));

    private static string Fact(string line, string key)
    {
        var match = Regex.Match(line, @"\b" + key + @"=(\S+)");
        Assert.IsTrue(match.Success, key + " is not in: " + line);
        return match.Groups[1].Value;
    }

    private static float Number(string line, string key) => float.Parse(Fact(line, key), CultureInfo.InvariantCulture);

    private void AssertFails(params string[] mentions)
    {
        var line = Line();
        StringAssert.Contains(line, "result=FAIL", line);
        foreach (var mention in mentions)
            StringAssert.Contains(line, mention, line);
    }

    // ---- chariots that work ----

    [TestMethod]
    public void TheStep_OnChariotsThatStandAndRun_PassesWithItsFacts()
    {
        Run();

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        Assert.AreEqual("6", Fact(line, "riders"));
        Assert.AreEqual("6", Fact(line, "mounted"));
        Assert.AreEqual("6", Fact(line, "mounted_end"));
        Assert.AreEqual("0.0", Fact(line, "stand"));
        Assert.AreEqual("11.0", Fact(line, "top"));
        Assert.AreEqual("0.2", Fact(line, "stop"));
        Assert.AreEqual("7", Fact(line, "pictures"));
        Assert.AreEqual("horse_skeleton_chariot", Fact(line, "skeleton"));
        Assert.AreEqual("chariot", Fact(line, "monster"));
        Assert.AreEqual("horse_skeleton_chariot", Fact(line, "visual"));
        Assert.AreEqual("60", Fact(line, "bones"));
        Assert.AreEqual("1.00", Fact(line, "scale"));
        Assert.AreEqual("0.05", Fact(line, "view_pitch"));
        Assert.AreEqual(ChariotTrialRules.CloseMetres, Number(line, "view_distance"), 0.1f);
        Assert.AreEqual("Soldier", Fact(line, "kind"));
        Assert.AreEqual("1", Fact(line, "chosen"));
        Assert.AreEqual("1", Fact(line, "letgo"));
        Assert.AreEqual("1", Fact(line, "seated"));
        Assert.AreEqual("0", Fact(line, "faulted"));
        CollectionAssert.AreEqual(new[] { "final" }, _finished);
    }

    [TestMethod]
    public void TheStep_HoldsTheArmy_ThenChargesOnce_ThenHoldsAgain_AndLeavesNoKeepAndNoInput()
    {
        Run();

        Assert.AreEqual(2, _world.HoldOrders);
        Assert.AreEqual(1, _world.ChargeOrders);
        var orders = _world.Writes.Where(w => w is "hold-all" or "charge-all").ToArray();
        CollectionAssert.AreEqual(new[] { "hold-all", "charge-all", "hold-all" }, orders);
        Assert.AreEqual(SeatKeepKind.None, _world.Keeping);
        Assert.IsNull(_world.Input);
    }

    [TestMethod]
    public void TheStep_ReadsAgentsAndGivesOrders_OnlyInTheMissionTick()
    {
        Run();

        Assert.AreEqual(0, _world.ChariotReadsOutsideTheMissionTick);
        Assert.AreEqual(0, _world.WritesOutsideTheMissionTick.Count, string.Join(", ", _world.WritesOutsideTheMissionTick));
    }

    [TestMethod]
    public void TheStep_SavesSevenPicturesUnderTheNameTheRunnerConverts_InTheRightPhases()
    {
        Run();

        var pictures = _world.Screenshots.Zip(_world.ScreenshotTimes, (name, time) => (name, time)).Where(p => p.name.Contains("chariot")).ToArray();
        CollectionAssert.AreEqual(Enumerable.Range(1, 7).Select(i => "hud_chariot_gaits_" + i + ".bmp").ToArray(), pictures.Select(p => p.name).ToArray());
        var chargedAt = _world.ChargedAtTime;
        Assert.IsTrue(pictures[0].time <= chargedAt, "the first picture is while the army stands");
        for (var i = 0; i < ChariotTrialRules.ChargePictureSeconds.Count; i++)
            Assert.AreEqual(chargedAt + ChariotTrialRules.ChargePictureSeconds[i], pictures[1 + i].time, 0.25f, "charge picture " + (i + 1));
        Assert.IsTrue(pictures[6].time >= chargedAt + ChariotTrialRules.ChargeSeconds, "the last picture is after the second Stop order");
    }

    [TestMethod]
    public void TheStandPicture_IsTakenInsideTheStandWindowBeforeTheCharge()
    {
        Run();

        var first = _world.Screenshots.Zip(_world.ScreenshotTimes, (name, time) => (name, time)).First(p => p.name.Contains("chariot"));
        Assert.AreEqual(_world.ChargedAtTime, first.time, ChariotTrialRules.StandWindowSeconds, "the stand picture is within the window before the charge");
    }

    // ---- the view ----

    // One input, whatever the frame rate: the notches are the orbit's own arithmetic from its start distance, so the point's easing and the frame rate cannot move the end.
    [DataTestMethod]
    [DataRow(30)]
    [DataRow(60)]
    [DataRow(144)]
    public void TheView_FromOneInput_EndsAtSixMetresAndThePitchFloor_AtAnyFrameRate(int framesPerSecond)
    {
        Run(1f / framesPerSecond);

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        Assert.AreEqual(1, _world.LowViewTimes.Count, "one camera frame carries the input");
        Assert.AreEqual(ChariotTrialRules.CloseMetres, _world.OrbitDistance, 0.1f);
        Assert.AreEqual(SeatOrbit.MinPitch, _world.KeptPitch);
        Assert.AreEqual("0.05", Fact(line, "view_pitch"));
        Assert.AreEqual(ChariotTrialRules.CloseMetres, Number(line, "view_distance"), 0.1f);
        Assert.IsNull(_world.Input);
    }

    [TestMethod]
    public void TheView_ComesInBeforeTheFirstPicture()
    {
        Run();

        var first = _world.Screenshots.Zip(_world.ScreenshotTimes, (name, time) => (name, time)).First(p => p.name.Contains("chariot")).time;
        Assert.IsTrue(_world.LowViewTimes[0] < first, "the input was sent before the first picture");
    }

    // A frame the Seat drops leaves the step no error; the two view facts are its only trace.
    [TestMethod]
    public void WhenTheSeatLosesTheInput_TheStepStillPasses_AndTheViewFactsShowTheOrbitUntouched()
    {
        _world.ViewInputIsLost = true;

        Run();

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        Assert.AreEqual(1, _world.LowViewTimes.Count, "the step sent the input");
        Assert.AreEqual("0.60", Fact(line, "view_pitch"));
        Assert.IsTrue(Number(line, "view_distance") > ChariotTrialRules.CloseMetres + 5f, line);
    }

    [TestMethod]
    public void WhenNoKeepHoldsAtTheLastPicture_TheDistanceSaysNone_ThePitchIsStillRead_AndNoInputWentOutWithNoKeep()
    {
        _world.KeptChariotRiderFallsAfterSeconds = 5f;
        _world.NoOtherChariotRider = true;

        Run();

        var line = Line();
        Assert.AreEqual("none", Fact(line, "view_distance"));
        Assert.AreEqual("0.50", Fact(line, "view_pitch"));
        Assert.AreEqual(0, _world.LowViewWithNoKeep);
    }

    // The input goes out only while a keep holds, in the tick that sees it: a later keep that ends soon after it began sends nothing on its own after that.
    [TestMethod]
    public void WhenALaterKeepEndsSoonAfterItBegan_NoViewInputIsEverSentWithNoKeepHeld()
    {
        _world.KeptChariotRiderFallsAfterSeconds = 5f;
        _world.LaterKeepsLastSeconds = 0.1f;

        Run();

        Assert.AreEqual(0, _world.LowViewWithNoKeep);
        StringAssert.Contains(Line(), "result=PASS");
    }

    // ---- the gaits ----

    [TestMethod]
    public void ChariotsThatStillWalkIntoTheirRanks_WhenTheHoldBegins_PassOnTheLastSecondsOfTheStand()
    {
        _world.ChariotSettleSpeed = 2.7f;
        _world.ChariotSettlesAfter = 3f;

        Run();

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        StringAssert.Contains(line, "stand=0.0", line);
    }

    [TestMethod]
    public void ChariotsThatStillMove_InTheLastSecondsOfTheStand_Fail()
    {
        _world.ChariotSettleSpeed = 2.7f;
        _world.ChariotSettlesAfter = ChariotTrialRules.StandSeconds + 5f;

        Run();

        AssertFails("stand=2.7");
    }

    [TestMethod]
    public void TheStopSpeed_IsReadOverTheLastTwoSecondsOfTheStop_NotTheFirstSix()
    {
        _world.ChariotSlowsAfter = 5.5f;

        Run();

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        Assert.AreEqual(0.2f, Number(line, "stop"), 0.05f);
        Assert.AreEqual(11f, Number(line, "top"), 0.05f);
    }

    [TestMethod]
    public void ChariotsStillRunningAtTheEndOfTheStop_ShowTheirSpeedInTheFacts_AndStillPass()
    {
        _world.ChariotSlowsAfter = 100f;

        Run();

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        Assert.AreEqual(11f, Number(line, "stop"), 0.05f);
    }

    [TestMethod]
    public void MountsThatFall_AreAFactForAPerson_NotAFailure_AndTheIdentityStaysFromTheEarlierReading()
    {
        _world.ChariotMountsDieAfterSeconds = 9f;

        Run();

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        Assert.AreEqual("6", Fact(line, "mounted"));
        Assert.AreEqual("0", Fact(line, "mounted_end"));
        Assert.AreEqual("6", Fact(line, "riders"));
        Assert.AreEqual("horse_skeleton_chariot", Fact(line, "skeleton"));
        Assert.AreEqual("60", Fact(line, "bones"));
    }

    // ---- a twin skeleton ----

    [TestMethod]
    public void ATwinSkeleton_PassesLikeTheRig_AndTheLineNamesIt()
    {
        _world.ChariotIdentity = new ChariotMountIdentity("horse_skeleton_chariot_warg", "chariot_warg", "horse_skeleton_chariot_warg", 64, 1.25f);

        Run();

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        Assert.AreEqual("horse_skeleton_chariot_warg", Fact(line, "skeleton"));
        Assert.AreEqual("chariot_warg", Fact(line, "monster"));
        Assert.AreEqual("64", Fact(line, "bones"));
        Assert.AreEqual("1.25", Fact(line, "scale"));
    }

    // ---- no chariots ----

    [TestMethod]
    public void WithNoChariotRider_TheStepFailsAfterItsWait_AndGivesNoOrder()
    {
        _world.NoChariots = true;

        Run();

        AssertFails("reason=no-chariots", "riders=0", "skeleton=none", "bones=-1");
        Assert.AreEqual(0, _world.HoldOrders);
        Assert.AreEqual(0, _world.ChargeOrders);
    }

    [TestMethod]
    public void RidersOnAMountThatIsNoChariot_FailAfterTheWait_NamingTheRigTheyRodeAndGivingNoOrder()
    {
        _world.RidersOnOtherMounts = 6;
        _world.ChariotIdentity = new ChariotMountIdentity("warg_skeleton", "warg", "warg_skeleton", 31, 1.1f);

        Run();

        AssertFails("reason=no-chariots", "riders=6", "mounted=0", "skeleton=warg_skeleton", "monster=warg", "bones=31", "scale=1.10");
        Assert.AreEqual(0, _world.HoldOrders);
        Assert.AreEqual(0, _world.ChargeOrders);
    }

    [TestMethod]
    public void WhenOnlySomeRidersSitOnAChariot_TheStepRunsAndFails_WithTheCountsInTheFacts()
    {
        _world.RidersOnOtherMounts = 2;

        Run();

        AssertFails("riders=6", "mounted=4", "top=11.0");
    }

    [TestMethod]
    public void RidersSpawnedAFewSecondsLater_AreWaitedFor()
    {
        _world.ChariotsAppearAt = 18f;

        Run();

        StringAssert.Contains(Line(), "result=PASS");
    }

    [TestMethod]
    public void WhenTheSeatWasNotEntered_TheStepFailsAtOnce()
    {
        _world.FaultOnEntry = true;

        Run();

        AssertFails("reason=not-seated");
        Assert.AreEqual(0, _world.ChariotChoices);
        Assert.AreEqual(0, _world.HoldOrders);
    }

    // ---- the facts, each broken alone ----

    [TestMethod]
    public void ChariotsThatDoNotRunWhenCharged_Fail_WithTheirTop()
    {
        _world.ChariotChargeSpeed = 1.2f;

        Run();

        AssertFails("top=1.2", "stand=0.0", "pictures=7");
    }

    [TestMethod]
    public void ChariotsThatMoveWhileHeld_Fail_WithTheirStand()
    {
        _world.ChariotStandSpeed = 2.4f;

        Run();

        AssertFails("stand=2.4", "top=");
    }

    [TestMethod]
    public void ASpeedThatIsNoNumber_Fails()
    {
        _world.ChariotSpeedIsNoNumber = true;

        Run();

        AssertFails("stand=NaN");
    }

    // ---- the keep ----

    [TestMethod]
    public void WhenTheKeepTakesNobody_TheStepFailsNamingTheMessage()
    {
        _world.KeepFindsNobody = true;

        Run();

        AssertFails("reason=not-kept", "said=");
        Assert.AreEqual(0, _world.ChargeOrders);
    }

    [TestMethod]
    public void WhenTheKeptOneIsNotTheChosenRider_TheStepFails()
    {
        _world.KeepsTheWrongOne = true;

        Run();

        AssertFails("chosen=0");
    }

    [TestMethod]
    public void WhenTheKeyDoesNotLetGo_TheStepFails()
    {
        _world.KeyLetsGo = false;

        Run();

        AssertFails("letgo=0");
    }

    [TestMethod]
    public void WhenTheKeptRiderFalls_TheViewGoesToAnotherRider_ComesInAgain_AndTheStepStillPasses()
    {
        _world.KeptChariotRiderFallsAfterSeconds = 5f;

        Run();

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        Assert.IsTrue(_world.ChariotChoices >= 2, "another rider was chosen");
        Assert.AreEqual(3, _world.KeepPresses, "the keep, the keep again and the let-go");
        Assert.AreEqual(2, _world.ChariotKeepsTaken);
        Assert.AreEqual(2, _world.LowViewTimes.Count, "a new keep starts at the orbit's own distance and pitch, so each keep gets the input");
        Assert.AreEqual(ChariotTrialRules.CloseMetres, _world.OrbitDistance, 0.1f, "the second keep came in too");
        Assert.AreEqual(SeatOrbit.MinPitch, _world.KeptPitch);
        Assert.AreEqual(0, _world.LowViewWithNoKeep);
        Assert.AreEqual("1", Fact(line, "letgo"));
    }

    [TestMethod]
    public void WhenTheKeptRiderFalls_AndNoRiderIsLeft_TheStepPressesNoKeyAgain()
    {
        _world.KeptChariotRiderFallsAfterSeconds = 5f;
        _world.NoOtherChariotRider = true;

        Run();

        Assert.AreEqual(1, _world.KeepPresses);
        Assert.AreEqual("1", Fact(Line(), "letgo"));
    }

    // ---- the table ----

    [TestMethod]
    public void TheChariotRow_HasAHandler()
    {
        foreach (var row in ChariotTrialRows.Rows)
            CollectionAssert.Contains(CommandTrialScript.HandlerNames.ToList(), row.Name);
    }
}
