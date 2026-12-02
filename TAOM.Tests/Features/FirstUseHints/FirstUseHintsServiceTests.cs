using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.FirstUseHints;

namespace TAOM.Tests.Features.FirstUseHints;

/// <summary>
/// #882: the opt-in interface tour. The offer shows once per session on a free map; option A is the saved accept and
/// option B, which the engine also runs on Escape, is the saved decline for that campaign. The mod options button still
/// starts a declined tour. Accepted hints are listed for the vanilla tutorial system until each one is completed.
/// </summary>
[TestClass]
public class FirstUseHintsServiceTests
{
    private const int OptionAIndex = 8;
    private const int OptionBIndex = 9;

    private IFirstUseHintsAdapter _adapter = null!;
    private IInquiryAdapter _inquiry = null!;
    private ITutorialSystemAdapter _tutorials = null!;
    private IFirstUseHintsSettings _settings = null!;
    private ICoopSessionProvider _coop = null!;
    private IDedicatedServerProvider _dedicated = null!;
    private IOutcomeLog _outcomes = null!;
    private FirstUseHintsService _service = null!;

    [TestInitialize]
    public void SetUp()
    {
        _adapter = Substitute.For<IFirstUseHintsAdapter>();
        _adapter.IsMapFree().Returns(true);
        _adapter.IsCampaignActive.Returns(true);
        _adapter.VanillaHintsEnabled.Returns(true);
        _inquiry = Substitute.For<IInquiryAdapter>();
        _tutorials = Substitute.For<ITutorialSystemAdapter>();
        _tutorials.IsAvailable.Returns(true);
        _tutorials.EnsureStarted().Returns(true);
        _coop = Substitute.For<ICoopSessionProvider>();
        _coop.IsAuthority.Returns(true);
        _dedicated = Substitute.For<IDedicatedServerProvider>();
        _settings = Substitute.For<IFirstUseHintsSettings>();
        _settings.OfferTour.Returns(true);
        _outcomes = Substitute.For<IOutcomeLog>();
        _service = new FirstUseHintsService(_adapter, _inquiry, _tutorials, _settings, _coop, _dedicated, _outcomes);
    }

    private int OfferCount() =>
        _inquiry.ReceivedCalls().Count(c => c.GetMethodInfo().Name == nameof(IInquiryAdapter.ShowTwoOptionInquiry));

    private Action OfferCallback(int index) =>
        (Action)_inquiry.ReceivedCalls()
            .Single(c => c.GetMethodInfo().Name == nameof(IInquiryAdapter.ShowTwoOptionInquiry))
            .GetArguments()[index]!;

    private void AcceptTheOffer()
    {
        _service.Tick();
        OfferCallback(OptionAIndex)();
    }

    [TestMethod]
    public void Tick_FreshCampaignOnFreeMap_ShowsTheOffer()
    {
        _service.Tick();

        Assert.AreEqual(1, OfferCount());
    }

    [TestMethod]
    public void Tick_OfferAlreadyShownThisSession_DoesNotShowItAgain()
    {
        _service.Tick();
        _service.Tick();

        Assert.AreEqual(1, OfferCount());
    }

    [TestMethod]
    public void Tick_MapNotFree_WaitsAndOffersLater()
    {
        _adapter.IsMapFree().Returns(false);
        _service.Tick();
        Assert.AreEqual(0, OfferCount(), "no popup over a menu, an encounter or another popup");

        _adapter.IsMapFree().Returns(true);
        _service.Tick();

        Assert.AreEqual(1, OfferCount());
    }

    [TestMethod]
    public void Tick_OfferSettingOff_DoesNotOffer()
    {
        _settings.OfferTour.Returns(false);

        _service.Tick();

        Assert.AreEqual(0, OfferCount());
    }

    [TestMethod]
    public void Tick_NoTutorialSystem_DoesNotOffer()
    {
        _tutorials.IsAvailable.Returns(false);

        _service.Tick();

        Assert.AreEqual(0, OfferCount(), "a dedicated server has no screen to show a hint on");
    }

    [TestMethod]
    public void Tick_TourAlreadyAccepted_DoesNotOffer()
    {
        _service.LoadFrom(true, Array.Empty<string>());

        _service.Tick();

        Assert.AreEqual(0, OfferCount());
    }

    [TestMethod]
    public void Offer_OptionA_AcceptsStartsTheSystemAndListsEveryHint()
    {
        AcceptTheOffer();

        Assert.IsTrue(_service.TourAccepted);
        _tutorials.Received(1).EnsureStarted();
        CollectionAssert.AreEqual(HintIds.All.ToList(), _service.PendingHints.ToList());
    }

    [TestMethod]
    public void Offer_OptionB_DeclinesTheTourForThisCampaign()
    {
        _service.Tick();

        OfferCallback(OptionBIndex)();

        Assert.IsTrue(_service.TourDeclined);
        Assert.IsFalse(_service.TourAccepted);
        Assert.AreEqual(0, _service.PendingHints.Count);
        _tutorials.DidNotReceive().EnsureStarted();
        _outcomes.Received(1).Pass(FirstUseHintsService.DeclinedCheck, "", "scope=campaign");
    }

    [TestMethod]
    public void Offer_DeclinedCampaign_IsNotOfferedAfterTheLoad()
    {
        _service.LoadFrom(false, null, declined: true);

        _service.Tick();

        Assert.AreEqual(0, OfferCount(), "No thanks is the player's answer for this campaign");
    }

    [TestMethod]
    public void StartTour_DeclinedCampaign_StartsTheTourAndClearsTheDecline()
    {
        _service.LoadFrom(false, null, declined: true);

        Assert.AreEqual(TourStart.Started, _service.StartTour());

        Assert.IsTrue(_service.TourAccepted);
        Assert.IsFalse(_service.TourDeclined);
    }

    [TestMethod]
    public void LoadFrom_AcceptedAndDeclined_KeepsOnlyTheAccept()
    {
        _service.LoadFrom(true, null, declined: true);

        Assert.IsTrue(_service.TourAccepted);
        Assert.IsFalse(_service.TourDeclined);
    }

    [TestMethod]
    public void Offer_Body_SaysNoThanksIsForThisCampaignAndStartStillWorks()
    {
        _service.Tick();

        var call = _inquiry.ReceivedCalls().Single(c => c.GetMethodInfo().Name == nameof(IInquiryAdapter.ShowTwoOptionInquiry));
        StringAssert.Contains((string)call.GetArguments()[3]!, "If you answer No thanks, this campaign does not ask again.",
            "Escape also answers No thanks, so the player must know how to get the tour back");
        Assert.AreEqual("No thanks", call.GetArguments()[7]);
    }

    [TestMethod]
    public void Offer_OptionA_VanillaHintsOff_TurnsThemOn()
    {
        _adapter.VanillaHintsEnabled.Returns(false);

        AcceptTheOffer();

        _adapter.Received(1).VanillaHintsEnabled = true;
    }

    [TestMethod]
    public void Offer_OptionA_VanillaHintsOn_LeavesTheSettingAlone()
    {
        AcceptTheOffer();

        _adapter.DidNotReceive().VanillaHintsEnabled = Arg.Any<bool>();
    }

    [TestMethod]
    public void PendingHints_TourNotAccepted_IsEmpty()
    {
        Assert.AreEqual(0, _service.PendingHints.Count);
    }

    [TestMethod]
    public void PendingHints_PlayerTurnedVanillaHintsOff_IsEmpty()
    {
        AcceptTheOffer();
        _adapter.VanillaHintsEnabled.Returns(false);

        Assert.AreEqual(0, _service.PendingHints.Count, "the bubble's own switch turns every hint off");
    }

    [TestMethod]
    public void PendingHints_NothingChanged_ReturnsTheSameList()
    {
        AcceptTheOffer();

        Assert.AreSame(_service.PendingHints, _service.PendingHints, "read every frame: no new list per read");
    }

    [TestMethod]
    public void OnTutorialCompleted_PendingHint_RemovesItAndRecordsIt()
    {
        AcceptTheOffer();

        _service.OnTutorialCompleted(HintIds.CareerButton);

        CollectionAssert.DoesNotContain(_service.PendingHints.ToList(), HintIds.CareerButton);
        CollectionAssert.Contains(_service.Completed.ToList(), HintIds.CareerButton);
        Assert.AreEqual(HintIds.All.Count - 1, _service.PendingHints.Count);
    }

    [TestMethod]
    public void OnTutorialCompleted_CareerPageBeforeItsButton_CompletesTheButtonHintToo()
    {
        AcceptTheOffer();

        _service.OnTutorialCompleted(HintIds.CareerPage);

        CollectionAssert.AreEquivalent(new[] { HintIds.CareerPage, HintIds.CareerButton }, _service.Completed.ToList());
        CollectionAssert.AreEqual(new[] { HintIds.CareerAbility }, _service.PendingHints.ToList());
    }

    [TestMethod]
    public void OnTutorialCompleted_VanillaTutorialId_IsIgnored()
    {
        AcceptTheOffer();

        _service.OnTutorialCompleted("EnterVillageTutorial");

        Assert.AreEqual(0, _service.Completed.Count);
        Assert.AreEqual(HintIds.All.Count, _service.PendingHints.Count);
    }

    [TestMethod]
    public void OnTutorialCompleted_NullId_IsIgnored()
    {
        AcceptTheOffer();

        _service.OnTutorialCompleted(null);

        Assert.AreEqual(0, _service.Completed.Count);
    }

    [TestMethod]
    public void OnTutorialCompleted_SameHintTwice_IsRecordedOnce()
    {
        AcceptTheOffer();

        _service.OnTutorialCompleted(HintIds.CareerAbility);
        _service.OnTutorialCompleted(HintIds.CareerAbility);

        Assert.AreEqual(1, _service.Completed.Count);
    }

    [TestMethod]
    public void LoadFrom_SavedTour_RestoresTheAcceptAndTheCompletedHints()
    {
        _service.LoadFrom(true, new[] { HintIds.CareerButton });

        Assert.IsTrue(_service.TourAccepted);
        CollectionAssert.AreEqual(new[] { HintIds.CareerButton }, _service.Completed.ToList());
        CollectionAssert.DoesNotContain(_service.PendingHints.ToList(), HintIds.CareerButton);
    }

    [TestMethod]
    public void LoadFrom_UnknownSavedId_DropsIt()
    {
        _service.LoadFrom(true, new[] { "ARemovedHint", HintIds.CareerPage });

        CollectionAssert.AreEqual(new[] { HintIds.CareerPage }, _service.Completed.ToList());
    }

    [TestMethod]
    public void LoadFrom_NullList_LoadsAnEmptyTour()
    {
        _service.LoadFrom(true, null);

        Assert.IsTrue(_service.TourAccepted);
        Assert.AreEqual(HintIds.All.Count, _service.PendingHints.Count);
    }

    [TestMethod]
    public void LoadFrom_ReplacesWhatWasLoadedBefore()
    {
        _service.LoadFrom(true, new[] { HintIds.CareerButton });

        _service.LoadFrom(false, Array.Empty<string>());

        Assert.IsFalse(_service.TourAccepted);
        Assert.AreEqual(0, _service.Completed.Count);
    }

    [TestMethod]
    public void ResetForNewSession_AfterAnAcceptedTour_ClearsEveryCampaignValue()
    {
        AcceptTheOffer();
        _service.OnTutorialCompleted(HintIds.CareerButton);
        _inquiry.ClearReceivedCalls();

        _service.ResetForNewSession();

        Assert.IsFalse(_service.TourAccepted);
        Assert.AreEqual(0, _service.Completed.Count);
        Assert.AreEqual(0, _service.PendingHints.Count);
        _service.Tick();
        Assert.AreEqual(1, OfferCount(), "a second campaign in one process gets its own offer");
    }

    [TestMethod]
    public void OnSessionLaunched_AcceptedTourWithPendingHints_StartsTheSystem()
    {
        _service.LoadFrom(true, new[] { HintIds.CareerButton });

        _service.OnSessionLaunched();

        _tutorials.Received(1).EnsureStarted();
    }

    [TestMethod]
    public void OnSessionLaunched_TourNotAccepted_DoesNotStartTheSystem()
    {
        _service.OnSessionLaunched();

        _tutorials.DidNotReceive().EnsureStarted();
    }

    [TestMethod]
    public void OnSessionLaunched_EveryHintCompleted_DoesNotStartTheSystem()
    {
        _service.LoadFrom(true, HintIds.All.ToArray());

        _service.OnSessionLaunched();

        _tutorials.DidNotReceive().EnsureStarted();
    }

    [TestMethod]
    public void OnSessionLaunched_PlayerTurnedVanillaHintsOff_DoesNotStartTheSystem()
    {
        _adapter.VanillaHintsEnabled.Returns(false);
        _service.LoadFrom(true, Array.Empty<string>());

        _service.OnSessionLaunched();

        _tutorials.DidNotReceive().EnsureStarted();
    }

    [TestMethod]
    public void Offer_Body_SaysTheTourTurnsOnTheGamesTutorialHints()
    {
        _service.Tick();

        var body = (string)_inquiry.ReceivedCalls()
            .Single(c => c.GetMethodInfo().Name == nameof(IInquiryAdapter.ShowTwoOptionInquiry))
            .GetArguments()[3]!;
        StringAssert.Contains(body, "If Bannerlord's tutorial hints are off in the game options, this turns them on.",
            "the switch is global and the game saves it, so the player must know before the accept");
    }

    [TestMethod]
    public void OnSessionLaunched_NoTutorialSystem_DoesNotStartIt()
    {
        _tutorials.IsAvailable.Returns(false);
        _service.LoadFrom(true, Array.Empty<string>());

        _service.OnSessionLaunched();

        _tutorials.DidNotReceive().EnsureStarted();
    }

    [TestMethod]
    public void StartTour_AfterAFinishedTour_ListsEveryHintAgain()
    {
        _service.LoadFrom(true, HintIds.All.ToArray());

        var started = _service.StartTour();

        Assert.AreEqual(TourStart.Started, started);
        Assert.AreEqual(0, _service.Completed.Count);
        Assert.AreEqual(HintIds.All.Count, _service.PendingHints.Count);
        _tutorials.Received(1).EnsureStarted();
    }

    [TestMethod]
    public void StartTour_NoTutorialSystem_ChangesNothing()
    {
        _tutorials.IsAvailable.Returns(false);

        var started = _service.StartTour();

        Assert.AreEqual(TourStart.Unavailable, started);
        Assert.IsFalse(_service.TourAccepted);
    }

    [TestMethod]
    public void StartTour_BeforeTheOffer_StopsTheOfferForThisSession()
    {
        _service.StartTour();

        _service.Tick();

        Assert.AreEqual(0, OfferCount());
    }

    [TestMethod]
    public void StartTour_NoCampaign_ChangesNothing()
    {
        _adapter.IsCampaignActive.Returns(false);

        var started = _service.StartTour();

        Assert.AreEqual(TourStart.NoCampaign, started, "the mod options open at the main menu too");
        Assert.IsFalse(_service.TourAccepted);
        _tutorials.DidNotReceive().EnsureStarted();
    }

    [TestMethod]
    public void StartTourFromSettings_InACampaign_StartsTheTourAndSaysSo()
    {
        _service.StartTourFromSettings();

        Assert.IsTrue(_service.TourAccepted);
        _inquiry.Received(1).ShowMessage(Arg.Is("taom_hints_start_done"), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public void StartTourFromSettings_NoCampaign_SaysWhyNothingStarted()
    {
        _adapter.IsCampaignActive.Returns(false);

        _service.StartTourFromSettings();

        Assert.IsFalse(_service.TourAccepted);
        _inquiry.Received(1).ShowMessage(Arg.Is("taom_hints_start_no_campaign"), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public void Offer_OptionA_WritesTheAcceptedPassLine()
    {
        AcceptTheOffer();

        _outcomes.Received(1).Pass(FirstUseHintsService.AcceptedCheck, "", "pending=" + HintIds.All.Count);
    }

    [TestMethod]
    public void Offer_OptionA_SystemDoesNotStart_AcceptsNothingAndSaysSo()
    {
        _tutorials.EnsureStarted().Returns(false);
        _adapter.VanillaHintsEnabled.Returns(false);

        AcceptTheOffer();

        Assert.IsFalse(_service.TourAccepted, "a tour with no tutorial system would be saved as accepted and show nothing");
        _adapter.DidNotReceive().VanillaHintsEnabled = Arg.Any<bool>();
        _outcomes.Received(1).Fail(FirstUseHintsService.AcceptedCheck, "", "reason=system_not_started");
        _outcomes.DidNotReceive().Pass(FirstUseHintsService.AcceptedCheck, Arg.Any<string>(), Arg.Any<string>());
        _inquiry.Received(1).ShowMessage(Arg.Is("taom_hints_start_failed"), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public void Offer_OptionA_SystemStartThrows_AcceptsNothingAndSaysSo()
    {
        var fault = new InvalidOperationException("no screen");
        _tutorials.When(t => t.EnsureStarted()).Do(_ => throw fault);
        _service.Tick();

        OfferCallback(OptionAIndex)();

        Assert.IsFalse(_service.TourAccepted);
        _outcomes.Received(1).Swallowed("FirstUseHints", FirstUseHintsService.StartSite, fault);
        _outcomes.Received(1).Fail(FirstUseHintsService.AcceptedCheck, "", "reason=system_not_started");
        _inquiry.Received(1).ShowMessage(Arg.Is("taom_hints_start_failed"), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public void OnTutorialCompleted_PendingHint_WritesTheCompletedLineWithWhatIsLeft()
    {
        AcceptTheOffer();

        _service.OnTutorialCompleted(HintIds.CareerAbility);

        _outcomes.Received(1).Pass(FirstUseHintsService.CompletedCheck, HintIds.CareerAbility,
            "hint=" + HintIds.CareerAbility + " left=" + (HintIds.All.Count - 1));
    }

    [TestMethod]
    public void OnTutorialCompleted_CareerPageBeforeItsButton_CountsBothAsDoneInTheLine()
    {
        AcceptTheOffer();

        _service.OnTutorialCompleted(HintIds.CareerPage);

        _outcomes.Received(1).Pass(FirstUseHintsService.CompletedCheck, HintIds.CareerPage,
            "hint=" + HintIds.CareerPage + " left=" + (HintIds.All.Count - 2));
    }

    [TestMethod]
    public void OnTutorialCompleted_VanillaTutorialId_WritesNoLine()
    {
        AcceptTheOffer();

        _service.OnTutorialCompleted("EnterVillageTutorial");

        _outcomes.DidNotReceive().Pass(FirstUseHintsService.CompletedCheck, Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public void Tick_CoopSession_DoesNotOffer()
    {
        _coop.IsSessionActive.Returns(true);

        _service.Tick();
        _service.Tick();

        Assert.AreEqual(0, OfferCount(), "a co-op server never accepts a tour, so the offer would return every session");
    }

    [TestMethod]
    public void Tick_CoopModTaomCannotProbe_DoesNotOffer()
    {
        _coop.ShouldDeferToHost.Returns(true);

        _service.Tick();

        Assert.AreEqual(0, OfferCount(), "BannerlordTogether shows no live session to the probe, only ShouldDeferToHost");
    }

    [TestMethod]
    public void PendingHints_SessionBecomesCoopAfterTheAccept_IsEmpty()
    {
        AcceptTheOffer();

        _coop.IsSessionActive.Returns(true);

        Assert.AreEqual(0, _service.PendingHints.Count, "the co-op state is read at each use, never kept");
    }

    [TestMethod]
    public void OnSessionLaunched_CoopSessionWithAnAcceptedSave_StartsNothingAndListsNothing()
    {
        _service.LoadFrom(true, Array.Empty<string>());
        _coop.IsSessionActive.Returns(true);

        _service.OnSessionLaunched();

        _tutorials.DidNotReceive().EnsureStarted();
        Assert.AreEqual(0, _service.PendingHints.Count);
        Assert.IsTrue(_service.TourAccepted, "the single-player save keeps its tour");
    }

    [TestMethod]
    public void StartTour_CoopSession_IsUnavailable()
    {
        _coop.IsSessionActive.Returns(true);

        var started = _service.StartTour();

        Assert.AreEqual(TourStart.Unavailable, started);
        Assert.IsFalse(_service.TourAccepted);
        _tutorials.DidNotReceive().EnsureStarted();
    }

    [TestMethod]
    public void StartTour_SystemDoesNotStart_KeepsTheFinishedTour()
    {
        _service.LoadFrom(true, HintIds.All.ToArray());
        _tutorials.EnsureStarted().Returns(false);

        var started = _service.StartTour();

        Assert.AreEqual(TourStart.Failed, started);
        Assert.AreEqual(HintIds.All.Count, _service.Completed.Count, "a failed start must not clear what the player completed");
    }

    [TestMethod]
    public void StartTourFromSettings_CoopSession_SaysTheTourIsNotAvailable()
    {
        _coop.IsSessionActive.Returns(true);

        _service.StartTourFromSettings();

        _inquiry.Received(1).ShowMessage(Arg.Is("taom_hints_start_unavailable"), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public void StartTourFromSettings_SystemDoesNotStart_SaysTheStartFailed()
    {
        _tutorials.EnsureStarted().Returns(false);

        _service.StartTourFromSettings();

        _inquiry.Received(1).ShowMessage(Arg.Is("taom_hints_start_failed"), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public void OnSessionLaunched_SystemDoesNotStart_TellsThePlayerAndKeepsTheTour()
    {
        _service.LoadFrom(true, new[] { HintIds.CareerButton });
        _tutorials.EnsureStarted().Returns(false);

        _service.OnSessionLaunched();

        Assert.IsTrue(_service.TourAccepted);
        CollectionAssert.AreEqual(new[] { HintIds.CareerButton }, _service.Completed.ToList());
        _inquiry.Received(1).ShowMessage(Arg.Is("taom_hints_start_failed"), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public void OnSessionLaunched_SystemStartThrows_TellsThePlayerAndDoesNotThrow()
    {
        var fault = new InvalidOperationException("no screen");
        _service.LoadFrom(true, Array.Empty<string>());
        _tutorials.When(t => t.EnsureStarted()).Do(_ => throw fault);

        _service.OnSessionLaunched();

        _outcomes.Received(1).Swallowed("FirstUseHints", FirstUseHintsService.StartSite, fault);
        _inquiry.Received(1).ShowMessage(Arg.Is("taom_hints_start_failed"), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public void StartTourFromSettings_SystemStartThrows_SaysTheStartFailed()
    {
        _tutorials.When(t => t.EnsureStarted()).Do(_ => throw new InvalidOperationException("no screen"));

        _service.StartTourFromSettings();

        Assert.IsFalse(_service.TourAccepted);
        _inquiry.Received(1).ShowMessage(Arg.Is("taom_hints_start_failed"), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public void StartTour_InTheMiddleOfATour_StartsFromTheFirstHint()
    {
        _service.LoadFrom(true, new[] { HintIds.CareerButton });

        _service.StartTour();

        Assert.AreEqual(0, _service.Completed.Count);
        CollectionAssert.AreEqual(HintIds.All.ToList(), _service.PendingHints.ToList());
    }
}
