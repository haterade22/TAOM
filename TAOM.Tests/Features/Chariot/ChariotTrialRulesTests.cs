using System.Linq;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.Chariot;
using TAOM.Features.Elephant;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.Chariot;

/// <summary>
/// The chariot gait step of the command trial: when it exists and is armed, which troop it adds to the battle, what a chariot mount is,
/// and the rule that turns the speeds of a stand, a charge and a stop into a pass or a fail.
/// </summary>
[TestClass]
public class ChariotTrialRulesTests
{
    private static readonly ChariotMountIdentity Rig = new("horse_skeleton_chariot", "chariot", "horse_skeleton_chariot", 60, 1f);

    // ---- the rows ----

    [TestMethod]
    public void TheChariotStep_IsKnownByName_NeedsTheSeat_AndHasTheBudgetOfTheSpiderStep()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose("enter,chariot_gaits", out var steps, out var error), error);

        CollectionAssert.AreEqual(new[] { "enter", "chariot_gaits" }, steps.Select(s => s.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "enter" }, steps[1].Requires.ToArray());
        Assert.AreEqual(240f, steps[1].BudgetSeconds);
    }

    [TestMethod]
    public void TheChariotStep_WithoutEnter_IsRefused()
    {
        Assert.IsFalse(SeatTrialSteps.TryChoose("chariot_gaits", out _, out var error));

        StringAssert.Contains(error, "needs step 'enter'");
    }

    [TestMethod]
    public void TheChariotStep_IsKnown_ButNotInTheListARunWithNoStepsArms()
    {
        Assert.IsTrue(SeatTrialSteps.Known.Any(s => s.Name == "chariot_gaits"));
        Assert.IsFalse(SeatTrialSteps.All.Any(s => s.Name == "chariot_gaits"));
        Assert.IsTrue(SeatTrialSteps.TryChoose(null, out var steps, out var error), error);
        Assert.IsFalse(steps.Any(s => s.Name == "chariot_gaits"));
    }

    [DataTestMethod]
    [DataRow("enter,fly,chariot_gaits", "fly")]
    [DataRow("enter,let_go_on_death,chariot_gaits", "let_go_on_death")]
    [DataRow("enter,crew_mumakil,chariot_gaits", "crew_mumakil")]
    [DataRow("enter,stamina_gate,chariot_gaits", "stamina_gate")]
    [DataRow("refuse_in_deployment,enter,chariot_gaits", "refuse_in_deployment")]
    public void TheChariotStep_BesideAStepOtherThanEnter_IsRefused_NamingThatStep(string list, string other)
    {
        Assert.IsFalse(SeatTrialSteps.TryChoose(list, out var steps, out var error));

        Assert.AreEqual(0, steps.Count);
        StringAssert.Contains(error, "step '" + other + "'");
    }

    // The spider and the warg rule come first in SeatTrialSteps.TryChoose, so each names the chariot step as the one that cannot share its battle.
    [DataTestMethod]
    [DataRow("enter,spider_gaits,chariot_gaits")]
    [DataRow("enter,warg_gaits,chariot_gaits")]
    public void TheChariotStep_BesideTheSpiderOrTheWargStep_IsRefused(string list)
    {
        Assert.IsFalse(SeatTrialSteps.TryChoose(list, out var steps, out var error));

        Assert.AreEqual(0, steps.Count);
        StringAssert.Contains(error, "chariot_gaits");
    }

    [TestMethod]
    public void TheChariotRule_NamesTheFirstOtherStep_AndNothingForEnterAlone()
    {
        Assert.IsNull(ChariotTrialRows.StepThatCannotShareAChariotBattle(new[] { "enter", "chariot_gaits" }));
        Assert.IsNull(ChariotTrialRows.StepThatCannotShareAChariotBattle(new[] { "enter", "fly", "crew_howdah" }));
        Assert.AreEqual("fly", ChariotTrialRows.StepThatCannotShareAChariotBattle(new[] { "enter", "fly", "chariot_gaits" }));
    }

    [TestMethod]
    public void TheChariotStep_BesideTheChariotRule_IsRefusedWithTheChariotText()
    {
        Assert.IsFalse(SeatTrialSteps.TryChoose("enter,fly,chariot_gaits", out _, out var error));

        StringAssert.Contains(error, "a chariot step runs with 'enter' only");
    }

    // ---- the roster ----

    [DataTestMethod]
    [DataRow("enter,chariot_gaits")]
    [DataRow(" Enter , CHARIOT_GAITS ")]
    public void AListThatNamesTheChariotStep_AddsSixChariotRidersToThePlayersArmy(string steps)
    {
        var roster = SeatTrialRoster.PlayerFor(steps);

        CollectionAssert.AreEqual(SeatTrialRoster.Player.Concat(ChariotTrialRows.Riders).ToArray(), roster.ToArray());
        CollectionAssert.AreEqual(new[] { ("wainrider_warlord_chariot", 6) }, ChariotTrialRows.Riders.Select(g => (g.Id, g.Count)).ToArray());
    }

    [DataTestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("enter,fly")]
    [DataRow("enter,crew_mumakil")]
    [DataRow("enter,spider_gaits")]
    [DataRow("enter,warg_gaits")]
    [DataRow("stamina_gate")]
    public void AListWithNoChariotStep_FieldsNoChariotRider(string? steps)
    {
        var roster = SeatTrialRoster.PlayerFor(steps);

        Assert.IsFalse(roster.Any(g => ChariotTrialRows.Riders.Any(r => r.Id == g.Id)), steps);
    }

    [TestMethod]
    public void AListThatNamesTheChariotStep_MeetsTheMeleeOrcs_AndNoArcher()
    {
        CollectionAssert.AreEqual(CrewTrialRows.Enemy.ToArray(), SeatTrialRoster.EnemyFor("enter,chariot_gaits").ToArray());
    }

    [TestMethod]
    public void AMissingChariotRiderTroop_RefusesTheStart_OnlyWhenTheChariotStepIsNamed()
    {
        bool Exists(string id) => id != "wainrider_warlord_chariot";

        CollectionAssert.Contains(SeatTrialRoster.Missing(_ => true, Exists, "enter,chariot_gaits").ToList(), "character:wainrider_warlord_chariot");
        Assert.AreEqual(0, SeatTrialRoster.Missing(_ => true, Exists, "enter,fly").Count);
    }

    [TestMethod]
    public void TheChariotRiderTroop_IsInTheRhunTroopFile_AndRidesAHorseWithAHarness()
    {
        var file = RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troops", "troops_rhun_new.xml");
        var troop = XDocument.Load(file).Descendants("NPCCharacter").Single(c => (string?)c.Attribute("id") == ChariotTrialRows.Riders[0].Id);

        var slots = troop.Descendants("equipment").Select(e => (string?)e.Attribute("slot")).ToList();
        CollectionAssert.Contains(slots, "Horse");
        CollectionAssert.Contains(slots, "HorseHarness");
    }

    // ---- what a chariot mount is ----

    [DataTestMethod]
    [DataRow("horse_skeleton_chariot", true)]
    [DataRow("horse_skeleton_chariot_warg", true)]
    [DataRow("horse_skeleton_chariot_unused", true)]
    [DataRow("horse_skeleton", false)]
    [DataRow("warg_skeleton", false)]
    [DataRow("chariot_skeleton", false)]
    [DataRow("a_horse_skeleton_chariot", false)]
    [DataRow("Horse_Skeleton_Chariot", false)]
    [DataRow("", false)]
    [DataRow(null, false)]
    public void AMountOnASkeletonWhoseNameStartsWithTheChariotRig_IsAChariotMount(string? skeleton, bool chariot)
    {
        Assert.AreEqual(chariot, ChariotTrialRules.IsChariotSkeleton(skeleton));
    }

    [TestMethod]
    public void TheChariotSkeletonPrefix_IsTheSkeletonOfTheChariotRigsActionSet()
    {
        var file = RepoPaths.RepoPath("docs", "reference", "lotrlome-armory-snapshot", "action_sets.xml");
        var set = XDocument.Load(file).Descendants("action_set").Single(s => (string?)s.Attribute("id") == "as_chariot");

        Assert.AreEqual((string?)set.Attribute("skeleton"), ChariotTrialRules.SkeletonPrefix);
    }

    // ---- the verdict ----

    [TestMethod]
    public void ChariotsThatStoodAndRan_Pass()
    {
        Assert.IsTrue(ChariotTrialRules.Passes(riders: 6, mounted: 6, stand: 0.2f, top: 11.4f, pictures: 7));
    }

    [DataTestMethod]
    [DataRow(0, 0)]
    [DataRow(0, 6)]
    public void NoRider_Fails(int riders, int mounted)
    {
        Assert.IsFalse(ChariotTrialRules.Passes(riders, mounted, stand: 0f, top: 11.4f, pictures: 7));
    }

    [DataTestMethod]
    [DataRow(6, 5)]
    [DataRow(6, 0)]
    [DataRow(1, 0)]
    public void ARiderWhoseMountWasNotAChariotAtTheFirstReading_Fails(int riders, int mounted)
    {
        Assert.IsFalse(ChariotTrialRules.Passes(riders, mounted, stand: 0.2f, top: 11.4f, pictures: 7));
    }

    [DataTestMethod]
    [DataRow(5.9f)]
    [DataRow(2.5f)]
    [DataRow(0f)]
    [DataRow(float.NaN)]
    [DataRow(float.NegativeInfinity)]
    public void ChariotsThatDidNotRunFastEnough_Fail(float top)
    {
        Assert.IsFalse(ChariotTrialRules.Passes(riders: 6, mounted: 6, stand: 0.2f, top, pictures: 7));
    }

    [DataTestMethod]
    [DataRow(1.6f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    public void ChariotsThatMovedWhileHeld_Fail(float stand)
    {
        Assert.IsFalse(ChariotTrialRules.Passes(riders: 6, mounted: 6, stand, top: 11.4f, pictures: 7));
    }

    [DataTestMethod]
    [DataRow(0)]
    [DataRow(5)]
    public void ARunWithFewerThanSixPictures_Fails(int pictures)
    {
        Assert.IsFalse(ChariotTrialRules.Passes(riders: 6, mounted: 6, stand: 0.2f, top: 11.4f, pictures));
    }

    [TestMethod]
    public void TheLimits_AreSixMetresAtLeastWhenCharged_OnePointFiveAtMostWhenHeld_AndSixPictures()
    {
        Assert.AreEqual(6f, ChariotTrialRules.TopAtLeastMetresPerSecond);
        Assert.AreEqual(1.5f, ChariotTrialRules.StandAtMostMetresPerSecond);
        Assert.AreEqual(6, ChariotTrialRules.PicturesAtLeast);
        Assert.IsTrue(ChariotTrialRules.Passes(riders: 1, mounted: 1, stand: 1.5f, top: 6f, pictures: 6));
    }

    // The riders may be in a fight by the end of the stop wait, so neither fact is in the rule: a person reads them.
    [TestMethod]
    public void TheStopSpeed_AndTheMountedCountAtTheEnd_AreNotInTheRule()
    {
        var rule = typeof(ChariotTrialRules).GetMethod("Passes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;

        CollectionAssert.AreEqual(new[] { "riders", "mounted", "stand", "top", "pictures" }, rule.GetParameters().Select(p => p.Name).ToArray());
    }

    // ---- the facts ----

    [TestMethod]
    public void TheFacts_AreKeyValueWords_WithOneDecimalAndTheInvariantCulture()
    {
        var current = System.Threading.Thread.CurrentThread.CurrentCulture;
        try
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");

            var facts = ChariotTrialRules.Facts(riders: 6, mounted: 6, mountedEnd: 4, stand: 0.04f, top: 11.46f, stop: 1.25f, pictures: 7, mount: Rig with { Scale = 1.046f }, viewPitch: 0.0504f, viewDistance: 6.04f);

            Assert.AreEqual("riders=6 mounted=6 mounted_end=4 stand=0.0 top=11.5 stop=1.3 pictures=7 skeleton=horse_skeleton_chariot monster=chariot visual=horse_skeleton_chariot bones=60 scale=1.05 view_pitch=0.05 view_distance=6.0", facts);
        }
        finally
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = current;
        }
    }

    [TestMethod]
    public void AMountThatWasNeverRead_ShowsNoneAndMinusOneAndNaN_NotAnInventedName()
    {
        var facts = ChariotTrialRules.Facts(riders: 0, mounted: 0, mountedEnd: 0, stand: 0f, top: 0f, stop: 0f, pictures: 0, mount: ChariotMountIdentity.None, viewPitch: float.NaN, viewDistance: float.NaN);

        StringAssert.EndsWith(facts, "skeleton=none monster=none visual=none bones=-1 scale=NaN view_pitch=none view_distance=none");
    }

    [DataTestMethod]
    [DataRow("horse skeleton chariot", "horse_skeleton_chariot")]
    [DataRow(" chariot\twarg ", "chariot_warg")]
    [DataRow("", "none")]
    [DataRow(null, "none")]
    [DataRow("   ", "none")]
    public void AnIdentityWord_HasNoWhitespace_SoItStaysOneKeyValueWord(string? raw, string word)
    {
        Assert.AreEqual(word, ChariotTrialRules.Word(raw));
    }

    [TestMethod]
    public void TheNoChariotFacts_NameTheReasonTheRidersAndTheMountThatWasSeen()
    {
        var facts = ChariotTrialRules.NoChariotFacts(riders: 6, mounted: 0, mount: new ChariotMountIdentity("warg_skeleton", "warg", "warg_skeleton", 31, 1.1f));

        Assert.AreEqual("reason=no-chariots riders=6 mounted=0 skeleton=warg_skeleton monster=warg visual=warg_skeleton bones=31 scale=1.10", facts);
    }

    [TestMethod]
    public void AReadingWithAMountThatWasRead_IsKnown_AndTheNoneIdentityIsNot()
    {
        Assert.IsTrue(Rig.IsKnown);
        Assert.IsFalse(ChariotMountIdentity.None.IsKnown);
        Assert.IsFalse(default(ChariotMountIdentity).IsKnown, "a struct nobody built has null names");
    }

    // ---- the times ----

    [TestMethod]
    public void ThePhases_AndPictures_FitInsideTheBudget()
    {
        var longest = ChariotTrialRules.ChariotWaitSeconds + ChariotTrialRules.StandSeconds + ChariotTrialRules.ChargeSeconds
            + ChariotTrialRules.StopSeconds + 3f * SeatTrialRules.ShortWaitSeconds;

        Assert.IsTrue(ChariotTrialRows.Rows[0].BudgetSeconds >= longest + 10f, "240 s for a run of up to " + longest + " s");
        Assert.AreEqual(ChariotTrialRules.PictureCount, 2 + ChariotTrialRules.ChargePictureSeconds.Count);
        Assert.IsTrue(ChariotTrialRules.PictureCount >= ChariotTrialRules.PicturesAtLeast);
        Assert.IsTrue(ChariotTrialRules.ChargePictureSeconds.Count >= 4);
        Assert.IsTrue(ChariotTrialRules.ChargePictureSeconds.All(t => t < ChariotTrialRules.ChargeSeconds));
        Assert.IsTrue(ChariotTrialRules.StopWindowSeconds < ChariotTrialRules.StopSeconds);
        Assert.IsTrue(ChariotTrialRules.StandWindowSeconds < ChariotTrialRules.StandSeconds);
    }

    [TestMethod]
    public void TheChargePictures_AreInIncreasingOrder_WithTheFirstEarlyAndTheLastLate()
    {
        var at = ChariotTrialRules.ChargePictureSeconds;

        CollectionAssert.AreEqual(at.OrderBy(t => t).ToList(), at.ToList());
        Assert.IsTrue(at[0] <= 2f, "the team is seen starting");
        Assert.IsTrue(at[at.Count - 1] >= ChariotTrialRules.ChargeSeconds - 2f, "the team is seen late in the charge");
    }

    [TestMethod]
    public void TheCloseView_IsNearerThanTheKeepStartsAt_AndAboveTheOrbitsFloor()
    {
        Assert.IsTrue(ChariotTrialRules.CloseMetres < SeatOrbit.StartDistance);
        Assert.IsTrue(ChariotTrialRules.CloseMetres > SeatOrbit.MinDistance);
    }

    [TestMethod]
    public void TheCloseView_IsSixMetres()
    {
        Assert.AreEqual(6f, ChariotTrialRules.CloseMetres);
    }

    [DataTestMethod]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    public void AViewValueThatIsNoNumber_ReadsNone(float value)
    {
        var facts = ChariotTrialRules.Facts(riders: 6, mounted: 6, mountedEnd: 6, stand: 0f, top: 11f, stop: 0f, pictures: 7, mount: Rig, viewPitch: value, viewDistance: value);

        StringAssert.EndsWith(facts, "view_pitch=none view_distance=none");
    }

    // The one shipped input, by the orbit's own arithmetic: any start pitch ends at the floor, the distance is the close one from the start distance, and no movement key lets go.
    [TestMethod]
    public void TheShippedInput_IsNegativeInPitch_AndCoversTheWholeRangeOfThePitch()
    {
        var turn = ChariotTrialRules.LowView.LookPitch * SeatOrbit.LookPerUnit;

        Assert.IsTrue(ChariotTrialRules.LowView.LookPitch < 0f, "a negative pitch levels the view");
        Assert.IsTrue(-turn >= SeatOrbit.MaxPitch - SeatOrbit.MinPitch, "from the highest pitch the floor is reached: " + turn);
    }

    [DataTestMethod]
    [DataRow(0.05f)]
    [DataRow(0.6f)]
    [DataRow(1.45f)]
    public void TheShippedInput_TakenByTheOrbitFromItsStart_EndsAtTheCloseDistanceAndThePitchFloor(float startPitch)
    {
        var begun = SeatOrbit.Begin(new SeatPose(0f, 0f, 20f, 0f, startPitch));

        var next = SeatOrbit.Step(begun, ChariotTrialRules.LowView, 0f, 12f, 2f, 1f / 144f);

        Assert.AreEqual(SeatOrbit.StartDistance, begun.Distance, "every keep begins at the start distance");
        Assert.AreEqual(ChariotTrialRules.CloseMetres, next.Distance, 0.01f);
        Assert.AreEqual(SeatOrbit.MinPitch, next.Pitch);
    }

    [TestMethod]
    public void TheCloseNotches_AreAFractionOfANotch_AboveSevenAndBelowEight()
    {
        Assert.IsTrue(ChariotTrialRules.CloseNotches > 7f && ChariotTrialRules.CloseNotches < 8f, ChariotTrialRules.CloseNotches.ToString());
        Assert.AreEqual(ChariotTrialRules.CloseNotches, ChariotTrialRules.LowView.ZoomNotches);
    }

    [TestMethod]
    public void TheShippedInput_UsesNoMovementKey_SoItLetsGoOfNoKeep()
    {
        var input = ChariotTrialRules.LowView;

        Assert.IsFalse(SeatKeepRule.LetsGo(input));
        Assert.AreEqual(0f, input.Right);
        Assert.AreEqual(0f, input.Forward);
        Assert.AreEqual(0f, input.Lift);
        Assert.AreEqual(0f, input.LookYaw, "the orbit keeps its yaw");
    }

    [TestMethod]
    public void ThePictureName_IsOneTheRunnerTurnsIntoAPng()
    {
        Assert.AreEqual("hud_chariot_gaits_2.bmp", SeatTrialRules.PictureName("chariot_gaits", 2));
    }
}
