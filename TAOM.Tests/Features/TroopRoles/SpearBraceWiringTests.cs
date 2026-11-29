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
    public void Weigh_TestsTheGateAndThePlayersCommandFirst_ThenTheCharge_ThenCountsTheSpears()
    {
        var source = Source(BehaviorPath);
        var start = source.IndexOf("protected override float Weigh()");
        var body = source.Substring(start, source.IndexOf("protected override void Plan()", start) - start);

        var gate = body.IndexOf("!runtime.Live || !formation.IsAIControlled");
        var horse = body.IndexOf("query.IsCavalryFormation || query.IsRangedCavalryFormation");
        var wall = body.IndexOf("running is BehaviorBracedDefend || running is BehaviorBracedAdvance");
        Assert.IsTrue(wall > horse, "a braced wall of the Culture Doctrine braces by itself, and a wall on a choke never goes square");
        var scan = body.IndexOf("EnemyScan.Pick(");
        var held = body.IndexOf("WallStances.Braced(charge, ref _lastChargeSignal)");
        var count = body.IndexOf("Count(runtime, now)");
        Assert.IsTrue(gate >= 0 && horse > gate && scan > horse && held > scan && count > held, "the soldiers are counted only while a charge is on");
        StringAssert.Contains(body, "SpearBraceRules.CountIsStale(now, _countedAt)");
        StringAssert.Contains(body, "SpearBraceRules.Weight(true, true, true, _spearFormation, true)");
        Assert.IsFalse(Regex.IsMatch(body, @"\bnew\b|IoC\.|Settings|Log"), "the AI thread: no allocation, no container, no setting, no log");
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

        log.Received(1).Pass(TroopRoleChecks.SpearId, "m1", "set_blows=0 rear_rolls=0 rears=0 reach_thrusts=0 reach_asks=0 reach_knockbacks=0 nontip_blows=0 ai_braces=3");
    }

    [TestMethod]
    public void ThePoisonLine_FailsAfterAStandDown_WhateverItCounted()
    {
        var log = Substitute.For<IOutcomeLog>();

        TroopRoleChecks.Poison(log, "m1", new TroopRoleSnapshot { PoisonHits = 4, PoisonStoodDown = true });

        log.Received(1).Fail(TroopRoleChecks.PoisonId, "m1", "reason=stood-down hits=4");
        log.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
    }
}
