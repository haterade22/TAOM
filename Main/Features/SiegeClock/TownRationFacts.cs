using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Buildings;
using TAOM.Features.CulturalFeats;

namespace TAOM.Features.SiegeClock;

public readonly struct TownRationFacts
{
    public TownRationFacts(bool applies, float prosperity, int prosperityDivisor, float populationFactor, float consumptionFactor,
        bool castle = false, float homelandCut = 0f)
    {
        Applies = applies;
        Prosperity = prosperity;
        ProsperityDivisor = prosperityDivisor;
        PopulationFactor = populationFactor;
        ConsumptionFactor = consumptionFactor;
        Castle = castle;
        HomelandCut = homelandCut;
    }

    public bool Applies { get; }
    public float Prosperity { get; }
    public int ProsperityDivisor { get; }
    public float PopulationFactor { get; }
    public float ConsumptionFactor { get; }
    public bool Castle { get; }
    public float HomelandCut { get; }

    public static TownRationFacts From(Town? town, int prosperityDivisor, HomelandStronghold stronghold)
    {
        if (town == null || !town.IsUnderSiege)
            return default;
        float cut = stronghold.BonusOf(town.Settlement);
        if (town.IsCastle && !(cut > 0f))
            return default;
        var population = new ExplainedNumber(0f);
        PerkHelper.AddPerkBonusForTown(DefaultPerks.Steward.MasterOfWarcraft, town, false, ref population);
        var consumption = new ExplainedNumber(0f);
        PerkHelper.AddPerkBonusForTown(DefaultPerks.Medicine.TriageTent, town, false, ref consumption);
        town.AddEffectOfBuildings(BuildingEffectEnum.FoodConsumption, ref consumption);
        return new TownRationFacts(true, town.Prosperity, prosperityDivisor, 1f + population.SumOfFactors, 1f + consumption.SumOfFactors,
            town.IsCastle, cut);
    }
}
