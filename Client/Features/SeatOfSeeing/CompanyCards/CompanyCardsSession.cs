using System;
using System.Collections.Generic;
using System.Globalization;
using TAOM.Client.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.SeatOfSeeing;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Client.Features.SeatOfSeeing.CompanyCards;

/// <summary>
/// The Company Cards strip for one mission (docs/features/seat-company-cards.md), over an adapter so a test drives it. While the view is in the
/// Seat of a battle the strip shows a card for each company and the order panel's own cards are hidden; a click selects (Shift selects a range, Ctrl adds or removes one card), and a double click
/// asks the Seat to fly to the company. Whenever the setting is on in a mission that can use it the session also keeps the strength baselines,
/// at a slower pace, so a view that enters the Seat late still shows what the battle has cost. Any fault gives the vanilla cards back and
/// turns the strip off for the mission.
/// </summary>
internal sealed class CompanyCardsSession
{
    /// <summary>Seconds between two reads of the companies while the strip shows.</summary>
    internal const float ShownPollSeconds = 0.5f;

    /// <summary>Seconds between two reads while only the baselines are kept: a count of the soldiers, no morale and no ammunition.</summary>
    internal const float TrackPollSeconds = 2f;

    private readonly ICompanyCardsAdapter _adapter;
    private readonly ISeatSettingsProvider _settings;
    private readonly IModLogger _logger;
    private readonly CompanyCardTally _tally = new();
    private readonly CompanyCardClickRule _clicks = new();
    private readonly List<int> _shownIndices = new();
    private bool _shown;
    private bool _clickable;
    private bool _vanillaHidden;
    private bool _stripFailed;
    private bool _finished;
    private float _nextPoll = float.NaN;

    internal CompanyCardsSession(ICompanyCardsAdapter adapter, ISeatSettingsProvider settings, IModLogger logger)
    {
        _adapter = adapter;
        _settings = settings;
        _logger = logger;
        ViewModel = new CompanyCardsVM();
    }

    internal CompanyCardsVM ViewModel { get; }

    internal bool Faulted { get; private set; }

    /// <summary>Once per real frame, from the screen tick.</summary>
    internal void Tick()
    {
        if (Faulted || _finished)
            return;
        try
        {
            var facts = _adapter.ReadFacts(_settings.CompanyCards);
            var visible = CompanyCardRules.Visible(facts);
            var shown = Place(visible, CompanyCardRules.Clickable(facts));
            Poll(facts, shown);
            if (!shown)
                return;
            HideVanilla(true);
            SyncSelection();
        }
        catch (Exception ex)
        {
            Fault(ex);
        }
    }

    /// <summary>A click on a card of the strip, from the card's view model.</summary>
    internal void OnCardClick(int index)
    {
        if (Faulted || _finished || !_shown)
            return;
        try
        {
            var click = _clicks.Step(index, _adapter.RealSeconds(), _adapter.KeysDown(), _adapter.IsSelected(index), _adapter.SelectedCount, _adapter.PanelOpen(), _shownIndices);
            if (click.Fly)
            {
                if (_adapter.TryCentre(index, out var x, out var y))
                    SeatPresence.RequestLookAt(x, y);
            }
            else if (click.Range != null)
            {
                SelectRange(click.Range);
            }
            else if (click.Action != SeatSelectAction.None)
            {
                _adapter.Select(index, click.Action);
            }
        }
        catch (Exception ex)
        {
            Fault(ex);
        }
    }

    /// <summary>A Shift click: selects the selectable cards in the range first, then drops the rest, leaving the selection unchanged if none is selectable.</summary>
    private void SelectRange(IReadOnlyList<int> range) => _adapter.SelectRange(range);

    /// <summary>The mission screen is going away. Safe to call twice, and from both teardown paths.</summary>
    internal void Finish()
    {
        if (_finished)
            return;
        _finished = true;
        Release();
        try
        {
            _adapter.Drop();
        }
        catch (Exception ex)
        {
            _logger.LogError($"[SeatOfSeeing][Cards] the company cards could not let go of the engine: {ex.Message}");
        }

        ViewModel.OnFinalize();
    }

    /// <summary>
    /// The strip goes up or down, and its mouse mask follows the cursor and the hide key.
    /// </summary>
    private bool Place(bool visible, bool clickable)
    {
        if (_stripFailed)
            return false;
        if (visible == _shown && clickable == _clickable)
            return _shown;

        var rose = visible && !_shown;
        if (!visible)
        {
            _adapter.ShowStrip(ViewModel, false, false);
            Release();
            return false;
        }

        ViewModel.IsShown = true;
        if (!_adapter.ShowStrip(ViewModel, true, clickable))
        {
            _stripFailed = true;
            Release();
            return false;
        }

        _shown = true;
        _clickable = clickable;
        if (rose)
            _nextPoll = float.NaN;
        return true;
    }

    private void Poll(CardFacts facts, bool visible)
    {
        var tracking = facts.SettingOn && !facts.FordsOfWar && !facts.NetworkSession && facts.OrderUiPresent;
        if (!tracking)
            return;

        var now = _adapter.RealSeconds();
        if (!float.IsNaN(_nextPoll) && now < _nextPoll)
            return;
        _nextPoll = now + (visible ? ShownPollSeconds : TrackPollSeconds);

        var reads = _adapter.ReadCompanies(visible);
        var missionNow = _adapter.MissionSeconds();
        foreach (var read in reads)
            _tally.Observe(read.Index, read.Units, read.Joined, read.Moved, !facts.Deployment, missionNow);
        if (visible)
            Fill(reads, missionNow);
    }

    private void Fill(IReadOnlyList<CompanyRead> reads, float missionNow)
    {
        var cards = CompanyCardRules.Cards(reads, _tally.HadSoldiers);
        var page = _adapter.ReadPage();
        var (width, height) = CompanyCardLayout.Size(page.WidthPixels, page.Scale, cards.Count);
        var portraitHeight = CompanyCardLayout.PortraitHeight(height);
        Rebuild(cards);

        for (var i = 0; i < cards.Count; i++)
            Apply(ViewModel.Cards[i], cards[i], width, height, portraitHeight, missionNow);
        SeatPresence.SetCardsBottomReserve(CompanyCardLayout.BottomReserve(height, cards.Count > 0));
    }

    private void Rebuild(IReadOnlyList<CompanyRead> cards)
    {
        var same = cards.Count == _shownIndices.Count;
        for (var i = 0; same && i < cards.Count; i++)
            same = cards[i].Index == _shownIndices[i];
        if (same)
            return;

        _shownIndices.Clear();
        ViewModel.Cards.Clear();
        foreach (var card in cards)
        {
            _shownIndices.Add(card.Index);
            ViewModel.Cards.Add(new CompanyCardVM(card.Index, OnCardClick, _adapter.MarksOf(card.Index)));
        }
    }

    private void Apply(CompanyCardVM card, CompanyRead read, float width, float height, float portraitHeight, float missionNow)
    {
        card.CardWidth = width;
        card.CardHeight = height;
        card.PortraitHeight = portraitHeight;
        card.PortraitWidth = CompanyCardLayout.PortraitWidth(CompanyCardLayout.InnerWidth(width), portraitHeight);
        card.CountText = read.Units.ToString(CultureInfo.InvariantCulture);
        var morale = !float.IsNaN(read.Morale) && !float.IsInfinity(read.Morale) ? (int)Math.Max(0f, Math.Min(100f, read.Morale)) : 0;
        card.MoraleText = morale.ToString(CultureInfo.InvariantCulture);
        card.StrengthWidth = CompanyCardLayout.InnerWidth(width) * CompanyCardRules.Strength(read.Units, _tally.Baseline(read.Index));
        card.HasAmmo = read.HasAmmo;
        card.AmmoWidth = CompanyCardLayout.InnerWidth(width) * Math.Max(0f, Math.Min(1f, read.Ammo));
        card.RoleClass = read.Role;
        card.IsReinforced = _tally.Reinforced(read.Index, missionNow);
        card.IsGreyed = read.Units <= 0;

        var main = CompanyCardRules.MainTroop(read.Troops);
        if (main == null)
            return;
        var tier = CompanyCardRules.TierSprite(main.Value.Tier);
        card.TierSprite = tier;
        card.HasTier = tier.Length > 0;
        if (card.PortraitTroopId != main.Value.Id)
        {
            card.PortraitTroopId = main.Value.Id;
            _adapter.SetPortrait(card, main.Value.Id);
        }
    }

    private void SyncSelection()
    {
        foreach (var card in ViewModel.Cards)
            card.IsSelected = _adapter.IsSelected(card.Index);
    }

    private void HideVanilla(bool hide)
    {
        _vanillaHidden |= hide;
        _adapter.HideVanillaCards(hide);
    }

    /// <summary>
    /// Gives the order panel its cards back and clears what the strip left in the Seat's statics. Safe at any time, and when nothing was hidden.
    /// </summary>
    private void Release()
    {
        _shown = false;
        _clickable = false;
        _clicks.Reset();
        ViewModel.IsShown = false;
        SeatPresence.SetCardsBottomReserve(0f);
        SeatPresence.SetPointerOverCard(false);
        if (!_vanillaHidden)
            return;
        _vanillaHidden = false;
        _adapter.HideVanillaCards(false);
    }

    private void Fault(Exception ex)
    {
        if (Faulted)
            return;
        Faulted = true;
        _logger.LogError($"[SeatOfSeeing][Cards] the company cards failed and are off for this mission, the order panel's own cards restored: {ex}");
        try
        {
            Release();
            _adapter.ShowStrip(ViewModel, false, false);
        }
        catch (Exception inner)
        {
            _logger.LogError($"[SeatOfSeeing][Cards] the company cards could not be taken down: {inner.Message}");
        }
    }
}
