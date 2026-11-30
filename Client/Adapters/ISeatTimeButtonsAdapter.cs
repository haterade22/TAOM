using TAOM.Client.Features.SeatOfSeeing.TimeButtons;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Client.Adapters;

/// <summary>The three hint texts of the time buttons, with the keys the player bound already in them.</summary>
internal readonly record struct TimeButtonHints(string Slower, string Pause, string Faster);

/// <summary>
/// Every engine read and write of the Seat's time buttons (docs/features/seat-time-buttons.md), as plain data out and the buttons' own view model
/// in. Main thread only.
/// </summary>
internal interface ISeatTimeButtonsAdapter
{
    /// <summary>The engine's side of the show rule and the Seat's published time state; the setting is the session's to read.</summary>
    TimeButtonFacts ReadFacts(bool settingOn);

    /// <summary>The label as player text: "Paused", or the level with an "x".</summary>
    string LabelText(TimeButtonLabel label);

    /// <summary>The hints, naming the keys as they are bound now.</summary>
    TimeButtonHints ReadHints();

    /// <summary>Puts the buttons on the screen or takes them off. <paramref name="clickable"/> gives the layer the mouse buttons.</summary>
    void Show(SeatTimeButtonsVM vm, bool shown, bool clickable);

    /// <summary>Lets go of the layer's press state at teardown.</summary>
    void Drop();
}
