using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.BoardIsSet;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;
using TAOM.Features.BoardIsSet.Play;
using TAOM.Tests.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Client;

/// <summary>Choose-squad hint visibility and Details card phase gating on BoardHudVM.</summary>
[TestClass]
[TestCategory("RequiresGame")]
public class BoardHudVMTests
{
    [TestMethod]
    public void Refresh_PlayersTurnWithNoSquadChosen_ShowsChooseHint()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (_, selection, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.West), BoardPhase.Playing);

        hud.Refresh();

        Assert.IsTrue(hud.IsChooseHintVisible);
        Assert.AreEqual(BoardHudText.Hint(selection, false, HexKind.Open), hud.HintText);
    }

    [TestMethod]
    public void Refresh_PlayersTurnWithSquadChosen_HidesChooseHint()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (_, selection, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.West), BoardPhase.Playing);

        selection.Click(west.Hex);
        hud.Refresh();

        Assert.IsFalse(hud.IsChooseHintVisible);
    }

    [TestMethod]
    public void Refresh_EnemysTurn_HidesChooseHint()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (_, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.East), BoardPhase.Playing);

        hud.Refresh();

        Assert.IsFalse(hud.IsChooseHintVisible);
    }

    [TestMethod]
    public void Refresh_PlayersTurnWithEverySquadDone_HidesChooseHint()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (_, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.West), BoardPhase.Playing);

        west.Done = true;
        hud.Refresh();

        Assert.IsTrue(hud.IsTurnDue);
        Assert.IsFalse(hud.IsChooseHintVisible, "with no squad left to act the lit End turn button is the next step, not a squad");
    }

    [TestMethod]
    public void Refresh_Deploying_HidesChooseHint() => Assert.IsFalse(ChooseHintAfterRefresh(BoardPhase.Deploying));

    [TestMethod]
    public void Refresh_MatchOver_HidesChooseHint() => Assert.IsFalse(ChooseHintAfterRefresh(BoardPhase.Over));

    [TestMethod]
    public void Refresh_PlayersTurnWithPointerOnEmptyWoods_ShowsTheWoodsRule()
    {
        var wood = new Hex(7, 4);
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var grid = new BoardGrid(16, 9, new Dictionary<Hex, HexKind> { [wood] = HexKind.Wood });
        var (_, selection, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, grid, first: BoardSide.West), BoardPhase.Playing);

        selection.Hover(wood);
        hud.Refresh();

        Assert.IsTrue(hud.IsChooseHintVisible);
        Assert.AreEqual(BoardGroundText.Rule(HexKind.Wood), hud.HintText);
    }

    [TestMethod]
    public void ExecuteDetails_SwitchedOnWhileDeploying_HidesCardsUntilPlaying()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 4));
        var (session, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }), BoardPhase.Deploying);

        hud.ExecuteDetails();
        Assert.IsFalse(hud.AreDetailsVisible);

        hud.Refresh();
        Assert.IsFalse(hud.AreDetailsVisible);

        session.Phase = BoardPhase.Playing;
        hud.Refresh();
        Assert.IsTrue(hud.AreDetailsVisible);
    }

    [TestMethod]
    public void ExecuteDetails_SwitchedOnWhilePlaying_ShowsCardsAndHidesWhenOver()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (session, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }), BoardPhase.Playing);

        hud.ExecuteDetails();
        Assert.IsTrue(hud.AreDetailsVisible);

        hud.Refresh();
        Assert.IsTrue(hud.AreDetailsVisible);

        session.Phase = BoardPhase.Over;
        hud.Refresh();
        Assert.IsFalse(hud.AreDetailsVisible);
    }

    [TestMethod]
    public void ExecuteDetails_SwitchedOnThenOffWhileDeploying_StaysHiddenInPlayAndAClickInPlayToggles()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 4));
        var (session, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }), BoardPhase.Deploying);

        hud.ExecuteDetails();
        hud.ExecuteDetails();
        session.Phase = BoardPhase.Playing;
        hud.Refresh();
        Assert.IsFalse(hud.AreDetailsVisible, "switched off in the muster, the cards stay hidden in play");

        hud.ExecuteDetails();
        Assert.IsTrue(hud.AreDetailsVisible);
        hud.ExecuteDetails();
        Assert.IsFalse(hud.AreDetailsVisible);
    }

    private static bool ChooseHintAfterRefresh(BoardPhase phase)
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 4));
        var (_, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.West), phase);
        hud.Refresh();
        return hud.IsChooseHintVisible;
    }

    private static (BoardSession Session, BoardSelection Selection, BoardHudVM Hud) OpenHud(BoardMatch match, BoardPhase phase)
    {
        var session = new BoardSession();
        var setup = new BoardMatchSetup("test_field", "west", "east", BoardAiLevel.Captain, 1, WestAi: false);
        var geometry = new BoardGeometry(match.Grid.Width, match.Grid.Height, new GroundPoint(0f, 0f), 0f, 4f);
        session.Open(
            setup,
            match,
            geometry,
            command =>
            {
                var events = new List<BoardEvent>();
                var refusal = match.Apply(command, events);
                if (refusal == BoardRefusal.None)
                    events.ForEach(session.Show);
                return refusal;
            },
            (id, to) => match.Redeploy(id, to, hex => BoardSetup.IsDeployHex(match.Rules, BoardSide.West, hex), out _),
            () => session.Phase = BoardPhase.Playing,
            _ => null);
        session.Phase = phase;
        var selection = new BoardSelection(session);
        var hud = new BoardHudVM(session, selection, "West", "East", () => { }, () => { }, null);
        return (session, selection, hud);
    }
}
