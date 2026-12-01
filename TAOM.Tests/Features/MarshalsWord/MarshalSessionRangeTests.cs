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

    [TestMethod]
    public void ThePanelOpen_ShowsTheArcOfTheSelectedArchers()
    {
        _session.OnScreenTick(Frame(time: 1f));

        Assert.IsTrue(_screen.ShownDashes.Last().Count > 0);
    }

    [TestMethod]
    public void Deployment_ShowsTheArc_UnlikeTheArrows()
    {
        _orders.IsDeployment = true;

        _session.OnScreenTick(Frame(time: 1f));

        Assert.IsTrue(_screen.ShownDashes.Last().Count > 0);
        Assert.AreEqual(0, _screen.ShownArrows.Count);
    }

    [TestMethod]
    public void ThePanelClosing_HidesTheArc_Once()
    {
        _session.OnScreenTick(Frame(time: 1f));

        _session.OnScreenTick(Frame(panel: false, time: 1.1f));
        _session.OnScreenTick(Frame(panel: false, time: 1.2f));

        CollectionAssert.AreEqual(new[] { "hide" }, _screen.DashCalls);
    }

    [TestMethod]
    public void TheSettingOff_ShowsNoArc_AndHidesTheOneShown_WhileTheArrowsStay()
    {
        _session.OnScreenTick(Frame(time: 1f));
        _settings.RangeArcs = false;

        _session.OnScreenTick(Frame(time: 1.5f));
        _session.OnScreenTick(Frame(time: 2f));

        Assert.AreEqual(1, _screen.ShownDashes.Count);
        CollectionAssert.AreEqual(new[] { "hide" }, _screen.DashCalls);
        Assert.AreEqual(3, _screen.ShownArrows.Count, "the arrows keep their own setting");
    }

    [TestMethod]
    public void AFault_HidesTheArc_BeforeTheTeardownDropsThePool()
    {
        _session.OnScreenTick(Frame(time: 1f));
        _orders.FailOnNow = new InvalidOperationException("boom");

        _session.OnMissionTick();

        CollectionAssert.AreEqual(new[] { "hide", "drop" }, _screen.DashCalls);
    }

    [TestMethod]
    public void Finish_DropsTheArcPool()
    {
        _session.OnScreenTick(Frame(time: 1f));

        _session.Finish();

        CollectionAssert.AreEqual(new[] { "drop" }, _screen.DashCalls);
    }

    [TestMethod]
    public void AChangeOfPlayerTeam_HidesTheArc_AndCountsTheNewTeamAfresh()
    {
        _session.OnScreenTick(Frame(time: 1f));
        Assert.AreEqual(1, _orders.CensusReads.Count);

        _orders.RaiseTeamChanged();

        CollectionAssert.AreEqual(new[] { "hide" }, _screen.DashCalls);

        _session.OnScreenTick(Frame(time: 1.3f));

        Assert.AreEqual(2, _orders.CensusReads.Count);
    }
}
