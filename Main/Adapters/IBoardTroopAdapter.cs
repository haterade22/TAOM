using System.Collections.Generic;
using TAOM.Features.BoardIsSet.Muster;

namespace TAOM.Adapters;

/// <summary>The troops of the running game, as the board reads them.</summary>
internal interface IBoardTroopAdapter
{
    /// <summary>The soldiers of a culture, in the order of their ids. A troop the game hides from the Custom Battle picker is left out.</summary>
    IReadOnlyList<TroopFacts> SoldiersOf(string cultureId);
}
