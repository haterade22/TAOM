using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.BoardIsSet;
using TAOM.Client.Features.FordsOfWar;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Tests.Features.BoardIsSet.Client;

/// <summary>Board camera rig arithmetic: panning, turning, zoom limits, board clamping and delayed draw-to-fight follow.</summary>
[TestClass]
public class BoardCameraRigTests
{
    private static readonly FordsCameraInput Idle = new(0f, 0f, 0f, 0f, 0f, 0f, false);

    [TestMethod]
    public void Step_PanForwardRightAndFast_MovesAlongBearingAndDoublesSpeedWithFast()
    {
        var board = new BoardGeometry(16, 9, new GroundPoint(0f, 0f), 0f, 4f);
        var forwardRig = new BoardCameraRig(board);
        var fastRig = new BoardCameraRig(board);
        var rightRig = new BoardCameraRig(board);
        var diagonalRig = new BoardCameraRig(board);
        var start = forwardRig.Focus;
        Assert.IsTrue(start.X < -5f, "the first look stands towards the player's own rows");

        forwardRig.Step(new FordsCameraInput(1f, 0f, 0f, 0f, 0f, 0f, false), 0.25f);
        fastRig.Step(new FordsCameraInput(1f, 0f, 0f, 0f, 0f, 0f, true), 0.25f);
        rightRig.Step(new FordsCameraInput(0f, 1f, 0f, 0f, 0f, 0f, false), 0.25f);
        diagonalRig.Step(new FordsCameraInput(1f, 1f, 0f, 0f, 0f, 0f, false), 0.25f);

        Assert.IsTrue(forwardRig.Focus.X > start.X);
        Assert.AreEqual(0f, forwardRig.Focus.Y, 1e-3f);
        Assert.AreEqual((forwardRig.Focus.X - start.X) * 2f, fastRig.Focus.X - start.X, 1e-3f);

        Assert.AreEqual(start.X, rightRig.Focus.X, 1e-3f);
        Assert.IsTrue(rightRig.Focus.Y < 0f);

        var straightDist = (float)Math.Sqrt(forwardRig.Focus.DistanceSquaredTo(start));
        var diagonalDist = (float)Math.Sqrt(diagonalRig.Focus.DistanceSquaredTo(start));
        Assert.AreEqual(straightDist, diagonalDist, 1e-3f);
    }

    [TestMethod]
    public void Step_RotateAndDrag_TurnsYawAndKeepsItWrapped()
    {
        var board = new BoardGeometry(16, 9, new GroundPoint(0f, 0f), 0f, 4f);
        var rig = new BoardCameraRig(board);
        var startYaw = rig.Yaw;

        rig.Step(new FordsCameraInput(0f, 0f, 1f, 0f, 0f, 0f, false), 0.2f);
        Assert.IsTrue(rig.Yaw > startYaw);

        var afterLeft = rig.Yaw;
        rig.Step(new FordsCameraInput(0f, 0f, 0f, 0f, 80f, 0f, false), 0.2f);
        Assert.IsTrue(rig.Yaw < afterLeft);

        for (var i = 0; i < 40; i++)
        {
            rig.Step(new FordsCameraInput(0f, 0f, 1f, 0f, 0f, 0f, false), 0.5f);
            Assert.IsTrue(rig.Yaw > -(float)Math.PI && rig.Yaw <= (float)Math.PI, $"Yaw {rig.Yaw} left (-pi, pi].");
        }
    }

    [TestMethod]
    public void Step_ZoomInAndOut_ClampsToMinAndMaxHeightAndSteepensPitchWhenHigher()
    {
        var board = new BoardGeometry(16, 9, new GroundPoint(0f, 0f), 0f, 4f);
        var rig = new BoardCameraRig(board);

        for (var i = 0; i < 40; i++)
            rig.Step(new FordsCameraInput(0f, 0f, 0f, 2f, 0f, 0f, false), 0.1f);
        var lowHeight = rig.Height;
        var lowPitch = rig.Pitch;

        for (var i = 0; i < 60; i++)
            rig.Step(new FordsCameraInput(0f, 0f, 0f, -2f, 0f, 0f, false), 0.1f);
        var highHeight = rig.Height;
        var highPitch = rig.Pitch;

        Assert.AreEqual(BoardCameraRig.MinHeight, lowHeight, 1e-4f);
        Assert.AreEqual(BoardCameraRig.MaxHeight, highHeight, 1e-4f);
        Assert.IsTrue(highPitch > lowPitch);
    }

    [TestMethod]
    public void Step_PanFarBeyondEdges_KeepsFocusOnBoardAcrossAxes()
    {
        foreach (var axis in new[] { 0f, 0.75f })
        {
            var board = new BoardGeometry(16, 9, new GroundPoint(50f, -30f), axis, 4f);
            var cos = (float)Math.Cos(axis);
            var sin = (float)Math.Sin(axis);
            var inputs = new[]
            {
                new FordsCameraInput(1f, 0f, 0f, 0f, 0f, 0f, true),
                new FordsCameraInput(-1f, 0f, 0f, 0f, 0f, 0f, true),
                new FordsCameraInput(0f, 1f, 0f, 0f, 0f, 0f, true),
                new FordsCameraInput(0f, -1f, 0f, 0f, 0f, 0f, true),
            };

            foreach (var input in inputs)
            {
                var rig = new BoardCameraRig(board);
                for (var i = 0; i < 30; i++)
                    rig.Step(input, 0.5f);

                var dx = rig.Focus.X - board.Centre.X;
                var dy = rig.Focus.Y - board.Centre.Y;
                var along = dx * cos + dy * sin;
                var across = -dx * sin + dy * cos;

                Assert.IsTrue(Math.Abs(along) <= board.HalfLength + 1e-3f, $"axis={axis} along={along} exceeded {board.HalfLength}.");
                Assert.IsTrue(Math.Abs(across) <= board.HalfBreadth + 1e-3f, $"axis={axis} across={across} exceeded {board.HalfBreadth}.");
            }
        }
    }

    [TestMethod]
    public void DrawTo_AnyHexOfTheBoardFromTheStartView_LeavesTheCameraStill()
    {
        foreach (var axis in new[] { 0f, 0.75f, 3.9f })
        {
            var board = new BoardGeometry(16, 9, new GroundPoint(50f, -30f), axis, 4f);
            var rig = new BoardCameraRig(board);
            var start = rig.Focus;
            for (var column = 0; column < 16; column++)
                for (var row = 0; row < 9; row++)
                {
                    rig.DrawTo(board.CentreOf(new Hex(column, row)));
                    rig.Step(Idle, 0.5f);
                    Assert.AreEqual(start, rig.Focus, $"axis {axis}, hex {column},{row}");
                }
        }
    }

    [TestMethod]
    public void DrawTo_AFightOutsideANearView_BringsTheCameraThereGently()
    {
        var board = new BoardGeometry(16, 9, new GroundPoint(0f, 0f), 0f, 4f);
        var rig = new BoardCameraRig(board, 8f);
        var fight = board.CentreOf(new Hex(14, 1));
        var start = rig.Focus.DistanceSquaredTo(fight);
        rig.DrawTo(fight);

        rig.Step(Idle, 0.1f);
        Assert.IsTrue(rig.Focus.DistanceSquaredTo(fight) < start, "the camera did not start");
        Assert.IsTrue(rig.Focus.DistanceSquaredTo(fight) > 0.4f * start, "the camera jumped");

        for (var i = 0; i < 40; i++)
            rig.Step(Idle, 0.1f);
        Assert.IsTrue(rig.Focus.DistanceSquaredTo(fight) < 0.05f);
    }

    [TestMethod]
    public void DrawTo_AfterThePlayerMovedTheView_WaitsForTheNextFight()
    {
        var board = new BoardGeometry(16, 9, new GroundPoint(0f, 0f), 0f, 4f);
        var rig = new BoardCameraRig(board, 8f);
        var fight = board.CentreOf(new Hex(14, 1));
        rig.DrawTo(fight);
        rig.Step(new FordsCameraInput(-1f, 0f, 0f, 0f, 0f, 0f, false), 0.2f);
        var chosen = rig.Focus;

        rig.DrawTo(fight);
        for (var i = 0; i < 60; i++)
            rig.Step(Idle, 0.1f);
        Assert.AreEqual(chosen, rig.Focus, "the camera went back to an old fight");

        rig.DrawTo(fight);
        for (var i = 0; i < 40; i++)
            rig.Step(Idle, 0.1f);
        Assert.IsTrue(rig.Focus.DistanceSquaredTo(fight) < 0.05f);
    }

    [TestMethod]
    public void Step_NonPositiveOrNaNTimeStep_ChangesNothing()
    {
        var board = new BoardGeometry(16, 9, new GroundPoint(10f, 20f), 0.3f, 4f);
        var rig = new BoardCameraRig(board);
        var startFocus = rig.Focus;
        var startYaw = rig.Yaw;
        var startHeight = rig.Height;
        var activeInput = new FordsCameraInput(1f, 1f, 1f, 2f, 50f, 0f, true);

        foreach (var badDt in new[] { 0f, -0.5f, float.NaN, float.NegativeInfinity })
            rig.Step(activeInput, badDt);

        Assert.AreEqual(startFocus, rig.Focus);
        Assert.AreEqual(startYaw, rig.Yaw);
        Assert.AreEqual(startHeight, rig.Height);
    }
}
