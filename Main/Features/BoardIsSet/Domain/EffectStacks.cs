using System;

namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>
/// The effects on one piece. The rule is the one of the real-time battle (<c>EffectStackTable</c>): a hit adds its step up to its own cap and
/// refreshes the time, a hit with a lower cap never takes anything away, and the whole effect ends when its time runs out.
/// </summary>
internal sealed class EffectStacks
{
    private static readonly int Kinds = Enum.GetValues(typeof(BoardEffect)).Length;

    private readonly int[] _value = new int[Kinds];
    private readonly int[] _rounds = new int[Kinds];

    public int this[BoardEffect effect] => _value[(int)effect];

    public int RoundsLeft(BoardEffect effect) => _rounds[(int)effect];

    /// <summary>One hit. Returns how much of the effect the piece has afterwards.</summary>
    public int Add(EffectRule rule)
    {
        var i = (int)rule.Effect;
        _value[i] = Math.Max(_value[i], Math.Min(_value[i] + rule.Step, rule.Cap));
        _rounds[i] = Math.Max(_rounds[i], rule.Rounds);
        return _value[i];
    }

    public void EndRound()
    {
        for (var i = 0; i < Kinds; i++)
            if (_rounds[i] > 0 && --_rounds[i] == 0)
                _value[i] = 0;
    }

    public EffectStacks Clone()
    {
        var copy = new EffectStacks();
        Array.Copy(_value, copy._value, Kinds);
        Array.Copy(_rounds, copy._rounds, Kinds);
        return copy;
    }
}
