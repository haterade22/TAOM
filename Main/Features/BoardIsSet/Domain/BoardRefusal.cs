namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>Why a command was refused. <see cref="None"/> for one that was carried out.</summary>
internal enum BoardRefusal
{
    None,
    MatchOver,
    NotThisSidesTurn,
    NoSuchSquad,
    TurnIsOver,
    OutOfReach,
    NoSuchTarget,
    OutOfRange,
    NoLineOfSight,

    /// <summary>The weapon needs more action points than are left.</summary>
    NotEnoughActions,

    /// <summary>An enemy stands beside the shooters: they must fight it or leave.</summary>
    Pressed,

    /// <summary>The guard facing is outside -1 to 5.</summary>
    NoSuchFacing,

    /// <summary>No call is left, the squad already spent one, or its role order does not fit the command.</summary>
    NoCall,
}
