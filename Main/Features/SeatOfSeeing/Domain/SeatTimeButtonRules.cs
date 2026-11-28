namespace TAOM.Features.SeatOfSeeing.Domain;

/// <summary>
/// Everything the time buttons' show rule reads. <paramref name="Allowed"/> is the Seat's own word for the time keys (the Seat is on and the
/// mission policy grants time), published by the time control; <paramref name="Index"/> and <paramref name="Ceiling"/> are its level and the
/// highest level a key may reach now. <paramref name="ClockOwned"/> is true while another system (Long Defeat) owns the clock and draws its own HUD
/// at the top centre.
/// </summary>
internal readonly record struct TimeButtonFacts(bool SettingOn, bool Seated, bool Allowed, bool BattleMode, bool HideBattleUi, bool UiHidden,
    bool CursorShown, bool Paused, int Index, int Ceiling, bool ClockOwned = false);

/// <summary>The level label in plain data: "Paused", or the level's number (the text adds the "x").</summary>
internal readonly record struct TimeButtonLabel(bool Paused, string Level);

/// <summary>The pure rules of the Seat's time buttons (docs/features/seat-time-buttons.md).</summary>
internal static class SeatTimeButtonRules
{
    /// <summary>The buttons show: the setting is on, the view is in the Seat of a battle that grants time, and the battle interface is not hidden.</summary>
    internal static bool Visible(TimeButtonFacts facts) =>
        facts.SettingOn && facts.Seated && facts.Allowed && facts.BattleMode && !facts.HideBattleUi && !facts.UiHidden;

    /// <summary>The buttons take mouse buttons: they show and the Seat shows a cursor.</summary>
    internal static bool Clickable(TimeButtonFacts facts) => Visible(facts) && facts.CursorShown;

    /// <summary>Slower greys at the lowest level. It stays enabled while paused: a step while paused is legal.</summary>
    internal static bool SlowerEnabled(int index) => index > SeatTimeLadder.Lowest;

    /// <summary>Faster greys at the ceiling a key could reach, so a greyed button never calls the time keys' rule.</summary>
    internal static bool FasterEnabled(int index, int ceiling) => index < ceiling;

    internal static TimeButtonLabel Label(int index, bool paused) =>
        paused ? new TimeButtonLabel(true, "") : new TimeButtonLabel(false, SeatTimeLadder.Name(index));

    /// <summary>The strip's top margin: below the vanilla power bar (15 tall), or below the Long Defeat HUD (about 40 tall at margin 4) while it owns the clock.</summary>
    internal static float StripTop(bool clockOwned) => clockOwned ? 48f : 22f;

    /// <summary>The level label shows only while the Seat's own level is the clock: another owner's clock makes it a wrong number.</summary>
    internal static bool LevelShown(bool clockOwned) => !clockOwned;
}
