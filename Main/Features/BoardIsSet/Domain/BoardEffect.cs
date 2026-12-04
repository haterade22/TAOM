namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>What a hit can leave on a piece (docs/features/role-effects.md), in board terms. The stacks add up, so "2" is two a round.</summary>
internal enum BoardEffect
{
    /// <summary>Hit points at the end of each round.</summary>
    Bleed,

    /// <summary>Hit points at the end of each round, never the last.</summary>
    Poison,

    /// <summary>Points off the armour.</summary>
    Sunder,

    /// <summary>Nerve at the end of each round; from missiles.</summary>
    Suppress,

    /// <summary>Nerve at the end of each round; from orc races in melee.</summary>
    Demoralize,

    /// <summary>Tiles off the move of a mounted piece or a beast.</summary>
    Slow,
}
