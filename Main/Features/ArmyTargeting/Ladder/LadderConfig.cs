namespace TAOM.Features.ArmyTargeting.Ladder;

public sealed class LadderConfig
{
    public bool Enabled { get; set; }

    public float OverallScale { get; set; } = 0.25f;

    public float ProductionExponent { get; set; } = 0.3f;

    public float ExposureWeight { get; set; } = 2.0f;

    public float ExposureRangeInTownGaps { get; set; } = 3.0f;

    public float CrownMultiplier { get; set; } = 8.0f;

    public float KeyMultiplier { get; set; } = 2.5f;

    public float AttackTown { get; set; } = 4.5f;

    public float AttackCastle { get; set; } = 1.5f;

    public float StarveTown { get; set; } = 2.25f;

    public float WeakCampFactor { get; set; } = 2.0f;

    public float HomeSiegeWeakScale { get; set; } = 0.35f;

    public float HomeSiegeWeakFullDays { get; set; } = 2.5f;

    public float HomeSiegeWeakFadeDays { get; set; } = 5.0f;

    public float RetakeTown { get; set; } = 2.5f;

    public float RetakeCastle { get; set; } = 2.25f;

    public float DefendTown { get; set; } = 3.5f;

    public float DefendCastle { get; set; } = 2.5f;

    public float VillageDefence { get; set; } = 0.5f;

    public float CoveredReliefMultiplier { get; set; } = 0.04f;

    public float AttackOdds { get; set; } = 1.5f;

    public float RetakeOdds { get; set; } = 1.2f;

    public float StarveTownOdds { get; set; } = 1.0f;

    public float ReliefMinOdds { get; set; } = 0.5f;

    public float CastleReliefMinOdds { get; set; } = 1.0f;

    public float CoverOdds { get; set; } = 1.25f;

    public float CastleJoinOdds { get; set; } = 2.0f;

    public float DefenderOddsCap { get; set; } = 1.1f;
}
