using System.Collections.Generic;
using TAOM.Client.Features.SeatOfSeeing.CompanyCards;
using TAOM.Features.BattleHud.UI;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Client.Adapters;

/// <summary>The size of the screen the strip lays out in: the page width in real pixels and the interface scale.</summary>
internal readonly record struct CardsPage(float WidthPixels, float Scale);

/// <summary>
/// Every engine read and write of the Company Cards strip (docs/features/seat-company-cards.md), as plain data out and the strip's own view
/// model in. Main thread only.
/// </summary>
internal interface ICompanyCardsAdapter
{
    /// <summary>The engine's side of the show rule; the setting is the session's to read.</summary>
    CardFacts ReadFacts(bool settingOn);

    CardsPage ReadPage();

    /// <summary>The mission's clock, which the "+" timer runs on.</summary>
    float MissionSeconds();

    /// <summary>The real clock, which the poll and the double click run on.</summary>
    float RealSeconds();

    /// <summary>
    /// Every company of the player's team (eight, empty ones too) with what the strip needs. <paramref name="detail"/> adds the morale, the
    /// ammunition and the troop kinds, which only a shown strip uses; the count and the soldiers who joined or moved are always read.
    /// </summary>
    IReadOnlyList<CompanyRead> ReadCompanies(bool detail);

    bool IsSelected(int index);

    int SelectedCount { get; }

    bool PanelOpen();

    /// <summary>The selection key held now: Ctrl (either) wins over Shift (either).</summary>
    CardKeys KeysDown();

    /// <summary>Writes the order controller's selection, as a click on a soldier does.</summary>
    void Select(int index, SeatSelectAction action);

    void SelectRange(IReadOnlyList<int> indices);

    /// <summary>The ground point under the company, for the view to fly to; false when it has no soldiers.</summary>
    bool TryCentre(int index, out float x, out float y);

    /// <summary>Gives the card a portrait of a troop kind, which the adapter owns until <see cref="Drop"/>; the card keeps none when the kind is unknown.</summary>
    void SetPortrait(CompanyCardVM card, string troopId);

    /// <summary>The role picture and the marks of the company (#1722), the same object for the whole mission.</summary>
    CompanyMarksVM MarksOf(int index);

    /// <summary>Puts the strip on the screen or takes it off. <paramref name="clickable"/> gives the layer the mouse buttons.</summary>
    bool ShowStrip(CompanyCardsVM vm, bool shown, bool clickable);

    /// <summary>Hides the order panel's own company cards, or gives them back.</summary>
    void HideVanillaCards(bool hide);

    /// <summary>Lets go of every engine object the adapter holds: the portraits, and the vanilla cards when they are still hidden.</summary>
    void Drop();
}
