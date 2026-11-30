namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// One team's row of the battle board, as a reader on any thread sees it (#1652 slice 3). <see cref="Known"/> is false for a team the
/// ticker has not published (or one whose index the board cannot hold), and then every other member is its neutral value: no ratio, no
/// flag. A rule that names a team value never holds on an unknown team.
/// </summary>
public readonly struct TeamReading
{
    public TeamReading(bool known, float ratio, float ownRemovedShare, float enemyRemovedShare, bool winning, bool leaderDead)
    {
        Known = known;
        Ratio = ratio;
        OwnRemovedShare = ownRemovedShare;
        EnemyRemovedShare = enemyRemovedShare;
        Winning = winning;
        LeaderDead = leaderDead;
    }

    public static TeamReading Unknown => new TeamReading(false, float.NaN, 0f, 0f, false, false);

    public bool Known { get; }

    /// <summary>Enemy soldiers over own; NaN when the team has no soldiers or the ratio was not read.</summary>
    public float Ratio { get; }

    /// <summary>The share, 0 to 1, of this team's side removed so far.</summary>
    public float OwnRemovedShare { get; }

    /// <summary>The share, 0 to 1, of the enemy side removed so far.</summary>
    public float EnemyRemovedShare { get; }

    public bool Winning { get; }

    public bool LeaderDead { get; }
}
