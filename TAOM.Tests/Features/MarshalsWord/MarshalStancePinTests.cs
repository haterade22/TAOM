using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.MarshalsWord;

/// <summary>
/// What the stance adapters must keep doing, pinned as source text because a test cannot build a mission to run them in. Each pin names the
/// engine line (v1.5.7) that makes the code necessary.
/// </summary>
[TestClass]
public class MarshalStancePinTests
{
    private const string OrderAdapter = "Main/Adapters/MarshalOrderAdapter.cs";
    private const string StanceAdapter = "Main/Adapters/MarshalStanceAdapter.cs";
    private const string Driver = "Main/Features/MarshalsWord/MarshalStanceDriver.cs";

    private static string Code(string path) => Regex.Replace(RepoPaths.ReadSource(path, stripComments: true), @"\s+", " ");

    [TestMethod]
    public void OnOrderIssued_ReadsTheMovePointFromTheFirstDelegateParameter_AfterTheClearingEvent()
    {
        // OrderController.cs:797 fires "FireOnOrderIssued(orderType, SelectedFormations, this, orderPosition)" for a Move and :1578, :1590 and :1599 fire
        // one Move per company of a line with its own WorldPosition (item4). A line ends with a MoveToLineSegment event for every selected company
        // (:1005), a clearing order: the stance therefore starts at the next pass, and the Move event is raised after the clearing one.
        var code = Code(OrderAdapter);

        StringAssert.Contains(code, "var moved = orderType == OrderType.Move && stance != StanceKind.None ? MoveGiven : null;");
        StringAssert.Contains(code, "direct?.Invoke(companies); advance?.Invoke(companies); if (moved != null && delegateParams.Length > 0 && delegateParams[0] is WorldPosition point)");
    }

    [TestMethod]
    public void Charge_IsSetOrderWithFormation_BecauseItSetsTheMovementOrderAndTheTarget()
    {
        // OrderController.cs:815-816: SetMovementOrder(MovementOrder.MovementOrderCharge) then SetTargetFormation(orderFormation). Formation.cs:734 ends
        // SetMovementOrder with SetTargetFormation(null), so a target set before the order would be lost; this call sets it after.
        var code = Code(StanceAdapter);

        StringAssert.Contains(code, "master.SetOrderWithFormation(OrderType.Charge, target)");
    }

    [TestMethod]
    public void MoveTo_IsSetOrderWithPositionMove_BecauseThatIsTheOneCallThatLeavesTheFacingAlone()
    {
        // OrderController.cs:771 applies MovementOrderMove(orderPosition) to each selected company and touches no facing order (the LookAtDirection case
        // is the other branch of the same switch), so a company that walks back to its point keeps the facing it was given.
        var code = Code(StanceAdapter);

        StringAssert.Contains(code, "master.SetOrderWithPosition(OrderType.Move, position)");
    }

    [TestMethod]
    public void Give_SelectsOnlyWhatTheMasterCanSelect_AndAlwaysClearsTheSelection()
    {
        var code = Code(StanceAdapter);

        StringAssert.Contains(code, "!master.IsFormationSelectable(formation)) return false; try { master.SelectFormation(formation);");
        StringAssert.Contains(code, "} finally { master.ClearSelectedFormations(); }");
    }

    [TestMethod]
    public void ReadCompany_TakesHorseArchersForRanged_BecauseIsRangedFormationIsFalseForThem()
    {
        // FormationQuerySystem.cs:443 and :445: IsRangedFormation compares RangedUnitRatio, and a company of mounted archers counts in RangedCavalryUnitRatio
        // and is IsRangedCavalryFormation.
        var code = Code(StanceAdapter);

        StringAssert.Contains(code, "query.IsRangedFormation || query.IsRangedCavalryFormation ? StanceClass.Ranged : query.IsCavalryFormation ? StanceClass.Riders : StanceClass.Foot");
    }

    [TestMethod]
    public void ReadEnemies_WalksFormationsOfEnemyTeams_AndNoAgent()
    {
        var code = Code(StanceAdapter);

        StringAssert.Contains(code, "team == player || !team.IsEnemyOf(player)");
        StringAssert.Contains(code, "foreach (var formation in team.FormationsIncludingSpecialAndEmpty)");
        Assert.IsFalse(code.Contains("GetNearby"), "a nearby-agent query past 15 m scans every agent");
        Assert.IsFalse(code.Contains("Agent"), "a stance holds no agent");
    }

    [TestMethod]
    public void TheDriverIssuesOnlyThroughTheStanceAdapter_AndSoOnTheMasterController()
    {
        // Team.cs:102 MasterOrderController is not the player's controller (:104), so the order adapter's OnOrderIssued listener never sees these orders and a
        // stance's own order does not end it.
        var code = Code(Driver);

        StringAssert.Contains(code, "_field.Charge(company, step.Target)");
        StringAssert.Contains(code, "_field.MoveTo(company, step.X, step.Y, step.Z)");
        Assert.IsFalse(code.Contains("PlayerController"));
    }
}
