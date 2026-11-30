using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Client.Features.MarshalsWord;
using TAOM.Core.Logging;
using TAOM.Features.MarshalsWord;
using TAOM.Features.MarshalsWord.Domain;
using TAOM.Tests.Features.SeatOfSeeing;

namespace TAOM.Tests.Features.MarshalsWord;

/// <summary>The order arrows in the session: when they are drawn, what road they show, and when they go (docs/features/order-arrows.md).</summary>
[TestClass]
[TestCategory("RequiresGame")]
public class MarshalSessionArrowTests
{
    private FakeMarshalOrders _orders = null!;
    private FakeMarshalScreen _screen = null!;
    private FakeMarshalSettings _settings = null!;
    private RecordingOutcomeLog _log = null!;
    private MarshalSession _session = null!;

    [TestInitialize]
    public void Setup()
    {
        MarshalHooks.Clear();
        _orders = new FakeMarshalOrders();
        _screen = new FakeMarshalScreen();
        _settings = new FakeMarshalSettings();
        _log = new RecordingOutcomeLog();
        _session = new MarshalSession(_orders, new FakeMarshalFire(), new FakeMarshalThrowers(), new FakeMarshalOutlines(), _screen, _settings, () => true, _log,
            Substitute.For<IModLogger>(), "7");
        _session.OnMissionTick();
        Assert.IsTrue(_session.IsLive);
        _orders.Selected.Add(1);
    }

    [TestCleanup]
    public void Cleanup() => MarshalHooks.Clear();

    private static MarshalScreenInput Frame(bool panel = true, float time = 0f) => new(false, false, panel, time);

    private void Walk(int company = 1, float toX = 50f, bool target = false) =>
        _orders.Routes[company] = new RouteRead(company, new RoutePoint(0f, 0f, 0f), true, new RoutePoint(toX, 0f, 0f), target, new RoutePoint(0f, 40f, 0f));

    private void Queue(float x, float y, int company = 1) =>
        _session.Queue.Enqueue(new[] { company }, StepEnd.Arrival, new FakePayload("move") { HasPoint = true, X = x, Y = y }, needsWaitTest: false);

    [TestMethod]
    public void AWalkingCompany_WithThePanelOpen_GetsGreenArrowsAlongItsWalk()
    {
        Walk();

        _session.OnScreenTick(Frame(time: 1f));

        var pieces = _screen.ShownArrows.Last();
        Assert.AreEqual(1, pieces.Count(p => p.IsHead), "one long arrow: one head");
        Assert.IsTrue(pieces.Count > 5, "a 50 m walk has a shaft of several segments");
        Assert.IsTrue(pieces.All(p => p.Kind == LegKind.Walk && p.FromY == 0f && p.ToY == 0f && p.ToX > p.FromX));
        Assert.AreEqual(50f, pieces.Single(p => p.IsHead).ToX, 1e-4f, "the head ends on the order point");
    }

    [TestMethod]
    public void AQueuedStep_AddsAQueuedLegAfterTheWalk()
    {
        Walk();
        Queue(50f, 30f);

        _session.OnScreenTick(Frame(time: 1f));

        var pieces = _screen.ShownArrows.Last();
        Assert.AreEqual(1, pieces.Count(p => p.IsHead && p.Kind == LegKind.Queued));
        Assert.IsTrue(pieces.Where(p => p.Kind == LegKind.Queued).All(p => Math.Abs(p.FromX - 50f) < 1e-4f && Math.Abs(p.ToX - 50f) < 1e-4f && p.ToY > p.FromY), "the queued leg runs from the order point to the queued point");
    }

    [TestMethod]
    public void AStartedStep_AddsNoLeg()
    {
        Queue(50f, 30f);
        _session.Queue.Start(_session.Queue.StepsOf(1)[0], 1.0, 30.0);
        _orders.Routes[1] = new RouteRead(1, new RoutePoint(0f, 0f, 0f), false, default, false, default);

        _session.OnScreenTick(Frame(time: 1f));

        Assert.AreEqual(0, _screen.ShownArrows.Last().Count);
    }

    [TestMethod]
    public void ACompanyWithATarget_GetsRedArrowsToIt()
    {
        _orders.Routes[1] = new RouteRead(1, new RoutePoint(0f, 0f, 0f), false, default, true, new RoutePoint(0f, 40f, 0f));

        _session.OnScreenTick(Frame(time: 1f));

        var pieces = _screen.ShownArrows.Last();
        Assert.IsTrue(pieces.Count > 0 && pieces.All(p => p.Kind == LegKind.Attack));
        Assert.AreEqual(40f, pieces.Single(p => p.IsHead).ToY, 1e-4f);
    }

    [TestMethod]
    public void TheRoad_RefreshesEveryQuarterSecond_WithNoQueueChange()
    {
        Walk();
        _session.OnScreenTick(Frame(time: 1f));
        var drawn = _screen.ShownArrows.Count;

        _session.OnScreenTick(Frame(time: 1.1f));
        Assert.AreEqual(drawn, _screen.ShownArrows.Count);

        _orders.Routes[1] = new RouteRead(1, new RoutePoint(10f, 0f, 0f), true, new RoutePoint(50f, 0f, 0f), false, default);
        _session.OnScreenTick(Frame(time: 1.3f));

        Assert.AreEqual(drawn + 1, _screen.ShownArrows.Count, "the company moved, so the walk is read again");
    }

    [TestMethod]
    public void ThePanelClosing_HidesTheArrows_Once()
    {
        Walk();
        _session.OnScreenTick(Frame(time: 1f));

        _session.OnScreenTick(Frame(panel: false, time: 1.1f));
        _session.OnScreenTick(Frame(panel: false, time: 1.2f));

        CollectionAssert.AreEqual(new[] { "hide" }, _screen.ArrowCalls);
    }

    [TestMethod]
    public void TheSettingOff_ShowsNoArrows_AndHidesThoseShown()
    {
        Walk();
        _session.OnScreenTick(Frame(time: 1f));
        _settings.OrderArrows = false;

        _session.OnScreenTick(Frame(time: 1.5f));
        _session.OnScreenTick(Frame(time: 2f));

        Assert.AreEqual(1, _screen.ShownArrows.Count, "no arrows are drawn once the setting is off");
        CollectionAssert.AreEqual(new[] { "hide" }, _screen.ArrowCalls);
        Assert.IsTrue(_screen.Shown.Count >= 1, "the flags keep their own rule");
    }

    [TestMethod]
    public void Deployment_ShowsNoArrows()
    {
        Walk();
        _orders.IsDeployment = true;

        _session.OnScreenTick(Frame(time: 1f));

        Assert.AreEqual(0, _screen.ShownArrows.Count);
    }

    [TestMethod]
    public void AFault_HidesTheArrows_BeforeTheTeardownDropsThePool()
    {
        Walk();
        _session.OnScreenTick(Frame(time: 1f));
        _orders.FailOnNow = new InvalidOperationException("boom");

        _session.OnMissionTick();

        CollectionAssert.AreEqual(new[] { "hide", "drop" }, _screen.ArrowCalls);
    }

    [TestMethod]
    public void Finish_DropsTheArrows()
    {
        Walk();
        _session.OnScreenTick(Frame(time: 1f));

        _session.Finish();

        CollectionAssert.AreEqual(new[] { "drop" }, _screen.ArrowCalls);
    }

    [TestMethod]
    public void TheFirstShow_WritesOnePassLineWithTheArrowCount_ForTheMission()
    {
        Walk();

        _session.OnScreenTick(Frame(time: 1f));
        _session.OnScreenTick(Frame(time: 2f));

        Assert.AreEqual(1, _log.Count("pass", MarshalChecks.ArrowsId));
    }

    [TestMethod]
    public void ARouteThatCannotBeRead_DrawsNothing()
    {
        _session.OnScreenTick(Frame(time: 1f));

        Assert.AreEqual(0, _screen.ShownArrows.Last().Count);
    }

    private static MarshalScreenInput AllRoutesFrame(float time) => new(false, false, true, time, allRoutesDown: true);

    [TestMethod]
    public void HoldingTheAllRoutesKey_AddsTheArrowsOfUnselectedCompanies_AndReleasingDropsThem()
    {
        Walk();
        Walk(company: 2, toX: 30f);
        _orders.Own.AddRange(new[] { 1, 2 });

        _session.OnScreenTick(Frame(time: 1f));
        Assert.AreEqual(1, _screen.ShownArrows.Last().Count(p => p.IsHead), "only the selected company");

        _session.OnScreenTick(AllRoutesFrame(1.01f));
        Assert.AreEqual(2, _screen.ShownArrows.Last().Count(p => p.IsHead), "the key adds the other company at once, inside the 0.25 s window");

        _session.OnScreenTick(Frame(time: 1.02f));
        Assert.AreEqual(1, _screen.ShownArrows.Last().Count(p => p.IsHead), "release hides the extra one at once");
    }

    [TestMethod]
    public void HoldingTheAllRoutesKey_SkipsACompanyOfOnlyThePlayersLord_AndKeepsTheRest()
    {
        Walk();
        Walk(company: 2, toX: 30f);
        _orders.Routes[3] = new RouteRead(3, new RoutePoint(0f, 0f, 0f), true, new RoutePoint(0f, 30f, 0f), false, default, playerAlone: true);
        _orders.Routes[4] = new RouteRead(4, new RoutePoint(0f, 0f, 0f), true, new RoutePoint(0f, 40f, 0f), false, default, playerAlone: true);
        _orders.Selected.Add(3);
        _orders.Own.AddRange(new[] { 1, 2, 3, 4 });

        _session.OnScreenTick(Frame(time: 1f));
        Assert.AreEqual(1, _screen.ShownArrows.Last().Count(p => p.IsHead), "selected: the lord's own company draws no arrow");

        _session.OnScreenTick(AllRoutesFrame(1.01f));
        Assert.AreEqual(2, _screen.ShownArrows.Last().Count(p => p.IsHead), "the all routes key adds the unselected normal company and skips the unselected lord's own company");
    }

    [TestMethod]
    public void HoldingTheAllRoutesKey_WithTheSettingOff_ShowsNothing()
    {
        Walk(company: 2, toX: 30f);
        _orders.Own.Add(2);
        _settings.OrderArrows = false;

        _session.OnScreenTick(AllRoutesFrame(1f));

        Assert.AreEqual(0, _screen.ShownArrows.Count);
    }

    [TestMethod]
    public void HoldingTheAllRoutesKey_DoesNotRebuildBetweenRefreshes()
    {
        Walk(company: 2, toX: 30f);
        _orders.Own.Add(2);

        _session.OnScreenTick(AllRoutesFrame(1f));
        _session.OnScreenTick(AllRoutesFrame(1.05f));
        _session.OnScreenTick(AllRoutesFrame(1.10f));

        Assert.AreEqual(1, _screen.ShownArrows.Count, "the 4 Hz refresh holds while the key stays down");
    }
}
