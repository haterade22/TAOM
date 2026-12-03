using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace TAOM.Features.GarrisonStrength;

public sealed class GarrisonModelBoundary
{
    private readonly GarrisonStrengthService _service;
    private readonly GarrisonRankReader _ranks;

    public GarrisonModelBoundary(GarrisonStrengthService service, GarrisonRankReader ranks)
    {
        _service = service;
        _ranks = ranks;
    }

    public void ApplyLimit(Settlement? fort, ref ExplainedNumber limit)
    {
        if (fort != null)
            _service.ApplyLimit(_ranks.Of(fort), ref limit);
    }

    public ExplainedNumber ApplyWage(MobileParty? party, ExplainedNumber wage)
    {
        if (party != null && party.IsGarrison)
            _service.ApplyWage(ref wage);
        return wage;
    }

    public int TakeWish(int wish) => _service.TakeWish(wish);

    public void ApplyLevy(Settlement? fort, ref ExplainedNumber change)
    {
        if (LevyIsOpen(fort))
            _service.AddLevy(fort!.IsTown, ref change);
    }

    public bool LevyIsOpen(Settlement? fort)
    {
        var town = fort?.Town;
        if (town == null || !town.GarrisonAutoRecruitmentIsEnabled)
            return false;
        var garrison = town.GarrisonParty;
        int men = garrison?.Party.NumberOfAllMembers ?? 0;
        float limit = garrison == null
            ? Campaign.Current.Models.PartySizeLimitModel.CalculateGarrisonPartySizeLimit(fort!).ResultNumber
            : garrison.Party.PartySizeLimit;
        return _service.BelowLevyShare(men, limit) && GarrisonStrengthService.HasFoodSurplus(town.FoodChange);
    }
}
