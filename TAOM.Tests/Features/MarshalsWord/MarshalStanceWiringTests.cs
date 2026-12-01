using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TAOM.Adapters;
using TAOM.Client.Features.MarshalsWord;
using TAOM.Core.Logging;
using TAOM.Features.MarshalsWord;
using TAOM.Features.MarshalsWord.Domain;
using TAOM.Tests.Features.SeatOfSeeing;

namespace TAOM.Tests.Features.MarshalsWord;

/// <summary>Where the stance keys are read, how a payload carries its stance, and how the session joins the driver to the order events.</summary>
[TestClass]
[TestCategory("RequiresGame")]
public class MarshalStanceWiringTests
{
    private FakeMarshalOrders _orders = null!;
    private FakeMarshalScreen _screen = null!;
    private FakeMarshalSettings _settings = null!;
    private FakeStanceAdapter _field = null!;
    private RecordingOutcomeLog _log = null!;
    private MarshalSession _session = null!;

    [TestInitialize]
    public void Setup()
    {
        MarshalHooks.Clear();
        _orders = new FakeMarshalOrders();
        _screen = new FakeMarshalScreen();
        _settings = new FakeMarshalSettings();
        _field = new FakeStanceAdapter();
        _log = new RecordingOutcomeLog();
        _session = Build(_field);
        _field.Companies[1] = new StanceCompanyRead(0f, 0f, false, StanceClass.Foot, 0f);
    }

    [TestCleanup]
    public void Cleanup() => MarshalHooks.Clear();

    private MarshalSession Build(IMarshalStanceAdapter? stances) =>
        new(_orders, new FakeMarshalFire(), new FakeMarshalThrowers(), new FakeMarshalOutlines(), _screen, _settings, () => true, _log, Substitute.For<IModLogger>(), "7", stances);

    private static MarshalScreenInput Frame(bool march = false, bool guard = false, bool panel = true) =>
        new(false, false, panel, 0f, marchKeyDown: march, guardKeyDown: guard);

    private void GoLive(double now = 1.0)
    {
        _orders.Now = now;
        _session.OnMissionTick();
        Assert.IsTrue(_session.IsLive);
    }

    [TestMethod]
    public void TheMarchKeyWithThePanelOpen_ArmsMarchAndFight()
    {
        GoLive();

        _session.OnScreenTick(Frame(march: true));

        Assert.AreEqual(StanceKind.MarchAndFight, MarshalHooks.StanceHeld);
    }

    [TestMethod]
    public void TheGuardKeyWithThePanelOpen_ArmsGuard()
    {
        GoLive();

        _session.OnScreenTick(Frame(guard: true));

        Assert.AreEqual(StanceKind.Guard, MarshalHooks.StanceHeld);
    }

    [TestMethod]
    public void BothKeysDown_MarchAndFightWins()
    {
        GoLive();

        _session.OnScreenTick(Frame(march: true, guard: true));

        Assert.AreEqual(StanceKind.MarchAndFight, MarshalHooks.StanceHeld);
    }

    [TestMethod]
    public void TheKeysWithThePanelShut_ArmNothing()
    {
        GoLive();

        _session.OnScreenTick(Frame(march: true, guard: true, panel: false));

        Assert.AreEqual(StanceKind.None, MarshalHooks.StanceHeld);
    }

    [TestMethod]
    public void TheSettingOff_ArmsNothingWhateverIsHeld()
    {
        GoLive();
        _settings.Stances = false;

        _session.OnScreenTick(Frame(march: true));

        Assert.AreEqual(StanceKind.None, MarshalHooks.StanceHeld);
    }

    [TestMethod]
    public void ReleasingTheKey_ClearsTheStanceAtTheNextFrame_AndTheClearClearsItToo()
    {
        GoLive();
        _session.OnScreenTick(Frame(march: true));

        _session.OnScreenTick(Frame());
        Assert.AreEqual(StanceKind.None, MarshalHooks.StanceHeld);

        _session.OnScreenTick(Frame(guard: true));
        MarshalHooks.Clear();
        Assert.AreEqual(StanceKind.None, MarshalHooks.StanceHeld);
    }

    [TestMethod]
    public void AMoveGivenByThePlayerWithAStanceHeld_StartsTheStanceAtTheNextTick_AndSaysSo()
    {
        GoLive();

        _orders.RaiseMoveGiven(StanceKind.Guard, 90f, 5f, 1);
        _orders.Now = 2.0;
        _session.OnMissionTick();

        Assert.AreEqual(90f, _session.Stances!.EntryOf(1)!.Value.PointX);
        CollectionAssert.AreEqual(new[] { (MarshalMessage.Guard, 1) }, _screen.SaidWithCount);
    }

    [TestMethod]
    public void ADirectOrderOnALaterFrame_EndsTheStanceTheSessionStarted()
    {
        GoLive();
        _orders.RaiseMoveGiven(StanceKind.MarchAndFight, 90f, 5f, 1);
        _orders.Now = 2.0;
        _session.OnMissionTick();

        _orders.RaiseDirectOrder(1);

        Assert.IsNull(_session.Stances!.EntryOf(1));
    }

    [TestMethod]
    public void AQueuedMoveStep_StartsItsStanceWhenItIsIssued_AndAPlainStepEndsIt()
    {
        GoLive();
        var move = new FakePayload("move");
        var plain = new FakePayload("charge");
        _orders.Stances[move] = StanceKind.Guard;
        _orders.Routes[1] = new RouteRead(1, new RoutePoint(0f, 0f, 0f), true, new RoutePoint(60f, 8f, 0f), false, default);
        _session.Queue.Enqueue(new[] { 1 }, StepEnd.Arrival, move, false);

        _orders.Now = 2.0;
        _session.OnMissionTick();
        Assert.AreEqual(StanceKind.Guard, _session.Stances!.EntryOf(1)!.Value.Kind);
        Assert.AreEqual(60f, _session.Stances.EntryOf(1)!.Value.PointX);

        _orders.Arrivals.Add(1);
        _session.Queue.Enqueue(new[] { 1 }, StepEnd.AtOnce, plain, false);
        _orders.Now = 3.0;
        _session.OnMissionTick();
        Assert.IsNull(_session.Stances.EntryOf(1), "a queued order that is not a stance move is a new order for the company");
    }

    [TestMethod]
    public void ARangedCompanyHaltedByItsOwnStance_DoesNotFinishTheQueuedArrivalStepItHeads_UntilItReallyArrives()
    {
        GoLive();
        _field.Companies[1] = new StanceCompanyRead(0f, 0f, false, StanceClass.Ranged, 100f);
        var move = new FakePayload("move");
        _orders.Stances[move] = StanceKind.MarchAndFight;
        _orders.Routes[1] = new RouteRead(1, new RoutePoint(0f, 0f, 0f), true, new RoutePoint(200f, 0f, 0f), false, default);
        _session.Queue.Enqueue(new[] { 1 }, StepEnd.Arrival, move, false);
        _orders.Now = 2.0;
        _session.OnMissionTick();

        _field.Enemies = new() { new EnemyRead(33, 30f, 0f, 0f, 60) };
        _orders.Now = 2.5;
        _session.OnMissionTick();
        Assert.AreEqual(("move", 1, -1, 0f, 0f), _field.Given[0], "the archers halt on their own spot");

        _orders.Arrivals.Add(1);
        _orders.Now = 3.0;
        _session.OnMissionTick();
        Assert.AreEqual(0, _session.StepsFinished.Finished, "the halt is the stance's, not the road's end");
        Assert.IsFalse(_session.Queue.IsEmpty);

        _field.Enemies = new();
        _orders.Arrivals.Remove(1);
        _orders.Now = 3.5;
        _session.OnMissionTick();
        _orders.Arrivals.Add(1);
        _orders.Now = 4.0;
        _session.OnMissionTick();

        Assert.AreEqual(1, _session.StepsFinished.ByArrival);
        Assert.IsTrue(_session.Queue.IsEmpty);
    }

    [TestMethod]
    public void AQueuedFireOrFormStep_KeepsTheStance_AndAQueuedMarkEndsIt()
    {
        GoLive();
        _orders.RaiseMoveGiven(StanceKind.Guard, 90f, 5f, 1);
        _orders.Now = 2.0;
        _session.OnMissionTick();
        var fire = new FakePayload("fire");
        _orders.KeepsStance.Add(fire);
        _session.Queue.Enqueue(new[] { 1 }, StepEnd.AtOnce, fire, false);

        _orders.Now = 3.0;
        _session.OnMissionTick();
        Assert.IsNotNull(_session.Stances!.EntryOf(1), "formation and fire orders keep a stance, as they do when given directly");

        _session.Queue.Enqueue(new[] { 1 }, StepEnd.AtOnce, new FakePayload("mark"), false);
        _orders.Now = 4.0;
        _session.OnMissionTick();
        Assert.IsNull(_session.Stances.EntryOf(1));
    }

    [TestMethod]
    public void ADirectMark_EndsTheStanceOfItsCompanies_LikeAQueuedOne()
    {
        var queue = new MarshalQueueDriver(_orders, _log, "7");
        var driver = new MarshalStanceDriver(_orders, _field, _settings, _log, (_, _) => { }, "7");
        queue.StepIssued += driver.OnStepIssued;
        driver.OnMoveGiven(new[] { 1 }, 90f, 5f, StanceKind.Guard);
        _orders.Now = 1.0;
        driver.Pass();
        Assert.IsNotNull(driver.EntryOf(1));
        _orders.Selected.Add(1);

        queue.CaptureMark(new FakePayload("mark"));
        _orders.Now = 2.0;
        queue.Pass();

        Assert.IsNull(driver.EntryOf(1));
    }

    [TestMethod]
    public void TheOrderAdapterTakesAMarkAndAMoveAsNewMovementOrders_AndAFireOrderNot()
    {
        var adapter = new MarshalOrderAdapter(Substitute.For<IModLogger>(), Substitute.For<TAOM.Features.MixedFormations.IFormationLayoutService>());

        Assert.IsTrue(adapter.ClearsStance(MarshalOrderPayload.ForPosition(OrderType.Move, default)));
        Assert.IsTrue(adapter.ClearsStance(MarshalOrderPayload.ForOrder(OrderType.Charge)));
        Assert.IsFalse(adapter.ClearsStance(MarshalOrderPayload.ForOrder(OrderType.FireAtWill)));
        Assert.IsFalse(adapter.ClearsStance(MarshalOrderPayload.ForOrder(OrderType.FormDeep)));
        Assert.IsFalse(adapter.ClearsStance(new object()));
    }

    [TestMethod]
    public void ATeamChange_ClearsTheStances()
    {
        GoLive();
        _orders.RaiseMoveGiven(StanceKind.MarchAndFight, 90f, 5f, 1);
        _orders.Now = 2.0;
        _session.OnMissionTick();

        _orders.RaiseTeamChanged();

        Assert.AreEqual(0, _session.Stances!.Count);
    }

    [TestMethod]
    public void Finish_UnsubscribesTheStanceDriverFromTheOrderAdapter()
    {
        GoLive();
        Assert.IsTrue(_orders.HasMoveListeners);

        _session.Finish();

        Assert.IsFalse(_orders.HasMoveListeners);
        Assert.IsFalse(_orders.HasDirectOrderListeners);
    }

    [TestMethod]
    public void ASessionBuiltWithNoStanceAdapter_RunsWithoutStances()
    {
        _session = Build(null);
        GoLive();

        _session.OnScreenTick(Frame(march: true));
        _session.OnMissionTick();

        Assert.IsNull(_session.Stances);
        Assert.IsFalse(_orders.HasMoveListeners);
    }

    [TestMethod]
    public void APayload_CarriesTheStanceHeldWhenAMoveOrALineWasGiven_AndNothingElseDoes()
    {
        MarshalHooks.Arm(queue: false, keepWidths: false, keepArray: true, arriveTogether: true, stance: StanceKind.Guard);

        Assert.AreEqual(StanceKind.Guard, MarshalOrderPayload.ForPosition(OrderType.Move, default).Stance);
        Assert.AreEqual(StanceKind.Guard, MarshalOrderPayload.ForTwoPositions(OrderType.MoveToLineSegment, default, default).Stance);
        Assert.AreEqual(StanceKind.None, MarshalOrderPayload.ForPosition(OrderType.LookAtDirection, default).Stance);
        Assert.AreEqual(StanceKind.None, MarshalOrderPayload.ForOrder(OrderType.Charge).Stance);

        MarshalHooks.Arm(queue: false, keepWidths: false, keepArray: true, arriveTogether: true);

        Assert.AreEqual(StanceKind.None, MarshalOrderPayload.ForPosition(OrderType.Move, default).Stance, "a payload keeps the key as it stood when it was given");
        MarshalHooks.Arm(queue: false, keepWidths: false, keepArray: true, arriveTogether: true, stance: StanceKind.MarchAndFight);
        var kept = MarshalOrderPayload.ForPosition(OrderType.Move, default);
        MarshalHooks.Arm(queue: false, keepWidths: false, keepArray: true, arriveTogether: true);
        Assert.AreEqual(StanceKind.MarchAndFight, kept.Stance);
    }

    [TestMethod]
    public void TheOrderAdapterAnswersAPayloadsStance_AndNoneForAnythingElse()
    {
        MarshalHooks.Arm(queue: false, keepWidths: false, keepArray: true, arriveTogether: true, stance: StanceKind.Guard);
        var adapter = new MarshalOrderAdapter(Substitute.For<IModLogger>(), Substitute.For<TAOM.Features.MixedFormations.IFormationLayoutService>());

        Assert.AreEqual(StanceKind.Guard, adapter.StanceOf(MarshalOrderPayload.ForPosition(OrderType.Move, default)));
        Assert.AreEqual(StanceKind.None, adapter.StanceOf(new object()));
    }

    [TestMethod]
    public void TheQueueDriver_RaisesStepIssuedForEveryStartedStep_WithItsStance()
    {
        var queue = new MarshalQueueDriver(_orders, _log, "7");
        var seen = new System.Collections.Generic.List<(int[] Companies, StanceKind Kind)>();
        queue.StepIssued += (companies, kind) => seen.Add((companies.ToArray(), kind));
        var move = new FakePayload("move");
        _orders.Stances[move] = StanceKind.MarchAndFight;
        _orders.Selected.AddRange(new[] { 1, 2 });
        queue.Capture(StepEnd.Arrival, move, "move");

        _orders.Now = 1.0;
        queue.Pass();

        Assert.AreEqual(1, seen.Count);
        CollectionAssert.AreEqual(new[] { 1, 2 }, seen[0].Companies);
        Assert.AreEqual(StanceKind.MarchAndFight, seen[0].Kind);
    }

    [TestMethod]
    public void TheQueueDriver_RaisesNothingWhenTheIssueFails()
    {
        var queue = new MarshalQueueDriver(_orders, _log, "7");
        var seen = 0;
        queue.StepIssued += (_, _) => seen++;
        _orders.IssueResult = false;
        _orders.Selected.Add(1);
        queue.Capture(StepEnd.Arrival, new FakePayload("move"), "move");

        _orders.Now = 1.0;
        queue.Pass();

        Assert.AreEqual(0, seen);
    }
}
