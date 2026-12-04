using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;
using TAOM.Features.BoardIsSet.Play;
using TAOM.Tests.Features.BoardIsSet.Domain;
using TAOM.Adapters;

namespace TAOM.Tests.Features.BoardIsSet.Mode;

/// <summary>Match director orchestration: AI-vs-AI completion without refused orders, player order gating on playback, deployment and turn handoff.</summary>
[TestClass]
public class BoardDirectorTests
{
    [TestMethod]
    public void Tick_AiVsAiMatchAcrossSeeds_RunsToEndWithNoRefusedOrders()
    {
        var rules = BoardRules.Default;
        var grid = new BoardGrid(rules.BoardWidth, rules.BoardHeight);
        var army = new[]
        {
            BoardTestData.Stats() with { TroopId = "foot_1" },
            BoardTestData.Stats() with { TroopId = "foot_2" },
        };

        foreach (var seed in new[] { 1u, 7u, 23u })
        {
            var match = BoardSetup.Create(rules, army, army, grid, seed, BoardSide.West);
            var setup = new BoardMatchSetup("field", "west", "east", BoardAiLevel.Captain, seed, WestAi: true);
            var geometry = new BoardGeometry(grid.Width, grid.Height, new GroundPoint(0f, 0f), 0f, 4f);
            var stage = new FakeStage { Arrived = true };
            var session = new BoardSession();
            var director = new BoardDirector(setup, match, geometry, stage, session);

            director.Open(_ => null);
            for (var tick = 0; tick < 5000 && !director.IsOver; tick++)
                director.Tick(0.5f);

            Assert.IsTrue(director.IsOver, $"AI match with seed {seed} did not finish.");
            Assert.IsTrue(match.IsOver);
            Assert.AreEqual(BoardPhase.Over, session.Phase);
            Assert.AreEqual(0, director.Refused, $"AI match with seed {seed} had refused orders.");
            Assert.IsTrue(director.Orders > 0);
        }
    }

    [TestMethod]
    public void Order_PlayerGivesSecondOrderWhileFieldIsActing_RefusesUntilFieldFinishes()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 4), BoardTestData.Stats() with { Move = 4 });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 4));
        var match = BoardTestData.Match(new[] { west, east });
        var setup = new BoardMatchSetup("field", "west", "east", BoardAiLevel.Captain, 1u, WestAi: false);
        var geometry = new BoardGeometry(match.Grid.Width, match.Grid.Height, new GroundPoint(0f, 0f), 0f, 4f);
        var stage = new FakeStage { Arrived = false };
        var session = new BoardSession();
        var director = new BoardDirector(setup, match, geometry, stage, session);

        director.Open(_ => null);
        Assert.AreEqual(BoardPhase.Deploying, session.Phase);

        session.Begin();
        TickUntilIdle(director, session);
        Assert.IsTrue(session.IsPlayersTurn);

        var moveRefusal = session.Order(BoardCommand.Move(BoardSide.West, west.Id, new Hex(2, 4)));
        Assert.AreEqual(BoardRefusal.None, moveRefusal);
        Assert.IsTrue(session.IsBusy);
        Assert.IsFalse(session.IsPlayersTurn);
        Assert.AreEqual(1, director.Orders);

        var whileBusyRefusal = session.Order(BoardCommand.Guard(BoardSide.West, west.Id));
        Assert.AreEqual(BoardRefusal.NotThisSidesTurn, whileBusyRefusal);
        Assert.IsFalse(west.Guarding);
        Assert.AreEqual(1, director.Orders);

        stage.Arrived = true;
        TickUntilIdle(director, session);
        Assert.IsTrue(session.IsPlayersTurn);

        var guardRefusal = session.Order(BoardCommand.Guard(BoardSide.West, west.Id));
        Assert.AreEqual(BoardRefusal.None, guardRefusal);
        Assert.IsTrue(west.Guarding);
        Assert.AreEqual(2, director.Orders);
    }

    [TestMethod]
    public void Open_PlayerMatchInDeployment_HoldsPlayAndPlacesRedeployedSquadsOnStage()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 4));
        var match = BoardTestData.Match(new[] { west, east });
        var setup = new BoardMatchSetup("field", "west", "east", BoardAiLevel.Captain, 1u, WestAi: false);
        var geometry = new BoardGeometry(match.Grid.Width, match.Grid.Height, new GroundPoint(0f, 0f), 0f, 4f);
        var stage = new FakeStage { Arrived = true };
        var session = new BoardSession();
        var director = new BoardDirector(setup, match, geometry, stage, session);

        director.Open(_ => null);
        director.Tick(1f);

        Assert.AreEqual(BoardPhase.Deploying, session.Phase);
        Assert.AreEqual(0, session.ShownCount);

        Assert.IsTrue(session.Redeploy(west.Id, new Hex(0, 2)));
        Assert.AreEqual(new Hex(0, 2), west.Hex);
        Assert.AreEqual(0, stage.Placements.Count, "the click comes from the field view; the soldiers move in the next mission tick");
        director.Tick(0.016f);
        Assert.AreEqual(1, stage.Placements.Count);
        Assert.AreEqual((west.Id, new Hex(0, 2), west.Facing), stage.Placements[0]);
    }

    [TestMethod]
    public void Tick_PlayerEndsTurn_AiPlaysEastTurnAndReturnsTurnToPlayer()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 4));
        var match = BoardTestData.Match(new[] { west, east });
        var setup = new BoardMatchSetup("field", "west", "east", BoardAiLevel.Captain, 1u, WestAi: false);
        var geometry = new BoardGeometry(match.Grid.Width, match.Grid.Height, new GroundPoint(0f, 0f), 0f, 4f);
        var stage = new FakeStage { Arrived = true };
        var session = new BoardSession();
        var director = new BoardDirector(setup, match, geometry, stage, session);

        director.Open(_ => null);
        session.Begin();
        TickUntilIdle(director, session);

        Assert.AreEqual(BoardRefusal.None, session.Order(BoardCommand.EndTurn(BoardSide.West)));
        for (var tick = 0; tick < 500 && !(session.IsPlayersTurn && match.Round == 2); tick++)
            director.Tick(0.5f);

        Assert.AreEqual(2, match.Round);
        Assert.AreEqual(BoardSide.West, match.ActiveSide);
        Assert.IsTrue(session.IsPlayersTurn);
        Assert.AreEqual(0, director.Refused);
        Assert.IsTrue(director.Orders > 1);
    }

    private static void TickUntilIdle(BoardDirector director, BoardSession session)
    {
        for (var i = 0; i < 100; i++)
        {
            director.Tick(0.2f);
            if (!session.IsBusy)
                return;
        }

        Assert.Fail("Session remained busy after ticking.");
    }

    private sealed class FakeStage : IBoardStageAdapter
    {
        public bool Arrived { get; set; }

        public List<(int PieceId, Hex At, int Facing)> Placements { get; } = new();

        public List<Piece> Exchanged { get; } = new();

        public void Exchange(Piece piece) => Exchanged.Add(piece);

        public void Walk(int pieceId, Hex to, int facing, bool halt) { }

        public bool HasArrived(int pieceId, bool halt) => Arrived;

        public void Place(int pieceId, Hex at, int facing) => Placements.Add((pieceId, at, facing));

        public void Face(int pieceId, int facing) { }

        public void Close(int attackerId, int targetId) { }

        public void Strike(StrikeRolled strike) { }

        public void Reform(int pieceId) { }

        public void FallTo(int pieceId, int figures) { }

        public void Brace(int pieceId) { }

        public void Stagger(int pieceId) { }

        public void Flee(int pieceId) { }

        public void Cheer(BoardSide side) { }

        public int Felled => 0;

        public int ShotsShown => 0;

        public bool IsLeaving(int pieceId) => false;

        public int StandingOf(int pieceId) => 0;
    }
}
