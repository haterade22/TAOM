using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Client.Features.SeatOfSeeing;
using TAOM.Core.Logging;
using TAOM.Features.SeatOfSeeing;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>What the session publishes for the time buttons, and how a click on one reaches the time rule.</summary>
[TestClass]
public class SeatTimePublishTests
{
    private const float Frame = 1f / 60f;
    private static readonly SeatPermissions Allowed = new(Camera: true, FightOn: true, Orders: true, Time: true, TakeSoldier: true);

    private FakeSeatScreen _screen = null!;
    private FakeSeatHero _hero = null!;
    private FakeSeatSettings _settings = null!;
    private SeatPermissions _permissions;
    private SeatSession _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        SeatPresence.Set(false);
        _screen = new FakeSeatScreen();
        _hero = new FakeSeatHero();
        _settings = new FakeSeatSettings();
        _permissions = Allowed;
        _sut = new SeatSession(_screen, _hero, _settings, () => _permissions, new RecordingOutcomeLog(), Substitute.For<IModLogger>(), "7");
    }

    [TestCleanup]
    public void Cleanup() => SeatPresence.Set(false);

    private void Seated()
    {
        _sut.OnScreenTick(true);
        for (var i = 0; i < 40 && _sut.State != SeatState.Seated; i++)
            _sut.OnFrame(0.1f);
        Assert.AreEqual(SeatState.Seated, _sut.State);
    }

    private void Frames(int count)
    {
        for (var i = 0; i < count; i++)
            _sut.OnFrameTick(Frame);
    }

    [TestMethod]
    public void OnFrameTick_Seated_PublishesTheLevelTheCeilingAndThePermission()
    {
        Seated();

        Frames(1);

        Assert.IsTrue(SeatPresence.TimeAllowed);
        Assert.AreEqual(SeatTimeLadder.Normal, SeatPresence.TimeIndex);
        Assert.AreEqual(SeatTimeLadder.Fastest, SeatPresence.TimeCeiling, "the Seat is up");
    }

    [TestMethod]
    public void OnFrameTick_NotSeated_PublishesNothing()
    {
        Frames(30);

        Assert.IsFalse(SeatPresence.TimeAllowed);
    }

    [TestMethod]
    public void OnFrameTick_TheTimePermissionDenied_PublishesNotAllowed()
    {
        _permissions = Allowed with { Time = false };
        Seated();

        Frames(1);

        Assert.IsFalse(SeatPresence.TimeAllowed);
    }

    [TestMethod]
    public void OnFrameTick_AnotherViewOwnsTheClock_PublishesTheCeilingAtNormal()
    {
        _screen.OwnedElsewhere = true;
        Seated();

        Frames(1);

        Assert.AreEqual(SeatTimeLadder.Normal, SeatPresence.TimeCeiling);
    }

    [TestMethod]
    public void OnFrameTick_AfterAStep_PublishesTheNewLevelWithinAFrame()
    {
        Seated();
        Frames(1);

        _sut.PressTime(SeatTimeKey.Quicken);
        Frames(1);

        Assert.AreEqual(SeatTimeLadder.Normal + 1, SeatPresence.TimeIndex);
    }

    [TestMethod]
    public void OnFrameTick_BetweenTwoQuarterSeconds_ReadsThePermissionOnce()
    {
        var reads = 0;
        _sut = new SeatSession(_screen, _hero, _settings, () =>
        {
            reads++;
            return _permissions;
        }, new RecordingOutcomeLog(), Substitute.For<IModLogger>(), "7");
        Seated();
        Frames(1);
        var before = reads;

        Frames(10);

        Assert.AreEqual(before, reads, "ten frames is under a quarter of a second");
    }

    [TestMethod]
    public void TakeTimeClick_AStayClickWhilePaused_Resumes()
    {
        Seated();
        _sut.PressTime(SeatTimeKey.Stay);
        Assert.IsTrue(_screen.Paused);

        SeatPresence.RequestTime(SeatTimeKey.Stay);
        _sut.TakeTimeClick();

        Assert.IsFalse(_screen.Paused);
    }

    [TestMethod]
    public void TakeTimeClick_AFasterClickAtTheCeiling_DoesNotMoveTheLevel()
    {
        _screen.OwnedElsewhere = true;
        Seated();

        SeatPresence.RequestTime(SeatTimeKey.Quicken);
        _sut.TakeTimeClick();

        Assert.AreEqual(1f, _sut.TimeLevel);
        Assert.IsFalse(_screen.FixedStep);
    }

    [TestMethod]
    public void TakeTimeClick_NothingWaiting_DoesNothing()
    {
        Seated();

        _sut.TakeTimeClick();

        Assert.AreEqual(1f, _sut.TimeLevel);
    }

    [TestMethod]
    public void TakeTimeClick_AClickOnQuicken_StepsAsTheKeyDoes()
    {
        Seated();

        SeatPresence.RequestTime(SeatTimeKey.Quicken);
        _sut.TakeTimeClick();

        Assert.AreEqual(2f, _sut.TimeLevel);
    }

    [TestMethod]
    public void TheKeysTick_TakesTheClickBeforeTheFrameRule()
    {
        var keys = System.IO.File.ReadAllText(TAOM.Tests.Infrastructure.RepoPaths.RepoPath("Client", "Features", "SeatOfSeeing", "SeatKeys.cs"));

        var take = keys.IndexOf("_session.TakeTimeClick();", System.StringComparison.Ordinal);
        var frame = keys.IndexOf("_session.OnFrameTick(dt);", System.StringComparison.Ordinal);
        Assert.IsTrue(take > 0 && take < frame, "a click lands in the same frame's time rule");
    }
}
