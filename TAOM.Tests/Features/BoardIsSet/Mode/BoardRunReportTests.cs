using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;
using TAOM.Features.BoardIsSet.Play;
using TAOM.Tests.Features.BoardIsSet.Domain;
using TAOM.Tests.Features.LoadTimeStamps;
using static TAOM.Tests.Infrastructure.RepoPaths;

namespace TAOM.Tests.Features.BoardIsSet.Mode;

/// <summary>A look counts its soldiers against the rules once, at its end, in a line the run's judge reads; a match counts at its quiet moments only.</summary>
[TestClass]
public class BoardRunReportTests
{
    private IModLogger _logger = null!;
    private IOutcomeLog _outcomes = null!;
    private BoardRunReport _report = null!;

    /// <summary>The outcome log writes no line for an id its pattern refuses, and the in-game check manifest waits for that line.</summary>
    [TestMethod]
    public void CheckId_IsAnIdTheOutcomeLogAccepts()
        => Assert.IsTrue(OutcomeLog.IsValidId(BoardRunReport.CheckId), BoardRunReport.CheckId);

    [TestMethod]
    public void Finish_ALookWhoseSoldiersAreNotOnTheField_SaysSoInItsCountLine()
    {
        var (director, stage, session, match) = Begin(look: true);

        _report.Finish(director, stage, session);

        _logger.Received(1).LogInfo(Arg.Is<string>(line => line.StartsWith($"[BoardIsSet][Look] field: {match.Pieces.Count} squads counted, WRONG #")));
        StringAssert.Contains(_report.LastLine, "looks=1 wrong=1");
    }

    [TestMethod]
    public void Finish_AMatch_WritesNoCountLineOfALook()
    {
        var (director, stage, session, _) = Begin(look: false);

        _report.Finish(director, stage, session);

        _logger.DidNotReceive().LogInfo(Arg.Is<string>(line => line.StartsWith("[BoardIsSet][Look]")));
        StringAssert.Contains(_report.LastLine, "looks=0 wrong=0");
    }

    [TestMethod]
    public void Finish_AMatchOverWithNoRefusalAndNoWrongLook_PassesTheCheck()
    {
        var (director, stage, session, match) = Begin(look: false);
        PlayToTheEnd(match);

        _report.Finish(director, stage, session);

        _outcomes.Received(1).Pass(BoardRunReport.CheckId, "", Arg.Is<string>(line => line.Contains("refused=0") && line.Contains("wrong=0")));
        _outcomes.DidNotReceiveWithAnyArgs().Fail(default!, default!, default!);
    }

    [TestMethod]
    public void Finish_AMatchOverWithARefusedOrder_FailsTheCheck()
    {
        var (director, stage, session, match) = Begin(look: false);
        session.Phase = BoardPhase.Playing;
        Assert.AreNotEqual(BoardRefusal.None, session.Order(BoardCommand.Move(BoardSide.West, 999, new Hex(0, 0))));
        PlayToTheEnd(match);

        _report.Finish(director, stage, session);

        _outcomes.Received(1).Fail(BoardRunReport.CheckId, "", Arg.Is<string>(line => line.Contains("refused=1")));
        _outcomes.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
    }

    /// <summary>A quiet moment after playback finds no soldier of the rules on the field: the stage spawned nobody.</summary>
    [TestMethod]
    public void Finish_AMatchOverAfterAWrongLook_FailsTheCheck()
    {
        var (director, stage, session, match) = Begin(look: false);
        session.IsBusy = true;
        _report.Tick(0.1f, director, stage, session);
        session.IsBusy = false;
        _report.Tick(0.1f, director, stage, session);
        PlayToTheEnd(match);

        _report.Finish(director, stage, session);

        _outcomes.Received(1).Fail(BoardRunReport.CheckId, "", Arg.Is<string>(line => line.Contains("wrong=1")));
    }

    [TestMethod]
    public void Finish_AMatchLeftBeforeItsEnd_WritesNoCheck()
    {
        var (director, stage, session, _) = Begin(look: false);

        _report.Finish(director, stage, session);

        StringAssert.StartsWith(_report.LastLine, "result=unfinished");
        _outcomes.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
        _outcomes.DidNotReceiveWithAnyArgs().Fail(default!, default!, default!);
    }

    /// <summary>The muster may exchange a squad, so the report names the armies when play starts, once, and not before.</summary>
    [TestMethod]
    public void Tick_TheFirstTickOfPlay_NamesEachSquadOnce()
    {
        var (director, stage, session, match) = Begin(look: false);
        _logger.DidNotReceive().LogInfo(Arg.Is<string>(line => line.StartsWith("[BoardIsSet][Army]")));

        session.Phase = BoardPhase.Playing;
        _report.Tick(0.1f, director, stage, session);
        _report.Tick(0.1f, director, stage, session);

        _logger.Received(match.Pieces.Count).LogInfo(Arg.Is<string>(line => line.StartsWith("[BoardIsSet][Army]")));
    }

    [TestMethod]
    public void Tick_InTheDeployment_NamesNoSquad()
    {
        var (director, stage, session, _) = Begin(look: false);
        session.Phase = BoardPhase.Deploying;

        _report.Tick(0.1f, director, stage, session);

        _logger.DidNotReceive().LogInfo(Arg.Is<string>(line => line.StartsWith("[BoardIsSet][Army]")));
    }

    [TestMethod]
    public void Finish_AMatchThatNeverPlayed_NamesEachSquadOnce()
    {
        var (director, stage, session, match) = Begin(look: false);

        _report.Finish(director, stage, session);

        _logger.Received(match.Pieces.Count).LogInfo(Arg.Is<string>(line => line.StartsWith("[BoardIsSet][Army]")));
    }

    /// <summary>The soldiers of a squad that runs from the field are still counted by the engine for a moment; the rules have none, so the look skips them.</summary>
    [TestMethod]
    public void Tick_AQuietMomentWhileASquadLeaves_CountsNothingWrongForIt()
    {
        var (director, stage, session, match) = Begin(look: false);
        stage.IsLeaving(Arg.Any<int>()).Returns(true);
        session.IsBusy = true;
        _report.Tick(0.1f, director, stage, session);
        session.IsBusy = false;
        _report.Tick(0.1f, director, stage, session);
        PlayToTheEnd(match);

        _report.Finish(director, stage, session);

        _outcomes.Received(1).Pass(BoardRunReport.CheckId, "", Arg.Is<string>(line => line.Contains("looks=1 wrong=0")));
    }

    [TestMethod]
    public void Finish_ALookWhoseSoldiersStandAsTheRulesSay_SaysSoInItsCountLine()
    {
        var (director, stage, session, match) = Begin(look: true);
        foreach (var piece in match.Pieces)
            stage.StandingOf(piece.Id).Returns(piece.LivingFigures);

        _report.Finish(director, stage, session);

        _logger.Received(1).LogInfo($"[BoardIsSet][Look] field: {match.Pieces.Count} squads counted, the field shows the soldiers of the rules");
        StringAssert.Contains(_report.LastLine, "looks=1 wrong=0");
    }

    /// <summary>
    /// The lines tools/ingame_checks/1721.toml judges, rendered by the real outcome log. The fixtures that <c>BoardIsSetManifestTests</c> in
    /// tools/tests/test_ingame_verdict.py reads must hold these exact lines, so a change of the line format fails here before the manifest reads it wrong.
    /// </summary>
    [TestMethod]
    public void RenderedLines_OfAPassAndAFail_AreTheOnesTheManifestFixturesHold()
    {
        var (director, stage, session, match) = Begin(look: false, realOutcomes: true);
        PlayToTheEnd(match);
        _report.Finish(director, stage, session);
        AssertInFixture("board_match_pass.txt", Rendered());

        (director, stage, session, match) = Begin(look: false, realOutcomes: true);
        session.IsBusy = true;
        _report.Tick(0.1f, director, stage, session);
        session.IsBusy = false;
        _report.Tick(0.1f, director, stage, session);
        PlayToTheEnd(match);
        _report.Finish(director, stage, session);
        AssertInFixture("board_match_fail.txt", Rendered());
    }

    private string[] Rendered() =>
        _logger.ReceivedCalls().Where(c => c.GetMethodInfo().Name == nameof(IModLogger.LogInfo)).Select(c => (string)c.GetArguments()[0])
            .Where(l => l.StartsWith("[BoardIsSet][Match] ", StringComparison.Ordinal) || l.StartsWith("[Check] ", StringComparison.Ordinal)).ToArray();

    private static void AssertInFixture(string fixture, string[] lines)
    {
        var path = RepoPath("tools", "tests", "fixtures", "ingame_verdict", fixture);
        Assert.IsTrue(File.Exists(path), path);
        Assert.AreEqual(2, lines.Length, string.Join(" | ", lines));
        var all = File.ReadAllLines(path);
        foreach (var line in lines)
            Assert.IsTrue(all.Any(l => l.EndsWith("] [INFO] " + line, StringComparison.Ordinal)), fixture + " lacks the rendered line: " + line + "; the rendered lines: " + string.Join(" || ", lines));
    }

    private static void PlayToTheEnd(BoardMatch match)
    {
        while (!match.IsOver)
            BoardTestData.MustApply(match, BoardCommand.EndTurn(match.ActiveSide));
    }

    /// <summary>A stage that spawned nobody: the engine has no soldier of any squad on its feet.</summary>
    private (BoardDirector, IBoardStageAdapter, BoardSession, BoardMatch) Begin(bool look, bool realOutcomes = false)
    {
        _logger = Substitute.For<IModLogger>();
        _outcomes = realOutcomes ? new OutcomeLog(_logger, new FakeStampClock(), () => 0) : Substitute.For<IOutcomeLog>();
        _report = new BoardRunReport(_logger, _outcomes);
        var rules = BoardRules.Default;
        var grid = new BoardGrid(rules.BoardWidth, rules.BoardHeight);
        var army = new[] { BoardTestData.Stats() with { TroopId = "foot_1" }, BoardTestData.Stats() with { TroopId = "foot_2" } };
        var match = BoardSetup.Create(rules, army, army, grid, 1u, BoardSide.West);
        var setup = new BoardMatchSetup("field", "west", "east", BoardAiLevel.Captain, 1u, Look: look);
        var geometry = new BoardGeometry(grid.Width, grid.Height, new GroundPoint(0f, 0f), 0f, 4f);
        var stage = Substitute.For<IBoardStageAdapter>();
        var session = new BoardSession();
        var director = new BoardDirector(setup, match, geometry, stage, session);
        _report.Begin(setup);
        director.Open(_ => null);
        return (director, stage, session, match);
    }
}
