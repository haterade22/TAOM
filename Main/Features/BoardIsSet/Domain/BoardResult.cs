namespace TAOM.Features.BoardIsSet.Domain;

internal enum BoardEndReason
{
    /// <summary>One side, or both in one stroke, has no squad on the board.</summary>
    NoSquadsLeft,

    /// <summary>A side had so little left that it gave up the field.</summary>
    ArmyBroken,
    PointsReached,
    RoundLimit,
}

/// <summary>How a match ended. The winner is null for a draw.</summary>
internal sealed record BoardResult(BoardSide? Winner, BoardEndReason Reason);
