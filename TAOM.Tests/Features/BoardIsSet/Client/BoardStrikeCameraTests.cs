using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.BoardIsSet;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;
using TAOM.Tests.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Client;

/// <summary>The near pictures of the blows: where the camera stands, how long it stays, and when it leaves.</summary>
[TestClass]
public class BoardStrikeCameraTests
{
    private Dictionary<int, (float X, float Y, float Z)?> _places = null!;
    private BoardSession _session = null!;
    private BoardStrikeCamera _camera = null!;

    [TestInitialize]
    public void SetUp() => Open(null);

    private void Open(BoardGrid? grid)
    {
        _places = new Dictionary<int, (float X, float Y, float Z)?> { [1] = (0f, 0f, 10f), [2] = (3f, 0f, 10f), [3] = (40f, 40f, 10f) };
        var match = BoardTestData.Match(new[]
        {
            BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4)),
            BoardTestData.Piece(2, BoardSide.East, new Hex(5, 4)),
            BoardTestData.Piece(3, BoardSide.East, new Hex(9, 4), BoardTestData.Stats() with { Figures = 1 }),
        }, grid);
        _session = new BoardSession();
        _session.Open(new BoardMatchSetup("scene", "gondor", "mordor", BoardAiLevel.Captain, 1), match, new BoardGeometry(16, 9, new GroundPoint(0f, 0f), 0f, 4f),
            _ => BoardRefusal.None, (_, _) => false, () => { }, id => _places[id]);
        _camera = new BoardStrikeCamera();
    }

    [TestMethod]
    public void Melee_IsSeenFromTheSideAtTheHeightOfAMan()
    {
        Show(new StrikeRolled { AttackerId = 1, TargetId = 2 });

        var shot = _camera.Shot!.Value;
        Assert.AreEqual(BoardStrikeCamera.SideMetres, Distance(shot, 1.5f, 0f), 1e-3);
        Assert.AreEqual(11.5f, shot.Z, 1e-3f);
        Assert.AreEqual((1.5f, 0f, 11.2f), (shot.LookX, shot.LookY, shot.LookZ));
        var fromLine = Math.Abs(Math.Atan2(shot.Y, shot.X - 1.5f)) * 180 / Math.PI;
        Assert.IsTrue(fromLine is >= 60 and <= 80, $"{fromLine:F0} degrees from the line of the attack");
    }

    [TestMethod]
    public void Shot_LooksAtItsPoint()
    {
        var shot = new BoardShot(0f, -5f, 6f, 0f, 0f, 1f, 42f);

        Assert.AreEqual(0f, shot.Yaw, 1e-4f);
        Assert.AreEqual(Math.PI / 4, shot.Pitch, 1e-4);
        Assert.AreEqual(Math.PI / 2, new BoardShot(5f, 0f, 1f, 0f, 0f, 1f, 42f).Yaw, 1e-4, "a look along -X is a quarter turn to the left");
    }

    [TestMethod]
    public void ABeast_IsSeenFromFartherAwayAndHigherUp()
    {
        Show(new StrikeRolled { AttackerId = 3, TargetId = 2 });

        var shot = _camera.Shot!.Value;
        Assert.AreEqual(BoardStrikeCamera.BeastMetres, Distance(shot, 21.5f, 20f), 1e-2);
        Assert.AreEqual(12.6f, shot.LookZ, 1e-3f);
    }

    [TestMethod]
    public void TheStrikeBack_KeepsThePicture()
    {
        Show(new StrikeRolled { AttackerId = 1, TargetId = 2 });
        var shot = _camera.Shot;
        _camera.Step(_session, 2.5f);

        Show(new StrikeRolled { AttackerId = 2, TargetId = 1 });
        Assert.AreEqual(shot, _camera.Shot);
        _camera.Step(_session, 2.5f);
        Assert.AreEqual(shot, _camera.Shot, "the second strike has its own time");
        _camera.Step(_session, 1f);
        Assert.IsNull(_camera.Shot);
    }

    [TestMethod]
    public void AnotherSquadBesideTheFight_SendsTheCameraToTheOtherSide()
    {
        foreach (var side in new[] { 1f, -1f })
        {
            SetUp();
            _places[3] = (2f, side * 5f, 10f);

            Show(new StrikeRolled { AttackerId = 1, TargetId = 2 });

            Assert.IsTrue(_camera.Shot!.Value.Y * side < 0f, $"the camera stands in the squad at {side * 5f}");
        }
    }

    [TestMethod]
    public void AWoodBesideTheFight_SendsTheCameraToTheOtherSide()
    {
        foreach (var side in new[] { 1f, -1f })
        {
            var wood = new BoardGeometry(16, 9, new GroundPoint(0f, 0f), 0f, 4f).HexAt(new GroundPoint(1.5f, side * 4f))!.Value;
            Open(new BoardGrid(16, 9, new Dictionary<Hex, HexKind> { [wood] = HexKind.Wood }));

            Show(new StrikeRolled { AttackerId = 1, TargetId = 2 });

            Assert.IsTrue(_camera.Shot!.Value.Y * side < 0f, $"the camera looks through the bushes at {side * 4f}");
        }
    }

    [TestMethod]
    public void AVolley_IsSeenFromBehindTheArchersAndThenAtTheTarget()
    {
        _places[2] = (20f, 0f, 10f);

        Show(new StrikeRolled { AttackerId = 1, TargetId = 2, Missile = true });
        var first = _camera.Shot!.Value;
        Assert.AreEqual(-BoardStrikeCamera.BehindMetres, first.X, 1e-3f);
        Assert.AreEqual(20f, first.LookX, 1e-3f);

        _camera.Step(_session, 1.3f);
        Assert.AreEqual(BoardStrikeCamera.TargetMetres, Distance(_camera.Shot!.Value, 20f, 0f), 1e-3);
        _camera.Step(_session, 2f);
        Assert.IsNull(_camera.Shot);
    }

    [TestMethod]
    public void AVolleyWithARockBehindTheArchers_IsSeenAtTheTargetAtOnce()
    {
        var rock = new BoardGeometry(16, 9, new GroundPoint(0f, 0f), 0f, 4f).HexAt(new GroundPoint(-4f, 0f))!.Value;
        Open(new BoardGrid(16, 9, new Dictionary<Hex, HexKind> { [rock] = HexKind.Blocked }));
        _places[2] = (20f, 0f, 10f);

        Show(new StrikeRolled { AttackerId = 1, TargetId = 2, Missile = true });

        Assert.AreEqual(BoardStrikeCamera.TargetMetres, Distance(_camera.Shot!.Value, 20f, 0f), 1e-3);
    }

    [TestMethod]
    public void TheNextTurn_EndsThePictureSoon()
    {
        Show(new StrikeRolled { AttackerId = 1, TargetId = 2, Dice = new List<DieResult> { new(0, 20, BlowOutcome.Critical, 7, true) } });

        Show(new TurnBegan(2, BoardSide.East));
        Assert.IsNotNull(_camera.Shot);
        _camera.Step(_session, 0.7f);

        Assert.IsNull(_camera.Shot);
    }

    [TestMethod]
    public void ASquadWithNobodyOnTheField_HasNoPicture()
    {
        _places[2] = null;

        Show(new StrikeRolled { AttackerId = 1, TargetId = 2 });

        Assert.IsNull(_camera.Shot);
    }

    private void Show(BoardEvent e)
    {
        _session.Show(e);
        _camera.Step(_session, 0f);
    }

    private static double Distance(BoardShot shot, float x, float y) => Math.Sqrt((shot.X - x) * (shot.X - x) + (shot.Y - y) * (shot.Y - y));
}
