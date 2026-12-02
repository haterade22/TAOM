using System;
using System.Collections.Generic;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;

namespace TAOM.Features.FirstUseHints;

public enum TourStart
{
    Started,
    NoCampaign,
    Unavailable,
    Failed,
}

/// <summary>
/// The opt-in interface tour (#882, docs/features/first-use-hints.md). It holds one campaign's tour: whether the player
/// accepted or declined it and which hints are completed. FirstUseHintsBehavior resets it for every campaign and carries
/// it through the save. The offer shows once per session on a free map. Option A is the saved accept; option B, which
/// the engine also runs on Escape, is the saved decline for this campaign. The offer text says that the mod options
/// button still starts a declined tour, so an Escape by reflex costs the player nothing. The tour is accepted only once
/// the tutorial system runs: a start that returns false or
/// throws changes nothing, writes one log line and tells the player, the same way from each of the three places that
/// start it. The tour is single player only (CoopSessionPolicy.IsSinglePlayerAuthority, read at each use): a co-op
/// session never offers, accepts or shows a tour, and a tour accepted in single player waits in the save until a single
/// player load. The engine calls the popup's buttons with no try, so the accept catches its own faults.
///
/// Cost: <see cref="Tick"/> and <see cref="PendingHints"/> run every frame on the main thread. Each is a few field and
/// property reads and allocates nothing; the pending list is rebuilt only when a hint is completed or the tour starts.
/// </summary>
public sealed class FirstUseHintsService
{
    internal const string AcceptedCheck = "taom.first-use-hints.accepted";
    internal const string CompletedCheck = "taom.first-use-hints.completed";
    internal const string DeclinedCheck = "taom.first-use-hints.declined";
    internal const string StartSite = "system-start";

    private static readonly IReadOnlyList<string> None = Array.Empty<string>();

    private readonly IFirstUseHintsAdapter _adapter;
    private readonly IInquiryAdapter _inquiry;
    private readonly ITutorialSystemAdapter _tutorials;
    private readonly IFirstUseHintsSettings _settings;
    private readonly ICoopSessionProvider _coop;
    private readonly IDedicatedServerProvider _dedicated;
    private readonly IOutcomeLog _outcomes;
    private readonly List<string> _completed = new();
    private IReadOnlyList<string> _pending = None;
    private bool _accepted;
    private bool _declined;
    private bool _offeredThisSession;

    public FirstUseHintsService(IFirstUseHintsAdapter adapter, IInquiryAdapter inquiry, ITutorialSystemAdapter tutorials,
        IFirstUseHintsSettings settings, ICoopSessionProvider coop, IDedicatedServerProvider dedicated, IOutcomeLog outcomes)
    {
        _adapter = adapter;
        _inquiry = inquiry;
        _tutorials = tutorials;
        _settings = settings;
        _coop = coop;
        _dedicated = dedicated;
        _outcomes = outcomes;
    }

    public bool TourAccepted => _accepted;

    public bool TourDeclined => _declined;

    public IReadOnlyCollection<string> Completed => _completed;

    /// <summary>The hints the tutorial system may show now. Empty while the player's own hint switch is off.</summary>
    public IReadOnlyList<string> PendingHints =>
        _accepted && _adapter.VanillaHintsEnabled && IsSinglePlayer ? _pending : None;

    private bool IsSinglePlayer => CoopSessionPolicy.IsSinglePlayerAuthority(_coop, _dedicated);

    public void ResetForNewSession()
    {
        _accepted = false;
        _declined = false;
        _offeredThisSession = false;
        _completed.Clear();
        _pending = None;
    }

    public void LoadFrom(bool accepted, IEnumerable<string>? completed, bool declined = false)
    {
        ResetForNewSession();
        _accepted = accepted;
        _declined = declined && !accepted;
        if (completed != null)
        {
            foreach (var id in completed)
            {
                if (IsHint(id) && !_completed.Contains(id))
                    _completed.Add(id);
            }
        }

        RebuildPending();
    }

    /// <summary>A loaded campaign with an unfinished tour needs the system before the first screen opens.</summary>
    public void OnSessionLaunched()
    {
        if (PendingHints.Count == 0 || !_tutorials.IsAvailable)
            return;

        if (!TryStartSystem())
            ShowStartFailed();
    }

    public void Tick()
    {
        if (_offeredThisSession || _accepted || _declined)
            return;
        if (!_tutorials.IsAvailable || !_settings.OfferTour || !_adapter.IsMapFree())
            return;

        _offeredThisSession = true;
        if (!IsSinglePlayer)
            return;

        _inquiry.ShowTwoOptionInquiry(
            "taom_hints_offer_title", "A Tour of the Interface",
            "taom_hints_offer_body",
            "Tales From the Age of Men adds screens and controls that Bannerlord does not have. Would you like short hints that point them out as you play? Each hint shows once, when you reach the screen it belongs to. If Bannerlord's tutorial hints are off in the game options, this turns them on. If you answer No thanks, this campaign does not ask again. You can start the tour at any time, or turn this offer off for every campaign, under Interface Tour in the mod options.",
            "taom_hints_offer_accept", "Show me",
            "taom_hints_offer_decline", "No thanks",
            OnOfferAccepted, OnOfferDeclined);
    }

    public void OnTutorialCompleted(string? id)
    {
        if (id == null || !IsHint(id) || _completed.Contains(id))
            return;

        _completed.Add(id);
        if (id == HintIds.CareerPage && !_completed.Contains(HintIds.CareerButton))
            _completed.Add(HintIds.CareerButton);
        RebuildPending();
        _outcomes.Pass(CompletedCheck, id, "hint=" + id + " left=" + _pending.Count);
    }

    /// <summary>The mod options button: starts the tour from the first hint, whatever the player has seen of it.</summary>
    public TourStart StartTour()
    {
        if (!_adapter.IsCampaignActive)
            return TourStart.NoCampaign;
        if (!_tutorials.IsAvailable || !IsSinglePlayer)
            return TourStart.Unavailable;

        return StartSystemThenAccept(fromTheFirstHint: true) ? TourStart.Started : TourStart.Failed;
    }

    public void StartTourFromSettings()
    {
        switch (StartTour())
        {
            case TourStart.Started:
                _inquiry.ShowMessage("taom_hints_start_done", "The interface tour is on. A hint appears when you open a screen it covers.", null, null);
                break;
            case TourStart.NoCampaign:
                _inquiry.ShowMessage("taom_hints_start_no_campaign", "Load a campaign to start the interface tour.", null, null);
                break;
            case TourStart.Unavailable:
                _inquiry.ShowMessage("taom_hints_start_unavailable", "The interface tour is not available in this session.", null, null);
                break;
            default:
                ShowStartFailed();
                break;
        }
    }

    private void OnOfferAccepted()
    {
        try
        {
            if (!StartSystemThenAccept(fromTheFirstHint: false))
                ShowStartFailed();
        }
        catch (Exception ex)
        {
            _outcomes.Swallowed("FirstUseHints", "offer-accept", ex);
        }
    }

    private void OnOfferDeclined()
    {
        _declined = true;
        _outcomes.Pass(DeclinedCheck, "", "scope=campaign");
    }

    private void ShowStartFailed() =>
        _inquiry.ShowMessage("taom_hints_start_failed", "The interface tour could not start. The TAOM log has the reason.", null, null);

    private bool TryStartSystem()
    {
        try
        {
            if (_tutorials.EnsureStarted())
                return true;
        }
        catch (Exception ex)
        {
            _outcomes.Swallowed("FirstUseHints", StartSite, ex);
        }

        _outcomes.Fail(AcceptedCheck, "", "reason=system_not_started");
        return false;
    }

    private bool StartSystemThenAccept(bool fromTheFirstHint)
    {
        if (!TryStartSystem())
            return false;

        if (fromTheFirstHint)
            _completed.Clear();
        _accepted = true;
        _declined = false;
        _offeredThisSession = true;
        if (!_adapter.VanillaHintsEnabled)
            _adapter.VanillaHintsEnabled = true;
        RebuildPending();
        _outcomes.Pass(AcceptedCheck, "", "pending=" + _pending.Count);
        return true;
    }

    private void RebuildPending()
    {
        var pending = new List<string>(HintIds.All.Count);
        foreach (var id in HintIds.All)
        {
            if (!_completed.Contains(id))
                pending.Add(id);
        }

        _pending = pending;
    }

    private static bool IsHint(string id)
    {
        foreach (var hint in HintIds.All)
        {
            if (string.Equals(hint, id, StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}
