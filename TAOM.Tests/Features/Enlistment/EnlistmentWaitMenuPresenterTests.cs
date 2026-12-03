using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.Enlistment;
using TAOM.Features.Enlistment.Domain;
using TAOM.Features.Enlistment.Hooks;

using TAOM.Features.Enlistment.Presentation;
namespace TAOM.Tests.Features.Enlistment;

/// <summary>
/// The release flow the player actually touches. The presenter had no tests at all before this
/// batch, which is how "ask to be released" shipped as an unannounced instant discharge.
/// </summary>
[TestClass]
public class EnlistmentWaitMenuPresenterTests
{
    private IEnlistmentStore _store;
    private ICommanderLordAdapter _commander;
    private IEnlistmentDialogGateService _gate;
    private IEnlistmentService _service;
    private IInquiryAdapter _inquiry;
    private ICoopSessionProvider _coop;
    private IEnlistmentPlayerActionService _actions = null!;
    private IGameMenuAdapter _menuAdapter = null!;
    private IEnlistmentFeatureSettingsProvider _settings = null!;
    private IServiceStatusService _status = null!;
    private IServiceStatusTextWriter _writer = null!;
    private EnlistmentWaitMenuPresenter _sut;
    private readonly TAOM.Features.CoopInterop.IDedicatedServerProvider _dedicated = Substitute.For<TAOM.Features.CoopInterop.IDedicatedServerProvider>();

    [TestInitialize]
    public void Setup()
    {
        _store = Substitute.For<IEnlistmentStore>();
        _commander = Substitute.For<ICommanderLordAdapter>();
        _gate = Substitute.For<IEnlistmentDialogGateService>();
        _service = Substitute.For<IEnlistmentService>();
        _inquiry = Substitute.For<IInquiryAdapter>();
        _coop = Substitute.For<ICoopSessionProvider>();

        _store.Record.Returns(new EnlistmentRecord());
        _coop.IsAuthority.Returns(true);
        _gate.EvaluateReleaseRequest(Arg.Any<double>()).Returns(ReleaseRequest.Granted);
        _gate.ClassifyLeaveReason(Arg.Any<double>()).Returns(DischargeReason.PlayerRequest);

        _actions = Substitute.For<IEnlistmentPlayerActionService>();
        _menuAdapter = Substitute.For<IGameMenuAdapter>();
        _settings = Substitute.For<IEnlistmentFeatureSettingsProvider>();
        _settings.IsEnabled.Returns(true);
        _settings.OfferLeaveOnArrival.Returns(true);
        _status = Substitute.For<IServiceStatusService>();
        _writer = Substitute.For<IServiceStatusTextWriter>();
        _sut = new EnlistmentWaitMenuPresenter(_store, _commander, _gate, _service, _inquiry, _coop, _dedicated,
            _actions, _menuAdapter, _status, _writer, _settings,
            Substitute.For<IModLogger>());
    }

    // ---- A discharge during load leaves the saved wait menu up with nobody serving (#828) ----

    [TestMethod]
    public void RefreshWaitText_NotEnlisted_WritesTheNotServingText()
    {
        _actions.IsServing.Returns(false);

        _sut.RefreshWaitText();

        _writer.Received(1).WriteNotServing();
        _status.DidNotReceive().RefreshIfChanged();
    }

    [TestMethod]
    public void RefreshWaitText_Enlisted_DoesNotWriteTheNotServingText()
    {
        _actions.IsServing.Returns(true);

        _sut.RefreshWaitText();

        _writer.DidNotReceive().WriteNotServing();
        _status.Received(1).RefreshIfChanged();
    }

    [TestMethod]
    public void RequestRelease_TermServed_DischargesHonourably_NoPopup()
    {
        _sut.RequestRelease(50.0);

        _service.Received(1).RequestDischarge(DischargeReason.PlayerRequest);
        _inquiry.DidNotReceiveWithAnyArgs().ShowTwoOptionInquiry(
            default, default, default, default, default, default, default, default, default, default);
    }

    [TestMethod]
    public void RequestRelease_InBattle_ShowsMessageAndDoesNotDischarge()
    {
        _gate.EvaluateReleaseRequest(Arg.Any<double>()).Returns(ReleaseRequest.RefusedInBattle);

        _sut.RequestRelease(50.0);

        _service.DidNotReceiveWithAnyArgs().RequestDischarge(default);
        _inquiry.ReceivedWithAnyArgs(1).ShowMessage(default, default, default, default);
    }

    [TestMethod]
    public void RequestRelease_TooSoon_PromptsWithTheRealDayCount_AndDoesNotDischargeYet()
    {
        _gate.EvaluateReleaseRequest(Arg.Any<double>()).Returns(ReleaseRequest.TooSoon(18));

        _sut.RequestRelease(3.0);

        // Nothing happens until the player answers — the popup is the decision point.
        _service.DidNotReceiveWithAnyArgs().RequestDischarge(default);

        // The number has to reach the popup, or the warning is unactionable.
        _inquiry.Received(1).ShowTwoOptionInquiry(
            Arg.Any<string>(), Arg.Any<string>(),
            "taom_enlist_release_refused_body", Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<Action>(), Arg.Any<Action>(),
            "DAYS", "18",
            bodyAppendKey: "taom_enlist_desert_cost", bodyAppendFallback: "Deserting will also cost you your commander's favor and your good name.",
            secondAppendKey: "taom_enlist_desert_memory",
            secondAppendFallback: "Your commander will not take your oath again for a time, and this term will count for nothing if you return.");
    }

    [TestMethod]
    public void RequestRelease_TooSoon_ConfirmingDesertion_DischargesAsDesertion()
    {
        _gate.EvaluateReleaseRequest(Arg.Any<double>()).Returns(ReleaseRequest.TooSoon(18));
        Action confirm = null;
        _inquiry.WhenForAnyArgs(a => a.ShowTwoOptionInquiry(
                default, default, default, default, default, default, default, default, default, default))
            .Do(call => confirm = call.ArgAt<Action>(8));

        _sut.RequestRelease(3.0);
        confirm();

        _service.Received(1).RequestDischarge(DischargeReason.Desertion);
    }

    [TestMethod]
    public void RequestRelease_TooSoon_DecliningLeavesPlayerEnlisted()
    {
        // "Stay and serve" is wired to no callback at all — the proof that choosing it cannot
        // discharge is that the negative action is null, not that it does something harmless.
        _gate.EvaluateReleaseRequest(Arg.Any<double>()).Returns(ReleaseRequest.TooSoon(18));
        Action decline = null;
        _inquiry.WhenForAnyArgs(a => a.ShowTwoOptionInquiry(
                default, default, default, default, default, default, default, default, default, default))
            .Do(call => decline = call.ArgAt<Action>(9));

        _sut.RequestRelease(3.0);

        Assert.IsNull(decline);
        _service.DidNotReceiveWithAnyArgs().RequestDischarge(default);
    }

    [TestMethod]
    public void RequestRelease_NonAuthority_DoesNothing()
    {
        _coop.IsAuthority.Returns(false);

        _sut.RequestRelease(50.0);

        _service.DidNotReceiveWithAnyArgs().RequestDischarge(default);
        _inquiry.DidNotReceiveWithAnyArgs().ShowTwoOptionInquiry(
            default, default, default, default, default, default, default, default, default, default);
    }

    [TestMethod]
    public void RequestRelease_RefusedConfirm_NonAuthority_DoesNotDischarge()
    {
        // THE pin for this batch. The confirmation callback runs on a LATER frame, outside the
        // menu-option consequence that checked authority — so the check at the option site does
        // not cover the moment the discharge actually runs. Authority can be lost in between.
        _gate.EvaluateReleaseRequest(Arg.Any<double>()).Returns(ReleaseRequest.TooSoon(18));
        Action confirm = null;
        _inquiry.WhenForAnyArgs(a => a.ShowTwoOptionInquiry(
                default, default, default, default, default, default, default, default, default, default))
            .Do(call => confirm = call.ArgAt<Action>(8));

        _sut.RequestRelease(3.0);
        _coop.IsAuthority.Returns(false);
        confirm();

        _service.DidNotReceiveWithAnyArgs().RequestDischarge(default);
    }

    // ---- Arrival offer (#512) ------------------------------------------------------------
    // The menu option alone is unreachable: a lord's town stop is a few campaign hours and the
    // wait menu runs at UnstoppableFastForward, so it appears and vanishes in about two real
    // seconds. The modal is the pause, because ShowInquiry halts the game while it is up.

    [TestMethod]
    public void OfferTownLeave_Eligible_AsksOnce()
    {
        _actions.CanTakeTownLeave().Returns(true);

        _sut.OfferTownLeave("town_EW1", 100.0);

        _inquiry.Received(1).ShowTwoOptionInquiry(
            "taom_enlist_arrival_title", Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<System.Action>(), Arg.Any<System.Action>(),
            Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<System.Collections.Generic.IReadOnlyDictionary<string, string>>(),
            Arg.Any<bool>());
    }

    [TestMethod]
    public void OfferTownLeave_SameSettlementTwice_AsksOnlyOnce()
    {
        _actions.CanTakeTownLeave().Returns(true);

        _sut.OfferTownLeave("town_EW1", 100.0);
        _sut.OfferTownLeave("town_EW1", 100.0);

        _inquiry.Received(1).ShowTwoOptionInquiry(
            "taom_enlist_arrival_title", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<System.Action>(), Arg.Any<System.Action>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<System.Collections.Generic.IReadOnlyDictionary<string, string>>(), Arg.Any<bool>());
    }

    [TestMethod]
    public void OfferTownLeave_ToggleOff_NeverAsks()
    {
        _actions.CanTakeTownLeave().Returns(true);
        _settings.OfferLeaveOnArrival.Returns(false);

        _sut.OfferTownLeave("town_EW1", 100.0);

        _inquiry.DidNotReceive().ShowTwoOptionInquiry(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<System.Action>(), Arg.Any<System.Action>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<System.Collections.Generic.IReadOnlyDictionary<string, string>>(), Arg.Any<bool>());
    }

    [TestMethod]
    public void OfferTownLeave_GateRefuses_NeverAsks()
    {
        // Never offer what the menu option itself would refuse — including an already-held pass.
        _actions.CanTakeTownLeave().Returns(false);

        _sut.OfferTownLeave("town_EW1", 100.0);

        _inquiry.DidNotReceive().ShowTwoOptionInquiry(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<System.Action>(), Arg.Any<System.Action>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<System.Collections.Generic.IReadOnlyDictionary<string, string>>(), Arg.Any<bool>());
    }

    [TestMethod]
    public void OfferTownLeave_OnADedicatedServer_NeverAsks()
    {
        _actions.CanTakeTownLeave().Returns(true);
        _dedicated.IsDedicatedServer.Returns(true);

        _sut.OfferTownLeave("town_EW1", 100.0);

        _inquiry.DidNotReceiveWithAnyArgs().ShowTwoOptionInquiry(
            default, default, default, default, default, default, default, default, default, default);
        _actions.DidNotReceive().TakeTownLeave();
    }

    [TestMethod]
    public void OfferTownLeave_NotAuthority_NeverAsks()
    {
        _actions.CanTakeTownLeave().Returns(true);
        _coop.IsAuthority.Returns(false);

        _sut.OfferTownLeave("town_EW1", 100.0);

        _inquiry.DidNotReceive().ShowTwoOptionInquiry(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<System.Action>(), Arg.Any<System.Action>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<System.Collections.Generic.IReadOnlyDictionary<string, string>>(), Arg.Any<bool>());
    }

    [TestMethod]
    public void OfferTownLeave_DifferentSettlementInsideTheCooldown_DoesNotAskAgain()
    {
        // A commander cycling three towns changes the id every few seconds. Per-settlement latching
        // alone would pop a modal on nearly every transition; the cooldown is what stops that.
        _actions.CanTakeTownLeave().Returns(true);

        _sut.OfferTownLeave("town_EW1", 100.0);
        _sut.OfferTownLeave("town_EW2", 100.5);   // half an hour later, still cycling

        _inquiry.Received(1).ShowTwoOptionInquiry(
            "taom_enlist_arrival_title", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<System.Action>(), Arg.Any<System.Action>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<System.Collections.Generic.IReadOnlyDictionary<string, string>>(), Arg.Any<bool>());
    }

    [TestMethod]
    public void OfferTownLeave_DifferentSettlementAfterTheCooldown_AsksAgain()
    {
        _actions.CanTakeTownLeave().Returns(true);

        _sut.OfferTownLeave("town_EW1", 100.0);
        _sut.OfferTownLeave("town_EW2", 130.0);   // a day and a bit later

        _inquiry.Received(2).ShowTwoOptionInquiry(
            "taom_enlist_arrival_title", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<System.Action>(), Arg.Any<System.Action>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<System.Collections.Generic.IReadOnlyDictionary<string, string>>(), Arg.Any<bool>());
    }

    // ---- once per stop, not once per session (plan 014, maintainer decision 2026-09-24) ---------

    private void AssertArrivalOffersShown(int count) =>
        _inquiry.Received(count).ShowTwoOptionInquiry(
            "taom_enlist_arrival_title", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<System.Action>(), Arg.Any<System.Action>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<System.Collections.Generic.IReadOnlyDictionary<string, string>>(), Arg.Any<bool>());

    [TestMethod]
    public void OfferTownLeave_SameSettlementAfterTheStopEnded_AsksAgain()
    {
        // The column left town_EW1 and came back more than a day later: a new stop, so a new offer.
        _actions.CanTakeTownLeave().Returns(true);
        _sut.OfferTownLeave("town_EW1", 100.0);

        _sut.OnStopEnded();
        _sut.OfferTownLeave("town_EW1", 130.0);

        AssertArrivalOffersShown(2);
    }

    [TestMethod]
    public void OfferTownLeave_SameSettlementWithinOneStop_AsksOnlyOnce_EvenPastTheCooldown()
    {
        // A re-follow inside the same stop (no exit in between) is not a new stop.
        _actions.CanTakeTownLeave().Returns(true);
        _sut.OfferTownLeave("town_EW1", 100.0);

        _sut.OfferTownLeave("town_EW1", 130.0);

        AssertArrivalOffersShown(1);
    }

    [TestMethod]
    public void OfferTownLeave_AfterTheStopEnded_TheCooldownStillHolds()
    {
        // Ending the stop forgets the settlement, not the time: a commander dipping straight back
        // in must not pop a second modal inside the day.
        _actions.CanTakeTownLeave().Returns(true);
        _sut.OfferTownLeave("town_EW1", 100.0);

        _sut.OnStopEnded();
        _sut.OfferTownLeave("town_EW1", 100.5);

        AssertArrivalOffersShown(1);
    }
}
