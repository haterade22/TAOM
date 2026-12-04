using System;

namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>
/// Everything that decides the dice of one strike before they fall. The attack rolls with it, the odds a player sees are counted from it and the AI
/// judges by it, so the three can never disagree.
/// </summary>
internal sealed class BlowTerms
{
    public const int DiceFaces = 20;

    public bool Missile { get; init; }

    public bool Charged { get; init; }

    public bool Flank { get; init; }

    public int Bonus { get; init; }

    public int Defence { get; init; }

    public DamageRoll Damage { get; init; }

    /// <summary>The sum of every percent on the attacker's dice.</summary>
    public int DamagePercent { get; init; }

    /// <summary>The percent the target's armour takes, after sunder and the attacker's piercing.</summary>
    public int ArmourPercent { get; init; }

    public int ResistPercent { get; init; }

    public int WardPercent { get; init; }

    /// <summary>The shield's part of the defence: a miss by no more than this is a block.</summary>
    public int ShieldDefence { get; init; }

    /// <summary>A miss by less than this is a parry; 0 when the target cannot parry.</summary>
    public int ParryMargin { get; init; }

    /// <summary>What <paramref name="rolled"/> on the damage dice takes from the target: at least one hit point.</summary>
    public int Wound(int rolled) =>
        Math.Max(1, Percent.Add(Percent.Add(Percent.Add(Math.Max(0, rolled), DamagePercent), -ArmourPercent), -ResistPercent));

    /// <summary>What a natural roll comes to, before the ward: a natural 1 always misses and a natural 20 always hits.</summary>
    public BlowOutcome Judge(int roll)
    {
        if (roll >= DiceFaces)
            return BlowOutcome.Critical;
        if (roll <= 1)
            return BlowOutcome.Miss;

        var missing = Defence - (roll + Bonus);
        if (missing <= 0)
            return BlowOutcome.Hit;
        if (missing <= ShieldDefence)
            return BlowOutcome.ShieldBlock;
        return missing < ParryMargin ? BlowOutcome.Parry : BlowOutcome.Miss;
    }
}
