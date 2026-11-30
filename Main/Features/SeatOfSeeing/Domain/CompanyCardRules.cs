using System;
using System.Collections.Generic;
using System.Linq;

namespace TAOM.Features.SeatOfSeeing.Domain;

/// <summary>The pure rules of the Company Cards strip (docs/features/seat-company-cards.md).</summary>
internal static class CompanyCardRules
{
    /// <summary>A team has eight companies (<c>Team.FormationsIncludingEmpty</c>).</summary>
    internal const int MaxCards = 8;

    private const int HighestTierIcon = 7;

    /// <summary>The share of the company's strength that is left, 0 to 1. With no baseline a company with soldiers counts as whole.</summary>
    internal static float Strength(int alive, int baseline)
    {
        if (baseline <= 0)
            return alive > 0 ? 1f : 0f;
        return Math.Max(0f, Math.Min(1f, (float)alive / baseline));
    }

    /// <summary>
    /// The cards to show, in the order of the number keys: a company with soldiers the order controller lets the player select, and an emptied
    /// company that once had soldiers (<paramref name="hadSoldiers"/>), kept greyed until the battle ends. At most <see cref="MaxCards"/>.
    /// </summary>
    internal static IReadOnlyList<CompanyRead> Cards(IReadOnlyList<CompanyRead> reads, Func<int, bool> hadSoldiers) =>
        reads.Where(read => read.Units > 0 ? read.Selectable : hadSoldiers(read.Index))
            .OrderBy(read => read.Index)
            .Take(MaxCards)
            .ToList();

    /// <summary>The kind with most soldiers; a tie goes to the higher tier, then to the lower id. Null for an empty list.</summary>
    internal static TroopCount? MainTroop(IReadOnlyList<TroopCount> troops)
    {
        TroopCount? best = null;
        foreach (var troop in troops)
        {
            if (best == null || troop.Count > best.Value.Count
                || (troop.Count == best.Value.Count && (troop.Tier > best.Value.Tier
                    || (troop.Tier == best.Value.Tier && string.CompareOrdinal(troop.Id, best.Value.Id) < 0))))
                best = troop;
        }

        return best;
    }

    /// <summary>The vanilla tier icon of a tier (1 to 7; higher gives 7), or an empty name for no tier, which hides the icon.</summary>
    internal static string TierSprite(int tier) =>
        tier <= 0 ? "" : "General\\TroopTierIcons\\icon_tier_" + Math.Min(tier, HighestTierIcon).ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The strip shows: the setting is on, the view is in the Seat of a battle the player owns, and the player has not hidden the battle interface.</summary>
    internal static bool Visible(CardFacts facts) =>
        facts.SettingOn && facts.Seated && !facts.FordsOfWar && !facts.NetworkSession && !facts.Deployment && facts.OrderUiPresent
        && !facts.HideBattleUi;

    /// <summary>The strip takes mouse buttons: it shows, the Seat shows a cursor, and the hide-interface key is not in force.</summary>
    internal static bool Clickable(CardFacts facts) => Visible(facts) && facts.CursorShown && !facts.UiHidden;

    /// <summary>
    /// The strip claims the click: the pointer is over a card, and either no button is down or the press began on the strip. A drag from the
    /// field that crosses the strip keeps the click shield, which would otherwise yield to the strip in mid-drag.
    /// </summary>
    internal static bool Claims(bool overCard, bool buttonDown, bool pressBeganOnStrip, bool fieldPressReleased) =>
        overCard && !fieldPressReleased && (!buttonDown || pressBeganOnStrip);

    /// <summary>
    /// The frame a press that began in the field ends: the button was down last frame, is up now, and the press did not begin on the strip. The
    /// strip leaves that frame to the shield, which needs the release to finish a box or a line drag.
    /// </summary>
    internal static bool FieldPressReleased(bool buttonWasDown, bool buttonDown, bool pressBeganOnStrip) => buttonWasDown && !buttonDown && !pressBeganOnStrip;

    /// <summary>The count the order panel shows for a company: the hero is not counted in his own company (OrderTroopItemVM.FormationOnOnUnitCountChanged).</summary>
    internal static int PanelCount(int countOfUnits, bool playerTroopInFormation) => Math.Max(0, countOfUnits - (playerTroopInFormation ? 1 : 0));
}
