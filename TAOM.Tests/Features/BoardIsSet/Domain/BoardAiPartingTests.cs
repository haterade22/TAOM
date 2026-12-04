using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Domain;

/// <summary>The AI prices a walk by the parting blows its first step draws: from each enemy it leaves, none from one it stays beside, and never more than it can lose.</summary>
[TestClass]
public class BoardAiPartingTests
{
    private Piece _walker = null!;
    private Piece _holder = null!;
    private MoveMap _moves = null!;

    [TestInitialize]
    public void SetUp()
    {
        _walker = BoardTestData.Piece(1, BoardSide.East, new Hex(5, 4));
        _holder = BoardTestData.Piece(2, BoardSide.West, new Hex(4, 4));
        _moves = BoardTestData.Match(new[] { _walker, _holder }).ThreatOf(_walker);
    }

    [TestMethod]
    public void PartingCost_AFirstStepAwayFromTheEnemy_PaysItsBlow()
    {
        var away = Enumerable.Range(0, 6).Select(_walker.Hex.Neighbour).First(h => !h.IsBeside(_holder.Hex) && h != _holder.Hex && _moves.CanEndAt(h));

        var cost = BoardAi.PartingCost(_walker, away, _moves, Partings(3.0));

        Assert.IsTrue(cost > 0.0, $"cost {cost}");
        Assert.IsTrue(BoardAi.PartingCost(_walker, away, _moves, Partings(6.0)) > cost, "a heavier blow costs more");
    }

    [TestMethod]
    public void PartingCost_AFirstStepThatStaysBesideTheEnemy_PaysNothing()
    {
        var beside = Enumerable.Range(0, 6).Select(_walker.Hex.Neighbour).First(h => h.IsBeside(_holder.Hex) && _moves.CanEndAt(h));

        Assert.AreEqual(0.0, BoardAi.PartingCost(_walker, beside, _moves, Partings(3.0)));
    }

    [TestMethod]
    public void PartingCost_StandingStill_PaysNothing()
        => Assert.AreEqual(0.0, BoardAi.PartingCost(_walker, _walker.Hex, _moves, Partings(3.0)));

    [TestMethod]
    public void PartingCost_ABlowAboveWhatTheSquadHasLeft_CostsOnlyWhatItHas()
    {
        var away = Enumerable.Range(0, 6).Select(_walker.Hex.Neighbour).First(h => !h.IsBeside(_holder.Hex) && h != _holder.Hex && _moves.CanEndAt(h));

        var cost = BoardAi.PartingCost(_walker, away, _moves, Partings(_walker.Hp * 10.0));

        Assert.AreEqual(BoardAi.PartingCost(_walker, away, _moves, Partings(_walker.Hp)), cost, 1e-9);
        Assert.IsTrue(cost > BoardAi.PartingCost(_walker, away, _moves, Partings(_walker.Hp - 1.0)), "the cap is at what the squad has, not below it");
    }

    private List<(Hex At, double Wound)> Partings(double wound) => new() { (_holder.Hex, wound) };
}
