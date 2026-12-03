using TaleWorlds.CampaignSystem.Party;
using TAOM.Features.CoopInterop;

namespace TAOM.Features.SiegeClock;

public static class AiBesieger
{
    public static bool Is(MobileParty? party, IPlayerControlQuery players) =>
        party?.BesiegerCamp != null && party.IsLordParty && party.LeaderHero != null
        && players.OfParty(party) == PlayerControl.NotPlayer
        && players.OfClan(party.ActualClan) == PlayerControl.NotPlayer;
}
