using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.SeatOfSeeing.Trial;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Features.SeatOfSeeing;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// The roles_show step against the stand-in: full phase sequence, pictures, hero healing, failure reasons, mission-tick write discipline, and the hand-back of the hero after a step that ended early.
/// </summary>
[TestClass]
public class CommandTrialShowStepsTests
{
    private const float Frame = 1f / 30f;
    private const string Step = "roles_show";

    private CommandTrialWorld _world = null!;
    private ListLogger _log = null!;
    private List<string> _finished = null!;
    private float _frame = Frame;
    private CommandTrialScript? _lastScript;

    [TestInitialize]
    public void Setup()
    {
        _world = new CommandTrialWorld { RolesArmy = 270, EnemiesLostPerSecond = 0.004f };
        _log = new ListLogger();
        _finished = new List<string>();
    }

    private void Run(params string[] steps)
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose(string.Join(",", steps), out var chosen, out var error), error);
        var script = new CommandTrialScript(_world, chosen, _log, _finished.Add);
        _lastScript = script;
        _world.Run(script, 400f, _frame);
        Assert.IsTrue(script.IsDone, "the run ended");
    }

    private string Line(string step = Step) =>
        _log.Lines.Single(l => l.StartsWith("[SeatTrial] step=" + step + " ", StringComparison.Ordinal));

    private static string Fact(string line, string key)
    {
        var match = Regex.Match(line, @"\b" + key + @"=(\S+)");
        Assert.IsTrue(match.Success, key + " is not in: " + line);
        return match.Groups[1].Value;
    }

    private static float Number(string line, string key) => float.Parse(Fact(line, key), CultureInfo.InvariantCulture);

    // ---- passing run ----

    [TestMethod]
    public void AWorkingRun_PassesWithAllSixPictures_CleanRestore_AndNoWritesOutsideMissionTick()
    {
        Run(Step);

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        Assert.IsFalse(line.Contains("why="), line);
        Assert.AreEqual("2", Fact(line, "effects_max"));
        Assert.AreEqual("bleed+sunder", Fact(line, "kinds"));
        Assert.IsTrue(Number(line, "bar_seconds") > 20f, line);
        Assert.AreEqual(20f, Number(line, "plate_seconds"), 0.3f, line);
        Assert.AreEqual("0.0", Fact(line, "target_effect_seconds"), "the man in focus held nothing");
        Assert.AreEqual("0.0", Fact(line, "target_drain_seconds"));
        Assert.AreEqual("2", Fact(line, "panel"));
        Assert.AreEqual("6", Fact(line, "pictures"));
        Assert.IsTrue(int.Parse(Fact(line, "healed"), CultureInfo.InvariantCulture) > 0, line);
        StringAssert.Matches(line, new Regex(@"allies=\d+/\d+ enemies=\d+/\d+$"));

        CollectionAssert.AreEqual(
            new[]
            {
                "hud_roles_show_orders_1.bmp",
                "hud_roles_show_fight.bmp",
                "hud_roles_show_look_1.bmp",
                "hud_roles_show_look_2.bmp",
                "hud_roles_show_look_3.bmp",
                "hud_roles_show_orders_2.bmp",
            },
            _world.Screenshots.ToArray());
        CollectionAssert.AreEqual(new[] { "AI", "Player", "AI", "Player" }, _world.ShowControllerLog.ToArray());
        Assert.AreEqual(1, _world.ChargeOrders);
        Assert.IsTrue(_world.ShowEnsureFormationCalls >= 1);
        Assert.IsFalse(_world.ShowHeroOnAi, "hero restored to Player");
        Assert.IsTrue(_world.ShowFightLooks > 100 && _world.ShowFriendLooks > 100, "the camera turns in the fights and in the look");
        Assert.IsFalse(_world.PanelOpen, "panel closed");
        Assert.AreEqual(0, _world.WritesOutsideTheMissionTick.Count, string.Join(", ", _world.WritesOutsideTheMissionTick));
        Assert.AreEqual(0, _world.ShowReadsOutsideTheMissionTick);
        CollectionAssert.AreEqual(new[] { "final" }, _finished);
    }

    [TestMethod]
    public void TheManInFocus_HisLastingEffectsAndHisDrain_CountOnlyWhileThePlateStands()
    {
        _world.ShowFocusedHoldsByTime = _ => (true, true);
        Run(Step);

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        Assert.AreEqual(Number(line, "plate_seconds"), Number(line, "target_effect_seconds"), 0.05f, line);
        Assert.AreEqual(Number(line, "plate_seconds"), Number(line, "target_drain_seconds"), 0.05f, line);
        Assert.AreEqual(0, _world.ShowReadsOutsideTheMissionTick);
    }

    [TestMethod]
    public void TheManInFocus_ALastingEffectHeld_ADrainThatFlickersEachFrame_CountsOnlyTheLastingEffect()
    {
        var calls = 0;
        _world.ShowFocusedHoldsByTime = _ => (true, calls++ % 2 == 0);
        Run(Step);

        var line = Line();
        Assert.AreEqual(Number(line, "plate_seconds"), Number(line, "target_effect_seconds"), 0.05f, line);
        Assert.IsTrue(Number(line, "plate_seconds") > 1f, line);
        Assert.AreEqual("0.0", Fact(line, "target_drain_seconds"), line);
    }

    [TestMethod]
    public void TheManInFocus_OutsideTenMetres_CountsNothing_ThoughHeHoldsBoth()
    {
        _world.ShowFocusedHoldsByTime = _ => (true, true);
        _world.ShowFocusedDistance = 12f;
        Run(Step);

        var line = Line();
        Assert.AreEqual("0.0", Fact(line, "target_effect_seconds"), line);
        Assert.AreEqual("0.0", Fact(line, "target_drain_seconds"), line);
    }

    [TestMethod]
    public void HeroHealing_WritesEightyPercentOfLimit_WheneverHealthDropsUnderThirtyFivePercent()
    {
        Run(Step);

        Assert.IsTrue(_world.ShowHealCalls > 0);
        foreach (var written in _world.ShowHealValues)
            Assert.AreEqual(0.80f * _world.ShowHeroHealthLimit, written, 1e-4f);
        Assert.AreEqual(_world.ShowHealCalls.ToString(CultureInfo.InvariantCulture), Fact(Line(), "healed"));
    }

    [TestMethod]
    public void TheFightPicture_WaitsOneFullSecondOfHoldingTwoEffects_AndResetsIfOneDropsEarly()
    {
        _world.ShowEffectsByChargeSecond = since =>
        {
            if (since >= 4f && since < 4.5f)
                return new[] { HeldEffectKind.Bleed, HeldEffectKind.Sunder };
            if (since >= 10f)
                return new[] { HeldEffectKind.Bleed, HeldEffectKind.Sunder };
            return new[] { HeldEffectKind.Bleed };
        };

        Run(Step);

        var fightIndex = _world.Screenshots.IndexOf("hud_roles_show_fight.bmp");
        Assert.AreEqual(1, fightIndex);
        var chargeAt = _world.DeploymentFinishedAt!.Value + ShowTrialRules.DeploySeconds + ShowTrialRules.OrdersSeconds;
        var pictureSinceCharge = _world.ScreenshotTimes[fightIndex] - chargeAt;
        Assert.IsTrue(pictureSinceCharge >= 10.9f && pictureSinceCharge < 11.5f, "taken 1 s after the second effect returned at 10 s, not after the 0.5 s flicker: " + pictureSinceCharge);
    }

    // ---- each failure reason ----

    [TestMethod]
    public void WhenHeroDies_FailsWithWhyHeroDead_AndRestoresEverything()
    {
        _world.ShowKillHeroAtChargeSeconds = 5f;

        Run(Step);

        var line = Line();
        StringAssert.Contains(line, "result=FAIL", line);
        StringAssert.Contains(line, "why=hero-dead ", line);
        Assert.IsFalse(_world.PanelOpen);
        for (var i = 0; i < 3; i++)
            _world.MissionTick(_lastScript!, Frame);
        CollectionAssert.AreEqual(new[] { "AI", "Player" }, _world.ShowControllerLog.ToArray(), "the dead hero's step gives the controller back once");
        Assert.AreEqual(0, _world.WritesOutsideTheMissionTick.Count, string.Join(", ", _world.WritesOutsideTheMissionTick));
    }

    [TestMethod]
    public void WhenHeroNeverHoldsTwoEffects_RunsFightToNinetySeconds_AndFailsWithWhyEffects()
    {
        _world.ShowEffectsByChargeSecond = since => since >= 3f ? new[] { HeldEffectKind.Bleed } : Array.Empty<HeldEffectKind>();

        Run(Step);

        var line = Line();
        StringAssert.Contains(line, "result=FAIL", line);
        StringAssert.Contains(line, "why=effects ", line);
        Assert.AreEqual("1", Fact(line, "effects_max"));
        Assert.AreEqual("bleed", Fact(line, "kinds"));
        Assert.AreEqual("5", Fact(line, "pictures"), "no fight picture when two effects never held");
        CollectionAssert.DoesNotContain(_world.Screenshots, "hud_roles_show_fight.bmp");
        Assert.AreEqual(ShowTrialRules.FightMaxSeconds, _world.ShowControllerTimes[1] - _world.ShowControllerTimes[0], 0.2f, "the first fight lasts its whole time");
    }

    [TestMethod]
    public void WhenTwoEffectsFlashForHalfASecond_FailsWithWhyPictures()
    {
        _world.ShowEffectsByChargeSecond = since => since >= 4f && since < 4.5f ? new[] { HeldEffectKind.Bleed, HeldEffectKind.Sunder } : new[] { HeldEffectKind.Bleed };

        Run(Step);

        var line = Line();
        StringAssert.Contains(line, "result=FAIL", line);
        StringAssert.Contains(line, "why=pictures ", line);
        Assert.AreEqual("2", Fact(line, "effects_max"));
        Assert.AreEqual("5", Fact(line, "pictures"));
    }

    [TestMethod]
    public void WhenThePanelNeverCloses_OneOpeningIsNotCountedTwice()
    {
        _world.PanelStaysOpenOnClose = true;

        Run(Step);

        var line = Line();
        StringAssert.Contains(line, "why=panel ", line);
        Assert.AreEqual("1", Fact(line, "panel"));
    }

    [TestMethod]
    public void WhenOneArmyIsGone_FailsWithWhyBattleOver_AndOpensNoSecondPanel()
    {
        _world.EnemiesLostPerSecond = 0.1f;

        Run(Step);

        var line = Line();
        StringAssert.Contains(line, "why=battle-over ", line);
        Assert.AreEqual("1", Fact(line, "panel"));
        StringAssert.Contains(line, "enemies=0/270");
    }

    [TestMethod]
    public void WhenTheBattleEndsInTheLastFight_AfterEveryPicture_ItPasses()
    {
        _world.EnemiesLostPerSecond = 0.0145f;

        Run(Step);

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        StringAssert.Contains(line, "enemies=0/270");
    }

    [TestMethod]
    public void WhenTheEngineRefusesTheHandOver_FailsWithItsReason()
    {
        _world.ShowRefusal = "not-player";

        Run(Step);

        StringAssert.Contains(Line(), "reason=hero-refused why=not-player");
        Assert.AreEqual(0, _world.ShowControllerLog.Count, "nothing to give back");
    }

    [TestMethod]
    public void WhenFocusedManStaysOutsideTenMetres_FailsWithWhyPlate()
    {
        _world.ShowFocusedDistance = 12f;

        Run(Step);

        var line = Line();
        StringAssert.Contains(line, "result=FAIL", line);
        StringAssert.Contains(line, "why=plate ", line);
        Assert.AreEqual("0.0", Fact(line, "plate_seconds"));
    }

    [TestMethod]
    public void WhenPanelCannotOpen_FailsWithWhyPanel()
    {
        _world.PanelSiteMissing = true;

        Run(Step);

        var line = Line();
        StringAssert.Contains(line, "result=FAIL", line);
        StringAssert.Contains(line, "why=panel ", line);
        Assert.AreEqual("0", Fact(line, "panel"));
    }

    [TestMethod]
    public void WhenABattleSizeCutsTheArmies_FailsWithReasonSmallArmies()
    {
        _world.RolesArmy = 200;

        Run(Step);

        var line = Line();
        StringAssert.Contains(line, "result=FAIL", line);
        StringAssert.Contains(line, "reason=small-armies allies=200 enemies=200", line);
        Assert.AreEqual(0, _world.ChargeOrders);
    }

    // ---- a step that ends early gives the hero back in the next mission tick ----

    [TestMethod]
    public void AnExceptionMidFight_GivesTheHeroBackInTheNextMissionTick_Once()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose(Step, out var chosen, out var error), error);
        var script = new CommandTrialScript(_world, chosen, _log, _finished.Add);
        _world.ShowThrowInLook = true;
        _world.Run(script, 400f, Frame);
        Assert.IsTrue(script.IsDone);
        Assert.IsTrue(_world.ShowHeroOnAi, "the failing tick itself gives nothing back");

        for (var i = 0; i < 3; i++)
        {
            _world.ScreenTick(script, Frame);
            _world.MissionTick(script, Frame);
        }

        CollectionAssert.AreEqual(new[] { "AI", "Player" }, _world.ShowControllerLog.ToArray());
        Assert.AreEqual(0, _world.WritesOutsideTheMissionTick.Count, string.Join(", ", _world.WritesOutsideTheMissionTick));
        CollectionAssert.AreEqual(new[] { "script_failed" }, _finished);
    }

    [TestMethod]
    public void WhenTheReturnThrowsOnce_TheNextMissionTickTriesAgain_AndOneThatKeepsThrowingIsGivenUp()
    {
        foreach (var throws in new[] { 1, 5 })
        {
            _world = new CommandTrialWorld { RolesArmy = 270, EnemiesLostPerSecond = 0.004f };
            _finished.Clear();
            Assert.IsTrue(SeatTrialSteps.TryChoose(Step, out var chosen, out var error), error);
            var script = new CommandTrialScript(_world, chosen, _log, _finished.Add);
            _world.ShowThrowsInEndFight = throws;
            _world.Run(script, 400f, Frame);
            for (var i = 0; i < 6; i++)
                _world.MissionTick(script, Frame);

            Assert.AreEqual(throws == 1, !_world.ShowHeroOnAi, "throws=" + throws);
            Assert.AreEqual(Math.Max(0, throws - 2), _world.ShowThrowsInEndFight, "two tries and no more");
            CollectionAssert.AreEqual(new[] { "script_failed" }, _finished);
        }
    }

    [TestMethod]
    public void AnExceptionWithTheOrderPanelOpen_ClosesIt()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose(Step, out var chosen, out var error), error);
        var script = new CommandTrialScript(_world, chosen, _log, _finished.Add);
        _world.ThrowInScreenshot = true;
        _world.Run(script, 400f, Frame);

        Assert.IsTrue(script.IsDone);
        Assert.IsFalse(_world.PanelOpen);
        CollectionAssert.AreEqual(new[] { "script_failed" }, _finished);
    }

    [TestMethod]
    public void WhenNobodyIsInFocusAtAnyPicture_FailsWithWhyPlatePicture()
    {
        var lookAt = float.NaN;
        _world.ShowFocusedDistanceByTime = time =>
        {
            if (float.IsNaN(lookAt))
                lookAt = time;
            var since = time - lookAt;
            return since < 3f ? 5f : -1f;
        };

        Run(Step);

        var line = Line();
        StringAssert.Contains(line, "result=FAIL", line);
        StringAssert.Contains(line, "why=plate-picture ", line);
        StringAssert.Contains(line, "pictures=6 plate_pictures=0", line);
    }

    [TestMethod]
    public void ATimeoutMidFight_WritesNothingInTheScreenTick_AndGivesTheHeroBackInTheMissionTick()
    {
        var shortBudget = new[] { new SeatTrialStep(RolesTrialRows.Show, Array.Empty<string>(), 22f) };
        var script = new CommandTrialScript(_world, shortBudget, _log, _finished.Add);
        _world.Run(script, 60f, Frame);
        _world.MissionTick(script, Frame);

        Assert.IsTrue(script.IsDone);
        var line = Line();
        StringAssert.Contains(line, "result=FAIL", line);
        StringAssert.Contains(line, "reason=timeout waiting=mission-tick", line);
        CollectionAssert.AreEqual(new[] { "AI", "Player" }, _world.ShowControllerLog.ToArray());
        Assert.IsFalse(_world.PanelOpen, "panel closed");
        Assert.AreEqual(0, _world.WritesOutsideTheMissionTick.Count, string.Join(", ", _world.WritesOutsideTheMissionTick));
        CollectionAssert.AreEqual(new[] { "final" }, _finished);
    }

    [TestMethod]
    public void TheShowRow_HasAHandler()
    {
        CollectionAssert.Contains(CommandTrialScript.HandlerNames.ToList(), RolesTrialRows.Show);
    }
}
