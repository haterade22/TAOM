using System.Collections.Generic;

namespace TAOM.Features.SeatOfSeeing.Domain;

/// <summary>The selection key held during a click on a card. Ctrl wins when both keys are down.</summary>
internal enum CardKeys
{
    None,
    Shift,
    Ctrl,
}

/// <summary>
/// What a click on a card does. A plain click selects the company; a double click on the same card within <see cref="DoubleSeconds"/> flies the
/// view there (the UI toolkit has no double click, so the rule tells it on real time). Ctrl+click adds or removes that one card and makes it the
/// anchor. Shift+click selects every card from the anchor (the last plain or Ctrl click) to the clicked card, inclusive, in strip order, and
/// keeps the anchor; with no anchor on the strip it acts as a plain click. Shift and Ctrl clicks never pair into a double click.
/// </summary>
internal sealed class CompanyCardClickRule
{
    internal const float DoubleSeconds = 0.35f;

    private int _lastIndex = -1;
    private float _lastAt;
    private int _anchor = -1;

    internal CardClick Step(int index, float nowReal, CardKeys keys, bool alreadySelected, int selectedCount, bool panelOpen, IReadOnlyList<int> strip)
    {
        if (keys == CardKeys.Shift)
        {
            var range = Range(strip, _anchor, index);
            if (range != null)
            {
                _lastIndex = -1;
                return new CardClick(SeatSelectAction.ReplaceWith, Fly: false, range);
            }

            keys = CardKeys.None;
        }

        var since = nowReal - _lastAt;
        if (keys == CardKeys.None && index == _lastIndex && since >= 0f && since <= DoubleSeconds)
        {
            _lastIndex = -1;
            return new CardClick(SeatSelectAction.None, Fly: true);
        }

        _anchor = index;
        if (keys == CardKeys.Ctrl)
        {
            _lastIndex = -1;
        }
        else
        {
            _lastIndex = index;
            _lastAt = nowReal;
        }

        return new CardClick(SeatSelectRule.Decide(keys == CardKeys.Ctrl, true, alreadySelected, selectedCount, panelOpen), Fly: false);
    }

    internal void Reset()
    {
        _lastIndex = -1;
        _anchor = -1;
    }

    /// <summary>The strip's indices from the anchor to the clicked card, inclusive and in strip order; null when either is not on the strip.</summary>
    private static List<int>? Range(IReadOnlyList<int> strip, int anchor, int index)
    {
        var from = -1;
        var to = -1;
        for (var i = 0; i < strip.Count; i++)
        {
            if (strip[i] == anchor)
                from = i;
            if (strip[i] == index)
                to = i;
        }

        if (from < 0 || to < 0)
            return null;
        var first = from < to ? from : to;
        var last = from < to ? to : from;
        var range = new List<int>(last - first + 1);
        for (var i = first; i <= last; i++)
            range.Add(strip[i]);
        return range;
    }
}
