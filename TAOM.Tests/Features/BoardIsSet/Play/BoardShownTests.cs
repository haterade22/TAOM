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
        }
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
