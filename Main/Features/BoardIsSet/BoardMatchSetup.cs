using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Features.BoardIsSet;

/// <summary>
/// What the player chose before the match. The player is West. <see cref="WestAi"/> lets the computer play both sides, for a run nobody watches, and <see cref="WestTroops"/> and <see cref="EastTroops"/> name the squads, comma separated.
/// <see cref="Look"/> is a watched run's look at a field: the armies stand and nobody begins.
/// </summary>
internal sealed record BoardMatchSetup(string Scene, string WestCulture, string EastCulture, BoardAiLevel Level, uint Seed, bool WestAi = false, string WestTroops = "", string EastTroops = "", bool Look = false);
