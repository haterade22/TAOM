namespace TAOM.Features.SeatOfSeeing.Domain;

/// <summary>
/// Single click against double click on a card. The UI toolkit has no double click, so the rule tells it on real time: a second plain click on
/// the same card within <see cref="DoubleSeconds"/> flies the view there. A modifier click (Ctrl or Shift) never pairs.
/// </summary>
internal sealed class CompanyCardClickRule
{
    internal const float DoubleSeconds = 0.35f;

    private int _lastIndex = -1;
    private float _lastAt;

    internal CardClick Step(int index, float nowReal, bool modifier, bool alreadySelected, int selectedCount, bool panelOpen)
    {
        var since = nowReal - _lastAt;
        if (!modifier && index == _lastIndex && since >= 0f && since <= DoubleSeconds)
        {
            Reset();
            return new CardClick(SeatSelectAction.None, Fly: true);
        }

        if (modifier)
        {
            Reset();
        }
        else
        {
            _lastIndex = index;
            _lastAt = nowReal;
        }

        return new CardClick(SeatSelectRule.Decide(modifier, true, alreadySelected, selectedCount, panelOpen), Fly: false);
    }

    internal void Reset() => _lastIndex = -1;
}
