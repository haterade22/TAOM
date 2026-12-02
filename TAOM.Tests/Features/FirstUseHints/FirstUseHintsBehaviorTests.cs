using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using TaleWorlds.CampaignSystem;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.FirstUseHints;
using TAOM.Features.FirstUseHints.Hooks;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.FirstUseHints;

/// <summary>
/// #882: the service is a process-lifetime singleton that holds one campaign's tour, so the behavior, built fresh for
/// every campaign start, resets it in its constructor and carries the tour through the save. The store round-trips
/// into a FRESH behavior, so a dropped SyncData key cannot hide behind the old instance. That the module builds the
/// behavior per campaign is pinned in <see cref="FirstUseHintsWiringTests"/>.
/// </summary>
[TestClass]
[TestCategory("RequiresGame")]
public class FirstUseHintsBehaviorTests
{
    private IFirstUseHintsAdapter _adapter = null!;
    private ITutorialSystemAdapter _tutorials = null!;
    private IModLogger _logger = null!;
    private IOutcomeLog _outcomes = null!;
    private ICoopSessionProvider _coop = null!;
    private FirstUseHintsService _service = null!;

    [TestInitialize]
    public void SetUp()
    {
        _adapter = Substitute.For<IFirstUseHintsAdapter>();
        _adapter.IsMapFree().Returns(true);
        _adapter.IsCampaignActive.Returns(true);
        _adapter.VanillaHintsEnabled.Returns(true);
        _tutorials = Substitute.For<ITutorialSystemAdapter>();
        _tutorials.IsAvailable.Returns(true);
        _tutorials.EnsureStarted().Returns(true);
        _outcomes = Substitute.For<IOutcomeLog>();
        _coop = Substitute.For<ICoopSessionProvider>();
        _coop.IsAuthority.Returns(true);
        var settings = Substitute.For<IFirstUseHintsSettings>();
        settings.OfferTour.Returns(true);
        _logger = Substitute.For<IModLogger>();
        _service = new FirstUseHintsService(_adapter, Substitute.For<IInquiryAdapter>(), _tutorials, settings,
            _coop, Substitute.For<IDedicatedServerProvider>(), _outcomes);
    }

    private FirstUseHintsBehavior NewBehavior() => new(_service, _logger);

    [TestMethod]
    public void Constructor_ResetsTheTour_ForANewCampaign()
    {
        _service.StartTour();
        _service.OnTutorialCompleted(HintIds.CareerButton);

        NewBehavior();

        Assert.IsFalse(_service.TourAccepted);
        Assert.AreEqual(0, _service.Completed.Count);
    }

    [TestMethod]
    public void Tour_SaveThenLoad_IntoAFreshBehavior_RoundTrips()
    {
        var a = NewBehavior();
        _service.StartTour();
        _service.OnTutorialCompleted(HintIds.CareerButton);
        var store = new EngineDataStore { Loading = false };
        a.SyncData(store);

        store.Loading = true;
        var b = NewBehavior();
        Assert.IsFalse(_service.TourAccepted, "precondition: the fresh behavior reset the service");
        b.SyncData(store);

        Assert.IsTrue(_service.TourAccepted);
        CollectionAssert.AreEqual(new[] { HintIds.CareerButton }, _service.Completed.ToList());
    }

    [TestMethod]
    public void Decline_SaveThenLoad_IntoAFreshBehavior_RoundTrips()
    {
        var a = NewBehavior();
        _service.LoadFrom(false, null, declined: true);
        var store = new EngineDataStore { Loading = false };
        a.SyncData(store);

        store.Loading = true;
        var b = NewBehavior();
        Assert.IsFalse(_service.TourDeclined, "precondition: the fresh behavior reset the service");
        b.SyncData(store);

        Assert.IsTrue(_service.TourDeclined);
        Assert.IsFalse(_service.TourAccepted);
    }

    [TestMethod]
    public void Tour_LoadOfASaveWithoutTheKeys_LoadsAsNotAccepted()
    {
        var store = new EngineDataStore { Loading = true };
        var behavior = NewBehavior();

        behavior.SyncData(store);

        Assert.IsFalse(_service.TourAccepted);
        Assert.AreEqual(0, _service.Completed.Count);
    }

    [TestMethod]
    public void OnCollect_AcceptedTour_AddsOneTutorialPerPendingHint()
    {
        var behavior = NewBehavior();
        _service.StartTour();
        _service.OnTutorialCompleted(HintIds.CareerButton);
        var tutorials = new List<CampaignTutorial>();

        behavior.OnCollect(tutorials);

        CollectionAssert.AreEqual(
            HintIds.All.Where(id => id != HintIds.CareerButton).ToList(),
            tutorials.Select(t => t.TutorialTypeId).ToList());
    }

    [TestMethod]
    public void OnCollect_TourNotAccepted_AddsNothing()
    {
        var behavior = NewBehavior();
        var tutorials = new List<CampaignTutorial>();

        behavior.OnCollect(tutorials);

        Assert.AreEqual(0, tutorials.Count);
    }

    [TestMethod]
    public void OnCollect_CalledEveryFrame_AddsTheSameObjects()
    {
        var behavior = NewBehavior();
        _service.StartTour();
        var first = new List<CampaignTutorial>();
        var second = new List<CampaignTutorial>();

        behavior.OnCollect(first);
        behavior.OnCollect(second);

        Assert.AreSame(first[0], second[0], "the tutorial system asks every frame: no new object per ask");
    }

    [TestMethod]
    public void OnTutorialCompleted_PendingHint_RecordsItInTheService()
    {
        var behavior = NewBehavior();
        _service.StartTour();

        behavior.OnTutorialCompleted(HintIds.CareerPage);

        CollectionAssert.Contains(_service.Completed.ToList(), HintIds.CareerPage);
    }

    [TestMethod]
    public void OnTick_MapTestThrows_GivesTheOfferUpForThisSessionAndLogsOnce()
    {
        _adapter.IsMapFree().Throws(new InvalidOperationException("no campaign"));
        var behavior = NewBehavior();

        behavior.OnTick();
        behavior.OnTick();

        _adapter.Received(1).IsMapFree();
        _logger.Received(1).LogError(Arg.Any<string>());
    }

    [TestMethod]
    public void OnSessionLaunched_ServiceThrows_DoesNotFaultTheLoad()
    {
        var a = NewBehavior();
        _service.StartTour();
        var store = new EngineDataStore { Loading = false };
        a.SyncData(store);
        store.Loading = true;
        var b = NewBehavior();
        b.SyncData(store);
        _coop.IsSessionActive.Returns(_ => throw new InvalidOperationException("no container"));

        b.OnSessionLaunched(null);

        _logger.Received(1).LogError(Arg.Any<string>());
    }

    [TestMethod]
    public void OnCollect_ListingThrows_GivesTheListingUpForThisSessionAndLogsOnce()
    {
        var behavior = NewBehavior();
        _service.StartTour();
        _adapter.VanillaHintsEnabled.Returns(_ => throw new InvalidOperationException("no config"));
        var tutorials = new List<CampaignTutorial>();

        behavior.OnCollect(tutorials);
        behavior.OnCollect(tutorials);

        Assert.AreEqual(0, tutorials.Count);
        _logger.Received(1).LogError(Arg.Any<string>());
    }

    [TestMethod]
    public void OnTutorialCompleted_ServiceThrows_DoesNotFaultTheFrame()
    {
        var behavior = NewBehavior();
        _service.StartTour();
        _outcomes.When(o => o.Pass(FirstUseHintsService.CompletedCheck, Arg.Any<string>(), Arg.Any<string>()))
            .Do(_ => throw new InvalidOperationException("log closed"));

        behavior.OnTutorialCompleted(HintIds.CareerAbility);

        _logger.Received(1).LogError(Arg.Any<string>());
    }

    [TestMethod]
    public void Tour_LoadOfASaveWithoutTheKeys_DoesNotKeepWhatTheServiceHeld()
    {
        var store = new EngineDataStore { Loading = true };
        var behavior = NewBehavior();
        _service.StartTour();
        _service.OnTutorialCompleted(HintIds.CareerAbility);

        behavior.SyncData(store);

        Assert.IsFalse(_service.TourAccepted, "a load reads the save, never the service's own state back into itself");
        Assert.AreEqual(0, _service.Completed.Count);
    }

    [TestMethod]
    public void Decline_LoadOfASaveWithoutTheKey_DoesNotKeepTheServicesDecline()
    {
        var store = new EngineDataStore { Loading = true };
        var behavior = NewBehavior();
        _service.LoadFrom(false, null, declined: true);

        behavior.SyncData(store);

        Assert.IsFalse(_service.TourDeclined, "a save from before the decline key has no decline");
    }
}
