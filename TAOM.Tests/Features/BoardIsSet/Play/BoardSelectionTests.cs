using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;
using TAOM.Features.BoardIsSet.Play;
using TAOM.Features.MissionPerf;
using TAOM.Tests.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Play;

/// <summary>Player selection and click-to-order flow over a real BoardSession and BoardMatch.</summary>
[TestClass]
public class BoardSelectionTests
{
    [TestMethod]
    public void Click_FriendlySquad_ChoosesComputesReachAndDropsOnSecondClick()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4), BoardTestData.Stats() with { Move = 4 });
        var doneWest = BoardTestData.Piece(2, BoardSide.West, new Hex(1, 2));
        var east = BoardTestData.Piece(3, BoardSide.East, new Hex(6, 4));
        var match = BoardTestData.Match(new[] { west, doneWest, east });
        BoardTestData.MustApply(match, BoardCommand.Guard(BoardSide.West, doneWest.Id));
        var (session, selection, _) = OpenSelection(match, BoardPhase.Playing);

        selection.Click(west.Hex);
        Assert.AreSame(west, selection.Squad);
        Assert.IsNotNull(selection.Moves);
        Assert.IsTrue(selection.Targets.ContainsKey(east.Id));

        selection.Click(west.Hex);
        Assert.IsNull(selection.Squad);
        Assert.IsNull(selection.Moves);
        Assert.AreEqual(0, selection.Targets.Count);

        selection.Click(doneWest.Hex);
        Assert.IsNull(selection.Squad);
        Assert.IsTrue(session.IsPlayersTurn);
    }

    [TestMethod]
    public void Click_ReachableEmptyHex_WalksSelectedSquad()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 4), BoardTestData.Stats() with { Move = 4 });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 4));
        var match = BoardTestData.Match(new[] { west, east });
        var (_, selection, orders) = OpenSelection(match, BoardPhase.Playing);

        selection.Click(west.Hex);
        selection.Click(new Hex(4, 4));

        Assert.AreEqual(new Hex(4, 4), west.Hex);
        Assert.AreEqual(1, orders.Count);
        Assert.AreEqual(BoardCommandKind.Move, orders[0].Kind);
    }

    /// <summary>The rules refuse a walk out of reach, and the match check counts each refused order as a fault, so a misclick sends nothing.</summary>
    [TestMethod]
    public void Click_EmptyHexOutOfReach_SendsNoOrder()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 4), BoardTestData.Stats() with { Move = 4 });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 4));
        var match = BoardTestData.Match(new[] { west, east });
        var refused = new List<BoardCommand>();
        var (_, selection, orders) = OpenSelection(match, BoardPhase.Playing, refused: refused);

        selection.Click(west.Hex);
        selection.Click(new Hex(12, 4));

        Assert.AreEqual(new Hex(2, 4), west.Hex);
        Assert.AreEqual(0, orders.Count);
        Assert.AreEqual(0, refused.Count, "an order the rules refuse must not be sent");
    }

    /// <summary>The guard key works on the chosen squad without a look at its turn; a second press after its turn is over sends nothing.</summary>
    [TestMethod]
    public void Guard_ASquadWhoseTurnIsOver_SendsNoOrder()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 4));
        var other = BoardTestData.Piece(3, BoardSide.West, new Hex(2, 6));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 4));
        var match = BoardTestData.Match(new[] { west, other, east });
        var refused = new List<BoardCommand>();
        var (_, selection, orders) = OpenSelection(match, BoardPhase.Playing, refused: refused);

        selection.Click(west.Hex);
        selection.Guard();
        selection.Guard();

        Assert.IsTrue(west.Done);
        Assert.AreEqual(1, orders.Count);
        Assert.AreEqual(0, refused.Count, "an order the rules refuse must not be sent");
    }

    [TestMethod]
    public void Click_AdjacentEnemy_AttacksFromStandingHexWithoutMoving()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 4));
        var match = BoardTestData.Match(new[] { west, east });
        var (_, selection, orders) = OpenSelection(match, BoardPhase.Playing);

        selection.Click(west.Hex);
        Assert.AreEqual(west.Hex, selection.Targets[east.Id]);

        selection.Click(east.Hex);

        Assert.AreEqual(new Hex(4, 4), west.Hex);
        Assert.IsTrue(west.Done);
        Assert.AreEqual(1, orders.Count);
        Assert.AreEqual(BoardCommandKind.Attack, orders[0].Kind);
    }

    [TestMethod]
    public void Click_EnemyInWalkAndStrikeRange_WalksFirstThenStrikesOnceSessionIsIdle()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4), BoardTestData.Stats() with { Move = 4 });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(6, 4));
        var match = BoardTestData.Match(new[] { west, east });
        var (session, selection, orders) = OpenSelection(match, BoardPhase.Playing, busyOnMove: true);

        selection.Click(west.Hex);
        Assert.AreEqual(new Hex(5, 4), selection.Targets[east.Id]);

        selection.Click(east.Hex);
        Assert.AreEqual(new Hex(5, 4), west.Hex);
        Assert.IsFalse(west.Done);
        Assert.AreEqual(1, orders.Count);
        Assert.AreEqual(BoardCommandKind.Move, orders[0].Kind);

        selection.Tick();
        Assert.IsFalse(west.Done);
        Assert.AreEqual(1, orders.Count);

        session.IsBusy = false;
        selection.Tick();
        Assert.IsTrue(west.Done);
        Assert.AreEqual(2, orders.Count);
        Assert.AreEqual(BoardCommandKind.Attack, orders[1].Kind);
        Assert.IsNull(selection.Squad);
    }

    [TestMethod]
    public void Targets_ChoiceOfStrikeHex_PrefersStandingThenFewestStepsThenFlank()
    {
        var archer = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 4), BoardTestData.ArcherStats());
        var walker = BoardTestData.Piece(2, BoardSide.West, new Hex(6, 2), BoardTestData.Stats() with { Move = 5 });
        var east = BoardTestData.Piece(3, BoardSide.East, new Hex(6, 4));
        var match = BoardTestData.Match(new[] { archer, walker, east });
        var (_, selection, _) = OpenSelection(match, BoardPhase.Playing);

        selection.Click(archer.Hex);
        Assert.AreEqual(archer.Hex, selection.Targets[east.Id]);

        selection.Click(walker.Hex);
        var chosen = selection.Targets[east.Id];
        Assert.AreEqual(1, walker.Hex.DistanceTo(chosen));
        Assert.IsTrue(east.Hex.IsBeside(chosen));
        Assert.IsFalse(east.Faces(chosen), $"Expected flank hex behind enemy, got {chosen}.");
        Assert.AreEqual(new Hex(6, 3), chosen);
    }

    [TestMethod]
    public void Click_DuringDeployment_MovesToFreeOwnHexSwapsFriendsAndRejectsForeignHex()
    {
        var first = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 2));
        var second = BoardTestData.Piece(2, BoardSide.West, new Hex(1, 5));
        var east = BoardTestData.Piece(3, BoardSide.East, new Hex(14, 4));
        var match = BoardTestData.Match(new[] { first, second, east });
        var (_, selection, _) = OpenSelection(match, BoardPhase.Deploying);

        selection.Click(first.Hex);
        selection.Click(new Hex(0, 3));
        Assert.AreEqual(new Hex(0, 3), first.Hex);
        Assert.IsNull(selection.Squad);

        selection.Click(first.Hex);
        selection.Click(second.Hex);
        Assert.AreEqual(new Hex(1, 5), first.Hex);
        Assert.AreEqual(new Hex(0, 3), second.Hex);
        Assert.IsNull(selection.Squad);

        selection.Click(first.Hex);
        selection.Click(new Hex(6, 4));
        Assert.AreEqual(new Hex(1, 5), first.Hex);
    }

    [TestMethod]
    public void Guard_WithSelectedSquad_GuardsAndClearsSelectionOnTick()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var match = BoardTestData.Match(new[] { west, east });
        var (_, selection, orders) = OpenSelection(match, BoardPhase.Playing);

        selection.Click(west.Hex);
        selection.Guard();
        selection.Tick();

        Assert.IsTrue(west.Guarding);
        Assert.IsTrue(west.Done);
        Assert.AreEqual(1, orders.Count);
        Assert.AreEqual(BoardCommandKind.Guard, orders[0].Kind);
        Assert.IsNull(selection.Squad);
    }

    [TestMethod]
    public void Next_WithReadyAndDoneSquads_CyclesOnlyReadySquads()
    {
        var first = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 2));
        var done = BoardTestData.Piece(2, BoardSide.West, new Hex(1, 4));
        var third = BoardTestData.Piece(3, BoardSide.West, new Hex(1, 6));
        var east = BoardTestData.Piece(4, BoardSide.East, new Hex(14, 4));
        var match = BoardTestData.Match(new[] { first, done, third, east });
        BoardTestData.MustApply(match, BoardCommand.Guard(BoardSide.West, done.Id));
        var (_, selection, _) = OpenSelection(match, BoardPhase.Playing);

        selection.Next();
        Assert.AreSame(first, selection.Squad);

        selection.Next();
        Assert.AreSame(third, selection.Squad);

        selection.Next();
        Assert.AreSame(first, selection.Squad);
    }

    [TestMethod]
    public void EndTurn_OnPlayersTurn_EndsWestTurnAndDropsSelection()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 4));
        var match = BoardTestData.Match(new[] { west, east });
        var (_, selection, _) = OpenSelection(match, BoardPhase.Playing);

        selection.Click(west.Hex);
        selection.EndTurn();

        Assert.AreEqual(BoardSide.East, match.ActiveSide);
        Assert.IsNull(selection.Squad);
        Assert.IsNull(selection.Moves);
    }

    [TestMethod]
    public void Actions_WhileSessionIsBusy_IssueNoOrders()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var otherWest = BoardTestData.Piece(2, BoardSide.West, new Hex(1, 2));
        var east = BoardTestData.Piece(3, BoardSide.East, new Hex(5, 4));
        var match = BoardTestData.Match(new[] { west, otherWest, east });
        var (session, selection, orders) = OpenSelection(match, BoardPhase.Playing);

        selection.Click(west.Hex);
        session.IsBusy = true;

        selection.Click(new Hex(3, 4));
        selection.Click(east.Hex);
        selection.Guard();
        selection.Next();
        selection.EndTurn();

        Assert.AreEqual(0, orders.Count);
        Assert.AreSame(west, selection.Squad);
        Assert.AreEqual(new Hex(4, 4), west.Hex);
        Assert.IsFalse(west.Guarding);
        Assert.AreEqual(BoardSide.West, match.ActiveSide);
    }

    [TestMethod]
    public void Actions_WhenEnemyHasTurn_IssueNoOrders()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 4));
        var match = BoardTestData.Match(new[] { west, east }, first: BoardSide.East);
        var (_, selection, orders) = OpenSelection(match, BoardPhase.Playing);

        selection.Next();
        Assert.IsNull(selection.Squad);

        selection.Click(new Hex(3, 4));
        selection.Click(east.Hex);
        selection.Guard();
        selection.EndTurn();

        Assert.AreEqual(0, orders.Count);
        Assert.AreEqual(BoardSide.East, match.ActiveSide);
    }

    [TestMethod]
    public void Hover_OverTargetEnemy_ComputesForecastWithAnswerAndClearsWhenLeaving()
    {
        var rider = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4), BoardTestData.Stats() with { Mounted = true });
        var spearman = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 4), BoardTestData.Stats() with
        {
            SetsSpear = true,
            SetSpearPercent = 50,
            StrikeBacks = 1,
        });
        var archer = BoardTestData.Piece(3, BoardSide.West, new Hex(2, 6), BoardTestData.ArcherStats());
        var match = BoardTestData.Match(new[] { rider, spearman, archer });
        var (_, selection, _) = OpenSelection(match, BoardPhase.Playing);

        selection.Click(rider.Hex);
        selection.Hover(spearman.Hex);

        Assert.IsNotNull(selection.Forecast);
        Assert.AreEqual(rider.Id, selection.Forecast.AttackerId);
        Assert.AreEqual(spearman.Id, selection.Forecast.TargetId);
        Assert.AreEqual(rider.Hex, selection.Forecast.From);
        Assert.AreEqual(3, selection.Forecast.Strikes);
        Assert.AreEqual(rider.AttackDice * 3, selection.Forecast.Odds.Dice);
        Assert.IsNotNull(selection.Forecast.Answer);
        Assert.IsTrue(selection.Forecast.AnswerComesFirst);

        selection.Hover(new Hex(8, 8));
        Assert.IsNull(selection.Forecast);

        selection.Click(archer.Hex);
        selection.Hover(spearman.Hex);
        Assert.IsNotNull(selection.Forecast);
        Assert.IsTrue(selection.Forecast.Terms.Missile);
        Assert.IsNull(selection.Forecast.Answer);
    }

    /// <summary>A forecast plays its rehearsals anew; a pointer that moves to another side of the same enemy and keeps the hex to strike from reuses it.</summary>
    [TestMethod]
    public void Hover_AnotherSideThatKeepsTheOrigin_KeepsTheSameForecast()
    {
        var archer = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 6), BoardTestData.ArcherStats());
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 4));
        var (_, selection, _) = OpenSelection(BoardTestData.Match(new[] { archer, east }), BoardPhase.Playing);
        selection.Click(archer.Hex);
        selection.Hover(east.Hex, 0);
        var first = selection.Forecast;
        var origin = selection.Origin;

        selection.Hover(east.Hex, 3);

        Assert.IsNotNull(first);
        Assert.AreEqual(origin, selection.Origin, "the archer shoots from where it stands, whichever side the pointer asks for");
        Assert.AreSame(first, selection.Forecast);
    }

    [TestMethod]
    public void Hover_OffTheEnemyAndBack_KeepsTheSameForecast()
    {
        var archer = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 6), BoardTestData.ArcherStats());
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 4));
        var (_, selection, _) = OpenSelection(BoardTestData.Match(new[] { archer, east }), BoardPhase.Playing);
        selection.Click(archer.Hex);
        selection.Hover(east.Hex);
        var first = selection.Forecast;
        selection.Hover(new Hex(0, 0));
        Assert.IsNull(selection.Forecast);

        selection.Hover(east.Hex);

        Assert.IsNotNull(first);
        Assert.AreSame(first, selection.Forecast);
    }

    /// <summary>An event shown on the board may have changed what the attack meets, so the same attack is counted anew.</summary>
    [TestMethod]
    public void Hover_TheSameAttackAfterTheBoardShowedAnEvent_CountsANewForecast()
    {
        var archer = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 6), BoardTestData.ArcherStats());
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 4));
        var match = BoardTestData.Match(new[] { archer, east });
        var (session, selection, _) = OpenSelection(match, BoardPhase.Playing);
        selection.Click(archer.Hex);
        selection.Hover(east.Hex);
        var first = selection.Forecast;

        session.Show(new TurnBegan(match.Round, BoardSide.West));
        selection.Tick();
        selection.Hover(east.Hex);

        Assert.IsNotNull(first);
        Assert.IsNotNull(selection.Forecast);
        Assert.AreNotSame(first, selection.Forecast);
    }

    [TestMethod]
    public void Hover_AnotherEnemyFromTheSameHex_CountsItsOwnForecast()
    {
        var archer = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 6), BoardTestData.ArcherStats());
        var near = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 4));
        var far = BoardTestData.Piece(3, BoardSide.East, new Hex(5, 6));
        var (_, selection, _) = OpenSelection(BoardTestData.Match(new[] { archer, near, far }), BoardPhase.Playing);
        selection.Click(archer.Hex);
        selection.Hover(near.Hex);
        var first = selection.Forecast;

        selection.Hover(far.Hex);

        Assert.AreEqual(near.Id, first?.TargetId);
        Assert.AreEqual(archer.Hex, selection.Origin, "both are shot from where the archer stands");
        Assert.AreEqual(far.Id, selection.Forecast?.TargetId);
    }

    [TestMethod]
    public void ToggleCall_WhileOverAnEnemy_CountsTheForecastAgain()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4), BoardTestData.Stats() with { Move = 4, Call = RoleCall.Shove });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(6, 4));
        var (_, selection, _) = OpenSelection(BoardTestData.Match(new[] { west, east }), BoardPhase.Playing);
        selection.Click(west.Hex);
        selection.Hover(east.Hex);
        Assert.AreEqual(RoleCall.None, selection.Forecast?.Call);

        selection.ToggleCall();

        Assert.AreEqual(RoleCall.Shove, selection.Forecast?.Call);
    }

    [TestMethod]
    public void Hover_EachSideOfTheEnemy_IsTheHexToStrikeFrom()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4), BoardTestData.Stats() with { Move = 7, SlipsAway = true });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(7, 4));
        var (_, selection, orders) = OpenSelection(BoardTestData.Match(new[] { west, east }), BoardPhase.Playing);
        selection.Click(west.Hex);

        // The far side takes all the steps the squad has, and with them the points for a strike.
        foreach (var side in new[] { 2, 3, 4 })
        {
            selection.Hover(east.Hex, side);
            Assert.AreEqual(east.Hex.Neighbour(side), selection.Origin, $"side {side}");
            Assert.AreEqual(selection.Origin, selection.Forecast!.From);
        }

        selection.Hover(east.Hex, 2);
        selection.Click(east.Hex);
        Assert.AreEqual(BoardCommandKind.Move, orders[0].Kind);
        Assert.AreEqual(east.Hex.Neighbour(2), west.Hex);
    }

    [TestMethod]
    public void Hover_TheMiddleOfTheEnemy_LeavesTheUsualHex()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4), BoardTestData.Stats() with { Move = 5 });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(6, 4));
        var (_, selection, _) = OpenSelection(BoardTestData.Match(new[] { west, east }), BoardPhase.Playing);
        selection.Click(west.Hex);

        selection.Hover(east.Hex, null);

        Assert.AreEqual(selection.Targets[east.Id], selection.Origin);
    }

    [TestMethod]
    public void Hover_ASideNobodyCanReach_TakesTheNearestOne()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4), BoardTestData.Stats() with { Move = 4 });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(6, 4));
        var wall = BoardTestData.Piece(3, BoardSide.East, east.Hex.Neighbour(2));
        var (_, selection, _) = OpenSelection(BoardTestData.Match(new[] { west, east, wall }), BoardPhase.Playing);
        selection.Click(west.Hex);

        selection.Hover(east.Hex, 2);

        Assert.AreEqual(1, Hex.Turn(east.Hex.DirectionTo(selection.Origin!.Value), 2));
    }

    [TestMethod]
    public void Hover_ASideWithShooters_LeavesThemWhereTheyStand()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4), BoardTestData.ArcherStats());
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(6, 4));
        var (_, selection, _) = OpenSelection(BoardTestData.Match(new[] { west, east }), BoardPhase.Playing);
        selection.Click(west.Hex);

        selection.Hover(east.Hex, 0);

        Assert.AreEqual(west.Hex, selection.Origin);
    }

    [TestMethod]
    public void ToggleCall_AndAClickOnAnEnemy_PutsTheCallOnTheAttack()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4), BoardTestData.Stats() with { Move = 4, Call = RoleCall.Shove });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(6, 4));
        var (_, selection, orders) = OpenSelection(BoardTestData.Match(new[] { west, east }), BoardPhase.Playing);
        selection.Click(west.Hex);

        selection.ToggleCall();
        selection.Hover(east.Hex);
        Assert.AreEqual(RoleCall.Shove, selection.Forecast!.Call);
        selection.Click(east.Hex);
        selection.Tick();

        Assert.IsTrue(orders[1].Call, "the walk comes first and the attack takes the call");
        Assert.IsFalse(selection.CallArmed);
    }

    [TestMethod]
    public void ToggleCall_ForASquadWithoutAnOrder_DoesNothing()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(6, 4));
        var (_, selection, _) = OpenSelection(BoardTestData.Match(new[] { west, east }), BoardPhase.Playing);
        selection.Click(west.Hex);

        selection.ToggleCall();

        Assert.IsFalse(selection.CallArmed);
    }

    [TestMethod]
    public void Click_WithAWatchInHand_GuardsTowardsThePointer()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4), BoardTestData.Stats() with { Call = RoleCall.Watch });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (_, selection, orders) = OpenSelection(BoardTestData.Match(new[] { west, east }), BoardPhase.Playing);
        selection.Click(west.Hex);
        selection.ToggleCall();
        var up = west.Hex.Neighbour(2);

        selection.Hover(up);
        Assert.AreEqual(2, selection.WatchFacing);
        selection.Click(up);

        Assert.AreEqual(BoardCommandKind.Guard, orders[0].Kind);
        Assert.AreEqual(2, west.Facing);
        Assert.IsTrue(west.Watching);
    }

    /// <summary>A click on a squad of the player's own chooses it, so the pointer over one must not promise a watch that way.</summary>
    [TestMethod]
    public void WatchFacing_OverASquadOfThePlayers_IsNone()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4), BoardTestData.Stats() with { Call = RoleCall.Watch });
        var friend = BoardTestData.Piece(3, BoardSide.West, new Hex(4, 4).Neighbour(2));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (_, selection, _) = OpenSelection(BoardTestData.Match(new[] { west, friend, east }), BoardPhase.Playing);
        selection.Click(west.Hex);
        selection.ToggleCall();

        selection.Hover(friend.Hex);

        Assert.IsNull(selection.WatchFacing);
    }

    [TestMethod]
    public void WatchFacing_OverAnEnemy_LooksAtIt()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4), BoardTestData.Stats() with { Call = RoleCall.Watch });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(4, 4).Neighbour(1));
        var (_, selection, _) = OpenSelection(BoardTestData.Match(new[] { west, east }), BoardPhase.Playing);
        selection.Click(west.Hex);
        selection.ToggleCall();

        selection.Hover(east.Hex);

        Assert.AreEqual(1, selection.WatchFacing);
    }

    /// <summary>The field view, the painter and the popup ask these every frame; once the board is counted they give the collector nothing.</summary>
    [TestMethod]
    public void PerFrameReads_ABoardThatDidNotChange_AllocateNothing()
    {
        Assert.IsTrue(AllocationCounter.Available, "without the counter this test proves nothing");
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(6, 4));
        var match = BoardTestData.Match(new[] { west, east });
        var (_, selection, _) = OpenSelection(match, BoardPhase.Playing);
        selection.Click(west.Hex);
        selection.Hover(east.Hex, 1);
        selection.Tick();

        // A collection that another thread starts gives back the rest of this thread's block, and the counter then counts it. What the path allocates shows in every run.
        var seen = 0;
        var allocated = long.MaxValue;
        for (var run = 0; run < 5 && allocated != 0; run++)
        {
            var before = AllocationCounter.ReadOrZero();
            for (var frame = 0; frame < 1000; frame++)
            {
                selection.Tick();
                selection.Hover(east.Hex, 1);
                seen += selection.Under != null ? 1 : 0;
                seen += selection.WatchFacing.HasValue ? 1 : 0;
                seen += match.HolderOf(new Hex(5, 4)) != null ? 1 : 0;
                seen += match.PieceAt(east.Hex) != null ? 1 : 0;
                seen += match.Find(east.Id) != null ? 1 : 0;
                seen += match.CanAct(west) ? 1 : 0;
            }

            allocated = Math.Min(allocated, AllocationCounter.ReadOrZero() - before);
        }

        Assert.AreEqual(0, allocated, "bytes for 1000 frames of the per-frame reads");
        Assert.IsTrue(seen > 0, "the reads found the squads, so they ran");
    }

    [TestMethod]
    public void Choose_AnotherSquad_PutsTheCallBack()
    {
        var first = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 2), BoardTestData.Stats() with { Call = RoleCall.Shove });
        var second = BoardTestData.Piece(2, BoardSide.West, new Hex(3, 6), BoardTestData.Stats() with { Call = RoleCall.Shove });
        var east = BoardTestData.Piece(3, BoardSide.East, new Hex(10, 4));
        var (_, selection, _) = OpenSelection(BoardTestData.Match(new[] { first, second, east }), BoardPhase.Playing);
        selection.Click(first.Hex);
        selection.ToggleCall();

        selection.Click(second.Hex);

        Assert.IsFalse(selection.CallArmed);
    }

    [TestMethod]
    public void Click_AfterASkirmishAttack_RidesAwayWithTheSameSquad()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(5, 4), BoardTestData.Stats() with { Move = 6, HpPerFigure = 40, Call = RoleCall.Skirmish });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(6, 4), BoardTestData.Stats() with { HpPerFigure = 40 });
        var (_, selection, orders) = OpenSelection(BoardTestData.Match(new[] { west, east }), BoardPhase.Playing);
        selection.Click(west.Hex);
        selection.ToggleCall();
        selection.Click(east.Hex);
        selection.Tick();
        Assert.AreSame(west, selection.Squad, "the squad can still ride away");

        selection.Click(new Hex(3, 4));

        Assert.AreEqual(new Hex(3, 4), west.Hex);
        Assert.AreEqual(2, orders.Count);
    }

    [TestMethod]
    public void Hover_WhileAQueuedSkirmishAttackPlays_FindsNoHexAndDoesNotThrow()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4), BoardTestData.Stats() with { Move = 6, HpPerFigure = 40, Call = RoleCall.Skirmish });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(6, 4), BoardTestData.Stats() with { HpPerFigure = 40 });
        var (session, selection, _) = OpenSelection(BoardTestData.Match(new[] { west, east }), BoardPhase.Playing, busyOnMove: true, showsLater: true);
        selection.Click(west.Hex);
        selection.ToggleCall();
        selection.Hover(east.Hex, 3);
        selection.Click(east.Hex);
        session.IsBusy = false;
        selection.Tick();
        Assert.IsTrue(west.SkirmishSteps > 0, "the attack went through and the squad may still leave");

        selection.Hover(east.Hex, 0);

        Assert.IsNull(selection.Origin);
        Assert.IsNull(selection.Forecast);
    }

    [TestMethod]
    public void Forecast_AgainstASquadThatFallsToTheFirstBlow_CountsNoAnswerOfTheDead()
    {
        var sure = new PieceWeapon(WeaponFamily.TwoHanded, new DamageRoll(1, 1, 0), 1, DamageKind.Cut, repeats: false);
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 100, Attack = 40, Melee = sure });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 4), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 1, Attack = 40, Melee = sure });

        var forecast = BoardForecast.Of(BoardTestData.Match(new[] { west, east }), west, east, west.Hex, 3);

        // Only a natural 1 misses, and only then does he answer, with one hit point.
        Assert.AreEqual(0.05, forecast.OwnLoss.Amount, 0.06);
        Assert.AreEqual(0.95, forecast.TheirLoss.Amount, 0.06);
        Assert.AreEqual(0.95, forecast.TheyAreGone, 0.06);
    }

    [TestMethod]
    public void Forecast_FromAHexBehindAPartingStrike_CountsThatStrike()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(5, 4), BoardTestData.Stats() with { Move = 5 });
        var guard = BoardTestData.Piece(2, BoardSide.East, new Hex(6, 4), BoardTestData.Stats() with { Attack = 40 });
        var east = BoardTestData.Piece(3, BoardSide.East, new Hex(5, 7), BoardTestData.Stats() with { StrikeBacks = 0 });
        var match = BoardTestData.Match(new[] { west, guard, east });
        var from = match.MovesOf(west).Ends.First(h => h.IsBeside(east.Hex) && !h.IsBeside(guard.Hex));

        var forecast = BoardForecast.Of(match, west, east, from, match.ActionsAfter(west, match.MovesOf(west).CostTo(from)));

        Assert.IsTrue(forecast.OwnLoss.Amount > 1.0, $"the guard strikes the squad that leaves him; the forecast says {forecast.OwnLoss.Amount:F2}");
        Assert.AreEqual(1, match.Round);
        Assert.AreEqual(new Hex(5, 4), west.Hex, "a rehearsal moves nobody");
    }

    [TestMethod]
    public void Hover_InALook_HoversNoHex()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(6, 4));
        var (_, selection, _) = OpenSelection(BoardTestData.Match(new[] { west, east }), BoardPhase.Playing, look: true);

        selection.Hover(east.Hex);

        Assert.IsNull(selection.Hovered, "a look is a watched picture of the field: the real pointer must not light a hex or open its popup");
    }

    private static (BoardSession Session, BoardSelection Selection, List<BoardCommand> Orders) OpenSelection(
        BoardMatch match, BoardPhase phase, bool busyOnMove = false, bool showsLater = false, bool look = false, List<BoardCommand>? refused = null)
    {
        var session = new BoardSession();
        var orders = new List<BoardCommand>();
        var setup = new BoardMatchSetup("test_field", "west", "east", BoardAiLevel.Captain, 1, WestAi: false, Look: look);
        var geometry = new BoardGeometry(match.Grid.Width, match.Grid.Height, new GroundPoint(0f, 0f), 0f, 4f);
        session.Open(
            setup,
            match,
            geometry,
            command =>
            {
                var events = new List<BoardEvent>();
                var refusal = match.Apply(command, events);
                if (refusal == BoardRefusal.None)
                {
                    orders.Add(command);
                    if (!showsLater)
                        events.ForEach(session.Show);
                    if (busyOnMove && command.Kind == BoardCommandKind.Move)
                        session.IsBusy = true;
                }

                else
                {
                    refused?.Add(command);
                }

                return refusal;
            },
            (id, to) => match.Redeploy(id, to, hex => BoardSetup.IsDeployHex(match.Rules, BoardSide.West, hex), out _),
            () => session.Phase = BoardPhase.Playing,
            _ => null);
        session.Phase = phase;
        return (session, new BoardSelection(session), orders);
    }
}
