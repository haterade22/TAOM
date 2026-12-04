using System.Collections.Generic;
using System.Linq;

namespace TAOM.Features.BoardIsSet.Domain;

internal enum BlowOutcome
{
    Miss,
    Parry,
    ShieldBlock,

    /// <summary>The roll reached the defence and a shield still caught the missile.</summary>
    Ward,
    Hit,
    Critical,
}

internal enum StrikeKind
{
    Attack,

    /// <summary>The answer of a squad that was attacked.</summary>
    StrikeBack,

    /// <summary>Spears that strike before a charge or a mounted attack lands.</summary>
    SetSpear,

    /// <summary>A strike at a squad that breaks away.</summary>
    Parting,

    /// <summary>A watching squad's strike at an enemy that ends a move in front of it.</summary>
    Watch,
}

/// <summary>One die: the soldier that swung, the natural roll, what it came to and the wound.</summary>
internal readonly struct DieResult
{
    public DieResult(int figure, int roll, BlowOutcome outcome, int damage, bool fells)
    {
        Figure = figure;
        Roll = roll;
        Outcome = outcome;
        Damage = damage;
        Fells = fells;
    }

    public int Figure { get; }

    public int Roll { get; }

    public BlowOutcome Outcome { get; }

    public int Damage { get; }

    /// <summary>True when this die took the last hit point of one enemy soldier or more.</summary>
    public bool Fells { get; }

    public bool Wounds => Outcome is BlowOutcome.Hit or BlowOutcome.Critical;
}

/// <summary>One strike of a squad: a die for each soldier. It holds the numbers the dice log shows and the outcomes the mission acts out.</summary>
internal sealed record StrikeRolled : BoardEvent
{
    public int AttackerId { get; init; }

    public int TargetId { get; init; }

    public StrikeKind Kind { get; init; }

    public bool Missile { get; init; }

    public bool Charged { get; init; }

    public bool Flank { get; init; }

    public int Bonus { get; init; }

    public int Defence { get; init; }

    public IReadOnlyList<DieResult> Dice { get; init; } = new DieResult[0];

    public int HpAfter { get; init; }

    public int FiguresBefore { get; init; }

    public int FiguresAfter { get; init; }

    public int Damage => Dice.Sum(d => d.Damage);

    public int Hits => Dice.Count(d => d.Wounds);
}
