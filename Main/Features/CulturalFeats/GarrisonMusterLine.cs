using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;
using TAOM.Features.GarrisonStrength;

namespace TAOM.Features.CulturalFeats;

public sealed class GarrisonMusterLine
{
    private static readonly TextObject MusterText = new("{=taom_feat_garr_mu}Ready Muster");
    private readonly ICulturalFeatsService _feats;
    private readonly GarrisonModelBoundary _levy;

    public GarrisonMusterLine(ICulturalFeatsService feats, GarrisonModelBoundary levy)
    {
        _feats = feats;
        _levy = levy;
    }

    public void Apply(Settlement? fort, ref ExplainedNumber change)
    {
        float recruits = _feats.GarrisonMusterBonus(CultureFeatAdapter.FromOwnerOrNull(fort));
        if (recruits > 0f && _levy.LevyIsOpen(fort))
            change.Add(recruits, MusterText);
    }
}
