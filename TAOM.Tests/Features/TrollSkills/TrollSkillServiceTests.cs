using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Features.TrollSkills;

namespace TAOM.Tests.Features.TrollSkills;

// Troll Skills (2026-11-23): the stomp on the kick, the Roar and the three Ground Slams. Expected numbers are worked by hand
// from the compiled defaults: roar cooldown 60, overhead 30, fists 20, shared 4; stomp impact at 0.42; roar radius 12.
[TestClass]
public class TrollSkillServiceTests
{
    private ITrollSkillsConfigProvider _configProvider = null!;
    private ITrollSkillsSettingsProvider _settings = null!;
    private TrollSkillsConfig _config = null!;
    private TrollSkillService _sut = null!;

    [TestInitialize]
    public void SetUp()
    {
        _configProvider = Substitute.For<ITrollSkillsConfigProvider>();
        _settings = Substitute.For<ITrollSkillsSettingsProvider>();
        _config = new TrollSkillsConfig();
        _configProvider.GetConfig().Returns(_config);
        _settings.SkillsEnabled.Returns(true);
        _settings.StompEnabled.Returns(true);
        _sut = new TrollSkillService(_configProvider, _settings);
    }

    private void Rebuild() => _sut = new TrollSkillService(_configProvider, _settings);

    // ---- who ----

    [DataTestMethod]
    [DataRow("cave_troll", true)]
    [DataRow("hill_troll", true)]
    [DataRow("hill_troll_child", false)]
    [DataRow("hill_troll_settlement", false)]
    [DataRow("human", false)]
    [DataRow(null, false)]
    public void OnlyTheBattleTrolls_HaveSkills(string? monster, bool expected)
    {
        Assert.AreEqual(expected, _sut.IsSkillTroll(monster));
    }

    [TestMethod]
    public void TheGreatBeastsAndTheTrolls_AreNeverFloored()
    {
        Assert.IsTrue(_sut.IsKnockdownImmune("taom_mumakil"));
        Assert.IsTrue(_sut.IsKnockdownImmune("cave_troll"));
        Assert.IsFalse(_sut.IsKnockdownImmune("human"));
        Assert.IsFalse(_sut.IsKnockdownImmune(null));
    }

    // ---- the key: the player's movement picks the skill ----

    [DataTestMethod]
    [DataRow(0f, 0f, TrollSkillKind.SlamOverhead, DisplayName = "standing: both fists")]
    [DataRow(0f, 1f, TrollSkillKind.SlamOverhead, DisplayName = "forward: both fists")]
    [DataRow(-1f, 0f, TrollSkillKind.SlamLeft)]
    [DataRow(1f, 0f, TrollSkillKind.SlamRight)]
    [DataRow(-1f, 1f, TrollSkillKind.SlamLeft, DisplayName = "forward and left: the left fist")]
    [DataRow(0f, -1f, TrollSkillKind.Roar)]
    [DataRow(1f, -1f, TrollSkillKind.Roar, DisplayName = "back wins over a strafe")]
    [DataRow(0.4f, -0.4f, TrollSkillKind.SlamOverhead, DisplayName = "a stick barely moved is no direction")]
    [DataRow(float.NaN, float.NaN, TrollSkillKind.SlamOverhead)]
    public void TheMovementInput_PicksTheSkill(float strafe, float forward, TrollSkillKind expected)
    {
        Assert.AreEqual(expected, _sut.KindForInput(strafe, forward));
    }

    // ---- cooldowns ----

    [TestMethod]
    public void AFreshTroll_HasEverySkillReady()
    {
        var state = new TrollSkillState();

        foreach (var kind in TrollSkillService.AllKinds)
            Assert.AreEqual(TrollSkillReadiness.Ready, _sut.Readiness(state, kind, now: 0f, hasClip: true, busy: false));
    }

    [TestMethod]
    public void AStartedSkill_IsBusyUntilItFinishes_ThenOnItsOwnCooldown()
    {
        var state = new TrollSkillState();
        _sut.NoteStarted(state, TrollSkillKind.SlamLeft, now: 100f);

        Assert.AreEqual(TrollSkillReadiness.Busy, _sut.Readiness(state, TrollSkillKind.Roar, 101f, true, false), "one skill at a time");
        _sut.NoteFinished(state);

        Assert.AreEqual(TrollSkillReadiness.OnCooldown, _sut.Readiness(state, TrollSkillKind.SlamLeft, 119.9f, true, false));
        Assert.AreEqual(0.1f, _sut.CooldownRemaining(state, TrollSkillKind.SlamLeft, 119.9f), 0.001f);
        Assert.AreEqual(TrollSkillReadiness.Ready, _sut.Readiness(state, TrollSkillKind.SlamLeft, 120f, true, false));
    }

    [TestMethod]
    public void AnySkill_HoldsTheOthersForTheSharedCooldown()
    {
        var state = new TrollSkillState();
        _sut.NoteStarted(state, TrollSkillKind.SlamLeft, now: 100f);
        _sut.NoteFinished(state);

        Assert.AreEqual(TrollSkillReadiness.OnCooldown, _sut.Readiness(state, TrollSkillKind.SlamRight, 103.9f, true, false));
        Assert.AreEqual(TrollSkillReadiness.Ready, _sut.Readiness(state, TrollSkillKind.SlamRight, 104f, true, false));
        Assert.AreEqual(TrollSkillReadiness.Ready, _sut.Readiness(state, TrollSkillKind.Roar, 104f, true, false));
    }

    [TestMethod]
    public void TwoTrolls_KeepSeparateClocks()
    {
        var first = new TrollSkillState();
        var second = new TrollSkillState();
        _sut.NoteStarted(first, TrollSkillKind.Roar, 10f);

        Assert.AreEqual(TrollSkillReadiness.Ready, _sut.Readiness(second, TrollSkillKind.Roar, 11f, true, false));
    }

    [TestMethod]
    public void ASkillIsRefused_WithoutAClip_WhenBusy_WhenSwitchedOff_AndOnABrokenClock()
    {
        var state = new TrollSkillState();

        Assert.AreEqual(TrollSkillReadiness.NoClip, _sut.Readiness(state, TrollSkillKind.Roar, 0f, hasClip: false, busy: false));
        Assert.AreEqual(TrollSkillReadiness.Busy, _sut.Readiness(state, TrollSkillKind.Roar, 0f, hasClip: true, busy: true));
        Assert.AreEqual(TrollSkillReadiness.OnCooldown, _sut.Readiness(state, TrollSkillKind.Roar, float.NaN, true, false), "NaN fails closed");

        _settings.SkillsEnabled.Returns(false);
        Assert.AreEqual(TrollSkillReadiness.FeatureOff, _sut.Readiness(state, TrollSkillKind.Roar, 0f, true, false));
        _settings.SkillsEnabled.Returns(true);

        _config.SlamLeft.Enabled = false;
        Rebuild();
        Assert.AreEqual(TrollSkillReadiness.FeatureOff, _sut.Readiness(state, TrollSkillKind.SlamLeft, 0f, true, false));
        Assert.AreEqual(TrollSkillReadiness.Ready, _sut.Readiness(state, TrollSkillKind.SlamRight, 0f, true, false));
    }

    [DataTestMethod]
    [DataRow(TrollSkillKind.Roar, 0.44f, false)]
    [DataRow(TrollSkillKind.Roar, 0.45f, true)]
    [DataRow(TrollSkillKind.SlamOverhead, 0.58f, false)]
    [DataRow(TrollSkillKind.SlamOverhead, 0.59f, true)]
    [DataRow(TrollSkillKind.SlamLeft, 0.42f, true)]
    [DataRow(TrollSkillKind.SlamRight, 0.36f, true)]
    [DataRow(TrollSkillKind.SlamRight, float.NaN, false)]
    public void ASkillLands_WhenItsClipReachesTheImpact(TrollSkillKind kind, float progress, bool expected)
    {
        Assert.AreEqual(expected, _sut.HasReachedImpact(kind, progress));
    }

    // ---- the stomp rides the kick ----

    [TestMethod]
    public void TheStomp_LandsOnce_WhenTheKickReachesItsImpact()
    {
        var state = new TrollSkillState();

        Assert.IsFalse(_sut.StompLands(state, inKick: true, inKickFollowUp: false, kickProgress: 0.1f));
        Assert.IsFalse(_sut.StompLands(state, true, false, 0.41f));
        Assert.IsTrue(_sut.StompLands(state, true, false, 0.42f));
        Assert.IsFalse(_sut.StompLands(state, true, false, 0.6f), "one stomp a kick");
        Assert.IsFalse(_sut.StompLands(state, false, true, 0f), "the follow-up of the same kick");
    }

    // The engine may end the kick action at its own hit moment, before our progress mark: the move to the follow-up is the impact.
    [TestMethod]
    public void TheStomp_LandsWhenTheEngineMovesOnToTheKicksFollowUp_BeforeTheProgressMark()
    {
        var state = new TrollSkillState();

        Assert.IsFalse(_sut.StompLands(state, true, false, 0.2f));
        Assert.IsTrue(_sut.StompLands(state, false, true, 0f));
        Assert.IsFalse(_sut.StompLands(state, false, true, 0f));
    }

    [TestMethod]
    public void TheNextKick_StompsAgain()
    {
        var state = new TrollSkillState();
        Assert.IsTrue(_sut.StompLands(state, true, false, 0.5f));
        Assert.IsFalse(_sut.StompLands(state, false, false, 0f), "the kick is over");

        Assert.IsTrue(_sut.StompLands(state, true, false, 0.5f));
    }

    [TestMethod]
    public void TheStomp_IsOffWithItsSetting_AndANaNProgressNeverLands()
    {
        var state = new TrollSkillState();
        Assert.IsFalse(_sut.StompLands(state, true, false, float.NaN));

        _settings.StompEnabled.Returns(false);
        Assert.IsFalse(_sut.StompLands(state, true, false, 0.9f));
        Assert.IsFalse(_sut.StompLands(state, false, true, 0f));
    }

    // ---- the kick becomes the stomp action (in-game test 2026-11-23: the engine's own kick clip is not the stomp) ----

    [TestMethod]
    public void AKick_IsReplacedByTheStompAction_WhenTheSetHasTheClip_AndTheStompIsOn()
    {
        var state = new TrollSkillState();

        Assert.IsTrue(_sut.ShouldReplaceKick(state, inKick: true, hasStompClip: true));
        Assert.IsFalse(_sut.ShouldReplaceKick(state, inKick: false, hasStompClip: true), "no kick");
        Assert.IsFalse(_sut.ShouldReplaceKick(state, inKick: true, hasStompClip: false), "a set without the clip keeps the engine's kick");

        _settings.StompEnabled.Returns(false);
        Assert.IsFalse(_sut.ShouldReplaceKick(state, true, true));
    }

    [TestMethod]
    public void APlayingStomp_CannotRestart_AndTheSameKickCannotStartASecondOne()
    {
        var state = new TrollSkillState();
        _sut.NoteStompStarted(state, now: 10f);

        Assert.IsFalse(_sut.ShouldReplaceKick(state, true, true), "mid-clip");

        // The stomp ends while the engine still shows the kick that started it (the replacement did not take): no loop.
        _sut.StompStep(state, ours: false, progress: -1f, now: 10.6f, canHold: true);
        Assert.IsFalse(state.StompPlaying);
        _sut.NoteKick(state, inKick: true, inKickFollowUp: false);
        Assert.IsFalse(_sut.ShouldReplaceKick(state, true, true));

        _sut.NoteKick(state, inKick: false, inKickFollowUp: false);
        Assert.IsTrue(_sut.ShouldReplaceKick(state, true, true), "the next kick stomps again");
    }

    [TestMethod]
    public void TheStompAction_LandsOnceAtItsImpact_AndEndsWithTheClip()
    {
        var state = new TrollSkillState();
        _sut.NoteStompStarted(state, 10f);

        Assert.AreEqual(TrollStompStep.Wait, _sut.StompStep(state, ours: false, -1f, 10.02f, true), "the action shows a frame late");
        Assert.AreEqual(TrollStompStep.Wait, _sut.StompStep(state, true, 0.2f, 10.7f, true));
        Assert.AreEqual(TrollStompStep.Land, _sut.StompStep(state, true, 0.42f, 11.4f, true));
        Assert.AreEqual(TrollStompStep.Wait, _sut.StompStep(state, true, 0.7f, 12.4f, true), "one ring a stomp");
        Assert.AreEqual(TrollStompStep.Wait, _sut.StompStep(state, true, 0.97f, 13.3f, true));
        Assert.AreEqual(TrollStompStep.End, _sut.StompStep(state, false, -1f, 13.5f, true), "the clip ran out");
        Assert.IsFalse(state.StompPlaying);
        Assert.AreEqual(TrollStompStep.End, _sut.StompStep(state, false, -1f, 13.6f, true));
    }

    [TestMethod]
    public void WhateverCutsTheStomp_IsAnsweredByStartingItAgain_AtTheProgressItHadReached()
    {
        var state = new TrollSkillState();
        _sut.NoteStompStarted(state, 10f);
        _sut.StompStep(state, true, 0.3f, 11f, true);

        Assert.AreEqual(TrollStompStep.Resume, _sut.StompStep(state, ours: false, -1f, 11.1f, canHold: true));
        Assert.AreEqual(0.3f, state.StompProgress, 0.0001f);
        Assert.IsTrue(state.StompPlaying);
        Assert.AreEqual(TrollStompStep.Land, _sut.StompStep(state, true, 0.45f, 11.6f, true), "the ring still lands after the cut");
    }

    [TestMethod]
    public void TheStomp_IsNotHeld_ForADeadOrFallingTroll_WithTheSwitchOff_PastEightSeconds_OrWhenItNeverShowed()
    {
        var state = new TrollSkillState();
        _sut.NoteStompStarted(state, 10f);
        _sut.StompStep(state, true, 0.3f, 11f, true);
        Assert.AreEqual(TrollStompStep.End, _sut.StompStep(state, false, -1f, 11.1f, canHold: false));

        _sut.NoteStompStarted(state, 20f);
        _sut.StompStep(state, true, 0.3f, 21f, true);
        Assert.AreEqual(TrollStompStep.End, _sut.StompStep(state, true, 0.5f, 28.1f, true), "no stomp is held past eight seconds");

        _sut.NoteStompStarted(state, 30f);
        Assert.AreEqual(TrollStompStep.End, _sut.StompStep(state, false, -1f, 30.6f, true), "it never showed");

        _config.Stomp.Uninterruptible = false;
        _sut.NoteStompStarted(state, 40f);
        _sut.StompStep(state, true, 0.3f, 41f, true);
        Assert.AreEqual(TrollStompStep.End, _sut.StompStep(state, false, -1f, 41.1f, true));
    }

    [TestMethod]
    public void NoSkillStarts_WhileTheStompPlays()
    {
        var state = new TrollSkillState();
        _sut.NoteStompStarted(state, 10f);

        Assert.AreEqual(TrollSkillReadiness.Busy, _sut.Readiness(state, TrollSkillKind.Roar, 11f, hasClip: true, busy: false));
    }

    // ---- where the ring lies ----

    [TestMethod]
    public void TheRing_LiesAheadOfTheTroll_AndToItsRight()
    {
        // Facing +Y: ahead is +Y, the right is +X.
        Assert.IsTrue(_sut.TryRingCentre(10f, 20f, 0f, 1f, forward: 1.4f, side: 0.2f, out float x, out float y));
        Assert.AreEqual(10.2f, x, 0.0001f);
        Assert.AreEqual(21.4f, y, 0.0001f);

        // Facing +X: ahead is +X, the right is -Y. A negative side is the left.
        Assert.IsTrue(_sut.TryRingCentre(0f, 0f, 5f, 0f, forward: 1.1f, side: -0.2f, out x, out y));
        Assert.AreEqual(1.1f, x, 0.0001f);
        Assert.AreEqual(0.2f, y, 0.0001f);
    }

    [DataTestMethod]
    [DataRow(0f, 0f, DisplayName = "no facing")]
    [DataRow(float.NaN, 1f)]
    [DataRow(float.PositiveInfinity, 0f)]
    public void AnUnusableFacing_GivesNoRing(float lookX, float lookY)
    {
        Assert.IsFalse(_sut.TryRingCentre(1f, 1f, lookX, lookY, 1f, 0f, out _, out _));
    }

    // ---- whom the ring strikes ----

    [TestMethod]
    public void TheRing_StrikesEveryoneInside_NearestFirst()
    {
        var picked = _sut.RingVictims(new List<float> { 2.9f, 0.5f, 3.1f, 1.5f }, radius: 3f, maxTargets: 0);

        CollectionAssert.AreEqual(new[] { 1, 3, 0 }, picked);
    }

    [TestMethod]
    public void ACap_KeepsTheNearest_AndATieGoesToTheEarlierOne()
    {
        var picked = _sut.RingVictims(new List<float> { 2f, 1f, 1f, 0.5f }, radius: 3f, maxTargets: 2);

        CollectionAssert.AreEqual(new[] { 3, 1 }, picked);
    }

    [TestMethod]
    public void BadDistancesAndABadRadius_StrikeNobody()
    {
        CollectionAssert.AreEqual(new int[0], _sut.RingVictims(new List<float> { float.NaN, -1f, float.PositiveInfinity }, 3f, 0));
        CollectionAssert.AreEqual(new int[0], _sut.RingVictims(new List<float> { 1f }, float.NaN, 0));
        CollectionAssert.AreEqual(new int[0], _sut.RingVictims(new List<float> { 1f }, 0f, 0));
    }

    [DataTestMethod]
    [DataRow(0f, 1f)]
    [DataRow(6f, 0.75f)]
    [DataRow(12f, 0.5f)]
    [DataRow(12.1f, 0f)]
    [DataRow(-1f, 0f)]
    [DataRow(float.NaN, 0f)]
    public void TheRoarsFear_FallsToHalfAtTheEdge_AndToNothingBeyond(float distance, float expected)
    {
        Assert.AreEqual(expected, _sut.RoarFalloff(distance), 0.0001f);
    }

    // ---- the AI ----

    private static bool[] Ready(bool roar = true, bool overhead = true, bool left = true, bool right = true)
        => new[] { roar, overhead, left, right };

    [TestMethod]
    public void TheAi_RoarsAtACrowd()
    {
        Assert.AreEqual(TrollSkillKind.Roar, _sut.ChooseForAi(Ready(), new[] { 0, 9, 9, 9 }, enemiesNear: 5, roll: 0.5f));
    }

    [TestMethod]
    public void TheAi_SlamsWhenARingHoldsEnoughEnemies_AndDrawsAmongThoseThatDo()
    {
        Assert.IsNull(_sut.ChooseForAi(Ready(), new[] { 0, 1, 1, 1 }, enemiesNear: 4, roll: 0.5f), "one enemy is the weapon's work");
        Assert.AreEqual(TrollSkillKind.SlamLeft, _sut.ChooseForAi(Ready(), new[] { 0, 1, 2, 1 }, 4, 0.99f));
        Assert.AreEqual(TrollSkillKind.SlamOverhead, _sut.ChooseForAi(Ready(), new[] { 0, 2, 2, 2 }, 4, 0f));
        Assert.AreEqual(TrollSkillKind.SlamRight, _sut.ChooseForAi(Ready(), new[] { 0, 2, 2, 2 }, 4, 0.99f));
        Assert.AreEqual(TrollSkillKind.SlamRight, _sut.ChooseForAi(Ready(), new[] { 0, 2, 2, 2 }, 4, 7f), "a roll above 1 reads as the last");
        Assert.AreEqual(TrollSkillKind.SlamOverhead, _sut.ChooseForAi(Ready(), new[] { 0, 2, 2, 2 }, 4, float.NaN));
    }

    [TestMethod]
    public void TheAi_NeverPicksASkillThatIsNotReady()
    {
        Assert.AreEqual(TrollSkillKind.SlamRight, _sut.ChooseForAi(Ready(roar: false, overhead: false, left: false), new[] { 0, 5, 5, 5 }, 9, 0f));
        Assert.IsNull(_sut.ChooseForAi(Ready(false, false, false, false), new[] { 0, 5, 5, 5 }, 9, 0f));
    }

    [TestMethod]
    public void TheAi_IsOffWithItsSwitch_AndWithTheSkills()
    {
        _settings.SkillsEnabled.Returns(false);
        Assert.IsNull(_sut.ChooseForAi(Ready(), new[] { 0, 5, 5, 5 }, 9, 0f));
        Assert.IsFalse(_sut.AiDecisionDue(new TrollSkillState(), 10f));
        _settings.SkillsEnabled.Returns(true);

        _config.Ai.Enabled = false;
        Rebuild();
        Assert.IsNull(_sut.ChooseForAi(Ready(), new[] { 0, 5, 5, 5 }, 9, 0f));
    }

    [TestMethod]
    public void TheAi_WeighsATrollEveryHalfSecond()
    {
        var state = new TrollSkillState();

        Assert.IsTrue(_sut.AiDecisionDue(state, 10f));
        Assert.IsFalse(_sut.AiDecisionDue(state, 10.4f));
        Assert.IsTrue(_sut.AiDecisionDue(state, 10.5f));
        Assert.IsFalse(_sut.AiDecisionDue(state, float.NaN));
    }
}
