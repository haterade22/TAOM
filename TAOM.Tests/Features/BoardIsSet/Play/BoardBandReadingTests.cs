using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;
using TAOM.Tests.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Play;

/// <summary>Pure arithmetic for the top band: scoring rounds, contested stones, win detection, worth ceiling and break warnings.</summary>
[TestClass]
public class BoardBandReadingTests
{
    private static readonly BoardRules Rules = new()
    {
        RoundLimit = 10,
        FirstScoringRound = 3,
        PointsToWin = 10,
        ArmyBreakPercent = 20,
    };

    [TestMethod]
    public void From_BeforeScoringRound_GainIsZeroAndNeitherSideWins()
    {
        var stones = new[] { StoneHold.West, StoneHold.West, StoneHold.East };

        var reading = BoardBandReading.From(Rules, round: 2, westPoints: 9, eastPoints: 0, westWorth: 100, eastWorth: 100, westStart: 100, eastStart: 100, stones);

        Assert.IsFalse(reading.Scoring);
        Assert.IsFalse(reading.FinalRound);
        Assert.AreEqual(0, reading.West.Gain);
        Assert.AreEqual(0, reading.East.Gain);
        Assert.IsFalse(reading.West.Wins);
        Assert.IsFalse(reading.East.Wins);
    }

    [TestMethod]
    public void From_FromScoringRound_ContestedAndFreeStonesScoreForNobody()
    {
        var stones = new[] { StoneHold.West, StoneHold.Contested, StoneHold.Free, StoneHold.East };

        var reading = BoardBandReading.From(Rules, round: 3, westPoints: 0, eastPoints: 0, westWorth: 100, eastWorth: 100, westStart: 100, eastStart: 100, stones);

        Assert.IsTrue(reading.Scoring);
        Assert.AreEqual(1, reading.West.Gain);
        Assert.AreEqual(1, reading.East.Gain);
    }

    [TestMethod]
    public void From_ExactlyAtTarget_LeadingSideWins()
    {
        var stones = new[] { StoneHold.West, StoneHold.West, StoneHold.Free };

        var reading = BoardBandReading.From(Rules, round: 6, westPoints: 8, eastPoints: 7, westWorth: 100, eastWorth: 100, westStart: 100, eastStart: 100, stones);

        Assert.IsTrue(reading.West.Wins);
        Assert.IsFalse(reading.East.Wins);
    }

    [TestMethod]
    public void From_TieAtOrOverTarget_NeitherSideWins()
    {
        var atTarget = BoardBandReading.From(Rules, round: 7, westPoints: 9, eastPoints: 8, westWorth: 100, eastWorth: 100, westStart: 100, eastStart: 100,
            new[] { StoneHold.West, StoneHold.East, StoneHold.East });
        var overTarget = BoardBandReading.From(Rules, round: 8, westPoints: 10, eastPoints: 9, westWorth: 100, eastWorth: 100, westStart: 100, eastStart: 100,
            new[] { StoneHold.West, StoneHold.East, StoneHold.East });

        Assert.IsFalse(atTarget.West.Wins);
        Assert.IsFalse(atTarget.East.Wins);
        Assert.IsFalse(overTarget.West.Wins);
        Assert.IsFalse(overTarget.East.Wins);
    }

    [TestMethod]
    public void From_BothOverTargetUnequally_HigherTotalWinsAndOtherDoesNot()
    {
        var stones = new[] { StoneHold.West, StoneHold.East, StoneHold.East };

        var reading = BoardBandReading.From(Rules, round: 8, westPoints: 10, eastPoints: 10, westWorth: 100, eastWorth: 100, westStart: 100, eastStart: 100, stones);

        Assert.IsFalse(reading.West.Wins);
        Assert.IsTrue(reading.East.Wins);
    }

    [TestMethod]
    public void From_WorthPercent_UsesIntegerCeilingAt21And20And20Point5Percent()
    {
        var exact21 = BoardBandReading.From(Rules, 3, 0, 0, westWorth: 21, eastWorth: 20, westStart: 100, eastStart: 100, Array.Empty<StoneHold>());
        var twentyPointFive = BoardBandReading.From(Rules, 3, 0, 0, westWorth: 41, eastWorth: 250, westStart: 200, eastStart: 200, Array.Empty<StoneHold>());

        Assert.AreEqual(21, exact21.West.WorthPercent);
        Assert.AreEqual(20, exact21.East.WorthPercent);
        Assert.AreEqual(21, twentyPointFive.West.WorthPercent, "20.5% must ceiling to 21 so <= 20 matches IsBroken");
        Assert.AreEqual(100, twentyPointFive.East.WorthPercent);
    }

    [TestMethod]
    public void From_NearBreak_TrueAt30PercentAndFalseAt31And30Point1Percent()
    {
        var exact = BoardBandReading.From(Rules, 3, 0, 0, westWorth: 30, eastWorth: 31, westStart: 100, eastStart: 100, Array.Empty<StoneHold>());
        var fractionOver = BoardBandReading.From(Rules, 3, 0, 0, westWorth: 301, eastWorth: 300, westStart: 1000, eastStart: 1000, Array.Empty<StoneHold>());

        Assert.IsTrue(exact.West.NearBreak);
        Assert.IsFalse(exact.East.NearBreak);
        Assert.IsFalse(fractionOver.West.NearBreak, "30.1% must not trigger near-break");
        Assert.IsTrue(fractionOver.East.NearBreak);
    }

    [TestMethod]
    public void From_StartWorthZero_NearBreakFollowsTheBreakTest()
    {
        var reading = BoardBandReading.From(Rules, 3, 0, 0, westWorth: 0, eastWorth: 50, westStart: 0, eastStart: 0, Array.Empty<StoneHold>());

        Assert.AreEqual(0, reading.West.WorthPercent);
        Assert.IsTrue(reading.West.NearBreak, "worth 0 of start 0 is broken: 0 * 100 <= 0");
        Assert.AreEqual(0, reading.East.WorthPercent);
        Assert.IsFalse(reading.East.NearBreak, "worth 50 of start 0 is not broken: 5000 <= 0 is false");
    }

    [TestMethod]
    public void From_OverAfterTieAtRoundLimit_NoGainAndNeitherSideLit()
    {
        var stones = new[] { StoneHold.West, StoneHold.West, StoneHold.East };

        var reading = BoardBandReading.From(Rules, round: 10, westPoints: 10, eastPoints: 10, westWorth: 40, eastWorth: 90, westStart: 100, eastStart: 100, stones, over: true);

        Assert.AreEqual(0, reading.West.Gain);
        Assert.AreEqual(0, reading.East.Gain);
        Assert.IsFalse(reading.West.Wins, "East won on worth; the band must not light West");
        Assert.IsFalse(reading.East.Wins);
    }

    [TestMethod]
    public void From_FinalRound_SetsFinalRoundAndCarriesRuleNumbers()
    {
        var custom = Rules with { RoundLimit = 8, FirstScoringRound = 4, PointsToWin = 12, ArmyBreakPercent = 25 };

        var before = BoardBandReading.From(custom, 7, 0, 0, 100, 100, 100, 100, Array.Empty<StoneHold>());
        var final = BoardBandReading.From(custom, 8, 0, 0, 100, 100, 100, 100, Array.Empty<StoneHold>());

        Assert.IsFalse(before.FinalRound);
        Assert.IsTrue(before.IsLate);
        Assert.IsTrue(final.FinalRound);
        Assert.IsTrue(final.IsLate);
        Assert.AreEqual(8, final.RoundLimit);
        Assert.AreEqual(4, final.FirstScoringRound);
        Assert.AreEqual(12, final.PointsToWin);
        Assert.AreEqual(25, final.ArmyBreakPercent);
    }

    [TestMethod]
    public void Of_MatchState_ReadsRoundPointsWorthStartWorthAndStones()
    {
        var stones = new[] { new Hex(3, 4), new Hex(8, 4), new Hex(13, 4) };
        var westOn = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4), BoardTestData.Stats() with { Cost = 100, Figures = 4, HpPerFigure = 10 });
        var westContest = BoardTestData.Piece(2, BoardSide.West, new Hex(7, 4), BoardTestData.Stats() with { Cost = 100, Figures = 4, HpPerFigure = 10 });
        var eastContest = BoardTestData.Piece(3, BoardSide.East, new Hex(9, 4), BoardTestData.Stats() with { Cost = 200, Figures = 4, HpPerFigure = 10 });
        var rules = BoardTestData.Rules with { FirstScoringRound = 2, PointsToWin = 10, RoundLimit = 10, ArmyBreakPercent = 20 };
        var match = BoardTestData.Match(new[] { westOn, westContest, eastContest }, stones: stones, rules: rules);

        BoardTestData.EndRound(match);
        BoardTestData.EndRound(match);
        westOn.Hp = 20;

        var reading = BoardBandReading.Of(match, new BoardShown());

        Assert.AreEqual(3, reading.Round);
        Assert.IsTrue(reading.Scoring);
        Assert.AreEqual(1, reading.West.Points);
        Assert.AreEqual(1, reading.West.Gain);
        Assert.AreEqual(75, reading.West.WorthPercent);
        Assert.AreEqual(0, reading.East.Points);
        Assert.AreEqual(0, reading.East.Gain);
        Assert.AreEqual(100, reading.East.WorthPercent);
        CollectionAssert.AreEqual(new[] { StoneHold.West, StoneHold.Contested, StoneHold.Free }, new[] { reading.Stones[0], reading.Stones[1], reading.Stones[2] });
    }

    [TestMethod]
    public void Of_WoundAndFallNotYetShown_KeepsWorthAndStonesAsShown()
    {
        var stones = new[] { new Hex(3, 4), new Hex(8, 4) };
        var stats = BoardTestData.Stats() with { Cost = 100, Figures = 4, HpPerFigure = 10 };
        var westOn = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4), stats);
        var westContest = BoardTestData.Piece(2, BoardSide.West, new Hex(7, 4), stats);
        var eastContest = BoardTestData.Piece(3, BoardSide.East, new Hex(9, 4), stats);
        var match = BoardTestData.Match(new[] { westOn, westContest, eastContest }, stones: stones);
        var shown = new BoardShown();
        shown.Begin(match);

        westOn.Hp = 20;
        westContest.OnBoard = false;

        var reading = BoardBandReading.Of(match, shown);

        Assert.AreEqual(100, reading.West.WorthPercent, "a wound counts in the band only when the blow lands");
        Assert.AreEqual(StoneHold.West, reading.Stones[0]);
        Assert.AreEqual(StoneHold.Contested, reading.Stones[1], "a squad that fell still holds its stone until its fall is shown");
    }

    [TestMethod]
    public void From_EveryWorthOfOneSquad_ShowsBreakLineExactlyWhenTheRulesBreakTheArmy()
    {
        var rules = BoardTestData.Rules with { ArmyBreakPercent = 20 };
        var stats = BoardTestData.Stats() with { Cost = 97, Figures = 4, HpPerFigure = 10 };
        for (var hp = 1; hp <= stats.MaxHp; hp++)
        {
            var west = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 4), stats);
            var east = BoardTestData.Piece(2, BoardSide.East, new Hex(13, 4), stats);
            var match = BoardTestData.Match(new[] { west, east }, rules: rules);
            west.Hp = hp;
            var reading = BoardBandReading.From(
                rules, match.Round, 0, 0, match.Worth(BoardSide.West), match.Worth(BoardSide.East), match.StartWorthOf(BoardSide.West), match.StartWorthOf(BoardSide.East), Array.Empty<StoneHold>());

            BoardTestData.EndRound(match);

            Assert.AreEqual(match.Result?.Reason == BoardEndReason.ArmyBroken, reading.West.WorthPercent <= rules.ArmyBreakPercent, $"hp {hp}: band shows {reading.West.WorthPercent}%");
        }
    }

    [TestMethod]
    public void Of_ShoveOffStoneNotYetShown_KeepsHoldUntilPushIsShown()
    {
        var stones = new[] { new Hex(3, 4) };
        var westOn = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(9, 4));
        var match = BoardTestData.Match(new[] { westOn, east }, stones: stones);
        var shown = new BoardShown();
        shown.Begin(match);

        westOn.Hex = new Hex(5, 4);

        Assert.AreEqual(StoneHold.West, BoardBandReading.Of(match, shown).Stones[0], "a shove counts in the band only when the field shows the push");

        shown.Show(new SquadPushed(westOn.Id, new Hex(3, 4), new Hex(5, 4), westOn.Facing));

        Assert.AreEqual(StoneHold.Free, BoardBandReading.Of(match, shown).Stones[0]);
    }

    [TestMethod]
    public void Of_MoveOntoStoneNotYetShown_HoldsStoneOnlyWhenWalkIsShown()
    {
        var stones = new[] { new Hex(6, 4) };
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(12, 4));
        var match = BoardTestData.Match(new[] { west, east }, stones: stones);
        var shown = new BoardShown();
        shown.Begin(match);

        west.Hex = new Hex(6, 4);

        Assert.AreEqual(StoneHold.Free, BoardBandReading.Of(match, shown).Stones[0], "the walk has not been shown yet");

        shown.Show(new SquadMoved(west.Id, new[] { new Hex(3, 4), new Hex(4, 4), new Hex(5, 4), new Hex(6, 4) }, west.Facing));

        Assert.AreEqual(StoneHold.West, BoardBandReading.Of(match, shown).Stones[0]);
    }

    [TestMethod]
    public void Of_MatchOverOnPoints_ShowsNoFurtherGainAndNoWinningRound()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(13, 4));
        var rules = BoardTestData.Rules with { FirstScoringRound = 1, PointsToWin = 1, RoundLimit = 10 };
        var match = BoardTestData.Match(new[] { west, east }, stones: new[] { new Hex(3, 4) }, rules: rules);

        BoardTestData.EndRound(match);
        Assert.IsTrue(match.IsOver, "the setup must end the match on points");

        var reading = BoardBandReading.Of(match, new BoardShown());

        Assert.AreEqual(1, reading.West.Points);
        Assert.AreEqual(0, reading.West.Gain, "a match that is over scores no further round");
        Assert.IsFalse(reading.West.Wins);
        Assert.IsFalse(reading.East.Wins);
    }
}
