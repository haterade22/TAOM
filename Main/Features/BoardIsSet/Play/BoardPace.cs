using System;

namespace TAOM.Features.BoardIsSet.Play;

/// <summary>How fast the mission's clock runs: what the player chose, twice that at least while the enemy moves, and four times while he holds the key.</summary>
internal static class BoardPace
{
    private const int EnemyTurn = 2;
    private const int Held = 4;

    public static int Of(int chosen, bool enemysTurn, bool held) => Math.Max(chosen, held ? Held : enemysTurn ? EnemyTurn : 1);
}
