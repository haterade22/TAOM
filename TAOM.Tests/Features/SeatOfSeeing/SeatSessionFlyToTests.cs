using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Client.Features.SeatOfSeeing;
using TAOM.Core.Logging;
using TAOM.Features.SeatOfSeeing;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>The glide to a point a company card asks for: it reaches the point, flight input ends it, a keep is let go, and the rise ignores it.</summary>
[TestClass]
public class SeatSessionFlyToTests
{
    private const float Eps = 0.05f;
    private const float Dt = 1f / 60f;
    private static readonly SeatPermissions Allowed = new(Camera: true, FightOn: true, Orders: true, Time: true, TakeSoldier: true);

    private FakeSeatScreen _screen = null!;
    private RecordingOutcomeLog _log = null!;
    private SeatSession _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        SeatPresence.Set(false);
        _screen = new FakeSeatScreen();
        _log = new RecordingOutcomeLog();
        _sut = new SeatSession(_screen, new FakeSeatHero(), new FakeSeatSettings(), () => Allowed, _log, Substitute.For<IModLogger>(), "9");
    }

    [TestCleanup]
    public void Cleanup() => SeatPresence.Set(false);

    private void Seated()
    {
        _sut.OnScreenTick(true);
        for (var i = 0; i < 40 && _sut.State != SeatState.Seated; i++)
            _sut.OnFrame(0.1f);
        Assert.AreEqual(SeatState.Seated, _sut.State);
        _sut.OnFrame(Dt);
    }

    private SeatPose LastPose => _screen.Frames.Last().Pose;

    private void Frames(int count)
    {
        for (var i = 0; i < count; i++)
            _sut.OnFrame(Dt);
    }

    [TestMethod]
    public void LookAt_WhileSeated_GlidesToTheViewThatShowsThePoint()
    {
        Seated();
        var start = LastPose;
        SeatPresence.RequestLookAt(150f, 260f);

        Frames(60);

        var end = LastPose;
        var height = start.Z - _screen.Ground;
        var back = Math.Min(height / (float)Math.Tan(start.Pitch), 4f * height);
        Assert.AreEqual(150f + (float)Math.Sin(start.Yaw) * back, end.X, Eps);
        Assert.AreEqual(260f - (float)Math.Cos(start.Yaw) * back, end.Y, Eps);
        Assert.AreEqual(start.Z, end.Z, Eps);
        Assert.AreEqual(start.Yaw, end.Yaw, 0.001f);
        Assert.AreEqual(start.Pitch, end.Pitch, 0.001f);
    }

    [TestMethod]
    public void LookAt_TheGlideMovesInSteps_NotInOneJump()
    {
        Seated();
        var start = LastPose;
        SeatPresence.RequestLookAt(400f, 600f);

        _sut.OnFrame(Dt);
        var first = LastPose;
        Frames(10);
        var later = LastPose;

        var jump = Math.Abs(first.Y - start.Y) + Math.Abs(first.X - start.X);
        var travelled = Math.Abs(later.Y - start.Y) + Math.Abs(later.X - start.X);
        Assert.IsTrue(jump < travelled, "the glide keeps moving over the next frames");
        Assert.IsTrue(travelled < 400f, "and has not reached the point after a sixth of a second");
    }

    [TestMethod]
    public void LookAt_FlightInputDuringTheGlide_EndsItAndTheViewFliesOnFromWhereItIs()
    {
        Seated();
        SeatPresence.RequestLookAt(400f, 600f);
        Frames(10);
        var before = LastPose;

        _screen.Input = new SeatInput(0f, 1f, 0f, 0f, 0f, 0f, false);
        Frames(1);
        _screen.Input = default;
        var afterInput = LastPose;
        Frames(60);

        var end = LastPose;
        Assert.AreEqual(afterInput.X, end.X, 0.5f, "no glide runs on after the input");
        Assert.AreEqual(afterInput.Y, end.Y, 0.5f);
        Assert.IsTrue(Math.Abs(end.Y - 600f) > 20f || Math.Abs(end.X - 400f) > 20f, "the view is not at the goal");
        Assert.IsTrue(Math.Abs(afterInput.Y - before.Y) + Math.Abs(afterInput.X - before.X) > 0f);
    }

    [TestMethod]
    public void LookAt_AfterTheGlide_TheViewHoldsTheGoal()
    {
        Seated();
        SeatPresence.RequestLookAt(200f, 300f);
        Frames(60);
        var arrived = LastPose;

        Frames(30);

        Assert.AreEqual(arrived.X, LastPose.X, Eps);
        Assert.AreEqual(arrived.Y, LastPose.Y, Eps);
    }

    [TestMethod]
    public void LookAt_WhileKeepingToASoldier_LetsTheKeepGo()
    {
        Seated();
        _screen.Kept = new SeatTargetRead(false, LastPose.X, LastPose.Y + 20f, LastPose.Z - 10f);
        _sut.PressKeep();
        _sut.OnMissionTick();
        Assert.AreNotEqual(SeatKeepKind.None, _sut.Keep);

        SeatPresence.RequestLookAt(300f, 300f);
        Frames(2);

        Assert.AreEqual(SeatKeepKind.None, _sut.Keep);
        Assert.AreEqual(1, _screen.Unkeeps);
    }

    [TestMethod]
    public void LookAt_WhileRising_IsDroppedAndNoGlideStartsLater()
    {
        _sut.OnScreenTick(true);
        Assert.AreEqual(SeatState.Rising, _sut.State);
        SeatPresence.RequestLookAt(900f, 900f);
        for (var i = 0; i < 40 && _sut.State != SeatState.Seated; i++)
            _sut.OnFrame(0.1f);
        Assert.AreEqual(SeatState.Seated, _sut.State);
        _sut.OnFrame(Dt);
        var arrived = LastPose;

        Frames(60);

        Assert.AreEqual(arrived.X, LastPose.X, Eps);
        Assert.AreEqual(arrived.Y, LastPose.Y, Eps);
        Assert.IsFalse(SeatPresence.TakeLookAt(out _, out _));
    }

    [TestMethod]
    public void LookAt_AGroundThatIsNotARealNumber_StartsNoGlide()
    {
        Seated();
        var start = LastPose;
        _screen.GroundAt = (_, _) => float.NaN;
        SeatPresence.RequestLookAt(400f, 600f);

        Frames(60);

        Assert.AreEqual(start.X, LastPose.X, Eps);
        Assert.AreEqual(start.Y, LastPose.Y, Eps);
        Assert.IsFalse(_sut.Faulted);
    }

    [TestMethod]
    public void PlaceCamera_MovesAndHoldsTheViewAtThePose_AndRefusesWhileOffOrNonFinite()
    {
        var target = new SeatPose(250f, 320f, 140f, 0.5f, 0.45f);
        Assert.IsFalse(_sut.PlaceCamera(target), "off state refuses placement");

        Seated();
        Assert.IsFalse(_sut.PlaceCamera(new SeatPose(float.NaN, 0f, 10f, 0f, 0f)), "non-finite pose refused");

        Assert.IsTrue(_sut.PlaceCamera(target));
        Frames(10);

        Assert.AreEqual(250f, LastPose.X, Eps);
        Assert.AreEqual(320f, LastPose.Y, Eps);
        Assert.AreEqual(140f, LastPose.Z, Eps);
        Assert.AreEqual(0.5f, LastPose.Yaw, Eps);
        Assert.AreEqual(0.45f, LastPose.Pitch, Eps);
        Assert.IsFalse(_sut.Faulted);
    }
}
