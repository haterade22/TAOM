using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Tests.Infrastructure;

// The wiring of the AI part of slice 10 (#1652): the set-spears behaviour is boundary code (ADR-008), so these pin what it calls and in which order. The decision
// itself is SpearBraceRules and the states are SpearBraceMachine's, each with behaviour tests of its own.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SpearBraceWiringTests
{
    private const string BehaviorPath = "Main/Features/TroopRoles/Hooks/Behaviors/BehaviorSetSpears.cs";
    private const string ShelterPath = "Main/Features/TroopRoles/Hooks/Behaviors/BehaviorShelterInRing.cs";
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
        var shelter = body.IndexOf("if (query.IsRangedFormation && !_machine.Ring && HostOf(formation) != null)");
        Assert.IsTrue(gate >= 0 && horse > gate && wall > horse && count > wall && few > count && shelter > few && scan > shelter && screen > scan,
            "a formation with few spears pays the count once in five seconds, no scan and no walk for a ring round it; a braced wall of the Culture Doctrine braces by itself");
        StringAssert.Contains(body, "SpearBraceRules.CountIsStale(now, _countedAt)");
        StringAssert.Contains(body, "var screen = FindScreen(formation, out var friendsCharged);");
        StringAssert.Contains(body, "if (!screen && !_machine.Ring)", "a ring keeps its friends while the horse pull back");
        StringAssert.Contains(body, "SpearBraceRules.HoldsPost(_machine.Ring, _machine.Applied == SpearBraceMode.Screen || _machine.Applied == SpearBraceMode.Set, formation.CachedAveragePosition.Distance(_screenPoint))", "a line set at its post stays at its post: no flapping between line and square");
        StringAssert.Contains(body, "WallStances.Braced(charge || (friendsCharged && atPost), ref _lastChargeSignal)", "a charge at the friends sets the spears only at their post: run 20261129-204009 squared up far off");
        StringAssert.Contains(body, "_mode = SpearBraceRules.ModeOf(true, charged, screen);");
        StringAssert.Contains(body, "return SpearBraceRules.WeightOf(_mode);");
        Assert.IsFalse(Regex.IsMatch(body, @"\bnew\b|IoC\.|Settings|Log"), "the AI thread: no allocation, no container, no setting, no log");
        var sheltered = body.Substring(shelter, scan - shelter);
        StringAssert.Contains(sheltered, "return 0f;", "friends inside a ring never set spears of their own: they shelter");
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
        StringAssert.Contains(source, "Do(_machine.Enter(_mode, _ward != null));", "the machine says what a mode that has just begun needs");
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
        var spearsMissing = source.IndexOf("if (ai.GetBehavior<BehaviorSetSpears>() == null)");
        var spears = source.IndexOf("ai.AddAiBehavior(new BehaviorSetSpears(formations[i]));", spearsMissing);
        var shelterMissing = source.IndexOf("if (ai.GetBehavior<BehaviorShelterInRing>() == null)", spears);
        var shelter = source.IndexOf("ai.AddAiBehavior(new BehaviorShelterInRing(formations[i]));", shelterMissing);
        Assert.IsTrue(spearsMissing >= 0 && spears > spearsMissing && shelterMissing > spears && shelter > shelterMissing,
            "the spear behaviour first: with every weight at nothing the engine runs the first behaviour in the list, and the shelter's activation squares a formation up");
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

        TroopRoleChecks.Poison(log, "m1", new TroopRoleSnapshot { PoisonHits = 4, PoisonBlades = 2, EffectsStoodDown = true });

        log.Received(1).Fail(TroopRoleChecks.PoisonId, "m1", "reason=stood-down hits=4 blades=2");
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
        var start = source.IndexOf("private void Do(SpearBraceActs acts)");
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
    public void TheRing_IsOfferedInTheCircle_WithTheEnginesCounts_AndPlacedByItsFrontRank()
    {
        var source = Source(BehaviorPath);
        var start = source.IndexOf("private void OfferRing()");
        var body = source.Substring(start, source.IndexOf("private void Do(SpearBraceActs acts)", start) - start);

        var circle = body.IndexOf("Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderCircle);");
        var offer = body.IndexOf("Do(_machine.OfferRing(Formation.Arrangement.UnitCount, ward.CountOfUnits, ward.UnitDiameter, Formation.UnitDiameter, Formation.Interval, Formation.Distance));");
        Assert.IsTrue(circle >= 0 && offer > circle, "the Circle first: its own spacing sizes the ring; the spearmen are the arrangement's, as BehaviorDefensiveRing.cs:48 counts them");
        Assert.AreEqual(1, Regex.Matches(source, "ArrangementOrderCircle").Count);
        Assert.IsFalse(Regex.IsMatch(source, @"OfferRing\(Formation\.CountOfUnits|Keep\(Formation\.CountOfUnits"), "CountOfUnits adds the detached soldiers, who stand in no ring");

        StringAssert.Contains(source, "Formation.SetFormOrder(FormOrder.FormOrderCustom(_machine.RingRadius * 2f));", "a circle's circumference is pi times its custom width");
        StringAssert.Contains(source, "_ringFacing = _screenFacing;", "the facing is fixed when the ring forms: a circle that turns moves its centre");
        StringAssert.Contains(source, "_ringCentre = WallStances.Here(ward);");
        StringAssert.Contains(source, "front.SetVec2(_ringCentre.AsVec2 + _ringFacing * _machine.RingRadius);", "the order position of a circle is its front rank");
        StringAssert.Contains(source, "FacingOrder.FacingOrderLookAtDirection(_ringFacing);");
        StringAssert.Contains(source, "if (!_machine.Ring && HostOf(friend) is { } other && other != this)", "one ring round one body of friends");
        StringAssert.Contains(source, "(_machine.Ring && friend != _ward)", "a ring keeps the friends it was formed round");
        StringAssert.Contains(source, "host._machine.Ring && ReferenceEquals(host._ward, formation) && ReferenceEquals(other.AI.ActiveBehavior, host)", "the friends shelter only while their own guards run a ring round them");
        Assert.IsFalse(source.Contains("Environment"), "the trial switch is gone");
    }

    [TestMethod]
    public void TheBehaviour_DoesEveryActTheMachineCanAsk_EachUnderItsOwnFlag_InTheEnumsOrder()
    {
        var source = Source(BehaviorPath);
        var start = source.IndexOf("private void Do(SpearBraceActs acts)");
        var body = source.Substring(start, source.IndexOf("private static bool WallIsArmed(", start) - start);
        var does = new System.Collections.Generic.Dictionary<string, string>
        {
            ["Wide"] = "Formation.SetFormOrder(FormOrder.FormOrderWide);",
            ["DropRing"] = "_ringCentre = WorldPosition.Invalid;",
            ["ForgetGround"] = "_ground = WorldPosition.Invalid;",
            ["HoldGround"] = "_ground = WallStances.Here(Formation);",
            ["Square"] = "Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderSquare);",
            ["Line"] = "Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderLine);",
            ["CountBrace"] = "Telemetry.CountAiBrace();",
            ["CountScreen"] = "Telemetry.CountAiScreen();",
            ["TryRing"] = "OfferRing();",
            ["CountRing"] = "Telemetry.CountAiRing();",
            ["FixRing"] = "_ringCentre = WallStances.Here(ward);",
            ["SizeRing"] = "Formation.SetFormOrder(FormOrder.FormOrderCustom(_machine.RingRadius * 2f));",
        };
        var acts = System.Linq.Enumerable.ToList(System.Linq.Enumerable.Where(System.Enum.GetNames(typeof(TAOM.Features.TroopRoles.Domain.SpearBraceActs)), a => a != "None"));
        Assert.AreEqual(does.Count, acts.Count, "a new act needs its line here");

        var last = -1;
        for (var i = 0; i < acts.Count; i++)
        {
            var at = body.IndexOf("(acts & SpearBraceActs." + acts[i] + ") != 0");
            Assert.IsTrue(at > last, acts[i] + ": every act is done, in the order the enum declares (wide before a square or a line, the ring fixed before it is sized)");
            var next = i + 1 < acts.Count ? body.IndexOf("(acts & SpearBraceActs." + acts[i + 1] + ") != 0", at) : body.Length;
            Assert.IsTrue(next > at, acts[i] + ": the next act's test follows");
            StringAssert.Contains(body.Substring(at, next - at), does[acts[i]], acts[i] + " does its own work under its own flag");
            last = at;
        }

        var enter = source.IndexOf("Do(_machine.Enter(_mode, _ward != null));");
        var word = source.IndexOf("SetStatus(_machine.Status);", enter);
        Assert.IsTrue(enter >= 0 && word > enter && word - enter < 80, "the status word follows the machine after each change of mode");
        var offer = source.Substring(source.IndexOf("private void OfferRing()"), start - source.IndexOf("private void OfferRing()"));
        StringAssert.Contains(offer, "Do(SpearBraceActs.Line);", "no friends known: a line, and no circle");
    }

    [TestMethod]
    public void TheRing_IsKeptOnEachTick_BeforeTheMode()
    {
        var source = Source(BehaviorPath);
        var tick = source.IndexOf("protected override void OnActiveTick()");
        var keep = source.IndexOf("KeepRing();", tick);
        var apply = source.IndexOf("Apply();", tick);
        Assert.IsTrue(tick >= 0 && keep > tick && apply > keep);

        var start = source.IndexOf("private void KeepRing()");
        var body = source.Substring(start, source.IndexOf("private void OfferRing()", start) - start);
        StringAssert.Contains(body, "if (!_machine.Ring)", "no ring: no read of the arrangement");
        StringAssert.Contains(body, "_machine.Keep(Formation.Arrangement.UnitCount, ward.CountOfUnits, ward.UnitDiameter, Formation.UnitDiameter, Formation.Interval, Formation.Distance)");
        StringAssert.Contains(body, "_machine.Keep(Formation.Arrangement.UnitCount, 0, 0f, 0f, 0f, 0f)", "friends that are gone close no ring");
    }

    [TestMethod]
    public void TheBehaviour_StopsAndStartsThroughTheMachine_WithTheAisHoldOnTheFormation()
    {
        var source = Source(BehaviorPath);
        var start = source.IndexOf("protected override void Canceled()");
        var body = source.Substring(start, source.IndexOf("private void Apply()", start) - start);
        StringAssert.Contains(body, "Do(_machine.Stop(Formation.IsAIControlled));",
            "orders only for a formation the AI still holds (the engine cancels with no such test, BehaviorComponent.cs:117 tests it only on activation); the state always");
        StringAssert.Contains(body, "_ward = null;");
        StringAssert.Contains(body, "SetStatus(_machine.Status);", "a canceled behaviour shows no stale word");
        Assert.IsFalse(body.Contains("SetArrangementOrder") || body.Contains("SetFormOrder"), "the machine decides the orders of a cancel");

        start = source.IndexOf("protected override void Activate()");
        body = source.Substring(start, source.IndexOf("protected override void OnActiveTick()", start) - start);
        var begin = body.IndexOf("Do(_machine.Start());");
        var apply = body.IndexOf("Apply();");
        Assert.IsTrue(begin >= 0 && apply > begin, "a formation taken by the player and handed back may never have seen Canceled");
    }

    [TestMethod]
    public void TheShelter_WeighsOnlyForAiArchersOnFootInsideARing_AndStandsInATightBlockInItsMiddle()
    {
        var source = Source(ShelterPath);
        var start = source.IndexOf("protected override float Weigh()");
        var body = source.Substring(start, source.IndexOf("protected override void Plan()", start) - start);

        var gate = body.IndexOf("!runtime.Live || !formation.IsAIControlled || formation.CountOfUnits <= 0");
        var ranged = body.IndexOf("if (!query.IsRangedFormation || query.IsCavalryFormation || query.IsRangedCavalryFormation)");
        var host = body.IndexOf("var host = BehaviorSetSpears.HostOf(formation);");
        var none = body.IndexOf("if (host == null)", host);
        var own = body.IndexOf("if (own != null && own.RingStands)", none);
        var weight = body.IndexOf("return SpearBraceRules.ScreenWeight;", own);
        Assert.IsTrue(gate >= 0 && ranged > gate && host > ranged && none > host && own > none && weight > own,
            "the player's formations and horse archers never shelter; a formation that rings other friends keeps its ring; a screen's weight, so the all-out charge takes the archers along");
        Assert.IsFalse(Regex.IsMatch(body, @"\bnew\b|IoC\.|Settings|Log"), "the AI thread: no allocation, no container, no setting, no log");
        var forget = body.IndexOf("_host = null;");
        var keep = body.IndexOf("_host = host;");
        Assert.IsTrue(forget >= 0 && forget < gate && keep > own && keep < weight, "the ring to stand in is forgotten on each weighing and kept only with the weight");
        var ctor = source.Substring(source.IndexOf("public BehaviorShelterInRing(Formation formation)"), source.IndexOf("public override void ResetBehavior()") - source.IndexOf("public BehaviorShelterInRing(Formation formation)"));
        StringAssert.Contains(ctor, "WeightFactor = 1f;", "a factor of nothing would keep the behaviour out until a tactic reset it");
        StringAssert.Contains(source, "CurrentOrder = MovementOrder.MovementOrderMove(middle);", "the order that takes them into the ring");

        StringAssert.Contains(source, ": TaomBehaviorBase", "its own type: the engine keys the sergeant's text and the F6 line on the type name");
        StringAssert.Contains(source, "public override void ResetBehavior() => WeightFactor = 1f;", "every vanilla tactic zeroes the behaviours it does not name");
        StringAssert.Contains(source, "middle.SetVec2(host.RingCentre.AsVec2 + host.RingFacing * (half > 0f && half < 50f ? half : 0f));",
            "a square's order position is its front side (SquareFormation.cs:157): half its depth ahead puts its middle on the ring's centre");
        StringAssert.Contains(source, "var half = Formation.Depth * 0.5f;");
        StringAssert.Contains(source, "if (host == null || !host.RingCentre.IsValid)", "no ring to stand in: hold where they are");
        StringAssert.Contains(source, "FacingOrder.FacingOrderLookAtDirection(host.RingFacing);");

        start = source.IndexOf("protected override void Activate()");
        body = source.Substring(start, source.IndexOf("protected override void Canceled()", start) - start);
        StringAssert.Contains(body, "Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderSquare);", "the friends stand in a tight block");
        StringAssert.Contains(body, "Formation.SetFiringOrder(FiringOrder.FiringOrderFireAtWill);");
        StringAssert.Contains(body, "SetStatus(\"Sheltering\");");

        body = source.Substring(source.IndexOf("protected override void Canceled()"));
        var ai = body.IndexOf("if (Formation.IsAIControlled)");
        var line = body.IndexOf("Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderLine);", ai);
        var clear = body.IndexOf("_host = null;", line);
        var status = body.IndexOf("SetStatus(\"\");", clear);
        Assert.IsTrue(ai >= 0 && line > ai && clear > line && status > clear, "a line again only for a formation the AI still holds; the state and the status word always");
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
