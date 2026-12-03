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

/// <summary>The range arcs in the session: shown with the panel open, in a deployment too, and gone with the panel, the setting, a fault and the teardown.</summary>
[TestClass]
[TestCategory("RequiresGame")]
public class MarshalSessionRangeTests
{
    private FakeMarshalOrders _orders = null!;
    private FakeMarshalScreen _screen = null!;
    private FakeMarshalSettings _settings = null!;
    private MarshalSession _session = null!;

    [TestInitialize]
    public void Setup()
    {
        MarshalHooks.Clear();
        _orders = new FakeMarshalOrders();
        _screen = new FakeMarshalScreen();
        _settings = new FakeMarshalSettings();
        _session = new MarshalSession(_orders, new FakeMarshalFire(), new FakeMarshalThrowers(), new FakeMarshalOutlines(), _screen, _settings, () => true,
            new RecordingOutcomeLog(), Substitute.For<IModLogger>(), "7");
        _session.OnMissionTick();
        Assert.IsTrue(_session.IsLive);
        _orders.Selected.Add(1);
        _orders.Fronts[1] = new RangeFront(1, new RoutePoint(0f, 0f, 0f), 0f, 1f);
        _orders.Censuses[1] = new RangeCensus(10, 10, 31.3f, 100f, 105f, 95f, 100f);
    }

    [TestCleanup]
    public void Cleanup() => MarshalHooks.Clear();

    private static MarshalScreenInput Frame(bool panel = true, float time = 0f) => new(false, false, panel, time);

    /// <summary>One screen tick, the mission tick that counts the soldiers, and the next screen tick that lays the arc.</summary>
    private void ShowArc(float time)
    {
        _session.OnScreenTick(Frame(time: time));
        _session.OnMissionTick();
        _session.OnScreenTick(Frame(time: time + 0.3f));
    }

    [TestMethod]
    public void ThePanelOpen_ShowsTheArcOfTheSelectedArchers()
    {
        ShowArc(1f);

        Assert.IsTrue(_screen.ShownDashes.Last().Count > 0);
    }

    [TestMethod]
    public void TheScreenTick_NeverCountsTheSoldiers_TheMissionTickDoes()
    {
        _session.OnScreenTick(Frame(time: 1f));
        _session.OnScreenTick(Frame(time: 5f));
        Assert.AreEqual(0, _orders.CensusReads.Count, "the agent tick may change the unit lists while the screen tick runs");

        _session.OnMissionTick();

        Assert.AreEqual(1, _orders.CensusReads.Count);
    }

    [TestMethod]
    public void AThrowingCensus_DoesNotSwitchTheFeatureOff()
    {
        _orders.CensusThrows.Add(1);
        _session.OnScreenTick(Frame(time: 1f));

        _session.OnMissionTick();

        Assert.IsFalse(_session.Faulted);
        Assert.IsTrue(_session.IsLive);
        _orders.CensusThrows.Clear();
        _session.OnScreenTick(Frame(time: 1.5f));
        _session.OnMissionTick();
        _session.OnScreenTick(Frame(time: 3.7f));
        _session.OnMissionTick();
        _session.OnScreenTick(Frame(time: 4f));
        Assert.IsTrue(_screen.ShownDashes.Last().Count > 0, "the next census lays the arc");
    }

    [TestMethod]
    public void Deployment_ShowsTheArc_UnlikeTheArrows()
    {
        _orders.IsDeployment = true;

        ShowArc(1f);

        Assert.IsTrue(_screen.ShownDashes.Last().Count > 0);
        Assert.AreEqual(0, _screen.ShownArrows.Count);
    }

    [TestMethod]
    public void ThePanelClosing_HidesTheArc_Once()
    {
        ShowArc(1f);

        _session.OnScreenTick(Frame(panel: false, time: 1.4f));
        _session.OnScreenTick(Frame(panel: false, time: 1.5f));
        var reads = _orders.CensusReads.Count;
        _session.OnScreenTick(Frame(panel: false, time: 9f));
        _session.OnMissionTick();

        CollectionAssert.AreEqual(new[] { "hide" }, _screen.DashCalls);
        Assert.AreEqual(reads, _orders.CensusReads.Count, "a closed panel counts no soldiers");
    }

    [TestMethod]
    public void TheSettingOff_ShowsNoArc_AndHidesTheOneShown_WhileTheArrowsStay()
    {
        ShowArc(1f);
        _settings.RangeArcs = false;

        _session.OnScreenTick(Frame(time: 1.6f));
        _session.OnScreenTick(Frame(time: 2f));

        Assert.AreEqual(2, _screen.ShownDashes.Count, "one empty show before the count, one with the arc");
        CollectionAssert.AreEqual(new[] { "hide" }, _screen.DashCalls);
        Assert.AreEqual(4, _screen.ShownArrows.Count, "the arrows keep their own setting");
    }

    [TestMethod]
    public void AFault_HidesTheArc_BeforeTheTeardownDropsThePool()
    {
        ShowArc(1f);
        _orders.FailOnNow = new InvalidOperationException("boom");

        _session.OnMissionTick();

        CollectionAssert.AreEqual(new[] { "hide", "drop" }, _screen.DashCalls);
    }

    [TestMethod]
    public void Finish_DropsTheArcPool()
    {
        ShowArc(1f);

        _session.Finish();

        CollectionAssert.AreEqual(new[] { "drop" }, _screen.DashCalls);
    }

    [TestMethod]
    public void AChangeOfPlayerTeam_HidesTheArc_AndCountsTheNewTeamAfresh()
    {
        _session.OnScreenTick(Frame(time: 1f));
        _session.OnMissionTick();
        Assert.AreEqual(1, _orders.CensusReads.Count);

        _orders.RaiseTeamChanged();

        CollectionAssert.AreEqual(new[] { "hide" }, _screen.DashCalls);

        _session.OnScreenTick(Frame(time: 1.3f));
        _session.OnMissionTick();

        Assert.AreEqual(2, _orders.CensusReads.Count);
    }
}
