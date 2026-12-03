using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.Library;
using TAOM.Client.Features.MapTour;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.MapTour;

/// <summary>The engine half as far as it runs without a map: the view ends the tour with the map screen, and a tour needs a map.</summary>
[TestClass]
[TestCategory("RequiresGame")]
public class MapTourWiringTests
{
    [ClassInitialize]
    public static void Init(Microsoft.VisualStudio.TestTools.UnitTesting.TestContext _) => GameAssemblies.EnsureLoaded();

    private static MapTourMachine TourWithHiddenModels(FakeMapTourHost host)
    {
        var tour = new MapTourMachine(MapTourPlan.Here(1f, 2f), host);
        for (var i = 0; i < 100_000 && !host.Hidden; i++)
        {
            host.Frame();
            tour.Tick(0.01);
        }

        Assert.IsTrue(host.Hidden);
        return tour;
    }

    private static object? Call(MapTourMapView view, string hook, params object[] args) =>
        typeof(MapTourMapView).GetMethod(hook, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)!.Invoke(view, args);

    [DataTestMethod]
    [DataRow("OnDeactivate")]
    [DataRow("OnFinalize")]
    public void View_TheMapScreenGoesAway_EndsTheTourAndBringsTheModelsBack(string hook)
    {
        var host = new FakeMapTourHost();
        var tour = TourWithHiddenModels(host);
        var view = new MapTourMapView();
        view.Begin(tour);

        Call(view, hook);

        Assert.AreEqual("map_left", tour.EndReason);
        Assert.IsFalse(host.Hidden);
    }

    [TestMethod]
    public void View_WithoutATour_DoesNothing()
    {
        var view = new MapTourMapView();

        Call(view, "OnMapScreenUpdate", 0.01f);
        Call(view, "OnDeactivate");
        Call(view, "OnFinalize");

        Assert.IsTrue(view.IsFinalized);
    }

    [TestMethod]
    public void View_LostFocus_KeepsTheEscapeMenuAwayOnlyWhileATourRuns()
    {
        var view = new MapTourMapView();
        Assert.AreEqual(true, Call(view, "IsOpeningEscapeMenuOnFocusChangeAllowed"));

        var tour = TourWithHiddenModels(new FakeMapTourHost());
        view.Begin(tour);
        Assert.AreEqual(false, Call(view, "IsOpeningEscapeMenuOnFocusChangeAllowed"));

        tour.End(MapTourMachine.Cancelled);
        Assert.AreEqual(true, Call(view, "IsOpeningEscapeMenuOnFocusChangeAllowed"));
    }

    private static MapTourControl Control(bool coopSession = false, bool dedicated = false)
    {
        var coop = Substitute.For<ICoopSessionProvider>();
        coop.IsAuthority.Returns(true);
        coop.IsSessionActive.Returns(coopSession);
        var server = Substitute.For<IDedicatedServerProvider>();
        server.IsDedicatedServer.Returns(dedicated);
        return new MapTourControl(Substitute.For<IModLogger>(), coop, server);
    }

    [TestMethod]
    public void Control_WithoutACampaign_RefusesAndHoldsNoTour()
    {
        var control = Control();

        Assert.IsFalse(control.Start(null, out var message));
        StringAssert.Contains(message, "map is not open");
        Assert.IsNull(control.EndReason);
        Assert.IsFalse(control.Stop());
    }

    [DataTestMethod]
    [DataRow(true, false)]
    [DataRow(false, true)]
    public void Control_OutsideSinglePlayer_Refuses(bool coopSession, bool dedicated)
    {
        Assert.IsFalse(Control(coopSession, dedicated).Start(null, out var message));
        StringAssert.Contains(message, "single player");
    }

    [DataTestMethod]
    [DataRow(false, false, false, false, false, false, null)]
    [DataRow(false, false, false, true, true, true, null)]
    [DataRow(false, false, false, true, false, true, "time_released")]
    [DataRow(false, false, false, true, true, false, "time_released")]
    [DataRow(true, false, false, true, false, false, "menu")]
    [DataRow(false, true, true, true, true, true, "escape_menu")]
    [DataRow(false, false, true, true, true, true, "game_paused")]
    public void Host_Blocker_NamesWhatEndsTheTour(bool menu, bool escapeMenu, bool paused, bool timeHeld, bool locked, bool stopped, string? expected)
    {
        Assert.AreEqual(expected, MapTourHost.Blocker(menu, escapeMenu, paused, timeHeld, locked, stopped));
    }

    [DataTestMethod]
    [DataRow(0.35f)]
    [DataRow(0.4625f)]
    [DataRow(1.25f)]
    [DataRow(1.555f)]
    public void Host_TiltOf_ReadsTheElevationTheEngineTurnedTheCameraBy(float elevation)
    {
        var rotation = Mat3.Identity;
        rotation.RotateAboutSide((float)Math.PI / 2f);
        rotation.RotateAboutForward(0f);
        rotation.RotateAboutSide(0f - elevation);

        Assert.AreEqual(elevation * 180.0 / Math.PI, MapTourHost.TiltOf(rotation), 0.05);
    }

    [TestMethod]
    public void Host_DrainEach_OneFailure_StillServesTheOthersClearsTheListAndThrowsAtTheEnd()
    {
        var items = new List<string> { "a", "bad", "b" };
        var served = new List<string>();
        var failures = new List<Exception>();

        var thrown = Assert.ThrowsException<InvalidOperationException>(() =>
            MapTourHost.DrainEach(items, item => served.Add(item == "bad" ? throw new InvalidOperationException(item) : item), failures.Add));
        Assert.AreEqual("bad", thrown.InnerException!.Message);

        CollectionAssert.AreEqual(new[] { "a", "b" }, served);
        Assert.AreEqual("bad", failures.Single().Message);
        Assert.AreEqual(0, items.Count);
    }

    [TestMethod]
    public void Host_DrainEach_TheReportItselfFails_StillClearsTheList()
    {
        var items = new List<string> { "bad" };

        Assert.ThrowsException<NotSupportedException>(() =>
            MapTourHost.DrainEach(items, _ => throw new InvalidOperationException(), _ => throw new NotSupportedException()));

        Assert.AreEqual(0, items.Count);
    }

    [TestMethod]
    public void ThreadClock_Read_HoldsTheCallingThreadAndItsWork()
    {
        var start = ThreadClock.Read();
        var burn = Stopwatch.StartNew();
        while (burn.ElapsedMilliseconds < 200)
        {
        }

        var end = ThreadClock.Read();

        Assert.AreEqual(start.MainThreadId, end.MainThreadId);
        Assert.IsTrue(end.Milliseconds.Count > 1, "only " + end.Milliseconds.Count + " threads");
        var main = end.Milliseconds[end.MainThreadId] - start.Milliseconds[start.MainThreadId];
        Assert.IsTrue(main is > 20.0 and < 2000.0, "the burning thread used " + main + " ms");
        Assert.IsTrue(end.ProcessMilliseconds - start.ProcessMilliseconds >= main - 32.0);
        Assert.IsTrue(end.Milliseconds.Values.All(ms => ms >= 0.0));
    }
}
