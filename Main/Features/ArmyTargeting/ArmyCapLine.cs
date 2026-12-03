using System;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace TAOM.Features.ArmyTargeting;

public sealed class ArmyCapLine
{
    private static readonly Func<MobileParty, float> SiegeStrength =
        party => party.Party.GetCustomStrength(BattleSideEnum.Attacker, MapEvent.PowerCalculationContext.Siege);

    private readonly float _share;

    public ArmyCapLine(IArmyTargetingConfigProvider provider) => _share = provider.GetConfig().ArmyShareOfWarParties;

    public bool Trim(bool canCreateArmy, MobileParty? leader, MBList<MobileParty>? members)
    {
        if (!canCreateArmy || leader == null || members == null)
            return canCreateArmy;

        int excess = ArmySizeCap.Excess(_share, leader.MapFaction?.WarPartyComponents?.Count ?? 0, members.Count);
        if (excess > 0)
            members.RemoveRange(0, ArmySizeCap.RemoveCount(excess, leader, members, SiegeStrength));
        return canCreateArmy;
    }
}
