using System;
using System.Collections.Generic;
using TAOM.Adapters;
using TAOM.Core.Logging;

namespace TAOM.Features.CharacterAlert;

/// <summary>
/// Keeps the Character map badge on while perks stay open (#1685). Vanilla clears the badge when the character
/// screen opens and raises it again only on the next skill gain or level-up, so perks left open went unflagged.
/// This runs once per screen close and counts only open perks: attribute, focus and career points can be
/// unspendable, and the badge tooltip names perks only (docs/features/character-alert.md).
/// </summary>
public sealed class CharacterAlertService
{
    internal const string RaisedCheckId = "taom.character-alert.raised";

    private readonly ICharacterAlertAdapter _adapter;
    private readonly IOutcomeLog _outcomes;

    public CharacterAlertService(ICharacterAlertAdapter adapter, IOutcomeLog outcomes)
    {
        _adapter = adapter;
        _outcomes = outcomes;
    }

    /// <summary>Counts the open perks and raises the badge when any are open; returns the count raised, or 0 when none are open or the write failed.</summary>
    /// <param name="mainHeroId">The main hero, always counted.</param>
    /// <param name="listedHeroIds">The other heroes the screen listed: counted only while the player picks their perks.</param>
    public int RefreshAfterClose(string? mainHeroId, IEnumerable<string?>? listedHeroIds)
    {
        var total = 0;
        if (!string.IsNullOrEmpty(mainHeroId))
            total += _adapter.OpenPerkCount(mainHeroId!);

        if (!_adapter.AutoAllocatesClanPerks && listedHeroIds != null)
        {
            foreach (var heroId in listedHeroIds)
            {
                if (string.IsNullOrEmpty(heroId) || string.Equals(heroId, mainHeroId, StringComparison.Ordinal))
                    continue;
                total += _adapter.OpenPerkCount(heroId!);
            }
        }

        if (total == 0)
            return 0;

        var detail = "open_perks=" + total.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (!_adapter.RaiseCharacterNotification(total))
        {
            _outcomes.Fail(RaisedCheckId, "", "reason=tracker-not-written " + detail);
            return 0;
        }

        _outcomes.Pass(RaisedCheckId, "", detail);
        return total;
    }
}
