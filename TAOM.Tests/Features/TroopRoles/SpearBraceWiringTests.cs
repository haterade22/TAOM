using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Tests.Infrastructure;

// The wiring of the AI part of slice 10 (#1652): the set-spears behaviour is boundary code (ADR-008), so these pin what it calls and in which order. The decision
// itself is SpearBraceRules, with behaviour tests of its own.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SpearBraceWiringTests
{
    private const string BehaviorPath = "Main/Features/TroopRoles/Hooks/Behaviors/BehaviorSetSpears.cs";
    private const string InstallerPath = "Main/Features/TroopRoles/Hooks/Behaviors/SpearBraceInstaller.cs";
    private const string TickerPath = "Main/Features/TroopRoles/Hooks/TeamBattleTicker.cs";

    private static string Source(string path) => RepoPaths.ReadSource(path, stripComments: true);

    [TestMethod]
    public void TheBehaviour_KeepsItsOwnWeightFactor_ThroughATacticsReset()
    {
        var source = Source(BehaviorPath);

        StringAssert.Contains(source, "public override void ResetBehavior() => WeightFactor = 1f;", "every vanilla tactic zeroes the behaviours it does not name");
        StringAssert.Contains(source, ": TaomBehaviorBase", "never a vanilla behaviour: a tactic that sets BehaviorDefend's weight would find a subclass of it");
    }

    [TestMethod]
    public void Weigh_TestsTheGateAndThePlayersCommandFirst_ThenCountsTheSpears_ThenScansOnlyForASpearFormation()
    {
        var source = Source(BehaviorPath);
        var start = source.IndexOf("protected override float Weigh()");
        var body = source.Substring(start, source.IndexOf("protected override void Plan()", start) - start);

        var gate = body.IndexOf("!runtime.Live || !formation.IsAIControlled");
        var horse = body.IndexOf("query.IsCavalryFormation || query.IsRangedCavalryFormation");
        var wall = body.IndexOf("if (WallIsArmed(formation.AI))");
        var count = body.IndexOf("Count(runtime, now)");
        var few = body.IndexOf("if (!_spearFormation)");
        var scan = body.IndexOf("EnemyScan.Pick(");
        var screen = body.IndexOf("FindScreen(formation, out var friendsCharged)");
        var shelter = body.IndexOf("if (query.IsRangedFormation && !_ring && (_host = FindHost(formation)) != null)");
        Assert.IsTrue(gate >= 0 && horse > gate && shelter > horse && wall > shelter && count > wall && few > count && scan > few && screen > scan,
            "a formation with few spears pays the count once in five seconds and no scan; a braced wall of the Culture Doctrine braces by itself");
        StringAssert.Contains(body, "SpearBraceRules.CountIsStale(now, _countedAt)");
        StringAssert.Contains(body, "var screen = FindScreen(formation, out var friendsCharged);");
        StringAssert.Contains(body, "if (!screen && !_ring)", "a ring keeps its friends while the horse pull back");
        StringAssert.Contains(body, "SpearBraceRules.HoldsPost(_ring, _applied == SpearBraceMode.Screen || _applied == SpearBraceMode.Set, formation.CachedAveragePosition.Distance(_screenPoint))", "a line set at its post stays at its post: no flapping between line and square");
        StringAssert.Contains(body, "WallStances.Braced(charge || (friendsCharged && atPost), ref _lastChargeSignal)", "a charge at the friends sets the spears only at their post: run 20261129-204009 squared up far off");
        StringAssert.Contains(body, "_mode = SpearBraceRules.ModeOf(true, charged, screen);");
        StringAssert.Contains(body, "return SpearBraceRules.WeightOf(_mode);");
        Assert.IsFalse(Regex.IsMatch(body, @"\bnew\b|IoC\.|Settings|Log"), "the AI thread: no allocation, no container, no setting, no log");
    }

    [TestMethod]
    public void TheScreen_StandsInALineBetweenTheFriendsAndTheHorse_AndCountsOnce()
    {
        var source = Source(BehaviorPath);

        StringAssert.Contains(source, "SpearBraceRules.ShouldScreen(horseDistance, ours.Distance(friendPosition), screening)");
        StringAssert.Contains(source, "SpearBraceRules.TryScreenPoint(friendPosition.x, friendPosition.y, horsePosition.x, horsePosition.y, out var x, out var y)");
        StringAssert.Contains(source, "!friendQuery.IsRangedFormation || friendQuery.IsRangedCavalryFormation", "the friends are archers on foot");
        StringAssert.Contains(source, "CavalryThreat.IsSignificant(enemy.CountOfUnits, friendCount)", "a few riders are no reason to leave the line");
        StringAssert.Contains(source, "Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderLine);");
        StringAssert.Contains(source, "Telemetry.CountAiScreen();");
        StringAssert.Contains(source, "if (_mode == _applied || _mode == SpearBraceMode.None)", "the arrangement and the count are for a mode that has just begun");
    }

    [TestMethod]
    public void TheBehaviour_HoldsItsGroundWithAMoveOrder_InASquare()
    {
        var source = Source(BehaviorPath);

        StringAssert.Contains(source, "MovementOrder.MovementOrderMove(_ground.IsValid ? _ground : WallStances.Here(Formation))", "a stop order never forms a line: shape a formation with a move");
        StringAssert.Contains(source, "Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderSquare);");
        StringAssert.Contains(source, "Telemetry.CountAiBrace();");
        StringAssert.Contains(source, "Traits.SetSpear != null", "a spearman is a soldier with the set-spear trait: no function name in the code");
    }

    [TestMethod]
    public void TheInstaller_AddsTheBehaviourOnce_ToEveryFormation()
    {
        var source = Source(InstallerPath);

        StringAssert.Contains(source, "FormationsIncludingSpecialAndEmpty");
        StringAssert.Contains(source, "ai.GetBehavior<BehaviorSetSpears>() != null");
        StringAssert.Contains(source, "ai.AddAiBehavior(new BehaviorSetSpears(formations[i]));");
    }

    [TestMethod]
    public void TheTicker_HandsTheBehaviourOut_OnTheMainThread_WhenTheOptionIsOn()
    {
        var source = Source(TickerPath);

        StringAssert.Contains(source, "if (count != _teamsWithSpearBrace)");
        var option = source.IndexOf("if (_runtime.Settings.AiSpearBraceEnabled && !mission.IsSiegeBattle)");
        var ensure = source.IndexOf("SpearBraceInstaller.Ensure(teams);");
        Assert.IsTrue(option >= 0 && ensure > option, "the option is read here, on the main thread, never by a behaviour");
    }

    [TestMethod]
    public void TheSpearLine_PassesOnAnAiBraceAlone_AndPrintsTheCount()
    {
        var log = Substitute.For<IOutcomeLog>();

        TroopRoleChecks.Spear(log, "m1", new TroopRoleSnapshot { AiBraces = 3 });

        log.Received(1).Pass(TroopRoleChecks.SpearId, "m1", "set_blows=0 rear_rolls=0 rears=0 reach_thrusts=0 reach_asks=0 reach_knockbacks=0 nontip_blows=0 ai_braces=3 ai_screens=0");
    }

    [TestMethod]
    public void ThePoisonLine_FailsAfterAStandDown_WhateverItCounted()
    {
        var log = Substitute.For<IOutcomeLog>();

        TroopRoleChecks.Poison(log, "m1", new TroopRoleSnapshot { PoisonHits = 4, PoisonStoodDown = true });

        log.Received(1).Fail(TroopRoleChecks.PoisonId, "m1", "reason=stood-down hits=4");
        log.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
    }

    [TestMethod]
    public void TheRoleChargeKnockdown_DeclinesABlowThatDidNoDamage_BeforeAnyProfileRead()
    {
        var source = Source("Main/Features/TroopRoles/Hooks/TroopRoleHooks.cs");
        var start = source.IndexOf("public static bool? ChargeKnockdown(");
        var body = source.Substring(start, source.IndexOf("public static bool WardsMissile(", start) - start);

        var decline = body.IndexOf("blow.InflictedDamage <= 0");
        var profile = body.IndexOf("runtime.ProfileOf(");
        Assert.IsTrue(decline >= 0 && profile > decline, "5 of 137 asks in run 20261129-164947 carried no damage; such a hit knocks nobody down");
    }

    [TestMethod]
    public void TheBehaviour_KeepsOut_WhileABracedWallIsArmed_RunningOrNot()
    {
        var source = Source(BehaviorPath);

        StringAssert.Contains(source, "ai.GetBehavior<BehaviorBracedDefend>()");
        StringAssert.Contains(source, "defend != null && defend.WeightFactor > 0f");
        StringAssert.Contains(source, "advance != null && advance.WeightFactor > 0f", "a wall that is armed and not yet running must not be locked out");
        StringAssert.Contains(source, "ai.GetBehavior<BehaviorDefensiveRing>()", "the engine's own ring (TacticDefensiveRing, the Culture Doctrine's ArcherRing) rings its archers by itself");
        StringAssert.Contains(source, "ring != null && ring.WeightFactor > 0f");
    }

    [TestMethod]
    public void TheScreen_ForgetsTheGroundOfAnEarlierSquare()
    {
        var source = Source(BehaviorPath);
        var start = source.IndexOf("private void Apply()");
        var body = source.Substring(start, source.IndexOf("private static bool WallIsArmed(", start) - start);

        var line = body.IndexOf("ArrangementOrder.ArrangementOrderLine");
        var forget = body.IndexOf("_ground = WorldPosition.Invalid;");
        Assert.IsTrue(forget >= 0 && line > forget, "a screen that ends with no other behaviour must not march back to the old square");
    }

    [TestMethod]
    public void TheSpearLine_PassesOnAnAiScreenAlone()
    {
        var log = Substitute.For<IOutcomeLog>();

        TroopRoleChecks.Spear(log, "m1", new TroopRoleSnapshot { AiScreens = 2 });

        log.Received(1).Pass(TroopRoleChecks.SpearId, "m1", "set_blows=0 rear_rolls=0 rears=0 reach_thrusts=0 reach_asks=0 reach_knockbacks=0 nontip_blows=0 ai_braces=0 ai_screens=2");
    }

    [TestMethod]
    public void TheFormationReading_ReadsTheSquareFromTheArrangement()
    {
        var source = Source("Main/Features/TroopRoles/Hooks/TroopRoleHooks.cs");

        StringAssert.Contains(source, "arrangement == ArrangementOrder.ArrangementOrderEnum.Square || arrangement == ArrangementOrder.ArrangementOrderEnum.Circle");
        StringAssert.Contains(source, ": ReadingOf(formation.ArrangementOrder.OrderEnum, formation.CountOfUnits);", "the one place a formation is read: the attacker's, the victim's and the nerve path's");
    }

    [TestMethod]
    public void TheRing_FormsOnlyWhenTheSpearmenCanCloseIt_AndOnlyRangedFormationsShelter()
    {
        var source = Source(BehaviorPath);

        StringAssert.Contains(source, "if (ward != null && TryRing(ward))", "too few spearmen: a line in front");
        StringAssert.Contains(source, "SpearBraceRules.TryRingRadius(Formation.CountOfUnits, ward.CountOfUnits, ward.UnitDiameter, Formation.UnitDiameter, Formation.Interval, Formation.Distance, out var radius)");
        StringAssert.Contains(source, "Formation.SetFormOrder(FormOrder.FormOrderCustom(radius * 2f));", "a circle's circumference is pi times its custom width");
        var formed = source.IndexOf("_ring = true;");
        var counted = source.IndexOf("Telemetry.CountAiRing();", formed);
        Assert.IsTrue(formed >= 0 && counted > formed, "the roles_screen line says whether the screen was a ring (ai_rings) or a line");
        StringAssert.Contains(source, "_ringFacing = _screenFacing;", "the facing is fixed when the ring forms: a circle that turns moves its centre");
        StringAssert.Contains(source, "front.SetVec2(_ringCentre.AsVec2 + _ringFacing * _ringRadius);", "the order position of a circle is its front rank");
        StringAssert.Contains(source, "FacingOrder.FacingOrderLookAtDirection(_ringFacing);");
        StringAssert.Contains(source, "middle.SetVec2(_host._ringCentre.AsVec2 + _host._ringFacing * (half > 0f && half < 50f ? half : 0f));",
            "a square's order position is its front side (SquareFormation.cs:157): half its depth ahead puts its middle on the ring's centre");
        StringAssert.Contains(source, "var half = Formation.Depth * 0.5f;");
        StringAssert.Contains(source, "if (!_ring && FindHost(friend) is { } other && other != this)", "one ring round one body of friends");
        var apply = source.IndexOf("private void Apply()");
        var shelter = source.IndexOf("if (_mode == SpearBraceMode.Shelter)", apply);
        var block = source.IndexOf("Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderSquare);", shelter);
        var sheltering = source.IndexOf("SetStatus(\"Sheltering\");", shelter);
        Assert.IsTrue(apply >= 0 && shelter > apply && block > shelter && sheltering > block, "the friends stand in a tight block in the ring's middle");
        StringAssert.Contains(source, "(_ring && friend != _ward)", "a ring keeps the friends it was formed round");
        StringAssert.Contains(source, "host._ring && ReferenceEquals(host._ward, formation) && ReferenceEquals(other.AI.ActiveBehavior, host)", "the friends shelter only while their own guards run a ring round them");
        Assert.IsFalse(source.Contains("Environment"), "the trial switch is gone");
        Assert.AreEqual(1, Regex.Matches(source, "ArrangementOrderCircle").Count);
    }

    [TestMethod]
    public void TheRing_IsSizedAgainWhenACountChanges_AndEndsWhenItCannotClose()
    {
        var source = Source(BehaviorPath);
        var tick = source.IndexOf("protected override void OnActiveTick()");
        var keep = source.IndexOf("KeepRing();", tick);
        var apply = source.IndexOf("Apply();", tick);
        Assert.IsTrue(tick >= 0 && keep > tick && apply > keep);

        var start = source.IndexOf("private void KeepRing()");
        var body = source.Substring(start, source.IndexOf("private void SizeRing(", start) - start);
        StringAssert.Contains(body, "Formation.CountOfUnits == _ringSpears && ward.CountOfUnits == _ringFriends", "nothing to do while both counts stay");
        StringAssert.Contains(body, "SizeRing(radius, ward.CountOfUnits);");
        StringAssert.Contains(body, "Formation.SetFormOrder(FormOrder.FormOrderWide);");
        var set = body.IndexOf("if (_applied == SpearBraceMode.Set)");
        var square = body.IndexOf("Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderSquare);", set);
        var otherwise = body.IndexOf("else", square);
        var line = body.IndexOf("Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderLine);", otherwise);
        Assert.IsTrue(set >= 0 && square > set && otherwise > square && line > otherwise, "a charge still on: the square where they stand; else a line");
    }

    [TestMethod]
    public void TheBehaviour_GivesTheFormationsANormalArrangementBack_AndForgetsAStaleRing()
    {
        var source = Source(BehaviorPath);
        var start = source.IndexOf("protected override void Canceled()");
        var body = source.Substring(start, source.IndexOf("private void Apply()", start) - start);
        var gate = body.IndexOf("if (Formation.IsAIControlled)");
        var ring = body.IndexOf("if (_ring)", gate);
        var wide = body.IndexOf("Formation.SetFormOrder(FormOrder.FormOrderWide);", ring);
        var shelter = body.IndexOf("else if (_applied == SpearBraceMode.Shelter)", wide);
        var clear = body.IndexOf("_ring = false;", shelter);
        Assert.IsTrue(gate >= 0 && ring > gate && wide > ring && shelter > wide && clear > shelter,
            "orders only for a formation the AI still holds (the engine cancels with no such test, BehaviorComponent.cs:117 tests it only on activation); the state always");
        StringAssert.Contains(body, "_ringCentre = WorldPosition.Invalid;");
        Assert.AreEqual(2, Regex.Matches(body, @"SetArrangementOrder\(ArrangementOrder\.ArrangementOrderLine\)").Count);

        start = source.IndexOf("protected override void Activate()");
        body = source.Substring(start, source.IndexOf("protected override void OnActiveTick()", start) - start);
        var wideFirst = body.IndexOf("Formation.SetFormOrder(FormOrder.FormOrderWide);");
        var reset = body.IndexOf("_ring = false;");
        var centre = body.IndexOf("_ringCentre = WorldPosition.Invalid;");
        var apply = body.IndexOf("Apply();");
        Assert.IsTrue(wideFirst >= 0 && reset > wideFirst && centre > reset && apply > centre, "a formation taken by the player and handed back may never have seen Canceled");
        StringAssert.Contains(body, "_screenCounted = false;");
    }

    [TestMethod]
    public void TheScreen_IsCountedOnceInEachActivation_WhateverCameFirst()
    {
        var source = Source(BehaviorPath);

        var check = source.IndexOf("if (!_screenCounted)");
        var mark = source.IndexOf("_screenCounted = true;", check);
        var count = source.IndexOf("Telemetry.CountAiScreen();", check);
        Assert.IsTrue(check >= 0 && mark > check && count > mark);
        Assert.IsFalse(source.Contains("was == SpearBraceMode.None"), "a square before the screen hid the screen from the count");
    }

    [TestMethod]
    public void FindScreen_SaysWhenTheHorseChargeTheFriends()
    {
        var source = Source(BehaviorPath);

        StringAssert.Contains(source, "friendsCharged = horseCharging;");
        StringAssert.Contains(source, "if (CavalryThreat.IsOnUs(d) || (d <= SpearBraceRules.ThreatMetres && CavalryThreat.IsInbound(point, position, enemy.CachedCurrentVelocity)))",
            "every enemy horse formation counts: the nearest may ride away while another charges");
    }
}
