using System.Collections.Generic;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Features.BoardIsSet;

/// <summary>The squads a kingdom can field (<see cref="BoardRosterService"/>), as the opening of a match asks for them.</summary>
internal interface IBoardRosters
{
    /// <summary>The squads of these troops, in their order; one the kingdom does not field is left out.</summary>
    IReadOnlyList<PieceStats> Named(string cultureId, string troopIds);

    /// <summary>The army of a side that does not pick its own.</summary>
    IReadOnlyList<PieceStats> Draft(string cultureId, BoardDice dice);
}
