namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// The arithmetic of the team battle board (#1652 slice 3, docs/features/troop-roles.md): the numbers ratio, the share of a side
/// removed, and who is winning. Counts and shares in, a number or a verdict out; the ticker that reads them off the engine's teams
/// decides nothing. Every guard is a positive requirement, so a value that is not a number never passes as one.
/// </summary>
public static class TeamBattleMath
{
    /// <summary>The gap in removed share between the sides from which the one with the smaller share is winning.</summary>
    public const float DefaultWinningMargin = 0.1f;

    /// <summary>
    /// Enemy soldiers over own soldiers. No enemy gives zero; no own soldiers gives NaN, which no rule reads as a ratio, so the row of a
    /// team with nobody left is not used. A count that is below zero or not a finite number also gives NaN.
    /// </summary>
    public static float Ratio(float enemy, float own)
    {
        if (!IsCount(enemy) || !IsCount(own) || !(own > 0f))
            return float.NaN;
        return enemy / own;
    }

    /// <summary>A share held to 0..1; a value that is not a number is zero.</summary>
    public static float Share(float share)
    {
        if (!(share > 0f))
            return 0f;
        return share < 1f ? share : 1f;
    }

    /// <summary>
    /// True when the enemy's removed share is above this side's by at least the margin. A margin of zero or less, or a value that is not a
    /// number, is not winning: an even start must not read as a won battle.
    /// </summary>
    public static bool Winning(float ownRemoved, float enemyRemoved, float margin)
    {
        if (!(margin > 0f) || !IsFinite(ownRemoved) || !IsFinite(enemyRemoved))
            return false;
        return enemyRemoved - ownRemoved >= margin;
    }

    /// <summary>
    /// The soldiers of one team and of its enemies: every team not hostile to it counts as its own (an allied army included, itself
    /// first), every hostile team as enemy. A side's reserve, the troops the engine has not spawned yet, is added once for each side that
    /// has a team in the group, so a battle with reinforcement waves does not read as lost because the rest of an army is still to come.
    /// <paramref name="hostile"/> is a flat table of <paramref name="teamCount"/> rows and columns. A side outside 0 and 1 has no reserve.
    /// </summary>
    public static void Strengths(int team, int teamCount, int[] sideOfTeam, int[] active, bool[] hostile, int[] reserveBySide, out float own, out float enemy)
    {
        own = 0f;
        enemy = 0f;
        if (team < 0 || team >= teamCount)
            return;
        var ownSides = 0;
        var enemySides = 0;
        for (var other = 0; other < teamCount; other++)
        {
            var isEnemy = other != team && hostile[team * teamCount + other];
            if (isEnemy)
                enemy += active[other];
            else
                own += active[other];
            var side = sideOfTeam[other];
            if (side >= 0 && side < reserveBySide.Length)
            {
                var bit = 1 << side;
                if (isEnemy && (enemySides & bit) == 0)
                {
                    enemySides |= bit;
                    enemy += reserveBySide[side];
                }
                else if (!isEnemy && (ownSides & bit) == 0)
                {
                    ownSides |= bit;
                    own += reserveBySide[side];
                }
            }
        }
    }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    private static bool IsCount(float value) => IsFinite(value) && value >= 0f;
}
