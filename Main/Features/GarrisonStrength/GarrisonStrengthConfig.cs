namespace TAOM.Features.GarrisonStrength;

public class GarrisonStrengthConfig
{
    public bool Enabled { get; set; }
    public float LimitBonusStandard { get; set; } = 0.3f;
    public float LimitBonusKey { get; set; } = 0.5f;
    public float LimitBonusCrown { get; set; } = 0.85f;
    public float WageRelief { get; set; } = 0.45f;
    public int DailyRecruitsCastle { get; set; } = 1;
    public int DailyRecruitsTown { get; set; } = 2;
    public float RecruitUpToShareOfLimit { get; set; } = 0.6f;
    public float WeightExponent { get; set; } = 0.5f;
    public float WeightKey { get; set; } = 1.25f;
    public float WeightCrown { get; set; } = 1.6f;
}
