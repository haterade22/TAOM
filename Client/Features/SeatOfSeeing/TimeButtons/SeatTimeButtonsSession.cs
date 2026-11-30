using System;
using TAOM.Adapters;
using TAOM.Client.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.SeatOfSeeing;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Client.Features.SeatOfSeeing.TimeButtons;

/// <summary>
/// The Seat's time buttons for one mission (docs/features/seat-time-buttons.md), over an adapter so a test drives it. While the view is in the Seat
/// of a battle three buttons and a level label show at the top of the screen. A click does what the matching time key does: it puts the key in the
/// Seat's mailbox, and the screen tick presses it through <c>SeatSession.PressTime</c>, so every rule of the keys stays the one rule. Any fault
/// takes the buttons down for the mission; the keys keep working.
/// </summary>
internal sealed class SeatTimeButtonsSession
{
    private readonly ISeatTimeButtonsAdapter _adapter;
    private readonly ISeatSettingsProvider _settings;
    private readonly IModLogger _logger;
    private readonly IOutcomeLog _outcomes;
    private bool _shown;
    private bool _clickable;
    private bool _showFailed;
    private bool _finished;
    private bool _slowerEnabled;
    private bool _fasterEnabled;
    private int _labelIndex = -1;
    private bool _labelPaused;

    internal SeatTimeButtonsSession(ISeatTimeButtonsAdapter adapter, ISeatSettingsProvider settings, IModLogger logger, IOutcomeLog outcomes)
    {
        _adapter = adapter;
        _settings = settings;
        _logger = logger;
        _outcomes = outcomes;
        ViewModel = new SeatTimeButtonsVM(() => Click(SeatTimeKey.Slow), () => Click(SeatTimeKey.Stay), () => Click(SeatTimeKey.Quicken));
    }

    internal SeatTimeButtonsVM ViewModel { get; }

    internal bool Faulted { get; private set; }

    /// <summary>Once per real frame, from the screen tick.</summary>
    internal void Tick()
    {
        if (Faulted || _finished)
            return;
        try
        {
            var facts = _adapter.ReadFacts(_settings.TimeButtons);
            var visible = SeatTimeButtonRules.Visible(facts);
            Place(visible, SeatTimeButtonRules.Clickable(facts));
            if (_shown)
                Fill(facts);
        }
        catch (Exception ex)
        {
            Fault(ex);
        }
    }

    /// <summary>The mission screen is going away. Safe to call twice, and from both teardown paths.</summary>
    internal void Finish()
    {
        if (_finished)
            return;
        _finished = true;
        Release();
        try
        {
            _adapter.Show(ViewModel, false, false);
            _adapter.Drop();
        }
        catch (Exception ex)
        {
            _logger.LogError($"[SeatOfSeeing][TimeButtons] the time buttons could not let go of the engine: {ex.Message}");
        }

        ViewModel.OnFinalize();
    }

    /// <summary>A click. A greyed button, a hidden strip and a faulted session pass nothing on.</summary>
    private void Click(SeatTimeKey key)
    {
        if (Faulted || _finished || !_shown)
            return;
        if ((key == SeatTimeKey.Slow && !_slowerEnabled) || (key == SeatTimeKey.Quicken && !_fasterEnabled))
            return;
        SeatPresence.RequestTime(key);
        _outcomes.Pass(SeatChecks.TimeButtonsId, "click:" + key, "event=click key=" + key);
    }

    private void Place(bool visible, bool clickable)
    {
        if (_showFailed)
            return;
        if (visible == _shown && clickable == _clickable)
            return;

        var rose = visible && !_shown;
        if (!visible)
        {
            _adapter.Show(ViewModel, false, false);
            Release();
            return;
        }

        ViewModel.IsShown = true;
        if (rose)
        {
            var hints = _adapter.ReadHints();
            ViewModel.SetHints(hints.Slower, hints.Pause, hints.Faster);
            _labelIndex = -1;
        }

        if (!_adapter.Show(ViewModel, true, clickable))
        {
            _showFailed = true;
            Release();
            return;
        }

        _shown = true;
        _clickable = clickable;
        if (rose)
            _outcomes.Pass(SeatChecks.TimeButtonsId, "shown", "event=shown");
    }

    private void Fill(TimeButtonFacts facts)
    {
        _slowerEnabled = SeatTimeButtonRules.SlowerEnabled(facts.Index);
        _fasterEnabled = SeatTimeButtonRules.FasterEnabled(facts.Index, facts.Ceiling);
        ViewModel.StripTop = SeatTimeButtonRules.StripTop(facts.ClockOwned);
        ViewModel.LevelShown = SeatTimeButtonRules.LevelShown(facts.ClockOwned);
        ViewModel.SlowerEnabled = _slowerEnabled;
        ViewModel.FasterEnabled = _fasterEnabled;
        ViewModel.PauseGlyph = facts.Paused ? SeatTimeButtonsVM.PauseGlyphPaused : SeatTimeButtonsVM.PauseGlyphRunning;
        if (facts.Index == _labelIndex && facts.Paused == _labelPaused)
            return;
        _labelIndex = facts.Index;
        _labelPaused = facts.Paused;
        ViewModel.LevelText = _adapter.LabelText(SeatTimeButtonRules.Label(facts.Index, facts.Paused));
    }

    private void Release()
    {
        _shown = false;
        _clickable = false;
        ViewModel.IsShown = false;
        SeatPresence.SetPointerOverTimeButtons(false);
    }

    private void Fault(Exception ex)
    {
        if (Faulted)
            return;
        Faulted = true;
        _logger.LogError($"[SeatOfSeeing][TimeButtons] the time buttons failed and are off for this mission, the time keys still work: {ex}");
        try
        {
            Release();
            _adapter.Show(ViewModel, false, false);
        }
        catch (Exception inner)
        {
            _logger.LogError($"[SeatOfSeeing][TimeButtons] the time buttons could not be taken down: {inner.Message}");
        }
    }
}
