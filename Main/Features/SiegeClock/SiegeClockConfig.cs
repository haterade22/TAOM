namespace TAOM.Features.SiegeClock;

public class SiegeClockConfig
{
    public bool StarveClock { get; set; }
    public float TownSiegeRation { get; set; } = 1f;
    public int TownFoodStockBonus { get; set; }
    public float BesiegerSiegeForage { get; set; }
    public float StormCaution { get; set; } = 1f;
    public int StormCautionDaysCastle { get; set; } = 21;
    public int StormCautionDaysTown { get; set; } = 42;
    public int StormEarliestDayCastle { get; set; }
    public float AiWallHitFactor { get; set; } = 1f;
}
