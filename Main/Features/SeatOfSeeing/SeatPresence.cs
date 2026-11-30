using System.Threading;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Features.SeatOfSeeing;

/// <summary>
/// What the Seat's patches read: whether the player's view is in the Seat, and whether it shows a cursor. Leaving or faulting clears
/// both through <see cref="Set"/>, so a patch is a no-op in the next mission.
/// </summary>
internal static class SeatPresence
{
    private static volatile bool _seated;
    private static volatile bool _cursorShown;
    private static volatile bool _focusSet;
    private static volatile bool _heroFightsOn;
    private static volatile bool _holdsBoundary;
    private static volatile bool _commandMouse;
    private static int _transferTo = -1;
    private static volatile float _cardsBottomReserve;
    private static volatile bool _pointerOverCard;
    private static int _timeKey = -1;
    private static volatile int _timeIndex = SeatTimeLadder.Normal;
    private static volatile int _timeCeiling = SeatTimeLadder.Normal;
    private static volatile bool _timeAllowed;
    private static volatile bool _pointerOverTimeButtons;
    private static volatile bool _pointerOverPanel;
    private static readonly object LookAtLock = new();
    private static bool _lookAtPending;
    private static float _lookAtX;
    private static float _lookAtY;

    internal static bool IsSeated => _seated;

    /// <summary>The hero is on the AI (build-spec 8.1); leaving does not clear it, because the hero stays on the AI until the mission tick hands him back.</summary>
    internal static bool HeroFightsOn => _heroFightsOn;

    internal static void SetHeroFightsOn(bool fighting) => _heroFightsOn = fighting;

    /// <summary>The morale models' refusal (build-spec 8.1, Begin step 5): the hero on the AI never panics.</summary>
    internal static bool RefusesPanic(bool agentIsMainAgent) => _heroFightsOn && agentIsMainAgent;

    /// <summary>The order panel's test (build-spec 8.2): the engine's answer, or yes for the main agent while the hero fights on.</summary>
    internal static bool CountsAsPlayerControlled(bool engineAnswer, bool agentIsMainAgent) => engineAnswer || (_heroFightsOn && agentIsMainAgent);

    /// <summary>The boundary patch's question (build-spec 8.2): the main agent is held inside the line while the view is in the Seat, where the policy allows the hand-off.</summary>
    internal static bool HoldsBoundaryCountdown(bool agentIsMainAgent) => _holdsBoundary && agentIsMainAgent;

    /// <summary>The Seat shows a cursor for the order panel: the formation focus patch aims at it.</summary>
    internal static bool CursorShown => _cursorShown;

    /// <summary>
    /// The command mouse is live (<see cref="Domain.SeatCommandRule.IsLive"/>): Marshal's Word arms its held keys and outlines as it does for an open
    /// order panel.
    /// </summary>
    internal static bool CommandMouse => _commandMouse;

    internal static void SetCommandMouse(bool live)
    {
        _commandMouse = live;
        if (!live)
            Interlocked.Exchange(ref _transferTo, -1);
    }

    /// <summary>The Ctrl and number prefix stores the company (0 to 7) to move the selected companies into.</summary>
    internal static void RequestTransfer(int formationIndex) => Interlocked.Exchange(ref _transferTo, formationIndex);

    /// <summary>The stored transfer target, once; -1 when none was asked for.</summary>
    internal static int TakeTransfer() => Interlocked.Exchange(ref _transferTo, -1);

    /// <summary>The height of bottom space the company cards strip takes now, unscaled; 0 while it does not show. Marshal's Word keeps its column above it.</summary>
    internal static float CardsBottomReserve => _cardsBottomReserve;

    internal static void SetCardsBottomReserve(float reserve) =>
        _cardsBottomReserve = !float.IsNaN(reserve) && !float.IsInfinity(reserve) && reserve > 0f ? reserve : 0f;

    /// <summary>The pointer is over a company card: the Seat's edge scroll stands still.</summary>
    internal static bool PointerOverCard => _pointerOverCard;

    internal static void SetPointerOverCard(bool over) => _pointerOverCard = over;

    /// <summary>A click on a time button stores its key for the screen tick, as the time keys do. One is kept: a second click before the tick replaces the first. Ignored while the view is not in the Seat.</summary>
    internal static void RequestTime(SeatTimeKey key)
    {
        if (_seated)
            Interlocked.Exchange(ref _timeKey, (int)key);
    }

    /// <summary>The stored time key, once; false when none was asked for.</summary>
    internal static bool TakeTime(out SeatTimeKey key)
    {
        var taken = Interlocked.Exchange(ref _timeKey, -1);
        key = taken < 0 ? SeatTimeKey.Stay : (SeatTimeKey)taken;
        return taken >= 0;
    }

    /// <summary>The time level (an index into the ladder), the highest level a key may reach, and whether the Seat grants the time keys: what the time buttons draw from.</summary>
    internal static int TimeIndex => _timeIndex;

    internal static int TimeCeiling => _timeCeiling;

    internal static bool TimeAllowed => _timeAllowed;

    /// <summary>Stores the time control's state for the time buttons. Ignored while the view is not in the Seat, so a late write never outlives <see cref="Set"/>.</summary>
    internal static void PublishTime(int index, int ceiling, bool allowed)
    {
        if (!_seated)
            return;
        _timeIndex = index;
        _timeCeiling = ceiling;
        _timeAllowed = allowed;
    }

    /// <summary>The pointer is over a time button: the Seat's edge scroll stands still.</summary>
    internal static bool PointerOverTimeButtons => _pointerOverTimeButtons;

    internal static void SetPointerOverTimeButtons(bool over) => _pointerOverTimeButtons = over;

    internal static bool PointerOverPanel => _pointerOverPanel;

    internal static void SetPointerOverPanel(bool over) => _pointerOverPanel = over;

    /// <summary>A double click on a company card stores the ground point to fly the view to. Ignored while the view is not in the Seat.</summary>
    internal static void RequestLookAt(float x, float y)
    {
        if (!_seated)
            return;
        lock (LookAtLock)
        {
            _lookAtX = x;
            _lookAtY = y;
            _lookAtPending = true;
        }
    }

    /// <summary>The stored look-at point, once; false when none was asked for.</summary>
    internal static bool TakeLookAt(out float x, out float y)
    {
        lock (LookAtLock)
        {
            x = _lookAtX;
            y = _lookAtY;
            var pending = _lookAtPending;
            _lookAtPending = false;
            return pending;
        }
    }

    /// <summary>Sets the seated flag and the boundary hold, which only the entry's fight-on permission raises; leaving also clears the cursor and the focus mark.</summary>
    internal static void Set(bool seated, bool holdsBoundary = false)
    {
        _seated = seated;
        _holdsBoundary = seated && holdsBoundary;
        if (!seated)
        {
            _cursorShown = false;
            _focusSet = false;
            _commandMouse = false;
            Interlocked.Exchange(ref _transferTo, -1);
            _cardsBottomReserve = 0f;
            _pointerOverCard = false;
            Interlocked.Exchange(ref _timeKey, -1);
            _timeIndex = SeatTimeLadder.Normal;
            _timeCeiling = SeatTimeLadder.Normal;
            _timeAllowed = false;
            _pointerOverTimeButtons = false;
            _pointerOverPanel = false;
            TakeLookAt(out _, out _);
        }
    }

    internal static void SetCursor(bool shown)
    {
        _cursorShown = shown;
        if (!shown)
            _focusSet = false;
    }

    /// <summary>The focus patch has put the pointer in the handler's field since the cursor was shown.</summary>
    internal static void MarkFocusSet() => _focusSet = true;

    /// <summary>True once after each <see cref="MarkFocusSet"/>.</summary>
    internal static bool TakeFocusSet()
    {
        if (!_focusSet)
            return false;
        _focusSet = false;
        return true;
    }
}
