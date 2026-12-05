using System;
using System.Globalization;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// Pure rules of the roles_show step: constants, phase borders, picture borders, look-target hysteresis, direction, healing, effect formatting, verdict reasons, and the facts line.
/// </summary>
[TestClass]
public class ShowTrialRulesTests
{
    private static ShowSummary Passing(
        bool heroAlive = true,
        int effectsMax = 2,
        int seenKindsMask = (1 << (int)HeldEffectKind.Bleed) | (1 << (int)HeldEffectKind.Sunder),
        float barSeconds = 18.4f,
        float plateSeconds = 6.2f,
        int panel = 2,
        int pictures = 6,
        int platePictures = 3,
        float targetEffectSeconds = 4.1f,
        float targetDrainSeconds = 2.6f,
        int healed = 3,
        int alliesLeft = 180,
        int alliesStart = 221,
        int enemiesLeft = 95,
        int enemiesStart = 270,
        bool panelLeftOpen = false) => new()
        {
            HeroAlive = heroAlive,
            EffectsMax = effectsMax,
            SeenKindsMask = seenKindsMask,
            BarSeconds = barSeconds,
            PlateSeconds = plateSeconds,
            Panel = panel,
            PanelLeftOpen = panelLeftOpen,
            Pictures = pictures,
            PlatePictures = platePictures,
            TargetEffectSeconds = targetEffectSeconds,
            TargetDrainSeconds = targetDrainSeconds,
            Healed = healed,
            AlliesLeft = alliesLeft,
            AlliesStart = alliesStart,
            EnemiesLeft = enemiesLeft,
            EnemiesStart = enemiesStart,
        };

    // ---- constants and budget ----

    [TestMethod]
    public void TheConstants_AndPictures_MatchTheContract()
    {
        Assert.AreEqual(20f, ShowTrialRules.BattleWaitSeconds);
        Assert.AreEqual(4f, ShowTrialRules.DeploySeconds);
        Assert.AreEqual(8f, ShowTrialRules.OrdersSeconds);
        Assert.AreEqual(4f, ShowTrialRules.OrdersPictureSeconds);
        Assert.AreEqual(1f, ShowTrialRules.FightPictureDelaySeconds);
        Assert.AreEqual(25f, ShowTrialRules.FightAfterPictureSeconds);
        Assert.AreEqual(90f, ShowTrialRules.FightMaxSeconds);
        Assert.AreEqual(20f, ShowTrialRules.LookSeconds);
        Assert.AreEqual(9f, ShowTrialRules.LookNearMetres);
        Assert.AreEqual(10f, ShowTrialRules.LookKeepMetres);
        Assert.AreEqual(4f, ShowTrialRules.LookHoldSeconds);
        CollectionAssert.AreEqual(new[] { 5f, 11f, 17f }, new System.Collections.Generic.List<float>(ShowTrialRules.LookPictureSeconds));
        Assert.AreEqual(15f, ShowTrialRules.SecondFightSeconds);
        Assert.AreEqual(10f, ShowTrialRules.PlateMaxMetres);
        Assert.AreEqual(0.35f, ShowTrialRules.HealBelowShare);
        Assert.AreEqual(0.80f, ShowTrialRules.HealToShare);
        Assert.AreEqual(2, ShowTrialRules.MinEffectsMax);
        Assert.AreEqual(1f, ShowTrialRules.MinPlateSeconds);
        Assert.AreEqual(2, ShowTrialRules.RequiredPanels);

        Assert.AreEqual(6, ShowTrialRules.RequiredPictures);
        Assert.AreEqual(0.9f, ShowTrialRules.MinArmyShare);
        Assert.AreEqual(3f, ShowTrialRules.TurnShare);
        Assert.AreEqual(1.6f, ShowTrialRules.TurnMaxRadians);

        const float slowestPanelTime = 0.25f;
        var longestNormal = ShowTrialRules.BattleWaitSeconds + ShowTrialRules.DeploySeconds
            + 2f * ShowTrialRules.OrdersSeconds / slowestPanelTime
            + ShowTrialRules.FightMaxSeconds + ShowTrialRules.LookSeconds + ShowTrialRules.SecondFightSeconds;
        Assert.IsTrue(ShowTrialRules.BudgetSeconds >= longestNormal + 10f, "budget " + ShowTrialRules.BudgetSeconds + " for " + longestNormal);

        StringAssert.StartsWith(ShowTrialRules.OrdersPicture(1), "hud_");
        StringAssert.EndsWith(ShowTrialRules.OrdersPicture(1), ".bmp");
        StringAssert.StartsWith(ShowTrialRules.FightPicture, "hud_");
        StringAssert.EndsWith(ShowTrialRules.FightPicture, ".bmp");
        StringAssert.StartsWith(ShowTrialRules.LookPicture(1), "hud_");
        StringAssert.EndsWith(ShowTrialRules.LookPicture(1), ".bmp");
    }

    // ---- phases at their borders ----

    [TestMethod]
    public void PhaseFor_AdvancesAtExactBorders_AndOnNaN()
    {
        Assert.AreEqual(ShowPhase.Settle, ShowTrialRules.PhaseFor(ShowPhase.Settle, 3.99f));
        Assert.AreEqual(ShowPhase.OrdersFirst, ShowTrialRules.PhaseFor(ShowPhase.Settle, 4f));
        Assert.AreEqual(ShowPhase.OrdersFirst, ShowTrialRules.PhaseFor(ShowPhase.Settle, float.NaN));

        Assert.AreEqual(ShowPhase.OrdersFirst, ShowTrialRules.PhaseFor(ShowPhase.OrdersFirst, 7.99f));
        Assert.AreEqual(ShowPhase.FightFirst, ShowTrialRules.PhaseFor(ShowPhase.OrdersFirst, 8f));
        Assert.AreEqual(ShowPhase.FightFirst, ShowTrialRules.PhaseFor(ShowPhase.OrdersFirst, float.NaN));

        Assert.AreEqual(ShowPhase.FightFirst, ShowTrialRules.PhaseFor(ShowPhase.FightFirst, 89.99f, null));
        Assert.AreEqual(ShowPhase.Look, ShowTrialRules.PhaseFor(ShowPhase.FightFirst, 90f, null));
        Assert.AreEqual(ShowPhase.Look, ShowTrialRules.PhaseFor(ShowPhase.FightFirst, float.NaN, null));

        Assert.AreEqual(ShowPhase.FightFirst, ShowTrialRules.PhaseFor(ShowPhase.FightFirst, 34.99f, 10f));
        Assert.AreEqual(ShowPhase.Look, ShowTrialRules.PhaseFor(ShowPhase.FightFirst, 35f, 10f));

        Assert.AreEqual(ShowPhase.FightFirst, ShowTrialRules.PhaseFor(ShowPhase.FightFirst, 89.99f, 80f));
        Assert.AreEqual(ShowPhase.Look, ShowTrialRules.PhaseFor(ShowPhase.FightFirst, 90f, 80f), "capped at 90 s even when picture + 25 s exceeds it");

        Assert.AreEqual(ShowPhase.Look, ShowTrialRules.PhaseFor(ShowPhase.Look, 19.99f));
        Assert.AreEqual(ShowPhase.OrdersSecond, ShowTrialRules.PhaseFor(ShowPhase.Look, 20f));
        Assert.AreEqual(ShowPhase.OrdersSecond, ShowTrialRules.PhaseFor(ShowPhase.Look, float.NaN));

        Assert.AreEqual(ShowPhase.OrdersSecond, ShowTrialRules.PhaseFor(ShowPhase.OrdersSecond, 7.99f));
        Assert.AreEqual(ShowPhase.FightSecond, ShowTrialRules.PhaseFor(ShowPhase.OrdersSecond, 8f));

        Assert.AreEqual(ShowPhase.FightSecond, ShowTrialRules.PhaseFor(ShowPhase.FightSecond, 14.99f));
        Assert.AreEqual(ShowPhase.Done, ShowTrialRules.PhaseFor(ShowPhase.FightSecond, 15f));
        Assert.AreEqual(ShowPhase.Done, ShowTrialRules.PhaseFor(ShowPhase.Done, 0f));
    }

    [TestMethod]
    public void PictureTriggers_FireAtExactBorders_AndNeverRepeat()
    {
        Assert.IsFalse(ShowTrialRules.OrdersPictureDue(3.99f, taken: false));
        Assert.IsTrue(ShowTrialRules.OrdersPictureDue(4f, taken: false));
        Assert.IsFalse(ShowTrialRules.OrdersPictureDue(5f, taken: true));

        Assert.IsNull(ShowTrialRules.UpdatedTwoEffectsSince(null, 1, 10f));
        Assert.AreEqual(10f, ShowTrialRules.UpdatedTwoEffectsSince(null, 2, 10f));
        Assert.AreEqual(10f, ShowTrialRules.UpdatedTwoEffectsSince(10f, 3, 10.5f));
        Assert.IsNull(ShowTrialRules.UpdatedTwoEffectsSince(10f, 1, 10.5f));

        Assert.IsFalse(ShowTrialRules.FightPictureDue(false, 2, 10f, 10.99f));
        Assert.IsTrue(ShowTrialRules.FightPictureDue(false, 2, 10f, 11f));
        Assert.IsFalse(ShowTrialRules.FightPictureDue(false, 1, 10f, 12f), "must still hold two effects at the picture");
        Assert.IsFalse(ShowTrialRules.FightPictureDue(false, 2, null, 12f));
        Assert.IsFalse(ShowTrialRules.FightPictureDue(true, 2, 10f, 12f));

        Assert.IsFalse(ShowTrialRules.LookPictureDue(4.99f, 0, true));
        Assert.IsTrue(ShowTrialRules.LookPictureDue(5f, 0, true));
        Assert.IsFalse(ShowTrialRules.LookPictureDue(10.99f, 1, true));
        Assert.IsTrue(ShowTrialRules.LookPictureDue(11f, 1, true));
        Assert.IsFalse(ShowTrialRules.LookPictureDue(16.99f, 2, true));
        Assert.IsTrue(ShowTrialRules.LookPictureDue(17f, 2, true));
        Assert.IsFalse(ShowTrialRules.LookPictureDue(19f, 3, true));
        Assert.IsFalse(ShowTrialRules.LookPictureDue(7.4f, 0, false), "it waits for a man in focus");
        Assert.IsTrue(ShowTrialRules.LookPictureDue(7.5f, 0, false), "and no longer than 2.5 s");
        Assert.IsTrue(ShowTrialRules.LookPictureSeconds[2] + ShowTrialRules.LookPictureWaitSeconds < ShowTrialRules.LookSeconds, "the last one comes before the look ends");
    }

    [TestMethod]
    public void NeedsFootFormation_IsNoFormationOrASpecialOne()
    {
        Assert.IsTrue(ShowTrialRules.NeedsFootFormation(null, 8));
        Assert.IsFalse(ShowTrialRules.NeedsFootFormation(0, 8));
        Assert.IsFalse(ShowTrialRules.NeedsFootFormation(7, 8));
        Assert.IsTrue(ShowTrialRules.NeedsFootFormation(8, 8), "the General's own formation");
    }

    [TestMethod]
    public void LargestFootFormation_IsTheRegularOneWithTheMostMenOnFoot()
    {
        Assert.AreEqual(-1, ShowTrialRules.LargestFootFormation(Array.Empty<(int, int)>(), 8));
        Assert.AreEqual(-1, ShowTrialRules.LargestFootFormation(new[] { (0, 0), (1, 0) }, 8), "nobody on foot");
        Assert.AreEqual(1, ShowTrialRules.LargestFootFormation(new[] { (0, 20), (1, 50), (2, 30) }, 8));
        Assert.AreEqual(0, ShowTrialRules.LargestFootFormation(new[] { (0, 50), (1, 50) }, 8), "the first of equals");
        Assert.AreEqual(1, ShowTrialRules.LargestFootFormation(new[] { (8, 90), (5, 10) }, 8), "a special formation never counts");
    }

    [TestMethod]
    public void LoneFormation_IsTheLastEmptyRegularOne()
    {
        Assert.AreEqual(-1, ShowTrialRules.LoneFormation(Array.Empty<(int, int)>(), 8));
        Assert.AreEqual(-1, ShowTrialRules.LoneFormation(new[] { (0, 20), (1, 5) }, 8), "every regular formation holds men");
        Assert.AreEqual(3, ShowTrialRules.LoneFormation(new[] { (0, 20), (1, 0), (2, 5), (7, 0), (8, 0) }, 8), "the last empty one, never a special one");
        Assert.AreEqual(1, ShowTrialRules.LoneFormation(new[] { (0, 20), (1, 0), (2, 5) }, 8));
    }

    // ---- look target selection and hysteresis ----

    [TestMethod]
    public void ChooseLookTarget_PrefersNearestEnemyWithinNine_ThenNearestFriendWithinNine_ThenNearestEnemy()
    {
        var enemyAndCloserFriend = new[]
        {
            new ShowCandidate(IsEnemy: false, Distance: 2f),
            new ShowCandidate(IsEnemy: true, Distance: 9f),
            new ShowCandidate(IsEnemy: true, Distance: 5f),
        };
        Assert.AreEqual(2, ShowTrialRules.ChooseLookTarget(enemyAndCloserFriend, -1, float.NaN), "nearest enemy within 9 m beats friend within 9 m");

        var enemyJustPastNine = new[]
        {
            new ShowCandidate(IsEnemy: true, Distance: 9.1f),
            new ShowCandidate(IsEnemy: false, Distance: 9f),
            new ShowCandidate(IsEnemy: false, Distance: 6f),
        };
        Assert.AreEqual(2, ShowTrialRules.ChooseLookTarget(enemyJustPastNine, -1, float.NaN), "nearest friend within 9 m beats enemy outside 9 m");

        var bothOutsideNine = new[]
        {
            new ShowCandidate(IsEnemy: false, Distance: 9.1f),
            new ShowCandidate(IsEnemy: true, Distance: 25f),
            new ShowCandidate(IsEnemy: true, Distance: 14f),
        };
        Assert.AreEqual(2, ShowTrialRules.ChooseLookTarget(bothOutsideNine, -1, float.NaN), "fallback is nearest enemy at any distance");

        var onlyFarFriend = new[]
        {
            new ShowCandidate(IsEnemy: false, Distance: 9.1f),
        };
        Assert.AreEqual(-1, ShowTrialRules.ChooseLookTarget(onlyFarFriend, -1, float.NaN), "no enemy and no friend within 9 m yields none");
        Assert.AreEqual(-1, ShowTrialRules.ChooseLookTarget(System.Array.Empty<ShowCandidate>(), -1, float.NaN));
    }

    [TestMethod]
    public void ChooseLookTarget_KeepsCurrentTargetForFourSecondsWhileAliveAndWithinTenMetres()
    {
        var candidates = new[]
        {
            new ShowCandidate(IsEnemy: false, Distance: 10f),
            new ShowCandidate(IsEnemy: true, Distance: 2f),
        };
        Assert.AreEqual(0, ShowTrialRules.ChooseLookTarget(candidates, currentIndex: 0, keptSeconds: 3.99f), "kept while within 10 m and under 4 s");
        Assert.AreEqual(1, ShowTrialRules.ChooseLookTarget(candidates, currentIndex: 0, keptSeconds: 4f), "switches once kept 4 s");
        Assert.AreEqual(1, ShowTrialRules.ChooseLookTarget(candidates, currentIndex: -1, keptSeconds: 1f), "dead or missing target switches at once");

        var walkedTooFar = new[]
        {
            new ShowCandidate(IsEnemy: false, Distance: 10.1f),
            new ShowCandidate(IsEnemy: true, Distance: 2f),
        };
        Assert.AreEqual(1, ShowTrialRules.ChooseLookTarget(walkedTooFar, currentIndex: 0, keptSeconds: 1f), "switches when current leaves 10 m");
    }

    [TestMethod]
    public void ChooseLookTarget_IgnoresNonFiniteAndNegativeDistances()
    {
        var candidates = new[]
        {
            new ShowCandidate(IsEnemy: true, Distance: float.NaN),
            new ShowCandidate(IsEnemy: true, Distance: -1f),
            new ShowCandidate(IsEnemy: true, Distance: float.PositiveInfinity),
            new ShowCandidate(IsEnemy: false, Distance: 4f),
        };
        Assert.AreEqual(3, ShowTrialRules.ChooseLookTarget(candidates, -1, float.NaN));
    }

    // ---- direction, healing, plate, effects ----

    [TestMethod]
    public void TurnToward_ClosesTheGap_NeverFasterThanTheLimit_AndTakesTheShortWayRound()
    {
        var (yaw, pitch) = ShowTrialRules.TurnToward(0f, 0f, 0.1f, -0.1f, 0.1f);
        Assert.AreEqual(0.03f, yaw, 1e-5f, "a share of three a second of a small gap");
        Assert.AreEqual(-0.03f, pitch, 1e-5f);

        (yaw, pitch) = ShowTrialRules.TurnToward(0f, 0f, 3f, -1.2f, 0.1f);
        Assert.AreEqual(0.16f, yaw, 1e-5f, "a large gap turns at the limit of 1.6 a second");
        Assert.AreEqual(-0.16f, pitch, 1e-5f);

        (yaw, _) = ShowTrialRules.TurnToward(3.1f, 0f, -3.1f, 0f, 0.1f);
        Assert.IsTrue(yaw > 3.1f, "over the back, not all the way round: " + yaw);
        (yaw, _) = ShowTrialRules.TurnToward(40f, 0f, 0f, 0f, 10f);
        Assert.AreEqual(0f, Math.IEEERemainder(yaw, 2.0 * Math.PI), 1e-4, "a bearing that grew over many turns still ends on the wanted look");
    }

    [TestMethod]
    public void TurnToward_ReachesTheWantedLookInTwoAndAHalfSeconds_FromBehind()
    {
        var yaw = 0f;
        var pitch = 0f;
        for (var i = 0; i < 75; i++)
            (yaw, pitch) = ShowTrialRules.TurnToward(yaw, pitch, 3.1f, 0.2f, 1f / 30f);
        Assert.AreEqual(3.1f, yaw, 0.2f);
        Assert.AreEqual(0.2f, pitch, 0.01f);
    }

    [DataTestMethod]
    [DataRow(float.NaN, 0f, 1f, 1f, 0.1f)]
    [DataRow(0f, float.NaN, 1f, 1f, 0.1f)]
    [DataRow(0f, 0f, float.NaN, 1f, 0.1f)]
    [DataRow(0f, 0f, 1f, float.PositiveInfinity, 0.1f)]
    [DataRow(0f, 0f, 1f, 1f, float.NaN)]
    [DataRow(0f, 0f, 1f, 1f, 0f)]
    [DataRow(0f, 0f, 1f, 1f, -1f)]
    public void TurnToward_LeavesTheLook_WhenAValueIsNoNumberOrNoTimePassed(float yaw, float pitch, float wantedYaw, float wantedPitch, float dt)
    {
        Assert.AreEqual((yaw, pitch), ShowTrialRules.TurnToward(yaw, pitch, wantedYaw, wantedPitch, dt));
    }

    [TestMethod]
    public void HeldSeconds_CountsALookOnlyWhenTheLastOneHeldToo()
    {
        Assert.AreEqual(1.1f, ShowTrialRules.HeldSeconds(true, true, 1.1f));
        Assert.AreEqual(0f, ShowTrialRules.HeldSeconds(false, true, 1.1f), "the first look after a long frame");
        Assert.AreEqual(0f, ShowTrialRules.HeldSeconds(true, false, 1.1f));
    }

    [TestMethod]
    public void ArmiesStand_NeedsNineTenthsOfBothRosters()
    {
        Assert.IsTrue(ShowTrialRules.ArmiesStand(198, 243));
        Assert.IsFalse(ShowTrialRules.ArmiesStand(197, 270));
        Assert.IsFalse(ShowTrialRules.ArmiesStand(221, 242));
        Assert.IsFalse(ShowTrialRules.ArmiesStand(0, 0));
    }

    [TestMethod]
    public void ShouldHeal_TriggersStrictlyUnderThirtyFivePercent_AndHealsToEightyPercent()
    {
        Assert.IsTrue(ShowTrialRules.ShouldHeal(34.9f, 100f));
        Assert.IsFalse(ShowTrialRules.ShouldHeal(35f, 100f));
        Assert.IsFalse(ShowTrialRules.ShouldHeal(80f, 100f));
        Assert.IsFalse(ShowTrialRules.ShouldHeal(10f, 0f));
        Assert.IsFalse(ShowTrialRules.ShouldHeal(float.NaN, 100f));
        Assert.IsFalse(ShowTrialRules.ShouldHeal(10f, float.NaN));

        Assert.AreEqual(80f, ShowTrialRules.HealedHealth(100f), 1e-5f);
        Assert.AreEqual(96f, ShowTrialRules.HealedHealth(120f), 1e-5f);
        Assert.AreEqual(0f, ShowTrialRules.HealedHealth(0f));
    }

    [TestMethod]
    public void CountsForPlate_AcceptsZeroThroughTenMetresOnly()
    {
        Assert.IsTrue(ShowTrialRules.CountsForPlate(0f));
        Assert.IsTrue(ShowTrialRules.CountsForPlate(10f));
        Assert.IsFalse(ShowTrialRules.CountsForPlate(10.01f));
        Assert.IsFalse(ShowTrialRules.CountsForPlate(-0.1f));
        Assert.IsFalse(ShowTrialRules.CountsForPlate(float.NaN));
        Assert.IsFalse(ShowTrialRules.CountsForPlate(float.PositiveInfinity));
    }

    [TestMethod]
    public void EffectMask_CountsDistinctKinds_AndFormatsJoinedByPlusOrNone()
    {
        Assert.AreEqual("none", ShowTrialRules.FormatKinds(0));
        Assert.AreEqual(0, ShowTrialRules.CountKinds(0));

        var buffer = new[]
        {
            new HeldEffect(HeldEffectKind.Sunder, 20f, 5f),
            new HeldEffect(HeldEffectKind.Bleed, 3f, 4f),
            new HeldEffect(HeldEffectKind.Bleed, 3f, 4f),
        };
        var mask = ShowTrialRules.EffectMaskOf(buffer, 3);
        Assert.AreEqual(2, ShowTrialRules.CountKinds(mask));
        Assert.AreEqual("bleed+sunder", ShowTrialRules.FormatKinds(mask));

        var all = (1 << (int)HeldEffectKind.Bleed) | (1 << (int)HeldEffectKind.Poison) | (1 << (int)HeldEffectKind.Sunder) | (1 << (int)HeldEffectKind.Slow);
        Assert.AreEqual(4, ShowTrialRules.CountKinds(all));
        Assert.AreEqual("bleed+poison+sunder+slow", ShowTrialRules.FormatKinds(all));
    }

    // ---- verdict and facts line ----

    [TestMethod]
    public void FirstUnmet_PassesWhenAllRequirementsMet_AndFailsWithEachReason()
    {
        Assert.IsNull(ShowTrialRules.FirstUnmet(Passing()));
        Assert.IsTrue(ShowTrialRules.Passes(Passing()));

        Assert.IsNull(ShowTrialRules.FirstUnmet(Passing(effectsMax: 2, plateSeconds: 1f, panel: 2)), "exact borders pass");

        Assert.AreEqual("hero-dead", ShowTrialRules.FirstUnmet(Passing(heroAlive: false)));
        Assert.AreEqual("hero-dead", ShowTrialRules.FirstUnmet(Passing(heroAlive: false, effectsMax: 0, plateSeconds: 0f, panel: 0)), "hero-dead comes first");

        Assert.AreEqual("effects", ShowTrialRules.FirstUnmet(Passing(effectsMax: 1)));
        Assert.AreEqual("effects", ShowTrialRules.FirstUnmet(Passing(effectsMax: 0, plateSeconds: 0f, panel: 0)));

        Assert.AreEqual("plate", ShowTrialRules.FirstUnmet(Passing(plateSeconds: 0.99f)));
        Assert.AreEqual("plate", ShowTrialRules.FirstUnmet(Passing(plateSeconds: float.NaN)));
        Assert.AreEqual("plate", ShowTrialRules.FirstUnmet(Passing(plateSeconds: float.PositiveInfinity)));

        Assert.AreEqual("panel", ShowTrialRules.FirstUnmet(Passing(panel: 1)));
        Assert.AreEqual("panel", ShowTrialRules.FirstUnmet(Passing(panel: 0)));
        Assert.AreEqual("panel", ShowTrialRules.FirstUnmet(Passing(panel: 3)));
        Assert.AreEqual("panel", ShowTrialRules.FirstUnmet(Passing(panelLeftOpen: true)), "a panel that stayed open at the end");

        Assert.AreEqual("pictures", ShowTrialRules.FirstUnmet(Passing(pictures: 5)));
        Assert.AreEqual("battle-over", ShowTrialRules.FirstUnmet(Passing(enemiesLeft: 0, panel: 1, pictures: 5)), "a battle that ended early says so first");
        Assert.AreEqual("battle-over", ShowTrialRules.FirstUnmet(Passing(alliesLeft: 0, effectsMax: 1)));
        Assert.IsNull(ShowTrialRules.FirstUnmet(Passing(enemiesLeft: 0)), "it ended after the last picture");
        Assert.AreEqual("hero-dead", ShowTrialRules.FirstUnmet(Passing(heroAlive: false, alliesLeft: 0)));
    }

    [TestMethod]
    public void Facts_FormatsEveryKeyInContractOrder_WithAndWithoutWhy()
    {
        var passFacts = ShowTrialRules.Facts(Passing());
        Assert.AreEqual(
            "effects_max=2 kinds=bleed+sunder bar_seconds=18.4 plate_seconds=6.2 panel=2 pictures=6 plate_pictures=3 target_effect_seconds=4.1 target_drain_seconds=2.6 healed=3 allies=180/221 enemies=95/270",
            passFacts);
        Assert.IsFalse(passFacts.Contains("why="));

        var deadFacts = ShowTrialRules.Facts(Passing(heroAlive: false, effectsMax: 1, seenKindsMask: 1 << (int)HeldEffectKind.Bleed, barSeconds: 2f, plateSeconds: 0f, panel: 1, pictures: 1, healed: 1, alliesLeft: 200, enemiesLeft: 240));
        Assert.AreEqual(
            "why=hero-dead effects_max=1 kinds=bleed bar_seconds=2.0 plate_seconds=0.0 panel=1 pictures=1 plate_pictures=3 target_effect_seconds=4.1 target_drain_seconds=2.6 healed=1 allies=200/221 enemies=240/270",
            deadFacts);

        var emptyFacts = ShowTrialRules.Facts(Passing(effectsMax: 0, seenKindsMask: 0, barSeconds: float.NaN, plateSeconds: 0f, panel: 0));
        StringAssert.StartsWith(emptyFacts, "why=effects effects_max=0 kinds=none bar_seconds=nan plate_seconds=0.0 panel=0 ");
    }

    [TestMethod]
    public void Passes_DoesNotNeedTheTargetToHoldAnything()
    {
        Assert.IsNull(ShowTrialRules.FirstUnmet(Passing(targetEffectSeconds: 0f, targetDrainSeconds: 0f)), "what the man in focus holds is chance: the line reports it, the verdict does not ask it");
    }

    [TestMethod]
    public void Facts_UsesInvariantCulture()
    {
        var before = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
            var facts = ShowTrialRules.Facts(Passing(barSeconds: 12.3f, plateSeconds: 4.5f));
            StringAssert.Contains(facts, "bar_seconds=12.3");
            StringAssert.Contains(facts, "plate_seconds=4.5");
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = before;
        }
    }

    [TestMethod]
    public void DeltaSeconds_ClampsNegativeAndNonFiniteToZero()
    {
        Assert.AreEqual(0.5f, ShowTrialRules.DeltaSeconds(10f, 10.5f), 1e-5f);
        Assert.AreEqual(0f, ShowTrialRules.DeltaSeconds(10f, 10f));
        Assert.AreEqual(0f, ShowTrialRules.DeltaSeconds(10f, 9f));
        Assert.AreEqual(0f, ShowTrialRules.DeltaSeconds(float.NaN, 10f));
        Assert.AreEqual(0f, ShowTrialRules.DeltaSeconds(10f, float.PositiveInfinity));
    }
}
