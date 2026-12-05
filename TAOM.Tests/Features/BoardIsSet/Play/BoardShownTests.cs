using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;
using TAOM.Tests.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Play;

/// <summary>The panel shows a wound when the blow lands and not when the dice are rolled.</summary>
[TestClass]
public class BoardShownTests
{
    [TestMethod]
    public void Show_AStrike_TakesTheHitPointsOnlyWhenTheBlowLands()
    {
        var (match, shown, east) = Open();
        var strike = match.Apply(BoardCommand.Attack(BoardSide.West, 1, 2), new List<BoardEvent>());
        Assert.AreEqual(BoardRefusal.None, strike);

        shown.Show(Strike(hpAfter: 12));
        shown.Tick(BoardShown.MeleeLands - 0.1f);
        Assert.AreEqual(east.Stats.MaxHp, shown.HpOf(east));

        shown.Tick(0.2f);
        Assert.AreEqual(12, shown.HpOf(east));
        Assert.AreEqual(2, shown.FiguresOf(east));
    }

    /// <summary>A mission time that is not a number lands no blow, and the blows still land on time after it.</summary>
    [TestMethod]
    public void Tick_ATimeThatIsNotANumber_LandsNothingAndTheBlowsLandAfterIt()
    {
        var (match, shown, east) = Open();
        Assert.AreEqual(BoardRefusal.None, match.Apply(BoardCommand.Attack(BoardSide.West, 1, 2), new List<BoardEvent>()));
        shown.Show(Strike(hpAfter: 12));

        shown.Tick(float.NaN);
        Assert.AreEqual(east.Stats.MaxHp, shown.HpOf(east));
        shown.Tick(BoardShown.MeleeLands + 0.1f);

        Assert.AreEqual(12, shown.HpOf(east));
    }

    [TestMethod]
    public void Show_TheFallOfASquad_LandsEveryBlowBeforeIt()
    {
        var (_, shown, east) = Open();

        shown.Show(Strike(hpAfter: 0));
        Assert.IsTrue(shown.IsOnBoard(east));
        shown.Show(new SquadFell(2, 1));

        Assert.AreEqual(0, shown.HpOf(east));
        Assert.AreEqual(0, shown.FiguresOf(east));
        Assert.IsFalse(shown.IsOnBoard(east));
    }

    [TestMethod]
    public void ShieldLostOf_BeforeShieldsBrokenIsShown_StaysFalseAndBeginResetsIt()
    {
        var (match, shown, east) = Open();

        east.ShieldLost = true;
        Assert.IsFalse(shown.ShieldLostOf(east), "live shield break must not show before ShieldsBroken");

        shown.Show(new ShieldsBroken(east.Id));
        Assert.IsTrue(shown.ShieldLostOf(east));

        east.ShieldLost = false;
        shown.Begin(match);
        Assert.IsFalse(shown.ShieldLostOf(east), "Begin must reset shown shield state");
    }

    [TestMethod]
    public void ShieldLostOf_UntrackedPiece_FallsBackToLivePiece()
    {
        var piece = BoardTestData.Piece(7, BoardSide.West, new Hex(4, 4));
        var shown = new BoardShown();

        Assert.IsFalse(shown.ShieldLostOf(piece));

        piece.ShieldLost = true;
        Assert.IsTrue(shown.ShieldLostOf(piece));
    }

    [TestMethod]
    public void Show_StaggerAndEffect_ChangeTheShownSquadOnlyWhenTheirEventsAreShown()
    {
        var (match, shown, east) = Open();
        east.Guarding = true;
        east.Watching = true;
        shown.Settle(match);
        Assert.IsTrue(shown.GuardingOf(east));

        east.Staggered = true;
        east.Guarding = false;
        east.Watching = false;
        east.Effects.Add(new EffectRule(BoardEffect.Bleed, 4, 4, 2));
        Assert.IsFalse(shown.StaggeredOf(east), "a rolled stagger shows when SquadStaggered is shown");
        Assert.IsTrue(shown.GuardingOf(east), "the guard stays until the stagger is shown");
        Assert.IsTrue(shown.WatchingOf(east));
        Assert.AreEqual(0, shown.EffectOf(east, BoardEffect.Bleed));

        shown.Show(new SquadStaggered(east.Id));
        Assert.IsTrue(shown.StaggeredOf(east));
        Assert.IsFalse(shown.GuardingOf(east));
        Assert.IsFalse(shown.WatchingOf(east));

        shown.Show(new EffectGained(east.Id, BoardEffect.Bleed, 4, 2));
        Assert.AreEqual(4, shown.EffectOf(east, BoardEffect.Bleed));
    }

    [TestMethod]
    public void Show_PinAndWatchStrike_ClearGuardAndWatchOnlyWhenShown()
    {
        var (match, shown, east) = Open();
        var west = match.Find(1)!;
        east.Guarding = true;
        east.Watching = true;
        west.Guarding = true;
        west.Watching = true;
        shown.Settle(match);
        east.Guarding = false;
        east.Watching = false;
        west.Watching = false;

        shown.Show(new SquadPinned(east.Id));
        Assert.IsFalse(shown.GuardingOf(east));
        Assert.IsFalse(shown.WatchingOf(east));
        Assert.IsTrue(shown.WatchingOf(west), "the watch stays until the watch strike is shown");

        shown.Show(new StrikeRolled { AttackerId = west.Id, TargetId = east.Id, Kind = StrikeKind.Watch, HpAfter = east.Hp });
        Assert.IsFalse(shown.WatchingOf(west));
        Assert.IsTrue(shown.GuardingOf(west), "a watch strike spends the watch, not the guard");
    }

    [TestMethod]
    public void Show_TurnAndEnd_FollowTheShownEventsNotTheLiveMatch()
    {
        var (match, shown, east) = Open();
        east.Guarding = true;
        east.Done = true;
        shown.Settle(match);
        Assert.AreEqual(BoardSide.West, shown.ActiveSide);
        Assert.IsFalse(shown.IsOver);
        Assert.IsFalse(shown.HasActionsLeftOf(east));

        Assert.AreEqual(BoardRefusal.None, match.Apply(BoardCommand.EndTurn(BoardSide.West), new List<BoardEvent>()));
        Assert.AreEqual(BoardSide.East, match.ActiveSide);
        Assert.AreEqual(BoardSide.West, shown.ActiveSide, "the side changes when TurnBegan is shown");
        Assert.IsTrue(shown.GuardingOf(east));

        shown.Show(new TurnBegan(1, BoardSide.East));
        Assert.AreEqual(BoardSide.East, shown.ActiveSide);
        Assert.IsFalse(shown.GuardingOf(east), "a side's guards end when its turn begins");
        Assert.IsTrue(shown.HasActionsLeftOf(east), "a side's squads may act again when its turn begins");

        shown.Show(new MatchEnded(new BoardResult(BoardSide.West, BoardEndReason.NoSquadsLeft)));
        Assert.IsTrue(shown.IsOver);
    }

    [TestMethod]
    public void Settle_AfterResetsWithNoEvent_TakesTheLiveFlags()
    {
        var (match, shown, east) = Open();
        shown.Show(new SquadStaggered(east.Id));
        shown.Show(new EffectGained(east.Id, BoardEffect.Bleed, 4, 2));

        shown.Settle(match);

        Assert.IsFalse(shown.StaggeredOf(east));
        Assert.AreEqual(0, shown.EffectOf(east, BoardEffect.Bleed));
    }

    [TestMethod]
    public void CallsLeft_DropWhenTheCallIsShownAndRefillWhenTheTurnIsShown()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(5, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(9, 4));
        var match = BoardTestData.Match(new[] { west, east }, first: BoardSide.West);
        var full = match.Rules.CallsPerTurn;
        var shown = new BoardShown();
        shown.Begin(match);
        Assert.AreEqual(full, shown.CallsOf(BoardSide.West));
        Assert.AreEqual(0, shown.CallsOf(BoardSide.East));

        shown.Show(new CallSpent(west.Id, RoleCall.Watch));
        Assert.AreEqual(full - 1, shown.CallsOf(BoardSide.West));

        shown.Settle(match);
        Assert.AreEqual(full, match.CallsOf(BoardSide.West), "the rules spent no call here");
        Assert.AreEqual(full, shown.CallsOf(BoardSide.West), "Settle takes the rules' count once the field is idle");

        shown.Show(new CallSpent(west.Id, RoleCall.Watch));
        shown.Show(new TurnBegan(1, BoardSide.East));
        Assert.AreEqual(0, shown.CallsOf(BoardSide.West));
        Assert.AreEqual(full, shown.CallsOf(BoardSide.East));
    }

    [TestMethod]
    public void StepsLeft_ASlowAfterAWalk_IsZeroNotBelow()
    {
        var rider = BoardTestData.Piece(1, BoardSide.West, new Hex(5, 4), BoardTestData.Stats() with { Move = 6, Mounted = true });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(12, 4));
        var match = BoardTestData.Match(new[] { rider, east }, first: BoardSide.West);
        rider.MoveSpent = 6;
        rider.Effects.Add(new EffectRule(BoardEffect.Slow, 2, 4, 2));

        Assert.AreEqual(4, rider.Move);
        Assert.AreEqual(1, match.ActionsLeft(rider));
        Assert.AreEqual(0, match.StepsLeft(rider));
    }

    [TestMethod]
    public void ActionsStepsStrikeBacksAndEffectRounds_WaitForEventsOrSettleAndResetOnTurnBegan()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(5, 4), BoardTestData.Stats() with { Move = 6, StrikeBacks = 2 });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(6, 4), BoardTestData.Stats() with { Move = 4, StrikeBacks = 1 });
        var match = BoardTestData.Match(new[] { west, east }, first: BoardSide.West);
        var shown = new BoardShown();
        shown.Begin(match);

        Assert.AreEqual(3, shown.ActionsLeftOf(west));
        Assert.AreEqual(6, shown.StepsLeftOf(west));
        Assert.AreEqual(6, shown.MoveLimitOf(west));
        Assert.AreEqual(2, shown.StrikeBacksOf(west));
        Assert.IsFalse(shown.CallSpentOf(west));

        west.MoveSpent = 3;
        west.StrikeBacks = 0;
        west.CallSpent = true;
        west.Effects.Add(new EffectRule(BoardEffect.Bleed, 2, 4, 3));
        Assert.AreEqual(3, shown.ActionsLeftOf(west), "live move waits for Settle");
        Assert.AreEqual(6, shown.StepsLeftOf(west));
        Assert.AreEqual(2, shown.StrikeBacksOf(west));
        Assert.IsFalse(shown.CallSpentOf(west));
        Assert.AreEqual(0, shown.EffectRoundsOf(west, BoardEffect.Bleed));

        shown.Show(new EffectGained(west.Id, BoardEffect.Bleed, 2, 3));
        shown.Show(new CallSpent(west.Id, RoleCall.Watch));
        shown.Show(new SquadGuarded(west.Id, 0));
        Assert.AreEqual(3, shown.EffectRoundsOf(west, BoardEffect.Bleed));
        Assert.IsTrue(shown.CallSpentOf(west));
        Assert.IsTrue(shown.WatchingOf(west));
        Assert.AreEqual(3, shown.StrikeBacksOf(west));

        shown.Show(new StrikeRolled { AttackerId = west.Id, TargetId = east.Id, Kind = StrikeKind.StrikeBack, HpAfter = east.Hp });
        Assert.AreEqual(2, shown.StrikeBacksOf(west));

        shown.Settle(match);
        Assert.AreEqual(2, shown.ActionsLeftOf(west));
        Assert.AreEqual(3, shown.StepsLeftOf(west));
        Assert.AreEqual(0, shown.StrikeBacksOf(west));
        Assert.AreEqual(3, shown.EffectRoundsOf(west, BoardEffect.Bleed));

        west.Done = true;
        west.Staggered = true;
        shown.Settle(match);
        Assert.AreEqual(0, shown.ActionsLeftOf(west));
        Assert.AreEqual(0, shown.StepsLeftOf(west));

        shown.Show(new TurnBegan(2, BoardSide.West));
        Assert.AreEqual(2, shown.ActionsLeftOf(west), "a staggered squad starts its turn with one fewer action");
        Assert.AreEqual(6, shown.StepsLeftOf(west));
        Assert.AreEqual(2, shown.StrikeBacksOf(west));
        Assert.IsFalse(shown.CallSpentOf(west));
    }

    [TestMethod]
    public void Settle_SkirmishStepsAfterAttack_ShowsRemainingSkirmishSteps()
    {
        var (match, shown, east) = Open();
        east.Done = true;
        east.SkirmishSteps = 2;
        shown.Settle(match);

        Assert.AreEqual(0, shown.ActionsLeftOf(east));
        Assert.AreEqual(2, shown.StepsLeftOf(east));
        Assert.IsTrue(shown.HasActionsLeftOf(east));
    }

    [TestMethod]
    public void Show_AWholeMatch_EndsWhereTheRulesEnd()
    {
        var west = Enumerable.Range(0, 3).Select(i => BoardTestData.Piece(i, BoardSide.West, new Hex(5, 2 * i + 1)));
        var east = Enumerable.Range(3, 3).Select(i => BoardTestData.Piece(i, BoardSide.East, new Hex(9, 2 * (i - 3) + 1)));
        var match = BoardTestData.Match(west.Concat(east));
        var shown = new BoardShown();
        shown.Begin(match);
        var mind = new BoardAi(BoardAiLevel.Captain, 5);
        while (!match.IsOver)
            foreach (var command in mind.Next(match))
            {
                var events = new List<BoardEvent>();
                match.Apply(command, events);
                events.ForEach(shown.Show);
            }

        shown.Tick(10f);
        foreach (var piece in match.Pieces)
        {
            Assert.AreEqual(piece.OnBoard, shown.IsOnBoard(piece), piece.ToString());
            Assert.AreEqual(piece.Hp, shown.HpOf(piece), piece.ToString());
            Assert.AreEqual(piece.LivingFigures, shown.FiguresOf(piece), piece.ToString());
            Assert.AreEqual(piece.Nerve, shown.NerveOf(piece), piece.ToString());
            Assert.AreEqual(piece.ShieldLost, shown.ShieldLostOf(piece), piece.ToString());
            Assert.AreEqual(piece.StrikeBacks, shown.StrikeBacksOf(piece), piece.ToString());
        }
        Assert.IsTrue(shown.IsOver);
    }

    private static (BoardMatch Match, BoardShown Shown, Piece East) Open()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(5, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(6, 4));
        var match = BoardTestData.Match(new[] { west, east });
        var shown = new BoardShown();
        shown.Begin(match);
        return (match, shown, east);
    }

    private static StrikeRolled Strike(int hpAfter) => new() { AttackerId = 1, TargetId = 2, Dice = new List<DieResult>(), HpAfter = hpAfter, FiguresBefore = 4, FiguresAfter = (hpAfter + 9) / 10 };
}
