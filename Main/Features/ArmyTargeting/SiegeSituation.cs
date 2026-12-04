using System.Collections.Generic;
using Helpers;
using TAOM.Core.Logging;
using TAOM.Core.Validation;
using TAOM.Features.CoopInterop;
using TAOM.Features.SiegeClock;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;

namespace TAOM.Features.ArmyTargeting;

public interface ISiegeSituation
{
    bool NeedsReliefArmy(Kingdom kingdom);

    float NearestHomeSiegeDays(MobileParty party);

    bool IsUnderHostileSiege(Settlement? fort, IFaction? defender);

    bool IsOwnAiSiegeOfOthers(Settlement fort, MobileParty party);

    bool IsAiLedSiege(Settlement fort);

    float NearestReliefThreatInTownGaps(Settlement target, MobileParty attacker, float attackerStrength);

    float BesiegerStrength(Settlement fort);

    float GarrisonStrength(Settlement fort);

    float DefenceEstimate(Settlement fort, float garrisonStrength);

    float ReliefOnTheWay(Settlement fort, MobileParty party);

    float TravelDays(MobileParty party, Settlement fort);

    void RestoreLastAttacker(Settlement? fort);
}

public class SiegeSituation : ISiegeSituation
{
    internal const string LastAttackerRestoredId = "taom.army-targeting.last-attacker";
    private static readonly OutcomeCounter LastAttackerRestored = Outcomes.Counter(LastAttackerRestoredId);

    private readonly IArmyTargetingService _service;
    private readonly IArmyTargetingSettingsProvider _settings;
    private readonly IPlayerControlQuery _players;

    public SiegeSituation(IArmyTargetingService service, IArmyTargetingSettingsProvider settings, IPlayerControlQuery players)
    {
        _service = service;
        _settings = settings;
        _players = players;
    }

    protected virtual List<SiegeEvent>? ActiveSieges => Campaign.Current?.SiegeEventManager?.SiegeEvents;

    public bool NeedsReliefArmy(Kingdom kingdom) =>
        _settings.EnableArmyStrategicIntelligence && HasHomeSiege(kingdom) && !HasGatheringDefenders(kingdom);

    public float NearestHomeSiegeDays(MobileParty party)
    {
        var sieges = ActiveSieges;
        if (sieges == null || party?.MapFaction is not Kingdom kingdom)
            return float.PositiveInfinity;

        float nearest = float.PositiveInfinity;
        for (int i = 0; i < sieges.Count; i++)
        {
            var fort = sieges[i]?.BesiegedSettlement;
            if (!IsHomeSiege(fort, kingdom))
                continue;

            float days = TravelDays(party, fort!);
            if (days >= 0f && days < nearest)
                nearest = days;
        }

        return nearest;
    }

    public bool IsUnderHostileSiege(Settlement? fort, IFaction? defender)
    {
        var siege = fort?.SiegeEvent;
        if (siege == null || defender == null || !fort!.IsFortification || siege.ReadyToBeRemoved)
            return false;
        var besieger = siege.BesiegerCamp?.MapFaction;
        return besieger != null && besieger.IsAtWarWith(defender);
    }

    public bool IsOwnAiSiegeOfOthers(Settlement fort, MobileParty party)
    {
        var siege = fort.SiegeEvent;
        if (siege == null || party.SiegeEvent == siege)
            return false;

        var camp = siege.BesiegerCamp;
        var faction = party.MapFaction;
        return camp != null && faction != null && camp.MapFaction == faction && AiBesieger.Is(camp.LeaderParty, _players);
    }

    public bool IsAiLedSiege(Settlement fort)
    {
        var camp = fort?.SiegeEvent?.BesiegerCamp;
        return camp != null && AiBesieger.Is(camp.LeaderParty, _players);
    }

    public float NearestReliefThreatInTownGaps(Settlement target, MobileParty attacker, float attackerStrength)
    {
        float nearest = float.PositiveInfinity;
        var armies = (target.MapFaction as Kingdom)?.Armies;
        for (int i = 0; i < (armies?.Count ?? 0); i++)
        {
            var army = armies![i];
            if (army == null || army == attacker.Army || !CanRelieve(army, target)
                || !_service.IsQualifyingReliefThreat(StrengthOf(army), attackerStrength))
                continue;

            float gaps = GapsBetween(army.LeaderParty, target);
            if (gaps >= 0f && gaps < nearest)
                nearest = gaps;
        }

        return nearest;
    }

    public float BesiegerStrength(Settlement fort)
    {
        var camp = fort.SiegeEvent?.BesiegerCamp;
        if (camp == null)
            return 0f;

        float strength = 0f;
        int index = -1;
        for (var party = camp.GetNextInvolvedPartyForEventType(ref index); party != null;
             party = camp.GetNextInvolvedPartyForEventType(ref index))
            strength += StrengthOf(party);

        return strength;
    }

    public float GarrisonStrength(Settlement fort)
    {
        float strength = 0f;
        int index = -1;
        for (var party = fort.GetNextInvolvedPartyForEventType(ref index); party != null;
             party = fort.GetNextInvolvedPartyForEventType(ref index))
            strength += StrengthOf(party);

        return strength;
    }

    public float DefenceEstimate(Settlement fort, float garrisonStrength)
    {
        float walls = 1f + 0.33f * WallLevel(fort);
        float food = FoodStocks(fort);
        if (FiniteFloatValidator.IsFinite(food) && food < 100f)
            walls -= 0.5f * (walls - 1f) * (100f - food) / 100f;
        return garrisonStrength * walls;
    }

    public float ReliefOnTheWay(Settlement fort, MobileParty party)
    {
        float total = 0f;
        var armies = (party.MapFaction as Kingdom)?.Armies;
        for (int i = 0; i < (armies?.Count ?? 0); i++)
        {
            var army = armies![i];
            if (army == null || army == party.Army || army.AiBehaviorObject != fort || army.IsDispersing
                || army.LeaderParty?.DefaultBehavior != AiBehavior.DefendSettlement)
                continue;

            total += StrengthOf(army);
        }

        return total;
    }

    public void RestoreLastAttacker(Settlement? fort)
    {
        if (!_settings.EnableArmyStrategicIntelligence || !IsUnderHostileSiege(fort, fort?.MapFaction))
            return;
        var besieger = fort!.SiegeEvent.BesiegerCamp.LeaderParty;
        if (besieger == null || !besieger.IsActive || fort.LastAttackerParty == besieger)
            return;

        SetLastAttacker(fort, besieger);
        LastAttackerRestored.Pass();
    }

    protected virtual void SetLastAttacker(Settlement fort, MobileParty besieger) => fort.LastAttackerParty = besieger;

    protected virtual bool IsGathering(Army army) => army.IsWaitingForArmyMembers();

    protected virtual float StrengthOf(Army army) => army.EstimatedStrength;

    protected virtual float StrengthOf(PartyBase party) => party.EstimatedStrength;

    protected virtual int WallLevel(Settlement fort) => fort.Town?.GetWallLevel() ?? 0;

    protected virtual float FoodStocks(Settlement fort) => fort.Town?.FoodStocks ?? 100f;

    public virtual float TravelDays(MobileParty party, Settlement fort) =>
        LandDistance(party, fort) / (Campaign.Current.EstimatedAverageLordPartySpeed * CampaignTime.HoursInDay);

    protected virtual float GapsBetween(MobileParty leader, Settlement target) =>
        LandDistance(leader, target)
        / Campaign.Current.GetAverageDistanceBetweenClosestTwoTownsWithNavigationType(MobileParty.NavigationType.All);

    private static float LandDistance(MobileParty party, Settlement fort) =>
        DistanceHelper.FindClosestDistanceFromMobilePartyToSettlement(party, fort, MobileParty.NavigationType.Default);

    private bool HasHomeSiege(Kingdom kingdom)
    {
        var sieges = ActiveSieges;
        for (int i = 0; i < (sieges?.Count ?? 0); i++)
        {
            if (IsHomeSiege(sieges![i]?.BesiegedSettlement, kingdom))
                return true;
        }

        return false;
    }

    private bool IsHomeSiege(Settlement? fort, Kingdom kingdom) =>
        fort != null && fort.MapFaction == kingdom && IsUnderHostileSiege(fort, kingdom);

    private bool HasGatheringDefenders(Kingdom kingdom)
    {
        var armies = kingdom.Armies;
        for (int i = 0; i < (armies?.Count ?? 0); i++)
        {
            var army = armies![i];
            if (army != null && army.ArmyType == Army.ArmyTypes.Defender && !army.IsDispersing
                && army.LeaderParty != null && !army.LeaderParty.IsMainParty && IsGathering(army))
                return true;
        }

        return false;
    }

    private static bool CanRelieve(Army army, Settlement target)
    {
        var leader = army.LeaderParty;
        return leader?.Party != null && leader.IsActive && !army.IsDispersing
            && leader.SiegeEvent == null && leader.CurrentSettlement != target
            && !(leader.IsMainParty && leader.ShouldBeIgnored);
    }
}
