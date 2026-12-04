using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Domain;

/// <summary>Turn flow: action points, interleaved squad orders, atomic refusals, end of turn, guard, strike-backs and stagger.</summary>
[TestClass]
public class BoardMatchTurnTests
{
    [TestMethod]
    public void MovesOf_ASquadWithNoActionPointLeft_HasNoStepLeftEither()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4), BoardTestData.Stats() with { Move = 4 });
        var match = BoardTestData.Match(new[] { west, BoardTestData.Piece(2, BoardSide.East, new Hex(14, 4)) });
        west.BeganStaggered = true;

        BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 1, new Hex(6, 4)));

        Assert.AreEqual(0, match.ActionsLeft(west));
        Assert.IsFalse(match.CanAct(west));
        Assert.AreEqual(1, match.MovesOf(west).Ends.Count);
    }

    [TestMethod]
    public void ActionsLeft_HalfAndFullMoveOddSpeed_RoundsHalfUpForOnePointAndCostsTwoBeyond()
    {
        var walker = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 2), BoardTestData.Stats() with { Move = 5 });
        var enemy = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 2));
        var match = BoardTestData.Match(new[] { walker, enemy });

        Assert.AreEqual(3, match.ActionsLeft(walker));

        BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 1, new Hex(4, 2)));
        Assert.AreEqual(2, match.ActionsLeft(walker));

        BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 1, new Hex(5, 2)));
        Assert.AreEqual(1, match.ActionsLeft(walker));
    }

    [TestMethod]
    public void ActionsLeft_TwoShortMovesWithinHalfEvenSpeed_CostOnePointTotalUntilCrossed()
    {
        var walker = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 2), BoardTestData.Stats() with { Move = 6 });
        var enemy = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 2));
        var match = BoardTestData.Match(new[] { walker, enemy });

        BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 1, new Hex(2, 2)));
        BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 1, new Hex(4, 2)));
        Assert.AreEqual(2, match.ActionsLeft(walker));

        BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 1, new Hex(5, 2)));
        Assert.AreEqual(1, match.ActionsLeft(walker));
    }

    [TestMethod]
    public void Apply_OrdersBackAndForthBetweenSquads_AllowsInterleavingWithinTurn()
    {
        var first = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 2), BoardTestData.Stats() with { Move = 4 });
        var second = BoardTestData.Piece(2, BoardSide.West, new Hex(1, 5), BoardTestData.Stats() with { Move = 4 });
        var enemy = BoardTestData.Piece(3, BoardSide.East, new Hex(14, 2));
        var match = BoardTestData.Match(new[] { first, second, enemy });

        BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 1, new Hex(2, 2)));
        BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 2, new Hex(2, 5)));
        BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 1, new Hex(3, 2)));
        BoardTestData.MustApply(match, BoardCommand.Guard(BoardSide.West, 2));
        BoardTestData.MustApply(match, BoardCommand.Guard(BoardSide.West, 1));

        Assert.AreEqual(new Hex(3, 2), first.Hex);
        Assert.AreEqual(new Hex(2, 5), second.Hex);
        Assert.IsTrue(first.Done);
        Assert.IsTrue(second.Done);
    }

    [TestMethod]
    public void Apply_RefusedCommands_ChangeNothingIncludingDiceState()
    {
        var grid = new BoardGrid(16, 9, new Dictionary<Hex, HexKind> { [new Hex(4, 2)] = HexKind.Blocked });
        var archer = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 2), BoardTestData.ArcherStats());
        var doneSquad = BoardTestData.Piece(2, BoardSide.West, new Hex(1, 5));
        var eastTarget = BoardTestData.Piece(3, BoardSide.East, new Hex(6, 2));
        var eastFar = BoardTestData.Piece(4, BoardSide.East, new Hex(14, 2));
        var match = BoardTestData.Match(new[] { archer, doneSquad, eastTarget, eastFar }, grid: grid, seed: 77);
        BoardTestData.MustApply(match, BoardCommand.Guard(BoardSide.West, 2));

        var diceBefore = match.DiceState;
        var invalidCommands = new (BoardCommand Command, BoardRefusal Expected)[]
        {
            (BoardCommand.EndTurn(BoardSide.East), BoardRefusal.NotThisSidesTurn),
            (BoardCommand.Guard(BoardSide.West, 99), BoardRefusal.NoSuchSquad),
            (BoardCommand.Guard(BoardSide.West, 3), BoardRefusal.NoSuchSquad),
            (BoardCommand.Move(BoardSide.West, 2, new Hex(2, 5)), BoardRefusal.TurnIsOver),
            (BoardCommand.Move(BoardSide.West, 1, new Hex(1, 2) == archer.Hex ? new Hex(1, 2) : new Hex(10, 2)), BoardRefusal.OutOfReach),
            (BoardCommand.Attack(BoardSide.West, 1, 2), BoardRefusal.NoSuchTarget),
            (BoardCommand.Attack(BoardSide.West, 1, 4), BoardRefusal.OutOfRange),
            (BoardCommand.Attack(BoardSide.West, 1, 3), BoardRefusal.NoLineOfSight),
        };

        foreach (var (command, expected) in invalidCommands)
        {
            var events = BoardTestData.Apply(match, command, out var refusal);

            Assert.AreEqual(expected, refusal, $"Unexpected refusal for {command}.");
            Assert.AreEqual(0, events.Count);
            Assert.AreEqual(diceBefore, match.DiceState);
            Assert.AreEqual(new Hex(2, 2), archer.Hex);
            Assert.IsFalse(archer.Done);
            Assert.AreEqual(3, match.ActionsLeft(archer));
        }
    }

    [TestMethod]
    public void EndTurn_AlternatesSidesAndBeginsNextRoundWithFirstSide()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 2));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 2));
        var match = BoardTestData.Match(new[] { west, east }, first: BoardSide.East);

        Assert.AreEqual(BoardSide.East, match.ActiveSide);
        Assert.AreEqual(1, match.Round);

        var firstEnd = BoardTestData.MustApply(match, BoardCommand.EndTurn(BoardSide.East));
        Assert.AreEqual(BoardSide.West, match.ActiveSide);
        Assert.AreEqual(1, match.Round);
        Assert.IsTrue(firstEnd.OfType<TurnBegan>().Contains(new TurnBegan(1, BoardSide.West)));

        var secondEnd = BoardTestData.MustApply(match, BoardCommand.EndTurn(BoardSide.West));
        Assert.AreEqual(BoardSide.East, match.ActiveSide);
        Assert.AreEqual(2, match.Round);
        Assert.IsTrue(secondEnd.OfType<TurnBegan>().Contains(new TurnBegan(2, BoardSide.East)));
    }

    [TestMethod]
    public void Guard_EndsTurnAddsDefenceAndStrikeBackAndTurnsToNearestEnemy()
    {
        var guarder = BoardTestData.Piece(1, BoardSide.West, new Hex(5, 4), BoardTestData.Stats() with { Defence = 12, StrikeBacks = 1 });
        var nearEnemy = BoardTestData.Piece(2, BoardSide.East, new Hex(3, 4));
        var farEnemy = BoardTestData.Piece(3, BoardSide.East, new Hex(12, 4));
        var match = BoardTestData.Match(new[] { guarder, nearEnemy, farEnemy });

        var events = BoardTestData.MustApply(match, BoardCommand.Guard(BoardSide.West, 1));
        var terms = match.TermsOf(nearEnemy, guarder, new Hex(4, 4), StrikeKind.Attack);

        Assert.IsTrue(guarder.Guarding);
        Assert.IsTrue(guarder.Done);
        Assert.AreEqual(0, match.ActionsLeft(guarder));
        Assert.AreEqual(2, guarder.StrikeBacks);
        Assert.AreEqual(3, guarder.Facing);
        Assert.AreEqual(15, terms.Defence);
        Assert.IsTrue(events.OfType<SquadGuarded>().Contains(new SquadGuarded(1, 3)));
    }

    [TestMethod]
    public void BeginTurn_AfterSpendingStrikeBacksAndGuarding_RestoresBaseStrikeBacksAndClearsGuard()
    {
        var defender = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with { Defence = 40, StrikeBacks = 1 });
        var attacker = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with { Attack = 0, Defence = 40 });
        var match = BoardTestData.Match(new[] { defender, attacker }, seed: BoardTestData.SeedWithoutExtremes(6));

        BoardTestData.MustApply(match, BoardCommand.Guard(BoardSide.West, 1));
        Assert.AreEqual(2, defender.StrikeBacks);
        BoardTestData.MustApply(match, BoardCommand.EndTurn(BoardSide.West));

        BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.East, 2, 1));
        Assert.AreEqual(0, defender.StrikeBacks);
        BoardTestData.MustApply(match, BoardCommand.EndTurn(BoardSide.East));

        Assert.IsFalse(defender.Guarding);
        Assert.AreEqual(1, defender.StrikeBacks);
        Assert.AreEqual(3, match.ActionsLeft(defender));
    }

    [TestMethod]
    public void Stagger_AppliedOnEnemyTurn_BlocksStrikeBackAndCostsOneActionOnNextTurn()
    {
        var stunner = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with
        {
            Figures = 1,
            Attack = 40,
            Melee = BoardTestData.HeavyMelee(2),
            StunPercent = 100,
        });
        var victim = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with
        {
            Figures = 4,
            HpPerFigure = 10,
            Defence = 10,
            StrikeBacks = 1,
        });
        var match = BoardTestData.Match(new[] { stunner, victim }, seed: BoardTestData.SeedWithoutExtremes(4));

        var events = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2));

        Assert.IsTrue(victim.Staggered);
        Assert.IsTrue(events.OfType<SquadStaggered>().Any(e => e.PieceId == 2));
        Assert.AreEqual(0, events.OfType<StrikeRolled>().Count(s => s.Kind == StrikeKind.StrikeBack));

        BoardTestData.MustApply(match, BoardCommand.EndTurn(BoardSide.West));
        Assert.AreEqual(2, match.ActionsLeft(victim));

        BoardTestData.MustApply(match, BoardCommand.EndTurn(BoardSide.East));
        Assert.IsFalse(victim.Staggered);
        BoardTestData.MustApply(match, BoardCommand.EndTurn(BoardSide.West));
        Assert.AreEqual(3, match.ActionsLeft(victim));
    }

    [TestMethod]
    public void Stagger_AppliedByStrikeBackDuringOwnTurn_RemovesStrikeBackAndCostsNextTurnAction()
    {
        var attacker = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with
        {
            Figures = 1,
            HpPerFigure = 40,
            Attack = 40,
            Defence = 10,
            Melee = BoardTestData.HeavyMelee(2),
            StrikeBacks = 1,
        });
        var defender = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with
        {
            Figures = 1,
            HpPerFigure = 40,
            Attack = 40,
            Defence = 10,
            Melee = BoardTestData.HeavyMelee(2),
            StrikeBacks = 1,
            StunPercent = 100,
        });
        var match = BoardTestData.Match(new[] { attacker, defender }, seed: BoardTestData.SeedWithoutExtremes(6));

        BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2));
        Assert.IsTrue(attacker.Staggered);
        BoardTestData.MustApply(match, BoardCommand.EndTurn(BoardSide.West));

        var eastEvents = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.East, 2, 1));
        Assert.IsTrue(attacker.Staggered);
        Assert.AreEqual(0, eastEvents.OfType<StrikeRolled>().Count(s => s.Kind == StrikeKind.StrikeBack));

        BoardTestData.MustApply(match, BoardCommand.EndTurn(BoardSide.East));
        Assert.AreEqual(2, match.ActionsLeft(attacker));
    }
}
