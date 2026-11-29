using System.Collections.Generic;

namespace TAOM.Features.SeatOfSeeing.Domain;

/// <summary>A kind of soldier in a company: his troop id, how many there are and his tier.</summary>
internal readonly record struct TroopCount(string Id, int Count, int Tier);

/// <summary>
/// One company as the adapter read it, in plain data. <paramref name="Joined"/> counts soldiers new to the player's side since the last read
/// (reinforcements); <paramref name="Moved"/> is the net count moved in from or out to another company since then (a transfer order).
/// </summary>
internal sealed record CompanyRead(int Index, int Units, bool Selectable, int Role, float Morale, bool HasAmmo, float Ammo,
    IReadOnlyList<TroopCount> Troops, int Joined, int Moved);

/// <summary>Everything the strip's show rule reads from the engine.</summary>
internal readonly record struct CardFacts(bool SettingOn, bool Seated, bool FordsOfWar, bool NetworkSession, bool Deployment, bool OrderUiPresent,
    bool HideBattleUi, bool CursorShown, bool UiHidden);

/// <summary>
/// What a click on a card does: a change of the selection, or a fly of the view to the company. <paramref name="Range"/> lists the cards a
/// Shift click selects (replacing the selection), in strip order; it is null for every other click.
/// </summary>
internal readonly record struct CardClick(SeatSelectAction Action, bool Fly, IReadOnlyList<int>? Range = null);
