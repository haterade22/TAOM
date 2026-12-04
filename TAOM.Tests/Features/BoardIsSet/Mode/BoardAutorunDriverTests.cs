using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Autorun;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;
using TAOM.Tests.Features.BoardIsSet.Domain;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.BoardIsSet.Mode;

/// <summary>An unattended run of several starts from the menu: each start in its order, and a start that fails is reported and never hidden by a later one.</summary>
[TestClass]
public class BoardAutorunDriverTests
{
    private FakeHost _host = null!;
    private BoardSession _session = null!;
    private BoardAutorunDriver _driver = null!;

    private void Arm(string more)
    {
        var paths = Substitute.For<IPathService>();
        paths.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        var logger = Substitute.For<IModLogger>();
        var plan = BoardAutorunPlan.Resolve("arm.txt", _ => "west=gondor\neast=mordor\nout=C:/out\nscene=field\n" + more);
        _host = new FakeHost();
        _session = new BoardSession();
        _driver = new BoardAutorunDriver(plan, _host, _session, new BoardCatalog(paths, logger), new BoardRunReport(logger, Substitute.For<IOutcomeLog>()), logger);
    }

    [TestMethod]
    public void Tick_LooksThenTheMatch_StartsEachLookThenTheMatchInOneRun()
    {
        Arm("looks=a,b\nthen_match=1\n");

        Look();
        Look();
        Start();
        _session.Close();
        Tick(2);
        BackAtMenu();

        Assert.AreEqual("a True, b True, field False", string.Join(", ", _host.Starts.Select(s => $"{s.Scene} {s.Look}")));
        CollectionAssert.AreEqual(new[] { "hud_look_00_a.bmp", "hud_look_01_b.bmp" }, _host.Shots);
        StringAssert.StartsWith(_host.Done, "reason=match-vanished");
    }

    [TestMethod]
    public void Tick_LooksWithoutTheMatch_EndAfterTheLastLookAsBefore()
    {
        Arm("looks=a,b\n");

        Look();
        Look();

        Assert.AreEqual(2, _host.Starts.Count);
        StringAssert.StartsWith(_host.Done, "reason=final");
        Assert.IsTrue(_host.Quitted);
    }

    [TestMethod]
    public void Tick_TheMenuDoesNotComeBackAfterALook_ReportsItAndSkipsNothingSilently()
    {
        Arm("looks=a,b\nthen_match=1\n");

        Start();
        Tick(6);
        _session.Close();
        Tick(70);

        StringAssert.StartsWith(_host.Done, "reason=no-menu");
        Assert.AreEqual(1, _host.Starts.Count);
    }

    [TestMethod]
    public void Tick_ALookThatVanishesBeforeItsPicture_IsAFailureThatTheMatchDoesNotHide()
    {
        Arm("looks=a\nthen_match=1\n");

        Start();
        Tick(1);
        _session.Close();
        Tick(1);
        BackAtMenu();
        Start();
        _session.Close();
        Tick(2);
        BackAtMenu();

        Assert.AreEqual(0, _host.Shots.Count);
        Assert.AreEqual(2, _host.Starts.Count, "the run goes on to the match");
        StringAssert.StartsWith(_host.Done, "reason=look-vanished");
    }

    [TestMethod]
    public void Tick_TheMenuNeverComes_EndsAtTheWallLimitWithADoneFile()
    {
        Arm("wall_limit_seconds=30\n");
        _host.AtMainMenu = false;

        Tick(40);

        StringAssert.StartsWith(_host.Done, "reason=wall-limit");
        Assert.IsTrue(_host.Quitted);
        Assert.AreEqual(0, _host.Starts.Count);
    }

    /// <summary>A start that fails inside the mission goes back to the menu by itself (<c>BoardExit</c>): the run ends at once and does not wait out the load limit.</summary>
    [TestMethod]
    public void Tick_AStartThatFailsBackToTheMenu_EndsAsNoStartAtOnce()
    {
        Arm("");
        _host.AtMainMenu = true;
        Tick(5);
        Assert.AreEqual(1, _host.Starts.Count);
        Tick(2);
        Assert.AreEqual("", _host.Done, "the menu still shows just after the start: no failure yet");

        _host.AtMainMenu = false;
        Tick(5);
        _host.AtMainMenu = true;
        Tick(2);

        StringAssert.StartsWith(_host.Done, "reason=no-start");
        Assert.AreEqual(1, _host.Starts.Count);
    }

    /// <summary>From the menu: the settle, the start and the load of the field.</summary>
    private void Start()
    {
        _host.AtMainMenu = true;
        Tick(5);
        _host.AtMainMenu = false;
        var setup = _host.Starts.Last();
        _session.Open(setup, BoardTestData.Match(new[] { BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4)), BoardTestData.Piece(2, BoardSide.East, new Hex(5, 4)) }),
            new BoardGeometry(16, 9, new GroundPoint(0f, 0f), 0f, 4f), _ => BoardRefusal.None, (_, _) => false, () => { }, _ => null);
        Tick(1);
    }

    /// <summary>A look from the menu to its picture and back to the menu.</summary>
    private void Look()
    {
        Start();
        Tick(5);
        _session.Close();
        BackAtMenu();
    }

    private void BackAtMenu()
    {
        _host.AtMainMenu = true;
        Tick(1);
    }

    private void Tick(int seconds)
    {
        for (var i = 0; i < seconds; i++)
            _driver.Tick(1f);
    }

    private sealed class FakeHost : IBoardAutorunHost
    {
        public bool AtMainMenu { get; set; } = true;

        public List<BoardMatchSetup> Starts { get; } = new();

        public List<string> Shots { get; } = new();

        public string Done { get; private set; } = "";

        public bool Quitted { get; private set; }

        public bool HideAnyInquiry() => false;

        public bool Start(BoardMatchSetup setup)
        {
            Starts.Add(setup);
            return true;
        }

        public void ReturnToMainMenu()
        {
        }

        public void PlayAgain()
        {
        }

        public void WriteFile(string name, string text)
        {
            if (name == BoardAutorunDriver.DoneFile)
                Done = text;
        }

        public void TakeScreenshot(string name) => Shots.Add(name);

        public void Quit() => Quitted = true;
    }
}
