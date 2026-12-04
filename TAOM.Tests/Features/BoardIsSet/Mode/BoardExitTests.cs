using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet;

namespace TAOM.Tests.Features.BoardIsSet.Mode;

/// <summary>The way back to the main menu: soon after a start that failed, with a word to the player; a while after a result, with none; once.</summary>
[TestClass]
public class BoardExitTests
{
    private IBoardMenuAdapter _menu = null!;
    private IModLogger _logger = null!;
    private BoardExit _exit = null!;

    [TestInitialize]
    public void SetUp()
    {
        _menu = Substitute.For<IBoardMenuAdapter>();
        _logger = Substitute.For<IModLogger>();
        _exit = new BoardExit(_menu, _logger);
    }

    [TestMethod]
    public void Tick_AMatchInPlay_NeverLeaves()
    {
        _exit.Tick(BoardExit.AfterResultSeconds * 2, failed: false, over: false);

        _menu.DidNotReceive().EndGame();
    }

    [TestMethod]
    public void Tick_AStartThatFailed_LeavesAfterItsWait_AndTellsThePlayer()
    {
        _exit.Tick(BoardExit.AfterFailureSeconds - 0.1f, failed: true, over: false);
        _menu.DidNotReceive().EndGame();

        _exit.Tick(0.2f, failed: true, over: false);

        _menu.Received(1).EndGame();
        _menu.Received(1).Notify(BoardExit.StartFailed);
    }

    [TestMethod]
    public void Tick_AMatchThatIsOver_LeavesAfterTheLongerWait_AndSaysNothing()
    {
        _exit.Tick(BoardExit.AfterFailureSeconds + 1f, failed: false, over: true);
        _menu.DidNotReceive().EndGame();

        _exit.Tick(BoardExit.AfterResultSeconds, failed: false, over: true);

        _menu.Received(1).EndGame();
        _menu.DidNotReceive().Notify(Arg.Any<string>());
    }

    [TestMethod]
    public void Tick_AfterItLeft_LeavesNoMore()
    {
        _exit.Tick(BoardExit.AfterFailureSeconds + 1f, failed: true, over: false);

        _exit.Tick(BoardExit.AfterResultSeconds * 2, failed: true, over: true);

        _menu.Received(1).EndGame();
    }

    [TestMethod]
    public void Tick_AStepThatIsNotATime_CountsNothing()
    {
        _exit.Tick(float.NaN, failed: true, over: false);
        _exit.Tick(0f, failed: true, over: false);
        _exit.Tick(-BoardExit.AfterResultSeconds, failed: true, over: false);
        _menu.DidNotReceive().EndGame();

        _exit.Tick(BoardExit.AfterFailureSeconds, failed: true, over: false);

        _menu.Received(1).EndGame();
    }

    [TestMethod]
    public void Tick_AMenuThatThrows_IsLoggedOnce_AndNotTriedAgain()
    {
        _menu.When(m => m.EndGame()).Do(_ => throw new InvalidOperationException("no game"));

        _exit.Tick(BoardExit.AfterFailureSeconds, failed: true, over: false);
        _exit.Tick(BoardExit.AfterFailureSeconds, failed: true, over: false);

        _menu.Received(1).EndGame();
        _logger.Received(1).LogWarning(Arg.Is<string>(line => line.Contains("returning to the main menu failed: no game")));
    }
}
