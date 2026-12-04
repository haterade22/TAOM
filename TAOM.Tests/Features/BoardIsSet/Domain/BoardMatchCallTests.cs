using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;

namespace TAOM.Tests.Features.BoardIsSet.Domain;

/// <summary>Calls, guard facings, role orders (Watch, Volley, Shove, Skirmish), bow strikes, cloning, determinism and AI play with calls.</summary>
[TestClass]
public class BoardMatchCallTests
{
    private const int MostOrders = 2000;

    [TestMethod]
    public void CallsOf_StartSpendAndTurnReset_StartsAtTwoZeroForInactiveAndResetsEachTurn()
    {
        var west1 = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 2), BoardTestData.Stats() with { Call = RoleCall.Watch });
        var west2 = BoardTestData.Piece(2, BoardSide.West, new Hex(2, 4), BoardTestData.Stats() with { Call = RoleCall.Watch });
        var east1 = BoardTestData.Piece(3, BoardSide.East, new Hex(10, 2), BoardTestData.Stats() with { Call = RoleCall.Watch });
        var east2 = BoardTestData.Piece(4, BoardSide.East, new Hex(10, 4), BoardTestData.Stats() with { Call = RoleCall.Watch });
        var match = BoardTestData.Match(new[] { west1, west2, east1, east2 }, first: BoardSide.West);

        Assert.AreEqual(BoardTestData.Rules.CallsPerTurn, match.CallsOf(BoardSide.West));
        Assert.AreEqual(0, match.CallsOf(BoardSide.East));

        var guardEvents = BoardTestData.MustApply(match, BoardCommand.Guard(BoardSide.West, 1, call: true));
        Assert.AreEqual(new CallSpent(1, RoleCall.Watch), guardEvents[0]);
        Assert.AreEqual(1, match.CallsOf(BoardSide.West));
        Assert.IsTrue(west1.CallSpent);
        Assert.IsTrue(west1.Watching);

        BoardTestData.MustApply(match, BoardCommand.EndTurn(BoardSide.West));
        Assert.AreEqual(0, match.CallsOf(BoardSide.West));
        Assert.AreEqual(BoardTestData.Rules.CallsPerTurn, match.CallsOf(BoardSide.East));

        BoardTestData.MustApply(match, BoardCommand.Guard(BoardSide.East, 3, call: true));
        BoardTestData.MustApply(match, BoardCommand.Guard(BoardSide.East, 4, call: true));
        Assert.AreEqual(0, match.CallsOf(BoardSide.East));

        BoardTestData.MustApply(match, BoardCommand.EndTurn(BoardSide.East));
        Assert.AreEqual(BoardTestData.Rules.CallsPerTurn, match.CallsOf(BoardSide.West));
        Assert.AreEqual(0, match.CallsOf(BoardSide.East));
        Assert.IsFalse(west1.CallSpent);
        Assert.IsFalse(west1.Watching);
    }

    [TestMethod]
    public void Apply_RefusedFacingAndCallCommands_ReturnExpectedRefusalAndChangeNothing()
    {
        var noCall = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 2), BoardTestData.Stats() with { Call = RoleCall.None });
        var watcher = BoardTestData.Piece(2, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with { Call = RoleCall.Watch });
        var archer = BoardTestData.Piece(3, BoardSide.West, new Hex(4, 4), BoardTestData.ArcherStats() with { Call = RoleCall.Volley });
        var shover = BoardTestData.Piece(4, BoardSide.West, new Hex(2, 6), BoardTestData.ArcherStats() with { Call = RoleCall.Shove });
        var skirmisher = BoardTestData.Piece(5, BoardSide.West, new Hex(2, 8), BoardTestData.Stats() with { Call = RoleCall.Skirmish });
        var alreadySpent = BoardTestData.Piece(6, BoardSide.West, new Hex(1, 1), BoardTestData.Stats() with { Call = RoleCall.Watch });
        alreadySpent.CallSpent = true;
        var watcherB = BoardTestData.Piece(7, BoardSide.West, new Hex(1, 3), BoardTestData.Stats() with { Call = RoleCall.Watch });
        var watcherC = BoardTestData.Piece(8, BoardSide.West, new Hex(1, 5), BoardTestData.Stats() with { Call = RoleCall.Watch });
        var enemyByWatcher = BoardTestData.Piece(9, BoardSide.East, new Hex(5, 2));
        var enemyByArcher = BoardTestData.Piece(10, BoardSide.East, new Hex(5, 4));
        var enemyFar = BoardTestData.Piece(11, BoardSide.East, new Hex(6, 6));
        var match = BoardTestData.Match(new[]
        {
            noCall, watcher, archer, shover, skirmisher, alreadySpent, watcherB, watcherC,
            enemyByWatcher, enemyByArcher, enemyFar,
        }, seed: 99);

        var diceBefore = match.DiceState;
        var invalid = new (BoardCommand Command, BoardRefusal Expected)[]
        {
            (BoardCommand.Guard(BoardSide.West, 2, facing: -2), BoardRefusal.NoSuchFacing),
            (BoardCommand.Guard(BoardSide.West, 2, facing: 6), BoardRefusal.NoSuchFacing),
            (BoardCommand.Guard(BoardSide.West, 1, call: true), BoardRefusal.NoCall),
            (BoardCommand.Attack(BoardSide.West, 2, 9, call: true), BoardRefusal.NoCall),
            (BoardCommand.Guard(BoardSide.West, 3, call: true), BoardRefusal.NoCall),
            (BoardCommand.Attack(BoardSide.West, 3, 10, call: true), BoardRefusal.NoCall),
            (BoardCommand.Attack(BoardSide.West, 4, 11, call: true), BoardRefusal.NoCall),
            (BoardCommand.Guard(BoardSide.West, 5, call: true), BoardRefusal.NoCall),
            (BoardCommand.Guard(BoardSide.West, 6, call: true), BoardRefusal.NoCall),
        };

        foreach (var (command, expected) in invalid)
        {
            var events = BoardTestData.Apply(match, command, out var refusal);

            Assert.AreEqual(expected, refusal, $"Unexpected refusal for {command}.");
            Assert.AreEqual(0, events.Count);
            Assert.AreEqual(diceBefore, match.DiceState);
            Assert.AreEqual(2, match.CallsOf(BoardSide.West));
        }

        BoardTestData.MustApply(match, BoardCommand.Guard(BoardSide.West, 7, call: true));
        BoardTestData.MustApply(match, BoardCommand.Guard(BoardSide.West, 8, call: true));
        var noCallsLeftEvents = BoardTestData.Apply(match, BoardCommand.Guard(BoardSide.West, 2, call: true), out var noCallsLeft);

        Assert.AreEqual(BoardRefusal.NoCall, noCallsLeft);
        Assert.AreEqual(0, noCallsLeftEvents.Count);
        Assert.AreEqual(diceBefore, match.DiceState);
        Assert.IsFalse(watcher.Done);
    }

    [TestMethod]
    public void Guard_WithExplicitFacing_TurnsToChosenDirectionAndToStringNamesBothFields()
    {
        var plainGuarder = BoardTestData.Piece(1, BoardSide.West, new Hex(5, 4), BoardTestData.Stats() with { Call = RoleCall.Watch });
        var callGuarder = BoardTestData.Piece(2, BoardSide.West, new Hex(5, 6), BoardTestData.Stats() with { Call = RoleCall.Watch });
        var enemy = BoardTestData.Piece(3, BoardSide.East, new Hex(3, 4));
        var match = BoardTestData.Match(new[] { plainGuarder, callGuarder, enemy });

        var plainCmd = BoardCommand.Guard(BoardSide.West, 1, facing: 1);
        var callCmd = BoardCommand.Guard(BoardSide.West, 2, facing: 5, call: true);
        var attackCmd = BoardCommand.Attack(BoardSide.West, 1, 3, call: true);

        StringAssert.Contains(plainCmd.ToString(), "facing 1");
        Assert.IsFalse(plainCmd.ToString().Contains("call"));
        StringAssert.Contains(callCmd.ToString(), "facing 5");
        StringAssert.Contains(callCmd.ToString(), "call");
        StringAssert.Contains(attackCmd.ToString(), "call");

        var plainEvents = BoardTestData.MustApply(match, plainCmd);
        var callEvents = BoardTestData.MustApply(match, callCmd);

        Assert.AreEqual(1, plainGuarder.Facing);
        Assert.IsTrue(plainGuarder.Guarding);
        Assert.IsFalse(plainGuarder.Watching);
        Assert.AreEqual(0, plainEvents.OfType<CallSpent>().Count());
        Assert.AreEqual(new SquadGuarded(1, 1), plainEvents.OfType<SquadGuarded>().Single());

        Assert.AreEqual(5, callGuarder.Facing);
        Assert.IsTrue(callGuarder.Guarding);
        Assert.IsTrue(callGuarder.Watching);
        Assert.AreEqual(new CallSpent(2, RoleCall.Watch), callEvents[0]);
        Assert.AreEqual(new SquadGuarded(2, 5), callEvents[1]);
    }

    [TestMethod]
    public void Watch_EnemyEndsMoveInFront_StrikesWithPenaltyEndsWatchKeepsGuardAndIgnoresSecondMover()
    {
        var watcher = BoardTestData.Piece(1, BoardSide.West, new Hex(5, 2), BoardTestData.Stats() with
        {
            Figures = 1,
            HpPerFigure = 50,
            Attack = 10,
            StrikeBacks = 1,
            Call = RoleCall.Watch,
        });
        var firstMover = BoardTestData.Piece(2, BoardSide.East, new Hex(8, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 50, Move = 4, StrikeBacks = 1 });
        var secondMover = BoardTestData.Piece(3, BoardSide.East, new Hex(7, 1), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 50, Move = 4, StrikeBacks = 1 });
        var match = BoardTestData.Match(new[] { watcher, firstMover, secondMover }, seed: BoardTestData.SeedWithoutExtremes(4));

        BoardTestData.MustApply(match, BoardCommand.Guard(BoardSide.West, 1, facing: 0, call: true));
        BoardTestData.MustApply(match, BoardCommand.EndTurn(BoardSide.West));

        var firstEvents = BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.East, 2, new Hex(6, 2)));
        var secondEvents = BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.East, 3, new Hex(5, 1)));

        var strike = firstEvents.OfType<StrikeRolled>().Single();
        Assert.AreEqual(StrikeKind.Watch, strike.Kind);
        Assert.AreEqual(1, strike.AttackerId);
        Assert.AreEqual(2, strike.TargetId);
        Assert.AreEqual(10 - BoardTestData.Rules.WatchAttack, strike.Bonus);
        Assert.AreEqual(1, watcher.StrikeBacks);
        Assert.IsFalse(watcher.Watching);
        Assert.IsTrue(watcher.Guarding);
        Assert.AreEqual(0, secondEvents.OfType<StrikeRolled>().Count());
    }

    [TestMethod]
    public void Watch_SetSpearWatcherHitsCharger_AppliesSetSpearPercentWithoutPenaltyAndCancelsCharge()
    {
        var spear = BoardTestData.Piece(1, BoardSide.West, new Hex(5, 2), BoardTestData.Stats() with
        {
            Figures = 1,
            HpPerFigure = 50,
            Attack = 40,
            Melee = BoardTestData.LightMelee(6, DamageKind.Pierce, WeaponFamily.Polearm),
            SetsSpear = true,
            SetSpearPercent = 50,
            StrikeBacks = 1,
            Call = RoleCall.Watch,
        });
        var charger = BoardTestData.Piece(2, BoardSide.East, new Hex(9, 2), BoardTestData.Stats() with
        {
            Figures = 1,
            HpPerFigure = 50,
            Attack = 40,
            Move = 6,
            Melee = BoardTestData.HeavyMelee(10),
            ChargePercent = 50,
            ChargeStaggerPercent = 100,
            StrikeBacks = 0,
        });
        var match = BoardTestData.Match(new[] { spear, charger }, seed: BoardTestData.SeedWithoutExtremes(4));

        BoardTestData.MustApply(match, BoardCommand.Guard(BoardSide.West, 1, facing: 0, call: true));
        BoardTestData.MustApply(match, BoardCommand.EndTurn(BoardSide.West));

        var moveEvents = BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.East, 2, new Hex(6, 2)));
        var attackEvents = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.East, 2, 1));

        var watch = moveEvents.OfType<StrikeRolled>().Single();
        Assert.AreEqual(StrikeKind.Watch, watch.Kind);
        Assert.AreEqual(40, watch.Bonus);
        Assert.AreEqual(9, watch.Damage);
        Assert.AreEqual(new Hex(6, 2), charger.TurnStart);

        var attack = attackEvents.OfType<StrikeRolled>().First(s => s.Kind == StrikeKind.Attack);
        Assert.IsFalse(attack.Charged);
        Assert.AreEqual(10, attack.Damage);
    }

    [TestMethod]
    public void Watch_MoverFromBehind_DoesNotTriggerAndKeepsWatchForFrontMover()
    {
        var watcher = BoardTestData.Piece(1, BoardSide.West, new Hex(5, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 50, Attack = 40, Call = RoleCall.Watch });
        var behind = BoardTestData.Piece(2, BoardSide.East, new Hex(2, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 50, Move = 4 });
        var front = BoardTestData.Piece(3, BoardSide.East, new Hex(8, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 50, Move = 4 });
        var match = BoardTestData.Match(new[] { watcher, behind, front }, seed: BoardTestData.SeedWithoutExtremes(4));

        BoardTestData.MustApply(match, BoardCommand.Guard(BoardSide.West, 1, facing: 0, call: true));
        BoardTestData.MustApply(match, BoardCommand.EndTurn(BoardSide.West));

        var behindEvents = BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.East, 2, new Hex(4, 2)));
        Assert.AreEqual(0, behindEvents.OfType<StrikeRolled>().Count());
        Assert.IsTrue(watcher.Watching);

        var frontEvents = BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.East, 3, new Hex(6, 2)));
        Assert.AreEqual(1, frontEvents.OfType<StrikeRolled>().Count(s => s.Kind == StrikeKind.Watch));
        Assert.IsFalse(watcher.Watching);
    }

    [TestMethod]
    public void Watch_NoStrikeBackLeftOrStaggeredWatcher_DoesNotTrigger()
    {
        var drainedWatcher = BoardTestData.Piece(1, BoardSide.West, new Hex(5, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 100, Attack = 40, StrikeBacks = 1, Call = RoleCall.Watch });
        var drainer = BoardTestData.Piece(2, BoardSide.East, new Hex(6, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 100, Attack = 0, Melee = BoardTestData.LightMelee(1) });
        var moverA = BoardTestData.Piece(3, BoardSide.East, new Hex(7, 1), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 100, Move = 4 });
        var matchA = BoardTestData.Match(new[] { drainedWatcher, drainer, moverA }, seed: BoardTestData.SeedWithoutExtremes(12));

        BoardTestData.MustApply(matchA, BoardCommand.Guard(BoardSide.West, 1, facing: 0, call: true));
        BoardTestData.MustApply(matchA, BoardCommand.EndTurn(BoardSide.West));
        BoardTestData.MustApply(matchA, BoardCommand.Attack(BoardSide.East, 2, 1));
        var moveEventsA = BoardTestData.MustApply(matchA, BoardCommand.Move(BoardSide.East, 3, new Hex(5, 1)));

        Assert.AreEqual(0, drainedWatcher.StrikeBacks);
        Assert.AreEqual(0, moveEventsA.OfType<StrikeRolled>().Count());

        var staggeredWatcher = BoardTestData.Piece(1, BoardSide.West, new Hex(5, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 100, Attack = 40, StrikeBacks = 1, Call = RoleCall.Watch });
        var stunner = BoardTestData.Piece(2, BoardSide.East, new Hex(4, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 100, Attack = 40, Melee = BoardTestData.HeavyMelee(2), StunPercent = 100 });
        var moverB = BoardTestData.Piece(3, BoardSide.East, new Hex(8, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 100, Move = 4 });
        var matchB = BoardTestData.Match(new[] { staggeredWatcher, stunner, moverB }, seed: BoardTestData.SeedWithoutExtremes(4));

        BoardTestData.MustApply(matchB, BoardCommand.Guard(BoardSide.West, 1, facing: 0, call: true));
        BoardTestData.MustApply(matchB, BoardCommand.EndTurn(BoardSide.West));
        BoardTestData.MustApply(matchB, BoardCommand.Attack(BoardSide.East, 2, 1));
        var moveEventsB = BoardTestData.MustApply(matchB, BoardCommand.Move(BoardSide.East, 3, new Hex(6, 2)));

        Assert.IsTrue(staggeredWatcher.Staggered);
        Assert.IsFalse(staggeredWatcher.Guarding);
        Assert.IsFalse(staggeredWatcher.Watching);
        Assert.AreEqual(0, moveEventsB.OfType<StrikeRolled>().Count());
    }

    [TestMethod]
    public void Volley_TwoWoundingDice_PinsTargetEndsGuardWatchAndTakesStrikeBackAndNerve()
    {
        var archer = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 2), BoardTestData.ArcherStats() with
        {
            Figures = 2,
            Attack = 40,
            Missile = BoardTestData.Crossbow(range: 6, damage: 1),
            Call = RoleCall.Volley,
        });
        var target = BoardTestData.Piece(2, BoardSide.East, new Hex(6, 2), BoardTestData.Stats() with
        {
            Figures = 4,
            HpPerFigure = 20,
            MaxNerve = 10,
            StrikeBacks = 1,
            Call = RoleCall.Watch,
        });
        var match = BoardTestData.Match(new[] { archer, target }, seed: BoardTestData.SeedWithoutExtremes(4), first: BoardSide.East);

        BoardTestData.MustApply(match, BoardCommand.Guard(BoardSide.East, 2, facing: 3, call: true));
        BoardTestData.MustApply(match, BoardCommand.EndTurn(BoardSide.East));
        var events = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2, call: true));

        Assert.AreEqual(new CallSpent(1, RoleCall.Volley), events[0]);
        Assert.IsTrue(events.OfType<SquadPinned>().Contains(new SquadPinned(2)));
        Assert.IsFalse(target.Guarding);
        Assert.IsFalse(target.Watching);
        Assert.AreEqual(1, target.StrikeBacks);
        Assert.AreEqual(8, target.Nerve);
    }

    [TestMethod]
    public void Volley_Limits_SingleHitDoesNotPinAndNerveStopsAtFloorAndStrikeBacksAtZero()
    {
        var oneDie = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 2), BoardTestData.ArcherStats() with
        {
            Figures = 1,
            Attack = 40,
            Missile = BoardTestData.Crossbow(range: 6, damage: 1),
            Call = RoleCall.Volley,
        });
        var twoDice = BoardTestData.Piece(2, BoardSide.West, new Hex(2, 5), BoardTestData.ArcherStats() with
        {
            Figures = 2,
            Attack = 40,
            Missile = BoardTestData.Crossbow(range: 6, damage: 1),
            Call = RoleCall.Volley,
        });
        var unpinned = BoardTestData.Piece(3, BoardSide.East, new Hex(6, 2), BoardTestData.Stats() with
        {
            Figures = 4,
            HpPerFigure = 20,
            MaxNerve = 10,
            StrikeBacks = 1,
            Call = RoleCall.Watch,
        });
        var lowNerve = BoardTestData.Piece(4, BoardSide.East, new Hex(6, 5), BoardTestData.Stats() with
        {
            Figures = 4,
            HpPerFigure = 20,
            MaxNerve = 10,
            StrikeBacks = 0,
        });
        lowNerve.Nerve = 3;
        var match = BoardTestData.Match(new[] { oneDie, twoDice, unpinned, lowNerve }, seed: BoardTestData.SeedWithoutExtremes(8), first: BoardSide.East);

        BoardTestData.MustApply(match, BoardCommand.Guard(BoardSide.East, 3, facing: 3, call: true));
        BoardTestData.MustApply(match, BoardCommand.EndTurn(BoardSide.East));

        var missPin = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 3, call: true));
        var floorPin = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 2, 4, call: true));

        Assert.AreEqual(0, missPin.OfType<SquadPinned>().Count());
        Assert.IsTrue(unpinned.Guarding);
        Assert.IsTrue(unpinned.Watching);
        Assert.AreEqual(2, unpinned.StrikeBacks);
        Assert.AreEqual(10, unpinned.Nerve);

        Assert.IsTrue(floorPin.OfType<SquadPinned>().Contains(new SquadPinned(4)));
        Assert.AreEqual(0, lowNerve.StrikeBacks);
        Assert.AreEqual(BoardTestData.Rules.NerveFloorOfFear, lowNerve.Nerve);
    }

    [TestMethod]
    public void Shove_WoundingMeleeAttack_PushesTargetStraightBackAndKeepsFacing()
    {
        var shover = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with
        {
            Figures = 1,
            HpPerFigure = 50,
            Attack = 40,
            Melee = BoardTestData.HeavyMelee(2),
            Call = RoleCall.Shove,
        });
        var target = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with { Figures = 4, HpPerFigure = 20, StrikeBacks = 0 });
        target.Facing = 2;
        var match = BoardTestData.Match(new[] { shover, target }, seed: BoardTestData.SeedWithoutExtremes(2));

        var events = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2, call: true));

        Assert.AreEqual(new CallSpent(1, RoleCall.Shove), events[0]);
        Assert.IsTrue(events.OfType<SquadPushed>().Contains(new SquadPushed(2, new Hex(5, 2), new Hex(6, 2), match.Find(2)!.Facing)));
        Assert.AreEqual(new Hex(6, 2), target.Hex);
        Assert.AreEqual(2, target.Facing);
        Assert.IsFalse(target.Staggered);
    }

    [TestMethod]
    public void Shove_Limits_BlockedOffBoardTakenStaggersOnceAndGiantResistsNonGiant()
    {
        var shoverStats = BoardTestData.Stats() with
        {
            Figures = 1,
            HpPerFigure = 50,
            Attack = 40,
            Melee = BoardTestData.HeavyMelee(2),
            Call = RoleCall.Shove,
        };
        var targetStats = BoardTestData.Stats() with { Figures = 4, HpPerFigure = 20, StrikeBacks = 0 };

        var blockedGrid = new BoardGrid(16, 9, new Dictionary<Hex, HexKind>
        {
            [new Hex(6, 2)] = HexKind.Blocked,
            [new Hex(5, 3)] = HexKind.Blocked,
        });
        var shover1 = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), shoverStats);
        var shover2 = BoardTestData.Piece(2, BoardSide.West, new Hex(4, 1), shoverStats);
        var againstRock = BoardTestData.Piece(3, BoardSide.East, new Hex(5, 2), targetStats);
        againstRock.Guarding = true;
        againstRock.Watching = true;
        var blockedMatch = BoardTestData.Match(new[] { shover1, shover2, againstRock }, grid: blockedGrid, seed: BoardTestData.SeedWithoutExtremes(6));

        var firstBlocked = BoardTestData.MustApply(blockedMatch, BoardCommand.Attack(BoardSide.West, 1, 3, call: true));
        var secondBlocked = BoardTestData.MustApply(blockedMatch, BoardCommand.Attack(BoardSide.West, 2, 3, call: true));

        Assert.AreEqual(new Hex(5, 2), againstRock.Hex);
        Assert.IsTrue(againstRock.Staggered);
        Assert.IsFalse(againstRock.Guarding);
        Assert.IsFalse(againstRock.Watching);
        Assert.AreEqual(1, firstBlocked.OfType<SquadStaggered>().Count());
        Assert.AreEqual(0, firstBlocked.OfType<SquadPushed>().Count());
        Assert.AreEqual(0, secondBlocked.OfType<SquadStaggered>().Count());
        Assert.AreEqual(0, secondBlocked.OfType<SquadPushed>().Count());

        var edgeShover = BoardTestData.Piece(1, BoardSide.West, new Hex(14, 2), shoverStats);
        var edgeTarget = BoardTestData.Piece(2, BoardSide.East, new Hex(15, 2), targetStats);
        var crowdShover = BoardTestData.Piece(3, BoardSide.West, new Hex(4, 5), shoverStats);
        var crowdTarget = BoardTestData.Piece(4, BoardSide.East, new Hex(5, 5), targetStats);
        var blocker = BoardTestData.Piece(5, BoardSide.East, new Hex(6, 5), targetStats);
        var edgeAndTakenMatch = BoardTestData.Match(new[] { edgeShover, edgeTarget, crowdShover, crowdTarget, blocker }, seed: BoardTestData.SeedWithoutExtremes(6));

        var edgeEvents = BoardTestData.MustApply(edgeAndTakenMatch, BoardCommand.Attack(BoardSide.West, 1, 2, call: true));
        var takenEvents = BoardTestData.MustApply(edgeAndTakenMatch, BoardCommand.Attack(BoardSide.West, 3, 4, call: true));

        Assert.IsTrue(edgeTarget.Staggered);
        Assert.AreEqual(new Hex(15, 2), edgeTarget.Hex);
        Assert.IsTrue(edgeEvents.OfType<SquadStaggered>().Contains(new SquadStaggered(2)));
        Assert.IsTrue(crowdTarget.Staggered);
        Assert.AreEqual(new Hex(5, 5), crowdTarget.Hex);
        Assert.IsTrue(takenEvents.OfType<SquadStaggered>().Contains(new SquadStaggered(4)));

        var man = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), shoverStats);
        var giant = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), targetStats with { DicePerFigure = 3 });
        var giantShover = BoardTestData.Piece(3, BoardSide.West, new Hex(4, 5), shoverStats with { DicePerFigure = 3 });
        var giantTarget = BoardTestData.Piece(4, BoardSide.East, new Hex(5, 5), targetStats with { DicePerFigure = 3 });
        var giantMatch = BoardTestData.Match(new[] { man, giant, giantShover, giantTarget }, grid: blockedGrid, seed: BoardTestData.SeedWithoutExtremes(10));

        var manVsGiant = BoardTestData.MustApply(giantMatch, BoardCommand.Attack(BoardSide.West, 1, 2, call: true));
        var giantVsGiant = BoardTestData.MustApply(giantMatch, BoardCommand.Attack(BoardSide.West, 3, 4, call: true));

        Assert.AreEqual(new Hex(5, 2), giant.Hex);
        Assert.IsFalse(giant.Staggered);
        Assert.AreEqual(0, manVsGiant.OfType<SquadPushed>().Count());
        Assert.AreEqual(0, manVsGiant.OfType<SquadStaggered>().Count());
        Assert.AreEqual(new Hex(6, 5), giantTarget.Hex);
        Assert.IsTrue(giantVsGiant.OfType<SquadPushed>().Contains(new SquadPushed(4, new Hex(5, 5), new Hex(6, 5), 3)));
    }

    [TestMethod]
    public void Skirmish_AttackThenMove_SkipsPartingAllowsOneMoveTriggersWatchAndClearsAtTurnEnd()
    {
        var rider = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with
        {
            Figures = 1,
            HpPerFigure = 50,
            Attack = 40,
            Move = 6,
            Melee = BoardTestData.HeavyMelee(2),
            SlipsAway = false,
            Call = RoleCall.Skirmish,
        });
        var foot = BoardTestData.Piece(2, BoardSide.West, new Hex(4, 6), BoardTestData.Stats() with
        {
            Figures = 1,
            HpPerFigure = 50,
            Attack = 40,
            Move = 3,
            Melee = BoardTestData.HeavyMelee(2),
            Call = RoleCall.Skirmish,
        });
        var engaged = BoardTestData.Piece(3, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 50, Attack = 0, StrikeBacks = 2 });
        var watcher = BoardTestData.Piece(4, BoardSide.East, new Hex(2, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 50, Attack = 40, StrikeBacks = 1, Call = RoleCall.Watch });
        var dummy = BoardTestData.Piece(5, BoardSide.East, new Hex(5, 6), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 50, StrikeBacks = 0 });
        var match = BoardTestData.Match(new[] { rider, foot, engaged, watcher, dummy }, seed: BoardTestData.SeedWithoutExtremes(10), first: BoardSide.East);

        BoardTestData.MustApply(match, BoardCommand.Guard(BoardSide.East, 4, facing: 0, call: true));
        BoardTestData.MustApply(match, BoardCommand.EndTurn(BoardSide.East));

        var attackEvents = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 3, call: true));
        Assert.AreEqual(new CallSpent(1, RoleCall.Skirmish), attackEvents[0]);
        Assert.IsTrue(rider.Done);
        Assert.AreEqual(0, match.ActionsLeft(rider));
        Assert.AreEqual(3, rider.SkirmishSteps);
        Assert.IsTrue(match.CanAct(rider));
        Assert.IsTrue(match.MovesOf(rider).CanEndAt(new Hex(3, 2)));

        BoardTestData.Apply(match, BoardCommand.Guard(BoardSide.West, 1), out var guardRefusal);
        BoardTestData.Apply(match, BoardCommand.Attack(BoardSide.West, 1, 3), out var attackRefusal);
        Assert.AreEqual(BoardRefusal.TurnIsOver, guardRefusal);
        Assert.AreEqual(BoardRefusal.TurnIsOver, attackRefusal);

        var retreatEvents = BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 1, new Hex(3, 2)));
        Assert.AreEqual(0, retreatEvents.OfType<StrikeRolled>().Count(s => s.Kind == StrikeKind.Parting));
        Assert.AreEqual(1, engaged.StrikeBacks);
        Assert.AreEqual(1, retreatEvents.OfType<StrikeRolled>().Count(s => s.Kind == StrikeKind.Watch));
        Assert.AreEqual(0, rider.SkirmishSteps);
        Assert.IsFalse(match.CanAct(rider));

        BoardTestData.Apply(match, BoardCommand.Move(BoardSide.West, 1, new Hex(3, 1)), out var secondMoveRefusal);
        Assert.AreEqual(BoardRefusal.TurnIsOver, secondMoveRefusal);

        BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 2, 5, call: true));
        Assert.AreEqual(2, foot.SkirmishSteps);
        BoardTestData.MustApply(match, BoardCommand.EndTurn(BoardSide.West));
        Assert.AreEqual(0, foot.SkirmishSteps);
    }

    [TestMethod]
    public void Bow_StrikesWith_ReturnsOneOneTwoAndThrownAndMeleeStayOneTwoThree()
    {
        var bow = BoardTestData.Bow();
        var thrown = new PieceWeapon(WeaponFamily.Thrown, new DamageRoll(1, 6, 1), 3, DamageKind.Pierce);
        var melee = BoardTestData.LightMelee();

        Assert.AreEqual(0, bow.StrikesWith(0));
        Assert.AreEqual(1, bow.StrikesWith(1));
        Assert.AreEqual(1, bow.StrikesWith(2));
        Assert.AreEqual(2, bow.StrikesWith(3));

        Assert.AreEqual(1, thrown.StrikesWith(1));
        Assert.AreEqual(2, thrown.StrikesWith(2));
        Assert.AreEqual(3, thrown.StrikesWith(3));
        Assert.AreEqual(1, melee.StrikesWith(1));
        Assert.AreEqual(2, melee.StrikesWith(2));
        Assert.AreEqual(3, melee.StrikesWith(3));

        var bowStats = BoardTestData.ArcherStats() with { Figures = 1, Attack = 40, Move = 4, Missile = BoardTestData.Bow(range: 7, damage: 1) };
        var standing = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 2), bowStats);
        var halfMoved = BoardTestData.Piece(2, BoardSide.West, new Hex(1, 4), bowStats);
        var fullMoved = BoardTestData.Piece(3, BoardSide.West, new Hex(1, 6), bowStats);
        var target = BoardTestData.Piece(4, BoardSide.East, new Hex(7, 4), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 100 });
        var match = BoardTestData.Match(new[] { standing, halfMoved, fullMoved, target }, seed: BoardTestData.SeedWithoutExtremes(10));

        var threeAp = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 4));
        BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 2, new Hex(3, 4)));
        var twoAp = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 2, 4));
        BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 3, new Hex(4, 6)));
        var oneAp = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 3, 4));

        Assert.AreEqual(2, threeAp.OfType<StrikeRolled>().Count());
        Assert.AreEqual(1, twoAp.OfType<StrikeRolled>().Count());
        Assert.AreEqual(1, oneAp.OfType<StrikeRolled>().Count());
    }

    [TestMethod]
    public void Clone_AndReplayWithCalls_CopyNewStateAndGiveIdenticalEvents()
    {
        BoardMatch Build()
        {
            var rider = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with { Move = 6, Call = RoleCall.Skirmish });
            var archer = BoardTestData.Piece(2, BoardSide.West, new Hex(1, 4), BoardTestData.ArcherStats() with { Call = RoleCall.Volley });
            var watcher = BoardTestData.Piece(3, BoardSide.East, new Hex(2, 2), BoardTestData.Stats() with { Call = RoleCall.Watch });
            var shover = BoardTestData.Piece(4, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with { Call = RoleCall.Shove });
            return BoardTestData.Match(new[] { rider, archer, watcher, shover }, seed: 20261203, first: BoardSide.East);
        }

        var firstHalf = new[]
        {
            BoardCommand.Guard(BoardSide.East, 3, facing: 0, call: true),
            BoardCommand.EndTurn(BoardSide.East),
            BoardCommand.Attack(BoardSide.West, 1, 4, call: true),
        };
        var secondHalf = new[]
        {
            BoardCommand.Move(BoardSide.West, 1, new Hex(3, 2)),
            BoardCommand.Attack(BoardSide.West, 2, 4, call: true),
            BoardCommand.EndTurn(BoardSide.West),
            BoardCommand.Attack(BoardSide.East, 4, 1, call: true),
            BoardCommand.EndTurn(BoardSide.East),
        };

        var matchA = Build();
        var matchB = Build();
        var eventsA = new List<BoardEvent>();
        var eventsB = new List<BoardEvent>();

        foreach (var command in firstHalf)
        {
            matchA.Apply(command, eventsA);
            matchB.Apply(command, eventsB);
        }

        var clone = matchA.Clone();
        Assert.AreEqual(matchA.CallsOf(BoardSide.West), clone.CallsOf(BoardSide.West));
        Assert.AreEqual(matchA.Find(1)!.SkirmishSteps, clone.Find(1)!.SkirmishSteps);
        Assert.AreEqual(matchA.Find(1)!.CallSpent, clone.Find(1)!.CallSpent);
        Assert.AreEqual(matchA.Find(3)!.Watching, clone.Find(3)!.Watching);

        var cloneEvents = new List<BoardEvent>(eventsA);
        foreach (var command in secondHalf)
        {
            matchA.Apply(command, eventsA);
            matchB.Apply(command, eventsB);
            clone.Apply(command, cloneEvents);
        }

        AssertEventsEqual(eventsA, eventsB);
        AssertEventsEqual(eventsA, cloneEvents);
        Assert.AreEqual(matchA.DiceState, matchB.DiceState);
        Assert.AreEqual(matchA.DiceState, clone.DiceState);
    }

    [TestMethod]
    public void Ai_FortyMatchesWithCallsOnBothSides_EndWithNoRefusedOrder()
    {
        var totalCalls = 0;
        for (uint seed = 1; seed <= 40; seed++)
        {
            var west = TestArmy(giant: seed % 2 == 0);
            var east = TestArmy(giant: seed % 3 == 0);
            var events = PlayAiMatch(west, east, seed, seed % 2 == 0 ? BoardSide.West : BoardSide.East, calls: true);
            totalCalls += events.OfType<CallSpent>().Count();
        }

        Assert.IsTrue(totalCalls > 0, "Expected the AI to spend calls across 40 matches.");

        var noCallEvents = PlayAiMatch(TestArmy(giant: false), TestArmy(giant: false), seed: 101, BoardSide.West, calls: false);
        Assert.AreEqual(0, noCallEvents.OfType<CallSpent>().Count());
    }

    private static IReadOnlyList<PieceStats> TestArmy(bool giant) => new[]
    {
        BoardTestData.Stats() with { TroopId = "line", Cost = 100, Defence = 14, ShieldDefence = 2, HoldsLine = true, Call = RoleCall.Watch },
        BoardTestData.Stats() with
        {
            TroopId = "spear",
            Cost = 110,
            Melee = BoardTestData.LightMelee(6, DamageKind.Pierce, WeaponFamily.Polearm),
            SetsSpear = true,
            SetSpearPercent = 40,
            SetSpearRearPercent = 40,
            Call = RoleCall.Watch,
        },
        BoardTestData.ArcherStats() with { TroopId = "bowman", Cost = 105, Move = 3, Call = RoleCall.Volley },
        giant
            ? BoardTestData.Stats() with { TroopId = "troll", Cost = 180, Figures = 1, HpPerFigure = 60, DicePerFigure = 3, Beast = true, Melee = BoardTestData.HeavyMelee(11), StrikeBacks = 2, Call = RoleCall.Shove }
            : BoardTestData.Stats() with { TroopId = "shock", Cost = 120, Melee = BoardTestData.HeavyMelee(10), Call = RoleCall.Shove },
        BoardTestData.Stats() with { TroopId = "cavalry", Cost = 130, Mounted = true, Move = 6, ChargePercent = 35, Call = RoleCall.Skirmish },
        BoardTestData.ArcherStats() with
        {
            TroopId = "skirmisher",
            Cost = 95,
            Move = 4,
            SlipsAway = true,
            Missile = new PieceWeapon(WeaponFamily.Thrown, new DamageRoll(1, 6, 1), 3, DamageKind.Pierce),
            Call = RoleCall.Skirmish,
        },
    };

    private static List<BoardEvent> PlayAiMatch(IReadOnlyList<PieceStats> west, IReadOnlyList<PieceStats> east, uint seed, BoardSide first, bool calls)
    {
        var rules = BoardRules.Default;
        var grid = new BoardGrid(rules.BoardWidth, rules.BoardHeight, BoardScatter.Lay(rules, BoardSetup.Stones(rules), seed));
        var match = BoardSetup.Create(rules, west, east, grid, seed, first);
        var minds = new[] { new BoardAi(BoardAiLevel.Captain, seed + 1, calls), new BoardAi(BoardAiLevel.Captain, seed + 2, calls) };
        var events = new List<BoardEvent>();
        var orders = 0;
        while (!match.IsOver && orders < MostOrders)
        {
            foreach (var command in minds[(int)match.ActiveSide].Next(match))
            {
                if (match.IsOver || (command.PieceId >= 0 && !match.Find(command.PieceId)!.OnBoard))
                    continue;

                Assert.AreEqual(BoardRefusal.None, match.Apply(command, events), $"Seed {seed}: AI gave refused order {command}.");
                orders++;
            }
        }

        Assert.IsTrue(match.IsOver, $"Seed {seed}: match did not end after {orders} orders.");
        return events;
    }

    private static void AssertEventsEqual(IReadOnlyList<BoardEvent> expected, IReadOnlyList<BoardEvent> actual)
    {
        Assert.AreEqual(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            if (expected[i] is StrikeRolled eStrike && actual[i] is StrikeRolled aStrike)
            {
                Assert.AreEqual(eStrike.AttackerId, aStrike.AttackerId);
                Assert.AreEqual(eStrike.TargetId, aStrike.TargetId);
                Assert.AreEqual(eStrike.Kind, aStrike.Kind);
                Assert.AreEqual(eStrike.Bonus, aStrike.Bonus);
                Assert.AreEqual(eStrike.Defence, aStrike.Defence);
                Assert.AreEqual(eStrike.HpAfter, aStrike.HpAfter);
                CollectionAssert.AreEqual(eStrike.Dice.ToList(), aStrike.Dice.ToList());
            }
            else if (expected[i] is SquadMoved eMove && actual[i] is SquadMoved aMove)
            {
                Assert.AreEqual(eMove.PieceId, aMove.PieceId);
                Assert.AreEqual(eMove.Facing, aMove.Facing);
                CollectionAssert.AreEqual(eMove.Path.ToList(), aMove.Path.ToList());
            }
            else
            {
                Assert.AreEqual(expected[i], actual[i], $"Event {i} differed.");
            }
        }
    }
}
