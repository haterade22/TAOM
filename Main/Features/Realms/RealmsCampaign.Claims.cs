using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.Core;
using TAOM.Adapters;
using TAOM.Features.Realms.Domain.Config;
using TAOM.Features.Realms.Domain.Services;
using TAOM.Features.Realms.Hooks;

namespace TAOM.Features.Realms;

/// <summary>
/// Buying and pressing claims. The player pays a bought claim in their people's special resource and a usurpation in
/// influence. AI clan leaders do the same in gold and influence, each clan on its own weekday; nothing here runs per tick or per frame.
/// </summary>
public sealed partial class RealmsCampaign
{
    private readonly ClaimWorld _claimWorld = new();

    private bool _claimDayRecorded;

    private FiefNeighbors Neighbors => _claimWorld.Neighbors(Config.Claims.Neighbors);

    public ClaimQuote QuoteBuyClaim(Hero hero, string titleId) =>
        _service.QuoteClaim(ClaimWorld.BuyerOf(hero), titleId, _claimWorld, Neighbors, Config.Claims);

    public ClaimQuote QuoteUsurp(Hero hero, string titleId) =>
        _service.QuoteUsurp(hero.StringId, hero.Clan?.StringId, titleId, _claimWorld, Config.Claims);

    /// <summary>The player may be known by this title: they hold it by right and none of their titles outranks it.</summary>
    public bool CanPlayerChoosePrimary(string titleId) =>
        Hero.MainHero?.StringId is { } heroId && !IsDisabled && _service.IsInitialized && _service.CanChoosePrimary(heroId, titleId);

    /// <summary>The player is known by this title now, chosen or by default (<see cref="TitleNames.KnownBy"/>).</summary>
    public bool IsPlayerKnownBy(string titleId) => Hero.MainHero is { } hero && TitleNames.KnownBy(hero, this)?.Id == titleId;

    /// <summary>
    /// The player is known by this title from now on: their style and party name follow it, and so do their realm's name
    /// and banner where it lends one. Laws keep following their highest title. False when it is not allowed.
    /// </summary>
    public bool PlayerChoosePrimary(string titleId)
    {
        var hero = Hero.MainHero;
        if (hero == null || !MayWrite() || !_service.ChoosePrimary(hero.StringId, titleId))
            return false;
        PartyNames.Refresh();
        UpdateKingdomNames();
        return true;
    }

    /// <summary>The player buys a claim, paying in their special resource. False when it is not allowed or not affordable.</summary>
    public bool PlayerBuyClaim(string titleId)
    {
        var hero = Hero.MainHero;
        if (hero == null || !MayWrite())
            return false;
        var quote = QuoteBuyClaim(hero, titleId);
        if (!quote.Allowed || !SpecialResources.TrySpend(hero, quote.Cost))
            return false;
        var events = _service.BuyClaim(ClaimWorld.BuyerOf(hero), titleId, CampaignTime.Now.ToDays, _claimWorld, Neighbors, Config.Claims);
        HolderResents(hero, events, Config.Claims.BuyRelation);
        Report(events);
        return events.Count > 0;
    }

    /// <summary>The player presses a claim, paying influence. False when it is not allowed or not affordable.</summary>
    public bool PlayerUsurp(string titleId)
    {
        var hero = Hero.MainHero;
        var clan = hero?.Clan;
        if (hero == null || clan == null || !MayWrite())
            return false;
        var quote = QuoteUsurp(hero, titleId);
        if (!quote.Allowed || clan.Influence < quote.Cost)
            return false;
        ChangeClanInfluenceAction.Apply(clan, -quote.Cost);
        var events = _service.Usurp(hero.StringId, clan.StringId, titleId, _claimWorld, Config.Claims);
        HolderResents(hero, events.Take(1).ToList(), Config.Claims.UsurpRelation);
        Report(events);
        return events.Count > 0;
    }

    /// <summary>
    /// The AI clans whose weekday it is ask for claims, once a week each, on the weekday their id hashes to
    /// (<see cref="ClaimSchedule"/>; the first week passes without claims): one seventh of the clans in a frame instead
    /// of all of them (#1715). Each day records one outcome line with the clans asked, the time and the events; a day with
    /// no clan to ask writes nothing. The events are reported once the day's clans have been asked.
    /// </summary>
    private void DailyAiClaims()
    {
        var config = Config.Claims;
        if (!config.AiEnabled || !_settings.AiClaims
            || !KingdomWarSnapshotAdapter.TryFloorElapsedDays(
                TaleWorlds.CampaignSystem.Campaign.Current?.Models?.CampaignTimeModel?.CampaignStartTime.ElapsedDaysUntilNow, out var day))
            return;

        var clock = System.Diagnostics.Stopwatch.StartNew();
        var cheapestUsurp = RealmsService.CheapestUsurpCost(config);
        var events = ClaimSchedule.Run(_claimWorld, Clan.All.ToList(), day, CampaignTime.DaysInWeek, clan => clan?.StringId,
            IsAiClaimant, clan => AiClaimsOf(clan, config, cheapestUsurp), out var asked);
        if (asked == 0)
            return;

        Report(events, everyParty: false);
        ClaimSchedule.RecordDay(_outcomes, day, asked, clock.ElapsedMilliseconds, events.Count, firstOfSession: !_claimDayRecorded);
        _claimDayRecorded = true;
    }

    /// <summary>A clan the AI claims are for: not a player's (<see cref="IsAPlayersClan"/>), not bandits, a living AI leader, and a town or castle.</summary>
    private bool IsAiClaimant(Clan clan)
    {
        var leader = clan?.Leader;
        return clan != null && !clan.IsEliminated && !clan.IsBanditFaction && !IsAPlayersClan(clan)
            && leader != null && leader.IsAlive && !IsAPlayersHero(leader) && clan.Settlements.Any(s => s.IsTown || s.IsCastle);
    }

    /// <summary>
    /// One clan's turn: its leader restores or forms the vacant titles they can (influence), presses the claims they can
    /// afford (influence) and, with <c>ai_chance</c>, buys one claim on a bordering title (gold). Forming a title weighs every
    /// vacant duchy and realm against the clan's side, so a clan that could not pay even the cheapest formation or
    /// usurpation is not quoted at all: it would stop at the first offer.
    /// </summary>
    private List<TitleEvent> AiClaimsOf(Clan clan, ClaimsConfig config, int? cheapestUsurp)
    {
        var events = new List<TitleEvent>();
        var leader = clan.Leader;
        var cheapestForm = _service.CheapestFormCost(leader.StringId, config);
        var formOffers = cheapestForm != null && clan.Influence >= cheapestForm.Value * config.AiReserve
            ? _service.FormOffers(leader.StringId, _claimWorld, config)
            : Array.Empty<(string, int, bool)>();
        foreach (var (titleId, cost, restore) in formOffers)
        {
            if (clan.Influence < cost * config.AiReserve)
                break;
            // Quoted again inside: an earlier formation in the same turn may have changed the picture. Paid only when it happens.
            var formed = restore
                ? _service.Restore(leader.StringId, titleId, _claimWorld, config)
                : _service.Form(leader.StringId, titleId, _claimWorld, config);
            if (formed.Count > 0)
                ChangeClanInfluenceAction.Apply(clan, -cost);
            events.AddRange(formed);
        }

        var usurpOffers = cheapestUsurp != null && clan.Influence >= cheapestUsurp.Value * config.AiReserve
            ? _service.UsurpOffers(leader.StringId, clan.StringId, _claimWorld, config)
            : Array.Empty<(string, int)>();
        foreach (var (titleId, cost) in usurpOffers)
        {
            if (clan.Influence < cost * config.AiReserve)
                break;
            ChangeClanInfluenceAction.Apply(clan, -cost);
            var usurped = _service.Usurp(leader.StringId, clan.StringId, titleId, _claimWorld, config);
            HolderResents(leader, usurped.Take(1).ToList(), config.UsurpRelation);
            events.AddRange(usurped);
        }

        if (MBRandom.RandomFloat >= config.AiChance)
            return events;
        var buyer = ClaimWorld.BuyerOf(leader);
        var affordable = _service.ClaimOffers(buyer, _claimWorld, Neighbors, config)
            .Where(o => leader.Gold >= o.Price * config.AiGoldPerPoint * config.AiReserve).ToList();
        if (affordable.Count == 0)
            return events;
        var (title, price) = affordable[MBRandom.RandomInt(affordable.Count)];
        GiveGoldAction.ApplyBetweenCharacters(leader, null, price * config.AiGoldPerPoint, true);
        var bought = _service.BuyClaim(buyer, title.Id, CampaignTime.Now.ToDays, _claimWorld, Neighbors, config);
        HolderResents(leader, bought, config.BuyRelation);
        events.AddRange(bought);
        return events;
    }

    /// <summary>The holder (the events' previous holder) thinks less of the hero who claimed or took their title.</summary>
    private static void HolderResents(Hero hero, IEnumerable<TitleEvent> events, int relation)
    {
        if (relation == 0)
            return;
        foreach (var holderId in events.Select(e => e.PreviousHolderId).Where(id => id != null && id != hero.StringId).Distinct())
        {
            var holder = Hero.Find(holderId);
            if (holder == null || !holder.IsAlive)
                continue;
            if (hero == Hero.MainHero)
                ChangeRelationAction.ApplyPlayerRelation(holder, relation);
            else
                ChangeRelationAction.ApplyRelationChangeBetweenHeroes(hero, holder, relation, false);
        }
    }
}
