using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.MarshalsWord;
using TAOM.Features.MarshalsWord.Domain;
using TAOM.Tests.Features.SeatOfSeeing;

namespace TAOM.Tests.Features.MarshalsWord;

/// <summary>The stance driver: begins applied at the next pass, a pass every quarter second, a direct order ending a stance, and the check lines.</summary>
[TestClass]
public class MarshalStanceDriverTests
{
    private FakeMarshalOrders _orders = null!;
    private FakeStanceAdapter _field = null!;
    private FakeMarshalSettings _settings = null!;
    private RecordingOutcomeLog _log = null!;
    private List<(MarshalMessage Message, int Count)> _said = null!;
    private MarshalStanceDriver _driver = null!;

    [TestInitialize]
    public void Setup()
    {
        _orders = new FakeMarshalOrders();
        _field = new FakeStanceAdapter();
        _settings = new FakeMarshalSettings();
        _log = new RecordingOutcomeLog();
        _said = new List<(MarshalMessage, int)>();
        _driver = new MarshalStanceDriver(_orders, _field, _settings, _log, (message, count) => _said.Add((message, count)), "9");
        _orders.MoveGiven += _driver.OnMoveGiven;
        _orders.DirectOrder += _driver.OnDirectOrder;
        _field.Companies[1] = new StanceCompanyRead(0f, 0f, false, StanceClass.Foot, 0f);
        _field.Companies[2] = new StanceCompanyRead(0f, 20f, false, StanceClass.Foot, 0f);
    }

    private void Pass(double now)
    {
        _orders.Now = now;
        _driver.Pass();
    }

    private void Begin(StanceKind kind, params int[] companies) => _orders.RaiseMoveGiven(kind, 200f, 0f, companies);

    [TestMethod]
    public void MoveGiven_StartsAtTheNextPass_AndSaysOnceForTheWholeLine()
    {
        _driver.OnMoveGiven(new[] { 1, 2 }, 200f, 0f, StanceKind.MarchAndFight);
        _driver.OnMoveGiven(new[] { 3 }, 200f, 0f, StanceKind.MarchAndFight);
        _field.Companies[3] = new StanceCompanyRead(0f, 40f, false, StanceClass.Foot, 0f);

        Assert.AreEqual(0, _driver.Count);
        Pass(1.0);

        Assert.AreEqual(3, _driver.Count);
        CollectionAssert.AreEqual(new[] { (MarshalMessage.MarchAndFight, 3) }, _said);
    }

    [TestMethod]
    public void AClearingOrderRaisedAfterTheMove_DoesNotCancelTheStance()
    {
        _driver.OnMoveGiven(new[] { 1 }, 200f, 0f, StanceKind.MarchAndFight);
        _driver.OnDirectOrder(new[] { 1 });

        Pass(1.0);

        Assert.IsNotNull(_driver.EntryOf(1));
    }

    [TestMethod]
    public void ADirectOrderOnALaterFrame_EndsTheStance()
    {
        _driver.OnMoveGiven(new[] { 1, 2 }, 200f, 0f, StanceKind.MarchAndFight);
        Pass(1.0);

        _driver.OnDirectOrder(new[] { 1 });

        Assert.IsNull(_driver.EntryOf(1));
        Assert.IsNotNull(_driver.EntryOf(2));
    }

    [TestMethod]
    public void AMessageNamesEachStance_WithItsOwnCount()
    {
        _driver.OnMoveGiven(new[] { 1 }, 200f, 0f, StanceKind.MarchAndFight);
        _driver.OnMoveGiven(new[] { 2 }, 100f, 0f, StanceKind.Guard);

        Pass(1.0);

        CollectionAssert.AreEquivalent(new[] { (MarshalMessage.MarchAndFight, 1), (MarshalMessage.Guard, 1) }, _said);
    }

    [TestMethod]
    public void TheSettingOff_StartsNothing_AndSaysWhy()
    {
        _settings.Stances = false;
        _driver.OnMoveGiven(new[] { 1 }, 200f, 0f, StanceKind.MarchAndFight);

        Pass(1.0);

        Assert.AreEqual(0, _driver.Count);
        Assert.AreEqual(0, _said.Count);
        Assert.IsTrue(_log.Lines.Any(l => l.Result == "skip" && l.Detail.Contains("reason=setting-off")));
    }

    [TestMethod]
    public void InDeployment_NothingStarts()
    {
        _orders.IsDeployment = true;
        _driver.OnMoveGiven(new[] { 1 }, 200f, 0f, StanceKind.Guard);

        Pass(1.0);

        Assert.AreEqual(0, _driver.Count);
        Assert.IsTrue(_log.Lines.Any(l => l.Detail.Contains("reason=deployment")));
    }

    [TestMethod]
    public void ACompanyUnderAiControl_NeverStarts()
    {
        _orders.Lost.Add(1);
        _driver.OnMoveGiven(new[] { 1, 2 }, 200f, 0f, StanceKind.MarchAndFight);

        Pass(1.0);

        Assert.IsNull(_driver.EntryOf(1));
        CollectionAssert.AreEqual(new[] { (MarshalMessage.MarchAndFight, 1) }, _said);
    }

    [TestMethod]
    public void AQueuedStep_TakesItsPointFromTheCompanysOrder()
    {
        _orders.Routes[1] = new RouteRead(1, new RoutePoint(0f, 0f, 0f), true, new RoutePoint(120f, 15f, 0f), false, default);
        _driver.OnStepIssued(new[] { 1 }, StanceKind.Guard);

        Pass(1.0);

        Assert.AreEqual(120f, _driver.EntryOf(1)!.Value.PointX);
        Assert.AreEqual(15f, _driver.EntryOf(1)!.Value.PointY);
        Assert.AreEqual(StanceKind.Guard, _driver.EntryOf(1)!.Value.Kind);
    }

    [TestMethod]
    public void AQueuedStep_OfACompanyWithNoOrderPoint_StartsNothing()
    {
        _driver.OnStepIssued(new[] { 1 }, StanceKind.MarchAndFight);

        Pass(1.0);

        Assert.AreEqual(0, _driver.Count);
        Assert.AreEqual(0, _said.Count);
    }

    [TestMethod]
    public void ThePassRunsEveryQuarterSecond_AndReadsTheEnemyOnce()
    {
        Begin(StanceKind.MarchAndFight, 1, 2);
        Pass(1.0);
        Assert.AreEqual(1, _field.EnemyReads);

        Pass(1.1);
        Assert.AreEqual(1, _field.EnemyReads, "0.1 s is under the pass gap");

        Pass(1.25);
        Assert.AreEqual(2, _field.EnemyReads, "two companies, one read");
    }

    [TestMethod]
    public void WithNoStance_TheEnemyIsNeverRead()
    {
        Pass(1.0);
        Pass(2.0);

        Assert.AreEqual(0, _field.EnemyReads);
    }

    [TestMethod]
    public void March_ChargesAnEnemyInReach_ThenWalksOnWhenItIsGone()
    {
        Begin(StanceKind.MarchAndFight, 1);
        _field.Enemies = new List<EnemyRead> { new(33, 25f, 0f, 0f, 60) };
        Pass(1.0);

        CollectionAssert.AreEqual(new[] { ("charge", 1, 33, 0f, 0f) }, _field.Given);

        _field.Enemies = new List<EnemyRead>();
        Pass(1.25);

        Assert.AreEqual(("move", 1, -1, 200f, 0f), _field.Given[1]);
        Assert.IsTrue(_log.Lines.Any(l => l.Result == "pass" && l.Detail.Contains("event=engaged")));
        Assert.IsTrue(_log.Lines.Any(l => l.Result == "pass" && l.Detail.Contains("event=resumed")));
    }

    [TestMethod]
    public void March_EndsOnArrival_AndWritesTheLineOnce()
    {
        Begin(StanceKind.MarchAndFight, 1);
        Pass(1.0);
        _orders.Arrivals.Add(1);

        Pass(1.25);

        Assert.IsNull(_driver.EntryOf(1));
        Assert.IsTrue(_log.Lines.Any(l => l.Result == "pass" && l.Detail.Contains("event=arrived")));
    }

    [TestMethod]
    public void Guard_HoldsChargesAndWalksBack_AndNeverEnds()
    {
        _orders.RaiseMoveGiven(StanceKind.Guard, 100f, 0f, 1);
        Pass(1.0);
        _field.Companies[1] = new StanceCompanyRead(100f, 0f, false, StanceClass.Foot, 0f);
        _orders.Arrivals.Add(1);
        Pass(1.25);
        Assert.AreEqual(StanceState.Holding, _driver.EntryOf(1)!.Value.State);

        _field.Enemies = new List<EnemyRead> { new(33, 100f, 30f, 0f, 60) };
        Pass(1.5);
        Assert.AreEqual(("charge", 1, 33, 0f, 0f), _field.Given[0]);

        _field.Enemies = new List<EnemyRead>();
        _field.Companies[1] = new StanceCompanyRead(100f, 25f, false, StanceClass.Foot, 0f);
        _orders.Arrivals.Remove(1);
        Pass(1.75);
        Assert.AreEqual(("move", 1, -1, 100f, 0f), _field.Given[1]);
        Assert.AreEqual(StanceState.Returning, _driver.EntryOf(1)!.Value.State);

        _orders.Arrivals.Add(1);
        Pass(2.0);
        Assert.AreEqual(StanceState.Holding, _driver.EntryOf(1)!.Value.State);
        Pass(900.0);
        Assert.AreEqual(StanceState.Holding, _driver.EntryOf(1)!.Value.State);
        Assert.IsTrue(_log.Lines.Any(l => l.Result == "pass" && l.Detail.Contains("stance=guard event=returned")));
    }

    [TestMethod]
    public void TheGuardRadius_IsReadFromTheSettingEachPass()
    {
        _orders.RaiseMoveGiven(StanceKind.Guard, 100f, 0f, 1);
        Pass(1.0);
        _orders.Arrivals.Add(1);
        Pass(1.25);
        _field.Enemies = new List<EnemyRead> { new(33, 100f, 60f, 0f, 60) };
        Pass(1.5);
        Assert.AreEqual(0, _field.Given.Count, "60 m is outside the 40 m circle");

        _settings.GuardRadius = 80f;
        Pass(1.75);

        Assert.AreEqual(1, _field.Given.Count);
    }

    [TestMethod]
    public void ACompanyThatLosesControl_LeavesTheTable_WithASkipLine()
    {
        Begin(StanceKind.MarchAndFight, 1);
        Pass(1.0);
        _orders.Lost.Add(1);

        Pass(1.25);

        Assert.IsNull(_driver.EntryOf(1));
        Assert.IsTrue(_log.Lines.Any(l => l.Result == "skip" && l.Detail.Contains("reason=lost-control")));
    }

    [TestMethod]
    public void ACompanyThatCannotBeRead_LeavesTheTable()
    {
        Begin(StanceKind.MarchAndFight, 1);
        Pass(1.0);
        _field.Companies.Remove(1);

        Pass(1.25);

        Assert.IsNull(_driver.EntryOf(1));
    }

    [TestMethod]
    public void AChangeOfTeam_ClearsTheTableAndWhatWaits()
    {
        Begin(StanceKind.MarchAndFight, 1);
        Pass(1.0);
        Begin(StanceKind.Guard, 2);

        _driver.OnPlayerTeamChanged();
        Pass(1.25);

        Assert.AreEqual(0, _driver.Count);
    }

    [TestMethod]
    public void AnOrderTheEngineRefuses_LeavesTheStanceInPlace_AndSaysSo()
    {
        Begin(StanceKind.MarchAndFight, 1);
        Pass(1.0);
        _field.Accepts = false;
        _field.Enemies = new List<EnemyRead> { new(33, 25f, 0f, 0f, 60) };

        Pass(1.25);

        Assert.AreEqual(StanceState.Marching, _driver.EntryOf(1)!.Value.State, "no order was given, so the stance did not advance");
        Assert.AreEqual(-1, _driver.EntryOf(1)!.Value.Target);
        Assert.IsTrue(_log.Lines.Any(l => l.Result == "skip" && l.Detail.Contains("reason=not-applied")));

        _field.Accepts = true;
        Pass(1.5);
        Assert.AreEqual(StanceState.Engaging, _driver.EntryOf(1)!.Value.State, "the next pass tries the same step again");
    }

    [TestMethod]
    public void TheSettingTurnedOffMidBattle_DropsEveryStance()
    {
        Begin(StanceKind.MarchAndFight, 1, 2);
        Pass(1.0);
        Assert.AreEqual(2, _driver.Count);

        _settings.Stances = false;
        Pass(1.25);

        Assert.AreEqual(0, _driver.Count);
    }

    [TestMethod]
    public void TheSettingTurnedOffMidBattle_StopsIsEngagedAtOnce_AndResetsThePassCadence()
    {
        Begin(StanceKind.MarchAndFight, 1);
        _field.Enemies = new List<EnemyRead> { new(33, 25f, 0f, 0f, 60) };
        Pass(1.0);
        Assert.IsTrue(_driver.IsEngaged(1));

        _settings.Stances = false;
        Assert.IsFalse(_driver.IsEngaged(1));
        Pass(1.05);
        Assert.AreEqual(0, _driver.Count);

        _settings.Stances = true;
        Begin(StanceKind.MarchAndFight, 1);
        Pass(1.1);

        Assert.AreEqual(1, _driver.Count);
        Assert.IsTrue(_driver.IsEngaged(1));
    }

    [TestMethod]
    public void AQueuedStanceStep_EndsTheOldStanceAtOnce_EvenWhenItsOwnBeginFails()
    {
        Begin(StanceKind.Guard, 1);
        Pass(1.0);
        _orders.Lost.Add(1);

        _driver.OnStepIssued(new[] { 1 }, StanceKind.MarchAndFight);

        Assert.IsNull(_driver.EntryOf(1), "an old guard must not walk the company back against the new order");
        Pass(1.25);
        Assert.IsNull(_driver.EntryOf(1));
    }

    [TestMethod]
    public void TheHeightOfThePoint_IsKept_AndGivenWithEveryWalkBackToIt()
    {
        _orders.RaiseMoveGivenAt(StanceKind.MarchAndFight, 200f, 0f, 14.5f, 1);
        _field.Enemies = new List<EnemyRead> { new(33, 25f, 0f, 0f, 60) };
        Pass(1.0);
        Assert.AreEqual(14.5f, _driver.EntryOf(1)!.Value.PointZ);

        _field.Enemies = new List<EnemyRead>();
        Pass(1.25);

        Assert.AreEqual(("move", 1, -1, 200f, 0f), _field.Given[1]);
        Assert.AreEqual(14.5f, _field.Heights[0]);
    }

    [TestMethod]
    public void AQueuedStep_TakesTheHeightOfTheOrderPointToo()
    {
        _orders.Routes[1] = new RouteRead(1, new RoutePoint(0f, 0f, 0f), true, new RoutePoint(120f, 15f, 9f), false, default);
        _driver.OnStepIssued(new[] { 1 }, StanceKind.Guard);

        Pass(1.0);

        Assert.AreEqual(9f, _driver.EntryOf(1)!.Value.PointZ);
    }

    [TestMethod]
    public void ADriverNotToldTheHeight_KeepsTheXyOnlyBehaviour()
    {
        Begin(StanceKind.MarchAndFight, 1);
        _field.Enemies = new List<EnemyRead> { new(33, 25f, 0f, 0f, 60) };
        Pass(1.0);
        _field.Enemies = new List<EnemyRead>();
        Pass(1.25);

        Assert.IsTrue(float.IsNaN(_field.Heights[0]));
    }

    [TestMethod]
    public void IsEngaged_IsTrueOnlyWhileTheCompanyChargesOrHaltsOnItsStance()
    {
        Begin(StanceKind.MarchAndFight, 1);
        Pass(1.0);
        Assert.IsFalse(_driver.IsEngaged(1));

        _field.Enemies = new List<EnemyRead> { new(33, 25f, 0f, 0f, 60) };
        Pass(1.25);
        Assert.IsTrue(_driver.IsEngaged(1));
        Assert.IsFalse(_driver.IsEngaged(2));
    }

    [TestMethod]
    public void TheOrderAdapterEvents_ReachTheDriver_ADirectOrderFirst_ThenTheMove()
    {
        _orders.RaiseDirectOrder(1);
        _orders.RaiseMoveGiven(StanceKind.MarchAndFight, 50f, 0f, 1);
        Pass(1.0);

        Assert.AreEqual(50f, _driver.EntryOf(1)!.Value.PointX);
    }
}
