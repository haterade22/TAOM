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
        var screen = body.IndexOf("FindScreen(formation)");
        Assert.IsTrue(gate >= 0 && horse > gate && wall > horse && count > wall && few > count && scan > few && screen > scan,
            "a formation with few spears pays the count once in five seconds and no scan; a braced wall of the Culture Doctrine braces by itself");
        StringAssert.Contains(body, "SpearBraceRules.CountIsStale(now, _countedAt)");
        StringAssert.Contains(body, "_mode = SpearBraceRules.ModeOf(true, charged, !charged && FindScreen(formation));", "no screen scan while a charge is on");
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

        StringAssert.Contains(source, "arrangement == ArrangementOrder.ArrangementOrderEnum.Square");
        StringAssert.Contains(source, ": ReadingOf(formation.ArrangementOrder.OrderEnum, formation.CountOfUnits);", "the one place a formation is read: the attacker's, the victim's and the nerve path's");
    }
}
