using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Autorun;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Tests.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Mode;

/// <summary>The event file of a watched run names who does what to whom, with the dice.</summary>
[TestClass]
public class BoardEventLineTests
{
    private static readonly BoardMatch Match = BoardTestData.Match(new[]
    {
        BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4), BoardTestData.Stats() with { Name = "Guards" }),
        BoardTestData.Piece(2, BoardSide.East, new Hex(5, 4), BoardTestData.Stats() with { Name = "Orcs" }),
    });

    [TestMethod]
    public void Of_AStrike_NamesBothSquadsAndTheDice()
    {
        var strike = new StrikeRolled
        {
            AttackerId = 1,
            TargetId = 2,
            Flank = true,
            Dice = new List<DieResult> { new(0, 20, BlowOutcome.Critical, 7, true), new(1, 3, BlowOutcome.Miss, 0, false) },
            FiguresBefore = 4,
            FiguresAfter = 3,
        };

        Assert.AreEqual("STRIKE melee Attack from-behind West#1 Guards -> East#2 Orcs dice=[20 3] CRITICAL hits=1 damage=7 fallen=1", BoardEventLine.Of(Match, strike));
    }

    [TestMethod]
    public void Of_ATurnACallAndTheEnd_SaysWhichOne()
    {
        Assert.AreEqual("TURN round=3 side=East", BoardEventLine.Of(Match, new TurnBegan(3, BoardSide.East)));
        Assert.AreEqual("CALL Shove by West#1 Guards", BoardEventLine.Of(Match, new CallSpent(1, RoleCall.Shove)));
        Assert.AreEqual("END winner=nobody reason=RoundLimit", BoardEventLine.Of(Match, new MatchEnded(new BoardResult(null, BoardEndReason.RoundLimit))));
    }

    [TestMethod]
    public void Of_ASmallChange_NeedsNoLine()
    {
        Assert.IsNull(BoardEventLine.Of(Match, new SquadTurned(1, 2)));
    }
}
