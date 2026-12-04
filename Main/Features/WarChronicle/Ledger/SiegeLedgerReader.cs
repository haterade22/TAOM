using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;
using TAOM.Adapters;
using TAOM.Features.FiefGranting;

namespace TAOM.Features.WarChronicle.Ledger;

/// <summary>
/// Reads a siege and its map events into <see cref="SiegeLedgerFacts"/> at the entry point, so no service names an engine
/// type (ADR-007). The kind of a battle and the besiegers' side come from the component, never from
/// <c>MapEvent.EventType</c>: the engine rewrites that type while the battle runs (an assault reads <c>SiegeOutside</c> once
/// a relief party joins, a relief battle reads <c>SallyOut</c> once the garrison joins). A siege that ends with parties in
/// its camp raises the end event twice (<c>SiegeEvent.FinalizeSiegeEvent</c>, and again when the last party leaves), so only
/// the call with an empty camp is read. A storm is read from <c>MapEventStarted</c>: <c>MapEvent.Initialize</c> sets the
/// component before it raises that event, and the siege event is still on the settlement.
/// </summary>
internal static class SiegeLedgerReader
{
    internal static SiegeLedgerFacts? ReadStarted(SiegeEvent? siege)
    {
        var facts = ReadFort(siege);
        if (facts == null || siege == null)
            return null;

        facts.CampStrength = CampStrength(siege);
        facts.DefenderStrength = DefenderStrength(siege.BesiegedSettlement);
        facts.Defenders = facts.GarrisonMen.GetValueOrDefault() + MilitiaMen(siege.BesiegedSettlement);
        facts.GarrisonCap = siege.BesiegedSettlement?.Town?.GarrisonParty?.Party?.PartySizeLimit;
        return facts;
    }

    internal static SiegeLedgerFacts? ReadStorm(MapEvent? mapEvent)
    {
        if (!(mapEvent?.Component is SiegeAssaultEventComponent))
            return null;

        var siege = mapEvent.MapEventSettlement?.SiegeEvent;
        var facts = ReadFort(siege);
        if (facts == null || siege == null)
            return null;

        facts.LengthDays = siege.SiegeStartTime.ElapsedDaysUntilNow;
        facts.CampStrength = CampStrength(siege);
        facts.DefenderStrength = DefenderStrength(siege.BesiegedSettlement);
        facts.ReliefStrength = ReliefStrength(siege);
        return facts;
    }

    internal static SiegeLedgerFacts? ReadEnded(SiegeEvent? siege)
    {
        if (siege == null || !CampIsEmpty(siege))
            return null;

        var facts = ReadFort(siege);
        if (facts == null)
            return null;

        facts.LengthDays = siege.SiegeStartTime.ElapsedDaysUntilNow;
        facts.DaysStarving = siege.BesiegedSettlement?.Party?.DaysStarving;
        return facts;
    }

    internal static SiegeLedgerFacts? ReadBattle(MapEvent? mapEvent)
    {
        if (mapEvent == null)
            return null;

        var kind = KindOf(mapEvent.Component);
        var captor = FiefSiegeCaptureRules.SideThatCapturesOnVictory(mapEvent);
        if (kind == SiegeBattleKind.Other && captor == BattleSideEnum.None)
            return null;

        var facts = ReadFort(mapEvent.MapEventSettlement?.SiegeEvent) ?? new SiegeLedgerFacts();
        facts.Battle = kind;
        facts.BesiegerWon = BesiegerWon(mapEvent.WinningSide, kind);
        facts.CapturesFort = captor != BattleSideEnum.None && mapEvent.WinningSide == captor;
        if (facts.FortId == null)
            facts.FortId = mapEvent.MapEventSettlement?.StringId;
        return facts;
    }

    internal static bool CampIsEmpty(SiegeEvent siege) =>
        siege.BesiegerCamp == null || !siege.BesiegerCamp.GetInvolvedPartiesForEventType().Any();

    private static SiegeBattleKind KindOf(MapEventComponent? component)
    {
        switch (component)
        {
            case SiegeAssaultEventComponent _: return SiegeBattleKind.Assault;
            case SiegeSallyOutEventComponent _: return SiegeBattleKind.Sally;
            case SiegeOutsideEventComponent _: return SiegeBattleKind.Relief;
            default: return SiegeBattleKind.Other;
        }
    }

    private static bool? BesiegerWon(BattleSideEnum winner, SiegeBattleKind kind)
    {
        if (winner == BattleSideEnum.None)
            return null;
        return winner == (kind == SiegeBattleKind.Assault ? BattleSideEnum.Attacker : BattleSideEnum.Defender);
    }

    private static SiegeLedgerFacts? ReadFort(SiegeEvent? siege)
    {
        var settlement = siege?.BesiegedSettlement;
        if (siege == null || settlement == null)
            return null;

        var kind = settlement.IsCastle ? SiegeFortKind.Castle : settlement.IsTown ? SiegeFortKind.Town : SiegeFortKind.Unknown;
        if (kind == SiegeFortKind.Unknown)
            return null;

        return new SiegeLedgerFacts
        {
            FortId = settlement.StringId,
            Kind = kind,
            Besieger = siege.BesiegerCamp?.MapFaction?.StringId,
            Holder = settlement.MapFaction?.StringId,
            GarrisonMen = settlement.Town?.GarrisonParty?.Party?.NumberOfAllMembers,
            Food = settlement.Town?.FoodStocks,
            WallsLeft = WallsLeft(settlement.SettlementWallSectionHitPointsRatioList),
        };
    }

    internal static float? WallsLeft(IReadOnlyList<float>? sections) =>
        sections == null || sections.Count == 0 ? null : sections.Average();

    private static float? CampStrength(SiegeEvent siege)
    {
        var parties = siege.BesiegerCamp?.GetInvolvedPartiesForEventType();
        if (parties == null)
            return null;

        var total = 0f;
        foreach (var party in parties)
            total += party?.EstimatedStrength ?? 0f;
        return total;
    }

    private static float? DefenderStrength(Settlement? settlement)
    {
        var parties = settlement?.GetInvolvedPartiesForEventType();
        if (parties == null)
            return null;

        var total = 0f;
        foreach (var party in parties)
        {
            var mobile = party?.MobileParty;
            if (party != null && party.IsMobile && mobile != null && mobile.CurrentSettlement == settlement
                && (mobile.Aggressiveness > 0.01f || mobile.IsMilitia || mobile.IsGarrison))
                total += party.EstimatedStrength;
        }
        return total;
    }

    private static float? ReliefStrength(SiegeEvent siege)
    {
        var fort = siege.BesiegedSettlement;
        var besieger = siege.BesiegerCamp?.LeaderParty;
        var warParties = fort?.MapFaction?.WarPartyComponents;
        if (besieger == null || warParties == null)
            return null;

        var radius = Campaign.Current.Models.MobilePartyAIModel.SettlementDefendingNearbyPartyCheckRadius;
        var total = 0f;
        foreach (var component in warParties)
        {
            var party = component.MobileParty;
            if (party != null && party.IsActive && party.AttachedTo == null && party.CurrentSettlement == null
                && party.DefaultBehavior == AiBehavior.DefendSettlement && party.TargetSettlement == fort
                && party.Position.Distance(besieger.Position) <= radius)
                total += party.Army?.LeaderParty == party ? party.Army.EstimatedStrength : party.Party.EstimatedStrength;
        }
        return total;
    }

    private static int MilitiaMen(Settlement? settlement)
    {
        var militia = settlement?.MilitiaPartyComponent?.MobileParty;
        return militia != null && militia.IsActive ? militia.Party.NumberOfAllMembers : 0;
    }
}
