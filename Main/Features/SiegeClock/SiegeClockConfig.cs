namespace TAOM.Features.SiegeClock;

public class SiegeClockConfig
{
    public bool StarveClock { get; set; }
    public float TownSiegeRation { get; set; } = 1f;
    public int TownFoodStockBonus { get; set; }
    public float BesiegerSiegeForage { get; set; }
}
