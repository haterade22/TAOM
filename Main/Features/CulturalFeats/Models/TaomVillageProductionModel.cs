using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TAOM.Features.FortProduction;

namespace TAOM.Features.CulturalFeats.Models;

public class TaomVillageProductionModel : DefaultVillageProductionCalculatorModel
{
    private readonly ICulturalFeatsService _feats;
    private readonly FortProductionService _fortProduction;

    public TaomVillageProductionModel(ICulturalFeatsService feats, FortProductionService fortProduction)
    {
        _feats = feats;
        _fortProduction = fortProduction;
    }

    public override ExplainedNumber CalculateDailyProductionAmount(Village village, ItemObject item)
    {
        var result = base.CalculateDailyProductionAmount(village, item);
        _feats.ApplyVillageProductionFeats(
            CultureFeatAdapter.FromOrNull(village.Settlement?.OwnerClan?.Culture),
            VillageProductionClassifier.Classify(item),
            isGrain: item.ItemCategory == DefaultItemCategories.Grain,
            ref result);
        _fortProduction.ApplyCastleVillageBonus(BoundFortFacts.From(village), ref result);
        return result;
    }
}
