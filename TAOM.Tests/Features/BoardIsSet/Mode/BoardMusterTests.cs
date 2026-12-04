using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;
using TAOM.Features.BoardIsSet.Play;
using TAOM.Tests.Features.BoardIsSet.Domain;
using TAOM.Adapters;

namespace TAOM.Tests.Features.BoardIsSet.Mode;

/// <summary>The exchange of a squad for another troop of the kingdom, while the player still places his army.</summary>
[TestClass]
public class BoardMusterTests
{
    private static readonly PieceStats Line = Stats("line", 100);
    private static readonly PieceStats Bows = Stats("bows", 120);
    private static readonly PieceStats Guard = Stats("guard", 200);

    private BoardSession _session = null!;
    private BoardMatch _match = null!;
    private BoardDirector _director = null!;
    private IBoardStageAdapter _stage = null!;

    [TestInitialize]
    public void Open()
    {
        _session = new BoardSession();
        _stage = Substitute.For<IBoardStageAdapter>();
        _match = BoardTestData.Match(new[]
        {
            new Piece(0, BoardSide.West, Line, new Hex(0, 1)),
            new Piece(1, BoardSide.West, Line, new Hex(0, 3)),
            new Piece(2, BoardSide.East, Line, new Hex(15, 3)),
        });
        var geometry = new BoardGeometry(16, 9, new GroundPoint(0f, 0f), 0f, 4f);
        _director = new BoardDirector(new BoardMatchSetup("scene", "gondor", "mordor", BoardAiLevel.Captain, 1), _match, geometry, _stage, _session);
        _director.Open(_ => null);
        _director.OpenMuster(new[] { Guard, Bows, Line }, new ArmyDraft(MusterRules.Default with { Budget = 300, MaxOfOneTroop = 2 }, 6));
    }

    [TestMethod]
    public void Roster_IsSortedByCost()
    {
        CollectionAssert.AreEqual(new[] { "line", "bows", "guard" }, _session.Roster.Select(s => s.TroopId).ToList());
    }

    /// <summary>The click comes from the panel; the soldiers change in the next mission tick, where spawns and fades belong.</summary>
    [TestMethod]
    public void Exchange_InsideTheBudget_PutsTheNewSquadOnTheSameHexWithTheSameNumber()
    {
        Assert.IsTrue(_session.Exchange(0, Bows));

        var squad = _match.Find(0)!;
        Assert.AreEqual("bows", squad.Stats.TroopId);
        Assert.AreEqual(new Hex(0, 1), squad.Hex);
        Assert.AreEqual(Bows.MaxHp, squad.Hp);
        _stage.DidNotReceiveWithAnyArgs().Exchange(default!);
        _director.Tick(0.016f);
        _stage.Received(1).Exchange(squad);
    }

    [TestMethod]
    public void Exchange_ToExactlyTheBudget_IsAllowed()
    {
        Assert.IsTrue(_session.Exchange(0, Guard));
    }

    [TestMethod]
    public void Exchange_OverTheBudget_ChangesNothing()
    {
        Assert.IsTrue(_session.Exchange(0, Guard));

        Assert.IsFalse(_session.CanExchange(1, Bows));
        Assert.IsFalse(_session.Exchange(1, Bows));
        Assert.AreEqual("line", _match.Find(1)!.Stats.TroopId);
    }

    [TestMethod]
    public void Exchange_ForATroopTheArmyHasTwice_IsRefused()
    {
        var third = new Piece(3, BoardSide.West, Bows, new Hex(0, 5));
        var match = BoardTestData.Match(_match.Pieces.Concat(new[] { third }).ToArray());
        var session = new BoardSession();
        var director = new BoardDirector(new BoardMatchSetup("scene", "gondor", "mordor", BoardAiLevel.Captain, 1), match, new BoardGeometry(16, 9, new GroundPoint(0f, 0f), 0f, 4f), _stage, session);
        director.Open(_ => null);
        director.OpenMuster(new[] { Line }, new ArmyDraft(MusterRules.Default with { MaxOfOneTroop = 2 }, 6));

        Assert.IsFalse(session.Exchange(3, Line));
    }

    [TestMethod]
    public void Exchange_OfAnEnemySquad_IsRefused()
    {
        Assert.IsFalse(_session.Exchange(2, Bows));
        Assert.AreEqual("line", _match.Find(2)!.Stats.TroopId);
    }

    [TestMethod]
    public void CanExchange_OnlyAsks()
    {
        Assert.IsTrue(_session.CanExchange(0, Bows));
        _director.Tick(0.016f);

        Assert.AreEqual("line", _match.Find(0)!.Stats.TroopId);
        _stage.DidNotReceive().Exchange(Arg.Any<Piece>());
    }

    [TestMethod]
    public void Exchange_AfterTheBattleHasBegun_IsRefused()
    {
        _session.Begin();

        Assert.IsFalse(_session.CanExchange(0, Bows));
        Assert.IsFalse(_session.Exchange(0, Bows));
    }

    [TestMethod]
    public void MatchExchange_AfterTheFirstOrder_ReturnsNull()
    {
        _match.Apply(BoardCommand.Guard(BoardSide.West, 0), new List<BoardEvent>());

        Assert.IsNull(_match.Exchange(1, Bows));
    }

    [TestMethod]
    public void MatchExchange_CountsTheArmysWorthAnew()
    {
        // The army of 200 becomes one of 300. When 100 is left of it, that is a third: it must not count as half.
        var rules = BoardTestData.Rules with { ArmyBreakPercent = 40 };
        var match = BoardTestData.Match(new[] { new Piece(0, BoardSide.West, Line, new Hex(0, 1)), new Piece(1, BoardSide.West, Line, new Hex(0, 7)), new Piece(2, BoardSide.East, Line, new Hex(15, 3)) }, rules: rules);
        var guard = match.Exchange(0, Guard)!;

        guard.OnBoard = false;
        BoardTestData.EndRound(match);

        Assert.AreEqual(new BoardResult(BoardSide.East, BoardEndReason.ArmyBroken), match.Result);
    }

    private static PieceStats Stats(string id, int cost) => BoardTestData.Stats() with { TroopId = id, Cost = cost };
}
