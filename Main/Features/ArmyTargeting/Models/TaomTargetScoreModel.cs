using TAOM.Features.ArmyTargeting.Ladder;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace TAOM.Features.ArmyTargeting.Models;

public class TaomTargetScoreModel : DefaultTargetScoreCalculatingModel
{
    private readonly ITargetScorer _scorer;
    private readonly VanillaTargetScore _vanilla;

    public TaomTargetScoreModel(ITargetScorer scorer)
    {
        _scorer = scorer;
        _vanilla = base.GetTargetScoreForFaction;
    }

    public override float GetTargetScoreForFaction(
        Settlement targetSettlement, Army.ArmyTypes missionType, MobileParty mobileParty, float ourStrength) =>
        _scorer.Score(_vanilla, targetSettlement, missionType, mobileParty, ourStrength);
}
