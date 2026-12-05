using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Domain;

/// <summary>Nerve, rout, rally, fear floor, bleed and poison, stones, win conditions and replay determinism.</summary>
[TestClass]
public class BoardMatchEndTests
{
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
                Assert.AreEqual(eStrike.Missile, aStrike.Missile);
                Assert.AreEqual(eStrike.Charged, aStrike.Charged);
                Assert.AreEqual(eStrike.Flank, aStrike.Flank);
                Assert.AreEqual(eStrike.Bonus, aStrike.Bonus);
                Assert.AreEqual(eStrike.Defence, aStrike.Defence);
                Assert.AreEqual(eStrike.HpAfter, aStrike.HpAfter);
                Assert.AreEqual(eStrike.FiguresBefore, aStrike.FiguresBefore);
                Assert.AreEqual(eStrike.FiguresAfter, aStrike.FiguresAfter);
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

    [TestMethod]
    public void Nerve_FiguresFall_LosesOneNervePerFallenFigure()
    {
        var attacker = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with { Figures = 1, Attack = 40, Melee = BoardTestData.HeavyMelee(20) });
        var target = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with { Figures = 4, HpPerFigure = 10, MaxNerve = 10, StrikeBacks = 0 });
        var match = BoardTestData.Match(new[] { attacker, target }, seed: BoardTestData.SeedWithoutExtremes(2));

        var events = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2));

        Assert.AreEqual(8, target.Nerve);
        Assert.IsTrue(events.OfType<NerveChanged>().Contains(new NerveChanged(2, -2, 8)));
    }

    [TestMethod]
    public void Nerve_FriendlySquadFalls_ShakesFriendsWithinTwoHexesOnlyAndRewardsKiller()
    {
        var killer = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with { Figures = 1, Attack = 40, MaxNerve = 10, Melee = BoardTestData.HeavyMelee(20) });
        killer.Nerve = 7;
        var victim = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 10 });
        var nearFriend = BoardTestData.Piece(3, BoardSide.East, new Hex(7, 2), BoardTestData.Stats() with { MaxNerve = 10 });
        var farFriend = BoardTestData.Piece(4, BoardSide.East, new Hex(8, 2), BoardTestData.Stats() with { MaxNerve = 10 });
        var match = BoardTestData.Match(new[] { killer, victim, nearFriend, farFriend }, seed: BoardTestData.SeedWithoutExtremes(2));

        var events = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2));

        Assert.AreEqual(9, killer.Nerve);
        Assert.AreEqual(8, nearFriend.Nerve);
        Assert.AreEqual(10, farFriend.Nerve);
        Assert.IsTrue(events.OfType<SquadFell>().Contains(new SquadFell(2, 1)));
    }

    [TestMethod]
    public void Nerve_DropsToZero_SquadBreaksLeavesBoardAndShakesNearbyFriend()
    {
        var attacker = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with { Figures = 1, Attack = 40, Melee = BoardTestData.HeavyMelee(10) });
        var fragile = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with { Figures = 3, HpPerFigure = 10, MaxNerve = 1, StrikeBacks = 0 });
        var nearFriend = BoardTestData.Piece(3, BoardSide.East, new Hex(6, 2), BoardTestData.Stats() with { MaxNerve = 10 });
        var match = BoardTestData.Match(new[] { attacker, fragile, nearFriend }, seed: BoardTestData.SeedWithoutExtremes(2));

        var events = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2));

        Assert.IsFalse(fragile.OnBoard);
        Assert.AreEqual(0, fragile.Nerve);
        Assert.AreEqual(8, nearFriend.Nerve);
        Assert.IsTrue(events.OfType<SquadBroke>().Contains(new SquadBroke(2)));
    }

    [TestMethod]
    public void Nerve_HoldNerve_NeverLosesNerveAndNeverBreaks()
    {
        var attacker = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with { Figures = 1, Attack = 40, Melee = BoardTestData.HeavyMelee(10) });
        var steadfast = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with { Figures = 3, HpPerFigure = 10, MaxNerve = 1, HoldsNerve = true, StrikeBacks = 0 });
        var match = BoardTestData.Match(new[] { attacker, steadfast }, seed: BoardTestData.SeedWithoutExtremes(2));

        var events = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2));

        Assert.IsTrue(steadfast.OnBoard);
        Assert.AreEqual(1, steadfast.Nerve);
        Assert.AreEqual(0, events.OfType<SquadBroke>().Count());
    }

    [TestMethod]
    public void EndRound_RallyAura_RestoresOneNerveWithinRadiusUpToMax()
    {
        var banner = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with { MaxNerve = 10, RallyRadius = 2 });
        var near = BoardTestData.Piece(2, BoardSide.West, new Hex(6, 2), BoardTestData.Stats() with { MaxNerve = 10 });
        var far = BoardTestData.Piece(3, BoardSide.West, new Hex(7, 2), BoardTestData.Stats() with { MaxNerve = 10 });
        var enemy = BoardTestData.Piece(4, BoardSide.East, new Hex(14, 2));
        near.Nerve = 5;
        far.Nerve = 5;
        var match = BoardTestData.Match(new[] { banner, near, far, enemy });

        var events = BoardTestData.EndRound(match);

        Assert.AreEqual(6, near.Nerve);
        Assert.AreEqual(5, far.Nerve);
        Assert.AreEqual(10, banner.Nerve);
        Assert.IsTrue(events.OfType<NerveChanged>().Contains(new NerveChanged(2, 1, 6)));
    }

    [TestMethod]
    public void EndRound_SuppressAndDemoralize_StopAtFloorOfTwoAndNeverBreak()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 2));
        var scared = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 2), BoardTestData.Stats() with { MaxNerve = 10 });
        var alreadyLow = BoardTestData.Piece(3, BoardSide.East, new Hex(12, 2), BoardTestData.Stats() with { MaxNerve = 10 });
        scared.Nerve = 5;
        alreadyLow.Nerve = 1;
        scared.Effects.Add(new EffectRule(BoardEffect.Suppress, step: 3, cap: 5, rounds: 2));
        scared.Effects.Add(new EffectRule(BoardEffect.Demoralize, step: 3, cap: 5, rounds: 2));
        alreadyLow.Effects.Add(new EffectRule(BoardEffect.Demoralize, step: 3, cap: 5, rounds: 2));
        var match = BoardTestData.Match(new[] { west, scared, alreadyLow });

        var events = BoardTestData.EndRound(match);

        Assert.IsTrue(scared.OnBoard);
        Assert.AreEqual(2, scared.Nerve);
        Assert.IsTrue(alreadyLow.OnBoard);
        Assert.AreEqual(1, alreadyLow.Nerve);
        Assert.AreEqual(0, events.OfType<SquadBroke>().Count());
    }

    [TestMethod]
    public void EndRound_BleedAndPoison_TakeHpAndPoisonNeverTakesLastHp()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 2));
        var poisoned = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 10 });
        var bleeding = BoardTestData.Piece(3, BoardSide.East, new Hex(12, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 10 });
        poisoned.Hp = 3;
        bleeding.Hp = 3;
        poisoned.Effects.Add(new EffectRule(BoardEffect.Poison, step: 5, cap: 5, rounds: 1));
        bleeding.Effects.Add(new EffectRule(BoardEffect.Bleed, step: 5, cap: 5, rounds: 1));
        var match = BoardTestData.Match(new[] { west, poisoned, bleeding });

        var events = BoardTestData.EndRound(match);

        Assert.IsTrue(poisoned.OnBoard);
        Assert.AreEqual(1, poisoned.Hp);
        Assert.AreEqual(0, poisoned.Effects[BoardEffect.Poison]);
        Assert.IsFalse(bleeding.OnBoard);
        Assert.AreEqual(0, bleeding.Hp);
        Assert.IsTrue(events.OfType<EffectHurt>().Any(e => e.PieceId == 2 && e.Effect == BoardEffect.Poison && e.Damage == 2));
        Assert.IsTrue(events.OfType<SquadFell>().Contains(new SquadFell(3, -1)));
    }

    [TestMethod]
    public void EndRound_StandingStones_ScoreFromRoundTwoOnlyWhenUncontested()
    {
        var stones = new[] { new Hex(3, 2), new Hex(8, 2), new Hex(13, 2) };
        var onFirst = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 2));
        var besideSecond = BoardTestData.Piece(2, BoardSide.West, new Hex(7, 2));
        var contestingWest = BoardTestData.Piece(3, BoardSide.West, new Hex(12, 2));
        var contestingEast = BoardTestData.Piece(4, BoardSide.East, new Hex(14, 2));
        var match = BoardTestData.Match(new[] { onFirst, besideSecond, contestingWest, contestingEast }, stones: stones);

        Assert.AreEqual(BoardSide.West, match.HolderOf(stones[0]));
        Assert.AreEqual(BoardSide.West, match.HolderOf(stones[1]));
        Assert.IsNull(match.HolderOf(stones[2]));

        var roundOne = BoardTestData.EndRound(match);
        Assert.AreEqual(0, roundOne.OfType<StonesScored>().Count());
        Assert.AreEqual(0, match.PointsOf(BoardSide.West));

        var roundTwo = BoardTestData.EndRound(match);
        Assert.AreEqual(2, match.PointsOf(BoardSide.West));
        Assert.AreEqual(0, match.PointsOf(BoardSide.East));
        Assert.IsTrue(roundTwo.OfType<StonesScored>().Contains(new StonesScored(2, 0, 2, 0)));
    }

    [TestMethod]
    public void EndRound_FirstSideToPointsToWin_WinsByPointsReached()
    {
        var stones = new[] { new Hex(3, 2), new Hex(8, 2) };
        var west1 = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 2));
        var west2 = BoardTestData.Piece(2, BoardSide.West, new Hex(8, 2));
        var east = BoardTestData.Piece(3, BoardSide.East, new Hex(14, 2));
        var match = BoardTestData.Match(new[] { west1, west2, east }, stones: stones);

        for (var round = 1; round <= 6; round++)
            BoardTestData.EndRound(match);

        Assert.IsTrue(match.IsOver);
        Assert.AreEqual(10, match.PointsOf(BoardSide.West));
        Assert.AreEqual(new BoardResult(BoardSide.West, BoardEndReason.PointsReached), match.Result);
    }

    [TestMethod]
    public void EndRound_BothPassGoalUnequallyInSameRound_SideAheadWins()
    {
        var stones = new[] { new Hex(2, 2), new Hex(6, 2), new Hex(10, 2), new Hex(14, 2), new Hex(14, 6) };
        var west1 = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 2));
        var west2 = BoardTestData.Piece(2, BoardSide.West, new Hex(6, 2));
        var west3 = BoardTestData.Piece(3, BoardSide.West, new Hex(10, 2));
        var east1 = BoardTestData.Piece(4, BoardSide.East, new Hex(14, 2));
        var east2 = BoardTestData.Piece(5, BoardSide.East, new Hex(14, 6));
        var rules = BoardTestData.Rules with { PointsToWin = 2, FirstScoringRound = 2 };
        var match = BoardTestData.Match(new[] { west1, west2, west3, east1, east2 }, stones: stones, rules: rules);

        BoardTestData.EndRound(match);
        BoardTestData.EndRound(match);

        Assert.IsTrue(match.IsOver);
        Assert.AreEqual(3, match.PointsOf(BoardSide.West));
        Assert.AreEqual(2, match.PointsOf(BoardSide.East));
        Assert.AreEqual(new BoardResult(BoardSide.West, BoardEndReason.PointsReached), match.Result);
    }

    [TestMethod]
    public void EndRound_BothPassGoalTiedInSameRound_MatchContinuesUntilOneLeads()
    {
        var stones = new[] { new Hex(2, 2), new Hex(6, 2), new Hex(10, 2), new Hex(14, 2) };
        var west1 = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 2));
        var west2 = BoardTestData.Piece(2, BoardSide.West, new Hex(6, 2));
        var west3 = BoardTestData.Piece(3, BoardSide.West, new Hex(8, 2));
        var east1 = BoardTestData.Piece(4, BoardSide.East, new Hex(10, 2));
        var east2 = BoardTestData.Piece(5, BoardSide.East, new Hex(14, 2));
        var rules = BoardTestData.Rules with { PointsToWin = 2, FirstScoringRound = 2 };
        var match = BoardTestData.Match(new[] { west1, west2, west3, east1, east2 }, stones: stones, rules: rules);

        BoardTestData.EndRound(match);
        BoardTestData.EndRound(match);
        Assert.IsFalse(match.IsOver);
        Assert.AreEqual(2, match.PointsOf(BoardSide.West));
        Assert.AreEqual(2, match.PointsOf(BoardSide.East));

        BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 3, new Hex(9, 2)));
        BoardTestData.EndRound(match);
        Assert.IsTrue(match.IsOver);
        Assert.AreEqual(4, match.PointsOf(BoardSide.West));
        Assert.AreEqual(3, match.PointsOf(BoardSide.East));
        Assert.AreEqual(new BoardResult(BoardSide.West, BoardEndReason.PointsReached), match.Result);
    }

    [TestMethod]
    public void EndRound_RoundLimitReached_WinnerDecidedByPointsThenWorthThenDraw()
    {
        var stones = new[] { new Hex(3, 2) };
        var westScored = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 2), BoardTestData.Stats() with { Cost = 100 });
        var eastBehind = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 2), BoardTestData.Stats() with { Cost = 500 });
        var pointsMatch = BoardTestData.Match(new[] { westScored, eastBehind }, stones: stones);

        for (var round = 1; round <= BoardTestData.Rules.RoundLimit; round++)
            BoardTestData.EndRound(pointsMatch);

        Assert.AreEqual(new BoardResult(BoardSide.West, BoardEndReason.RoundLimit), pointsMatch.Result);

        var westWounded = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 2), BoardTestData.Stats() with { Cost = 200, Figures = 2, HpPerFigure = 10 });
        westWounded.Hp = 10;
        var eastWhole = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 2), BoardTestData.Stats() with { Cost = 150, Figures = 2, HpPerFigure = 10 });
        var worthMatch = BoardTestData.Match(new[] { westWounded, eastWhole });

        for (var round = 1; round <= BoardTestData.Rules.RoundLimit; round++)
            BoardTestData.EndRound(worthMatch);

        Assert.AreEqual(new BoardResult(BoardSide.East, BoardEndReason.RoundLimit), worthMatch.Result);

        var westEqual = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 2), BoardTestData.Stats() with { Cost = 100 });
        var eastEqual = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 2), BoardTestData.Stats() with { Cost = 100 });
        var drawMatch = BoardTestData.Match(new[] { westEqual, eastEqual });

        for (var round = 1; round <= BoardTestData.Rules.RoundLimit; round++)
            BoardTestData.EndRound(drawMatch);

        Assert.AreEqual(new BoardResult(null, BoardEndReason.RoundLimit), drawMatch.Result);
    }

    [TestMethod]
    public void Attack_RemovesLastEnemySquad_EndsMatchWithNoSquadsLeft()
    {
        var attacker = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with { Figures = 1, Attack = 40, Melee = BoardTestData.HeavyMelee(20) });
        var lastEnemy = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 10 });
        var match = BoardTestData.Match(new[] { attacker, lastEnemy }, seed: BoardTestData.SeedWithoutExtremes(2));

        var events = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2));
        BoardTestData.Apply(match, BoardCommand.EndTurn(BoardSide.West), out var afterEndRefusal);

        Assert.IsTrue(match.IsOver);
        Assert.AreEqual(new BoardResult(BoardSide.West, BoardEndReason.NoSquadsLeft), match.Result);
        Assert.IsTrue(events.OfType<MatchEnded>().Contains(new MatchEnded(new BoardResult(BoardSide.West, BoardEndReason.NoSquadsLeft))));
        Assert.AreEqual(BoardRefusal.MatchOver, afterEndRefusal);
    }

    [TestMethod]
    public void Apply_SameSeedAndCommands_ProducesIdenticalEventsTwiceAndOnClone()
    {
        BoardMatch BuildMatch()
        {
            var west1 = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 2), BoardTestData.Stats() with
            {
                Move = 4,
                MeleeEffects = new[] { new EffectRule(BoardEffect.Bleed, 2, 4, 2) },
                StunPercent = 30,
            });
            var west2 = BoardTestData.Piece(2, BoardSide.West, new Hex(2, 4), BoardTestData.ArcherStats());
            var east1 = BoardTestData.Piece(3, BoardSide.East, new Hex(6, 2), BoardTestData.Stats() with { ShieldDefence = 2, WardPercent = 25 });
            var east2 = BoardTestData.Piece(4, BoardSide.East, new Hex(7, 4), BoardTestData.Stats());
            return BoardTestData.Match(new[] { west1, west2, east1, east2 }, stones: new[] { new Hex(6, 2) }, seed: 20261203);
        }

        var firstHalf = new[]
        {
            BoardCommand.Move(BoardSide.West, 1, new Hex(5, 2)),
            BoardCommand.Attack(BoardSide.West, 1, 3),
            BoardCommand.Attack(BoardSide.West, 2, 3),
            BoardCommand.EndTurn(BoardSide.West),
        };
        var secondHalf = new[]
        {
            BoardCommand.Move(BoardSide.East, 4, new Hex(6, 3)),
            BoardCommand.Guard(BoardSide.East, 4),
            BoardCommand.EndTurn(BoardSide.East),
            BoardCommand.Guard(BoardSide.West, 2),
            BoardCommand.EndTurn(BoardSide.West),
            BoardCommand.EndTurn(BoardSide.East),
        };

        var matchA = BuildMatch();
        var matchB = BuildMatch();
        var eventsA = new List<BoardEvent>();
        var eventsB = new List<BoardEvent>();

        foreach (var command in firstHalf)
        {
            matchA.Apply(command, eventsA);
            matchB.Apply(command, eventsB);
        }

        var cloneA = matchA.Clone();
        var cloneEvents = new List<BoardEvent>(eventsA);

        foreach (var command in secondHalf)
        {
            matchA.Apply(command, eventsA);
            matchB.Apply(command, eventsB);
            cloneA.Apply(command, cloneEvents);
        }

        AssertEventsEqual(eventsA, eventsB);
        AssertEventsEqual(eventsA, cloneEvents);
        Assert.AreEqual(matchA.DiceState, matchB.DiceState);
        Assert.AreEqual(matchA.DiceState, cloneA.DiceState);
        Assert.AreEqual(matchA.PointsOf(BoardSide.West), cloneA.PointsOf(BoardSide.West));
        Assert.AreEqual(matchA.PointsOf(BoardSide.East), cloneA.PointsOf(BoardSide.East));
    }

    [TestMethod]
    public void HoldOf_AllStoneStates_ReturnsHoldAndKeepsHolderOfConsistent()
    {
        var freeStone = new Hex(2, 4);
        var westStone = new Hex(5, 4);
        var eastStone = new Hex(8, 4);
        var contestedStone = new Hex(11, 4);
        var fallenStone = new Hex(14, 4);
        var farStone = new Hex(14, 7);

        var westOn = BoardTestData.Piece(1, BoardSide.West, westStone);
        var eastBeside = BoardTestData.Piece(2, BoardSide.East, new Hex(9, 4));
        var contestWest = BoardTestData.Piece(3, BoardSide.West, new Hex(10, 4));
        var contestEast = BoardTestData.Piece(4, BoardSide.East, new Hex(12, 4));
        var offBoard = BoardTestData.Piece(5, BoardSide.West, fallenStone);
        offBoard.OnBoard = false;
        var twoAway = BoardTestData.Piece(6, BoardSide.West, new Hex(12, 7));

        var match = BoardTestData.Match(
            new[] { westOn, eastBeside, contestWest, contestEast, offBoard, twoAway },
            stones: new[] { freeStone, westStone, eastStone, contestedStone, fallenStone, farStone });

        StoneHold Live(Hex stone) => match.HoldOf(stone, piece => piece.OnBoard, piece => piece.Hex);

        Assert.AreEqual(StoneHold.Free, Live(freeStone));
        Assert.IsNull(match.HolderOf(freeStone));

        Assert.AreEqual(StoneHold.West, Live(westStone));
        Assert.AreEqual(BoardSide.West, match.HolderOf(westStone));

        Assert.AreEqual(StoneHold.East, Live(eastStone));
        Assert.AreEqual(BoardSide.East, match.HolderOf(eastStone));

        Assert.AreEqual(StoneHold.Contested, Live(contestedStone));
        Assert.IsNull(match.HolderOf(contestedStone));

        Assert.AreEqual(StoneHold.Free, Live(fallenStone));
        Assert.IsNull(match.HolderOf(fallenStone));

        Assert.AreEqual(StoneHold.Free, Live(farStone));
        Assert.IsNull(match.HolderOf(farStone));
    }

    [TestMethod]
    public void StartWorthOf_AfterConstructionAndExchange_ReflectsInitialAndExchangedWorth()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 4), BoardTestData.Stats() with { Cost = 120 });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 4), BoardTestData.Stats() with { Cost = 180 });
        var match = BoardTestData.Match(new[] { west, east });

        Assert.AreEqual(120, match.StartWorthOf(BoardSide.West));
        Assert.AreEqual(180, match.StartWorthOf(BoardSide.East));

        Assert.IsNotNull(match.Exchange(1, BoardTestData.Stats() with { Cost = 250 }));
        Assert.AreEqual(250, match.StartWorthOf(BoardSide.West));
        Assert.AreEqual(180, match.StartWorthOf(BoardSide.East));
    }
}
