using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Infrastructure;

// The duel step of the command trial (#1670) needs an engine mission for its host, its mission logic and its launcher, so these pin the wiring in source text.
// The decisions (whose side, the end, the winner, the line) are DuelTrialRulesTests' and DuelTallyTests'.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class DuelTrialWiringTests
{
    private const string HostPath = "Client/Features/TroopRoles/Trial/CommandTrialHost.Duel.cs";
    private const string LogicPath = "Client/Features/TroopRoles/Trial/DuelTallyLogic.cs";
    private const string LauncherPath = "Client/Features/SeatOfSeeing/Trial/CommandTrialLauncher.cs";

    private static int At(string text, string part)
    {
        var at = text.IndexOf(part, System.StringComparison.Ordinal);
        Assert.IsTrue(at >= 0, "missing: " + part);
        return at;
    }

    /// <summary>The text of one member: from its signature to the next public member.</summary>
    private static string Body(string text, string signature)
    {
        var start = At(text, signature);
        var next = text.IndexOf("    public ", start + signature.Length, System.StringComparison.Ordinal);
        return next < 0 ? text.Substring(start) : text.Substring(start, next - start);
    }

    [TestMethod]
    public void TheHost_ReadsTheCultureAndTheTally_FromTheGame()
    {
        var host = RepoPaths.ReadSource(HostPath, stripComments: true);

        StringAssert.Contains(Body(host, "public string DuelCulture("), "CharacterCulture.IdOf(");
        StringAssert.Contains(Body(host, "public DuelTallyReading ReadDuelTally()"), "_duelLogic?.Tally.Read()");
        StringAssert.Contains(Body(host, "public void DuelRestartTally()"), "_duelLogic?.Tally.Reset();");
    }

    [TestMethod]
    public void TheHost_HoldsEachFormationOfBothSides_OffAIControl_WithAStopOrder()
    {
        var host = RepoPaths.ReadSource(HostPath, stripComments: true);

        var hold = Body(host, "public void DuelHoldBoth()");
        StringAssert.Contains(hold, "NoteWrite(\"CommandTrialHost.DuelHoldBoth\");");
        StringAssert.Contains(hold, "OrderBoth(MovementOrder.MovementOrderStop);");
        StringAssert.Contains(Body(host, "public void DuelChargeBoth()"), "OrderBoth(MovementOrder.MovementOrderCharge);");
    }

    [TestMethod]
    public void TheHost_AddsTheTallyLogicOnce()
    {
        var host = RepoPaths.ReadSource(HostPath, stripComments: true);

        StringAssert.Contains(host, "if (_duelLogic != null)");
        StringAssert.Contains(host, "_duelLogic = new DuelTallyLogic(aOnPlayerSide);");
        StringAssert.Contains(host, "_mission.AddMissionBehavior(_duelLogic);");
    }

    [TestMethod]
    public void TheHost_TakesEachFormationOffAIControl_BeforeItsChargeOrder_OnBothSides()
    {
        var host = RepoPaths.ReadSource(HostPath, stripComments: true);

        Assert.IsTrue(At(host, "formation.SetControlledByAI(false);") < At(host, "formation.SetMovementOrder(order);"));
        StringAssert.Contains(host, "team != player && !team.IsEnemyOf(player)");
        StringAssert.Contains(host, "NoteWrite(\"CommandTrialHost.DuelChargeBoth\");");
    }

    [TestMethod]
    public void TheHost_LeavesTheHeroOutOfEveryCount_AndReadsOneTroopOnOneSide()
    {
        var host = RepoPaths.ReadSource(HostPath, stripComments: true);

        var read = Body(host, "public DuelSideReading ReadDuelSide(");
        StringAssert.Contains(read, "agent.IsMainAgent");
        StringAssert.Contains(read, "agent.Character?.StringId != troopId");
        StringAssert.Contains(read, "agent.Team.IsEnemyOf(team) != enemies");
    }

    [TestMethod]
    public void TheHost_MovesTheHeroOnlyToAPlaceInsideTheBoundaryOnTheNavmesh()
    {
        var host = RepoPaths.ReadSource(HostPath, stripComments: true);

        StringAssert.Contains(host, "DuelTrialRules.AsidePoints(");
        Assert.IsTrue(At(host, "_mission.IsPositionInsideBoundaries(") < At(host, "hero.TeleportToPosition("));
        Assert.IsTrue(At(host, "GetNavigationMeshForPosition(") < At(host, "hero.TeleportToPosition("));
        StringAssert.Contains(host, "NoteWrite(\"CommandTrialHost.DuelMoveHeroAside\");");
    }

    [TestMethod]
    public void TheLogic_ForwardsTheHitsTheRemovalsAndTheShots_CreditingAMountsBlowToItsRider()
    {
        var logic = RepoPaths.ReadSource(LogicPath, stripComments: true);

        StringAssert.Contains(logic, "class DuelTallyLogic : MissionLogic");
        StringAssert.Contains(logic, "Tally.NoteHit(PartyOf(RiderOf(affectorAgent)), PartyOf(RiderOf(affectedAgent)), affectedAgent?.IsMount == true, isBlocked, missile, damagedHp)");
        StringAssert.Contains(logic, "var missile = collisionData.IsMissile;");
        StringAssert.Contains(logic, "GuardedRemoval.Run(\"TroopRoles\", \"DuelTallyLogic.OnScoreHit\",");
        StringAssert.Contains(logic, "GuardedRemoval.Run(\"TroopRoles\", \"DuelTallyLogic.OnAgentRemoved\",");
        StringAssert.Contains(logic, "Tally.NoteRemoved(PartyOf(affectedAgent), PartyOf(RiderOf(affectorAgent)), DuelTally.LossOf(agentState));");
        StringAssert.Contains(logic, "Tally.NoteShot(PartyOf(shooterAgent));");
        StringAssert.Contains(logic, "agent != null && agent.IsMount ? agent.RiderAgent : agent");
        StringAssert.Contains(logic, "DuelTally.PartyOf(agent.IsMainAgent,");
    }

    [TestMethod]
    public void TheLauncher_FieldsTheDuelArmies_AndRefusesAnUnknownTroopWithAFailLine()
    {
        var launcher = RepoPaths.ReadSource(LauncherPath, stripComments: true);

        StringAssert.Contains(launcher, "SeatTrialRoster.Missing(");
        StringAssert.Contains(launcher, "_options.Steps, duel);");
        StringAssert.Contains(launcher, "SeatTrialRoster.PlayerFor(_options.Steps, duel)");
        StringAssert.Contains(launcher, "SeatTrialRoster.EnemyFor(_options.Steps, duel)");
        StringAssert.Contains(launcher, "DuelTrialRules.RefusedFacts(");
        StringAssert.Contains(launcher, "CultureOf(duel?.PlayerGroup.Id, objects) ??");
        StringAssert.Contains(launcher, "CultureOf(duel?.EnemyGroup.Id, objects) ??");
        StringAssert.Contains(launcher, "CharacterCulture.Of(objects.GetObject<BasicCharacterObject>(troopId))");
        Assert.IsTrue(At(launcher, "DuelTrialRules.RefusedFacts(") < At(launcher, "return \"start_refused\";"));
    }

    [TestMethod]
    public void TheScript_RegistersTheDuelHandler()
    {
        var script = RepoPaths.ReadSource("Client/Features/TroopRoles/Trial/CommandTrialScript.Roles.cs", stripComments: true);

        StringAssert.Contains(script, "into[RolesTrialRows.Duel] = s => s.RolesDuel();");
    }
}
