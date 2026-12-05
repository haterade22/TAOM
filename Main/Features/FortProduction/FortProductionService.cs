using TaleWorlds.CampaignSystem;

namespace TAOM.Features.FortProduction;

public sealed class FortProductionService
{
    private readonly IFortProductionConfigProvider _configProvider;

    public FortProductionService(IFortProductionConfigProvider configProvider)
    {
        _configProvider = configProvider;
    }

    public void ApplyCastleVillageBonus(BoundFortFacts fort, ref ExplainedNumber result)
    {
        var factor = CastleBonusFactor(fort);
        if (factor > 0f)
            result.AddFactor(factor);
    }

    /// <summary>The factor the castle village bonus adds for a village bound to this fort, or 0 when it does not apply.</summary>
    public float CastleBonusFactor(BoundFortFacts fort)
    {
        var config = _configProvider.GetConfig();
        return !config.Enabled || !fort.IsCastle || fort.UnderSiege || fort.GarrisonMen < config.CastleMinGarrisonMen
            ? 0f
            : config.CastleVillageBonus;
    }
}
