using System.Collections.Generic;

namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>What one kind of ground does for one squad: the steps to enter it and points on the d20 while the squad stands on it. One point is five in a hundred.</summary>
internal sealed record GroundEffect
{
    public static readonly GroundEffect None = new();

    /// <summary>The rows of a squad to which all ground is the same, one for each <see cref="HexKind"/> in its order.</summary>
    public static readonly IReadOnlyList<GroundEffect> Common = new[] { None, None, None, None, None, None, None };

    public int Steps { get; init; } = 1;

    public int MeleeAttack { get; init; }

    public int MissileAttack { get; init; }

    public int MeleeDefence { get; init; }

    public int MissileDefence { get; init; }

    /// <summary>The squad's charge is lost when it stands here or strikes at an enemy that does.</summary>
    public bool StopsCharge { get; init; }

    /// <summary>The squad is at home here: one point more from the role data of its kingdom, and none of the ground's harm but the steps.</summary>
    public bool Home { get; init; }

    /// <summary>The sum of the points a squad has from it, with the attack it uses most.</summary>
    public int WorthTo(PieceStats stats) => MeleeDefence + MissileDefence + (stats.Missile != null ? MissileAttack : MeleeAttack);
}
