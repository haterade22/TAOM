namespace TAOM.Features.ArmyTargeting.Ladder;

public readonly struct LadderFacts
{
    public LadderFacts()
    {
        BaseScore = 0f;
        Move = default;
        IsCastle = false;
        FortId = null;
        ViewerId = null;
        IsLastFort = false;
        Geography = 1f;
        ExposureInTownGaps = float.NaN;
        IsRunningSiege = false;
        IsAggressionAttempt = false;
        IsStarveAttempt = false;
        IsCovered = false;
    }

    public float BaseScore { get; init; }

    public LadderMove Move { get; init; }

    public bool IsCastle { get; init; }

    public string? FortId { get; init; }

    /// <summary>The realm whose loss the fort is: its holder in an attack and a defence, the attacker in a retake.</summary>
    public string? ViewerId { get; init; }

    public bool IsLastFort { get; init; }

    public float Geography { get; init; }

    public float ExposureInTownGaps { get; init; }

    public bool IsRunningSiege { get; init; }

    public bool IsAggressionAttempt { get; init; }

    public bool IsStarveAttempt { get; init; }

    public bool IsCovered { get; init; }
}
