using TaleWorlds.CampaignSystem.Settlements;
using TAOM.Features.ArmyTargeting.Ladder;

namespace TAOM.Features.GarrisonStrength;

public sealed class GarrisonRankReader
{
    private readonly TargetLadderService _ladder;

    public GarrisonRankReader(TargetLadderService ladder) => _ladder = ladder;

    public FortTier Of(Settlement fort) => _ladder.TierOf(fort.StringId, fort.MapFaction?.StringId);
}
