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
        var config = _configProvider.GetConfig();
        if (!config.Enabled
            || !fort.IsCastle
            || fort.UnderSiege
            || fort.GarrisonMen < config.CastleMinGarrisonMen)
            return;

        result.AddFactor(config.CastleVillageBonus);
    }
}
