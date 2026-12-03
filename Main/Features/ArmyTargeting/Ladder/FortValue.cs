namespace TAOM.Features.ArmyTargeting.Ladder;

public sealed class FortValue
{
    public static readonly FortValue Unknown = new FortValue(null, FortTier.Standard, 1f);

    public FortValue(string? home, FortTier tier, float production)
    {
        Home = home;
        Tier = tier;
        Production = production;
    }

    public string? Home { get; }

    public FortTier Tier { get; }

    public float Production { get; }
}
