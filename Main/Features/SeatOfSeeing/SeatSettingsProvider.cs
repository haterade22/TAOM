using TAOM.Core.Validation;

namespace TAOM.Features.SeatOfSeeing;

/// <summary>
/// <see cref="ISeatSettingsProvider"/> over the MCM <c>TaomSettings</c> singleton, never keeping a null, with the defaults here so the
/// fallback and the MCM property cannot drift.
/// </summary>
internal sealed class SeatSettingsProvider : ISeatSettingsProvider
{
    internal const bool DefaultEnabled = true;

    /// <summary>Off by default: a player who never asks sees vanilla behaviour (build-spec section 1).</summary>
    internal const bool DefaultBeginBattlesInSeat = false;

    /// <summary>On, because the pointer is the point of stage S2; it only acts while the order panel is open in the Seat.</summary>
    internal const bool DefaultCursorWithPanel = true;

    /// <summary>Off by default: a player who never asks sees vanilla behaviour.</summary>
    internal const bool DefaultKeepPanelOpen = false;

    /// <summary>Off until a run in the game proves the hand-off (build-spec section 8): a player who never asks sees vanilla behaviour.</summary>
    internal const bool DefaultHeroFightsOn = false;

    /// <summary>On: it acts only after the hero has fallen, in a battle, and only on the key.</summary>
    internal const bool DefaultTakeSoldierAfterFall = true;

    /// <summary>Off by default: a player who never asks sees vanilla behaviour (build-spec section 1).</summary>
    internal const bool DefaultRiseWithPanel = false;

    /// <summary>On: it acts only with the cursor shown, which is with the order panel open, or all the time while the command mouse is on (turn this off for a windowed game).</summary>
    internal const bool DefaultEdgeScroll = true;

    /// <summary>On: it acts only in the Seat, and the setting off gives back the vanilla mouse exactly.</summary>
    internal const bool DefaultCommandMouse = true;

    /// <summary>On: it shows only in the Seat of a battle, and the setting off gives back the vanilla side cards exactly.</summary>
    internal const bool DefaultCompanyCards = true;

    /// <summary>On: they show only in the Seat of a battle, and the setting off gives today's screen exactly.</summary>
    internal const bool DefaultTimeButtons = true;

    internal const float DefaultPanSpeed = 1f;
    internal const float MinPanSpeed = 0.25f;
    internal const float MaxPanSpeed = 4f;

    private TaomSettings? _settings;

    private TaomSettings? Settings => _settings ??= TaomSettings.Instance;

    public SeatSettingsProvider() { }

    internal SeatSettingsProvider(TaomSettings settings) => _settings = settings;

    public bool Enabled => Settings?.SeatEnabled ?? DefaultEnabled;

    public bool BeginBattlesInSeat => Settings?.BeginBattlesInSeat ?? DefaultBeginBattlesInSeat;

    public bool CursorWithPanel => Settings?.SeatCursorWithPanel ?? DefaultCursorWithPanel;

    public bool KeepPanelOpen => Settings?.SeatKeepPanelOpen ?? DefaultKeepPanelOpen;

    public bool HeroFightsOn => Settings?.SeatHeroFightsOn ?? DefaultHeroFightsOn;

    public bool TakeSoldierAfterFall => Settings?.SeatTakeSoldierAfterFall ?? DefaultTakeSoldierAfterFall;

    public bool RiseWithPanel => Settings?.SeatRiseWithPanel ?? DefaultRiseWithPanel;

    public bool EdgeScroll => Settings?.SeatEdgeScroll ?? DefaultEdgeScroll;

    public bool CommandMouse => Settings?.SeatCommandMouse ?? DefaultCommandMouse;

    public bool CompanyCards => Settings?.SeatCompanyCards ?? DefaultCompanyCards;

    public bool TimeButtons => Settings?.SeatTimeButtons ?? DefaultTimeButtons;

    public float PanSpeed => Settings is { } settings && FiniteFloatValidator.IsFiniteInRange(settings.SeatPanSpeed, MinPanSpeed, MaxPanSpeed)
        ? settings.SeatPanSpeed
        : DefaultPanSpeed;
}
