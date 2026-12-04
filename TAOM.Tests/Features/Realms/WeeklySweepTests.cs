using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.Realms;
using TAOM.Features.Realms.Domain.Config;
using TAOM.Features.Realms.Domain.Ledger;
using TAOM.Features.Realms.Domain.Services;
using TAOM.Features.Realms.Domain.Titles;
using TAOM.Features.Realms.Hooks;
using TAOM.Tests.Features.LoadTimeStamps;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.Realms;

/// <summary>
/// What keeps the daily AI claim sweep (titles formed, claims pressed and bought, each clan on its own weekday) and the
/// weekly sweep from freezing the map: the shortcuts give the same answers as the long way round.
/// </summary>
[TestClass]
public class WeeklySweepTests
{
    private sealed class FakeWorld : IClaimWorld
    {
        public Dictionary<string, string> Owners { get; } = new()
        {
            ["town_a"] = "king_n", ["town_b"] = "lord_b", ["town_c"] = "lord_c", ["castle_a"] = "lord_b",
            ["village_a1"] = "king_n", ["village_ca"] = "lord_b", ["town_s"] = "king_s",
        };

        public Dictionary<string, string> Clans { get; } = new()
        {
            ["king_n"] = "clan_n", ["lord_b"] = "clan_b", ["lord_c"] = "clan_c", ["king_s"] = "clan_s", ["heir"] = "clan_h",
        };

        public Dictionary<string, string> Kingdoms { get; } = new()
        {
            ["king_n"] = "north", ["lord_b"] = "north", ["lord_c"] = "north", ["king_s"] = "south", ["heir"] = "north",
        };

        public Dictionary<string, string> Rulers { get; } = new() { ["north"] = "king_n", ["south"] = "king_s" };

        public string? OwnerOf(string settlementId) => Owners.TryGetValue(settlementId, out var h) ? h : null;
        public string? KingdomOfSettlement(string settlementId) => OwnerOf(settlementId) is { } owner ? KingdomOfHero(owner) : null;
        public string? KingdomOfHero(string heroId) => Kingdoms.TryGetValue(heroId, out var k) ? k : null;
        public string? ClanOf(string heroId) => Clans.TryGetValue(heroId, out var c) ? c : null;
        public string? RulerOf(string kingdomId) => Rulers.TryGetValue(kingdomId, out var h) ? h : null;
        public string? CultureOf(string heroId) => null;
    }

    private static RealmsService Service(RealmsConfig? config = null)
    {
        var service = new RealmsService();
        service.Initialize(TestWorld.Build(), config ?? RealmsConfig.Defaults());
        return service;
    }

    // The holder index

    [TestMethod]
    public void Titles_held_by_a_hero_follow_every_change_of_holder()
    {
        var service = Service();
        var ledger = service.Ledger;
        var ids = service.Catalog.All.Select(t => t.Id).ToList();
        var heroes = new[] { "king_n", "lord_b", "lord_c", "king_s", "heir" };

        for (var i = 0; i < ids.Count * 3; i++)
        {
            var title = ids[(i * 7) % ids.Count];
            ledger.SetHolder(title, i % 5 == 4 ? null : heroes[(i * 3) % heroes.Length]);
            if (i % 4 == 0)
                ledger.SetHolder(title, ledger.HolderOf(title)); // the same holder again changes nothing
        }

        foreach (var hero in heroes.Concat(new[] { "nobody" }))
            CollectionAssert.AreEqual(
                ledger.Holders.Where(p => p.Value == hero).Select(p => p.Key).OrderBy(id => id).ToList(),
                ledger.TitlesHeldBy(hero).ToList(), hero);
    }

    // Who is not quoted

    [TestMethod]
    public void The_cheapest_usurpation_is_the_lowest_usurp_cost_at_the_options_percentage()
    {
        var claims = new ClaimsConfig();
        Assert.AreEqual(claims.UsurpInfluence.Values.Min(), RealmsService.CheapestUsurpCost(claims));

        claims.InfluencePercent = 50;
        Assert.AreEqual(claims.UsurpInfluence.Keys.Select(claims.UsurpCost).Min(), RealmsService.CheapestUsurpCost(claims));

        claims.UsurpInfluence.Clear();
        Assert.IsNull(RealmsService.CheapestUsurpCost(claims), "nothing can be usurped");
    }

    [TestMethod]
    public void The_cheapest_formation_counts_duchies_and_higher_and_the_hero_s_own_coronation()
    {
        var config = RealmsConfig.Defaults();
        var service = Service(config);
        var claims = new ClaimsConfig();
        Assert.AreEqual(claims.UsurpCost(TitleRank.Duchy), service.CheapestFormCost("heir", claims), "a lordship or county is never formed");

        config.Coronations.Add(new CoronationConfig("k_north", "heir", "House", null, null, new string[0], new string[0],
            null, 4, 33, 0, 0, influence: 30));
        Assert.AreEqual(30, service.CheapestFormCost("heir", claims));
        Assert.AreEqual(claims.UsurpCost(TitleRank.Duchy), service.CheapestFormCost("lord_b", claims), "another hero's coronation");

        foreach (var rank in new[] { TitleRank.Duchy, TitleRank.Kingdom, TitleRank.Empire, TitleRank.Union })
            claims.UsurpInfluence.Remove(rank);
        Assert.AreEqual(30, service.CheapestFormCost("heir", claims));
        Assert.IsNull(service.CheapestFormCost("lord_b", claims), "nothing can be formed");
    }

    [TestMethod]
    public void Every_formation_offer_costs_at_least_the_cheapest_formation()
    {
        var config = RealmsConfig.Defaults();
        config.VacantThrones.Add("north");
        var service = Service(config);
        var world = new FakeWorld();
        var claims = new ClaimsConfig();
        config.Coronations.Add(new CoronationConfig("k_north", "heir", "House", null, null, new string[0], new string[0],
            null, 4, 33, 0, 0, influence: 300));
        service.Ledger.AddClaim(new TitleClaim("k_north", "heir", ClaimKind.Ancestral, 0));
        foreach (var duchy in service.Catalog.All.Where(t => t.Rank == TitleRank.Duchy))
            service.Ledger.SetHolder(duchy.Id, null);

        foreach (var hero in new[] { "king_n", "heir" })
        {
            var offers = service.FormOffers(hero, world, claims);
            Assert.IsTrue(offers.Count > 0, hero);
            Assert.IsTrue(offers.All(o => o.Cost >= service.CheapestFormCost(hero, claims)), hero);
        }
    }

    // One side per offer list

    [TestMethod]
    public void Usurp_offers_quote_each_claim_as_a_single_quote_does()
    {
        var service = Service();
        var world = new FakeWorld();
        var claims = new ClaimsConfig();
        var duchy = service.Catalog.Get("c_town_b")!.ParentId!;
        // lord_b's side holds every land of the duchy, held by a southern lord: pressing it is allowed.
        foreach (var land in service.Catalog.ChildrenOf(duchy))
            service.Ledger.SetHolder(land.Id, "lord_b");
        service.Ledger.SetHolder(duchy, "king_s");
        foreach (var title in new[] { duchy, "k_south", "c_town_s", "c_town_c" })
            service.Ledger.AddClaim(new TitleClaim(title, "lord_b", ClaimKind.Fabricated, 0));

        var expected = service.Ledger.ClaimsOf("lord_b")
            .Select(c => (c.TitleId, Quote: service.QuoteUsurp("lord_b", "clan_b", c.TitleId, world, claims)))
            .Where(o => o.Quote.Allowed).Select(o => (o.TitleId, o.Quote.Cost)).ToList();

        CollectionAssert.Contains(expected.Select(o => o.TitleId).ToList(), duchy);
        CollectionAssert.AreEqual(expected, service.UsurpOffers("lord_b", "clan_b", world, claims).ToList());
        Assert.AreEqual(0, service.UsurpOffers("king_s", "clan_s", world, claims).Count, "no claims, no offers");
    }

    // The sweep's hero table and the party names

    [TestMethod]
    public void The_hero_table_keeps_the_first_hero_of_each_id_as_a_search_would()
    {
        var heroes = new[] { ("a", "dead a"), ((string?)null, "no id"), ("b", "b"), ("a", "living a") };

        var table = ClaimWorld.IndexFirst(heroes, h => h.Item1);

        Assert.AreEqual(2, table.Count);
        Assert.AreEqual("dead a", table["a"].Item2, "the first of an id, as Hero.Find returns it");
        Assert.AreEqual("b", table["b"].Item2);
    }

    [TestMethod]
    public void Party_names_are_built_again_for_new_and_former_holders_but_not_for_claimants()
    {
        var events = new[]
        {
            new TitleEvent(TitleEventKind.HolderChanged, TitleEventReason.Usurpation, "c_town_a", "lord_b", "king_n"),
            new TitleEvent(TitleEventKind.HolderChanged, TitleEventReason.Formation, "k_north", "lord_c", null),
            new TitleEvent(TitleEventKind.OfficeChanged, TitleEventReason.Appointment, "steward", "heir", "duke"),
            new TitleEvent(TitleEventKind.ClaimGained, TitleEventReason.Purchase, "c_town_s", "buyer", "king_s"),
        };

        var owners = PartyNames.OwnersAffectedBy(events);

        CollectionAssert.AreEquivalent(new[] { "lord_b", "king_n", "lord_c", "heir", "duke" }, owners.ToList());
    }

    // The AI claims on each clan's own day of the week (#1715)

    private sealed class FakeSweepWorld : ISweepWorld
    {
        public int Begins { get; private set; }
        public int Ends { get; private set; }
        public void BeginSweep() => Begins++;
        public void EndSweep() => Ends++;
    }

    private static List<string> ClanIds(int count, string prefix = "clan")
    {
        var cultures = new[] { "empire", "sturgia", "aserai", "vlandia", "khuzait", "battania" };
        return Enumerable.Range(1, count).Select(i => $"{prefix}_{cultures[i % cultures.Length]}_{i}").ToList();
    }

    private static List<TitleEvent> AskDay(FakeSweepWorld world, IEnumerable<string> clans, int day, List<string> asked,
        System.Func<string, bool>? eligible = null, System.Func<string, IEnumerable<TitleEvent>>? ask = null)
    {
        return ClaimSchedule.Run(world, clans, day, 7, id => id, eligible ?? (_ => true), ask ?? (id =>
        {
            asked.Add(id);
            return new[] { new TitleEvent(TitleEventKind.ClaimGained, TitleEventReason.Purchase, "c_" + id, id, null) };
        }), out _);
    }

    [TestMethod]
    public void IsDue_ThreeHundredClans_EachAskedExactlyOnceOverAnySevenDaysInARow()
    {
        var ids = ClanIds(300);

        for (var start = 7; start < 80; start++)
            foreach (var id in ids)
                Assert.AreEqual(1, Enumerable.Range(start, 7).Count(day => ClaimSchedule.IsDue(id, day, 7)), $"{id} from day {start}");
    }

    [TestMethod]
    public void Run_ThreeHundredClans_EachAskedExactlyOnceOverAnySevenDaysInARow()
    {
        var ids = ClanIds(300);
        var world = new FakeSweepWorld();

        foreach (var start in new[] { 7, 8, 13, 14, 45 })
        {
            var asked = new List<string>();
            for (var day = start; day < start + 7; day++)
                AskDay(world, ids, day, asked);

            Assert.AreEqual(300, asked.Count, $"from day {start}");
            CollectionAssert.AreEquivalent(ids, asked, $"from day {start}");
        }
    }

    [TestMethod]
    public void IsDue_AClanBornOnAnyDay_IsAskedWithinSevenDays()
    {
        foreach (var id in ClanIds(60, "clan_new"))
            for (var born = 7; born < 40; born++)
            {
                var firstDay = Enumerable.Range(born, 7).Where(day => ClaimSchedule.IsDue(id, day, 7)).Cast<int?>().FirstOrDefault();
                Assert.IsNotNull(firstDay, $"{id} born on day {born}");
            }
    }

    [TestMethod]
    public void IsDue_BeforeTheFirstWeekIsOver_NobodyIsAsked()
    {
        var ids = ClanIds(300);
        var world = new FakeSweepWorld();
        var asked = new List<string>();

        for (var day = 0; day < 7; day++)
            AskDay(world, ids, day, asked);

        Assert.AreEqual(0, asked.Count);
        Assert.AreEqual(0, world.Begins, "a day with nobody due builds no sweep table");
        Assert.IsTrue(ids.Any(id => ClaimSchedule.IsDue(id, 7, 7)), "day 7 is the first day of claims");
    }

    [TestMethod]
    public void Run_ThreeHundredClansOverDaysSevenToThirteen_SpreadWithEachClanOnItsOwnDayAndNoDayAboveAFifth()
    {
        var ids = ClanIds(300);
        var world = new FakeSweepWorld();
        var perDay = new Dictionary<int, int>();
        var dayAsked = new Dictionary<string, int>();

        for (var day = 7; day <= 13; day++)
        {
            var askedToday = new List<string>();
            AskDay(world, ids, day, askedToday);
            perDay[day] = askedToday.Count;
            foreach (var id in askedToday)
            {
                Assert.AreEqual(ClaimSchedule.DayOf(id, 7), day % 7, $"{id} on day {day}");
                Assert.IsFalse(dayAsked.ContainsKey(id), $"{id} asked on two days");
                dayAsked[id] = day;
            }
        }

        Assert.AreEqual(300, dayAsked.Count);
        Assert.IsTrue(perDay.Values.All(n => n > 0 && n <= 300 / 5),
            "a day with a bigger share keeps the frame long: " + string.Join(",", perDay.OrderBy(p => p.Key).Select(p => p.Value)));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-7)]
    public void IsDue_AWeekWithNoDays_AsksNobody(int daysInWeek)
    {
        Assert.IsFalse(ClaimSchedule.IsDue("clan_empire_1", 70, daysInWeek));
    }

    [TestMethod]
    public void Run_ADayWithClansDue_BeginsAndEndsOneSweepAndReportsTheEventsInClanOrder()
    {
        var ids = ClanIds(300);
        var world = new FakeSweepWorld();
        var asked = new List<string>();

        var events = AskDay(world, ids, 9, asked);

        Assert.IsTrue(asked.Count > 0);
        Assert.AreEqual(1, world.Begins);
        Assert.AreEqual(1, world.Ends);
        CollectionAssert.AreEqual(asked, events.Select(e => e.HeroId).ToList());
        CollectionAssert.AreEqual(ids.Where(id => ClaimSchedule.IsDue(id, 9, 7)).ToList(), asked);
    }

    [TestMethod]
    public void Run_AClansClaimThrows_TheSweepStillEndsAndTheErrorGoesOn()
    {
        var ids = ClanIds(300);
        var world = new FakeSweepWorld();
        var asked = new List<string>();

        Assert.ThrowsException<System.InvalidOperationException>(() =>
            AskDay(world, ids, 9, asked, ask: id =>
            {
                asked.Add(id);
                throw new System.InvalidOperationException(id);
            }));

        Assert.AreEqual(1, asked.Count, "the day stops at the clan that threw, as the weekly sweep did");
        Assert.AreEqual(1, world.Begins);
        Assert.AreEqual(world.Begins, world.Ends);
    }

    [TestMethod]
    public void Run_NoDueClanCanClaim_BeginsNoSweep()
    {
        var world = new FakeSweepWorld();
        var asked = new List<string>();

        var events = AskDay(world, ClanIds(300), 9, asked, eligible: _ => false);

        Assert.AreEqual(0, events.Count);
        Assert.AreEqual(0, asked.Count);
        Assert.AreEqual(0, world.Begins);
        Assert.AreEqual(0, world.Ends);
    }

    [TestMethod]
    public void Run_ReportsHowManyClansWereAsked()
    {
        var ids = ClanIds(300);
        var due = ids.Where(id => ClaimSchedule.IsDue(id, 10, 7)).ToList();
        var eligible = new HashSet<string>(due.Where((_, i) => i % 2 == 0));
        var called = new List<string>();

        ClaimSchedule.Run(new FakeSweepWorld(), ids, 10, 7, id => id, eligible.Contains, id =>
        {
            called.Add(id);
            return new List<TitleEvent>();
        }, out var asked);

        Assert.IsTrue(eligible.Count > 0 && eligible.Count < due.Count, "need both eligible and ineligible due clans");
        Assert.AreEqual(eligible.Count, asked);
        CollectionAssert.AreEqual(due.Where(eligible.Contains).ToList(), called);
    }

    [TestMethod]
    [DataRow(0L)]
    [DataRow(19L)]
    [DataRow(20L)]
    public void RecordDay_AtOrBelowTwentyMs_PassesWithDayKeyAndCounts(long elapsedMs)
    {
        var outcomes = Substitute.For<IOutcomeLog>();

        ClaimSchedule.RecordDay(outcomes, 7, 31, elapsedMs, 2, firstOfSession: false);

        outcomes.Received(1).Pass(ClaimSchedule.DailyCheckId, "7", $"day=7 clans=31 ms={elapsedMs} events=2");
        outcomes.DidNotReceiveWithAnyArgs().Fail(default!, default!, default!);
        outcomes.DidNotReceiveWithAnyArgs().Skip(default!, default!, default!);
    }

    [TestMethod]
    [DataRow(21L)]
    [DataRow(35L)]
    public void RecordDay_AboveTwentyMs_FailsWithDayKeyAndCounts(long elapsedMs)
    {
        var outcomes = Substitute.For<IOutcomeLog>();

        ClaimSchedule.RecordDay(outcomes, 12, 26, elapsedMs, 0, firstOfSession: false);

        outcomes.Received(1).Fail(ClaimSchedule.DailyCheckId, "12", $"day=12 clans=26 ms={elapsedMs} events=0");
        outcomes.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
        outcomes.DidNotReceiveWithAnyArgs().Skip(default!, default!, default!);
    }

    [TestMethod]
    [DataRow(5L)]
    [DataRow(26L)]
    public void RecordDay_FirstClaimDayOfTheSession_SkipsWithItsTimeAndNeitherPassesNorFails(long elapsedMs)
    {
        var outcomes = Substitute.For<IOutcomeLog>();

        ClaimSchedule.RecordDay(outcomes, 7, 31, elapsedMs, 2, firstOfSession: true);

        outcomes.Received(1).Skip(ClaimSchedule.DailyCheckId, "7", $"reason=first-day day=7 clans=31 ms={elapsedMs} events=2");
        outcomes.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
        outcomes.DidNotReceiveWithAnyArgs().Fail(default!, default!, default!);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void RecordDay_WithNullOutcomes_DoesNothing(bool firstOfSession)
    {
        ClaimSchedule.RecordDay(null, 7, 31, 5, 1, firstOfSession);
    }

    [TestMethod]
    public void RecordDay_RenderedLines_AreTheOnesThe1715ManifestTestJudges()
    {
        var logger = Substitute.For<IModLogger>();
        var log = new OutcomeLog(logger, new FakeStampClock(), () => 0);

        ClaimSchedule.RecordDay(log, 7, 31, 26, 2, firstOfSession: true);
        ClaimSchedule.RecordDay(log, 8, 31, 9, 2, firstOfSession: false);
        ClaimSchedule.RecordDay(log, 14, 31, 21, 2, firstOfSession: false);

        CollectionAssert.AreEqual(new[]
        {
            "[Check] id=taom.realms.ai-claims result=skip reason=first-day day=7 clans=31 ms=26 events=2",
            "[Check] id=taom.realms.ai-claims result=pass day=8 clans=31 ms=9 events=2",
            "[Check] id=taom.realms.ai-claims result=fail day=14 clans=31 ms=21 events=2",
        }, logger.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IModLogger.LogInfo))
            .Select(c => (string)c.GetArguments()[0])
            .ToArray());
    }

    // Where the claims are called from

    private static string Body(string file, string signature)
    {
        var src = RepoPaths.ReadSource(file, stripComments: true);
        var body = System.Text.RegularExpressions.Regex.Match(src, System.Text.RegularExpressions.Regex.Escape(signature) + @"[\s\S]*?\r?\n    \}").Value;
        Assert.IsTrue(body.Length > 0, signature + " not found");
        return body;
    }

    [TestMethod]
    public void OnWeeklyTick_RunsConsequencesAndOfficesInOneSweepAndNoClaims()
    {
        var body = Body("Main/Features/Realms/RealmsCampaign.cs", "private void OnWeeklyTick()");

        StringAssert.Matches(body, new System.Text.RegularExpressions.Regex(
            @"BeginSweep\(\);\s*try\s*\{[\s\S]*WeeklyConsequences\(\);[\s\S]*WeeklyOffices\(\);[\s\S]*\}\s*finally\s*\{\s*_claimWorld\.EndSweep\(\);"));
        Assert.IsFalse(body.Contains("AiClaims"), "the claims are daily");
    }

    [TestMethod]
    public void OnDailyTick_RunsTheAiClaimsAfterTheAuthorityCheck()
    {
        var body = Body("Main/Features/Realms/RealmsCampaign.cs", "private void OnDailyTick()");

        StringAssert.Matches(body, new System.Text.RegularExpressions.Regex(@"!_isAuthority\(\)\)\s*return;[\s\S]*DailyAiClaims\(\);"));
    }

    [TestMethod]
    public void OnSessionLaunched_BuildsTheNeighbourTableOnTheAuthorityWhenEnabled()
    {
        var body = Body("Main/Features/Realms/RealmsCampaign.cs", "private void OnSessionLaunched()");

        StringAssert.Matches(body, new System.Text.RegularExpressions.Regex(@"if \(!IsDisabled && _isAuthority\(\)\)\s*_ = Neighbors;"));
    }

    [TestMethod]
    public void DailyAiClaims_ChecksBothTogglesRunsTheScheduleAndRecordsTheDay()
    {
        var body = Body("Main/Features/Realms/RealmsCampaign.Claims.cs", "private void DailyAiClaims()");

        StringAssert.Matches(body, new System.Text.RegularExpressions.Regex(
            @"!config\.AiEnabled\s*\|\|\s*!_settings\.AiClaims[\s\S]*TryFloorElapsedDays\([\s\S]*CampaignStartTime\.ElapsedDaysUntilNow,\s*out var day\)\)\s*return;"));
        StringAssert.Matches(body, new System.Text.RegularExpressions.Regex(
            @"ClaimSchedule\.Run\(_claimWorld,\s*Clan\.All\.ToList\(\),\s*day,\s*CampaignTime\.DaysInWeek,[\s\S]*IsAiClaimant,[\s\S]*AiClaimsOf\([\s\S]*out var asked\);"));
        StringAssert.Matches(body, new System.Text.RegularExpressions.Regex(
            @"if \(asked == 0\)\s*return;\s*Report\(events, everyParty: false\);\s*ClaimSchedule\.RecordDay\(_outcomes,\s*day,\s*asked,\s*clock\.ElapsedMilliseconds,\s*events\.Count,\s*firstOfSession:\s*!_claimDayRecorded\);\s*_claimDayRecorded\s*=\s*true;"));
        Assert.IsFalse(body.Contains("Debug.Print"), "the outcome line carries the daily timing");
        StringAssert.Matches(RepoPaths.ReadSource("Main/Features/Realms/RealmsCampaign.Claims.cs", stripComments: true),
            new System.Text.RegularExpressions.Regex(@"(?m)^    private bool _claimDayRecorded;\r?$"),
            "the first-day latch starts false for each campaign session: an instance field with no initializer");
    }

    [TestMethod]
    public void RealmsModule_WiresOutcomeLogIntoRealmsCampaign()
    {
        var module = RepoPaths.ReadSource("Main/Features/Realms/RealmsModule.cs", stripComments: true);
        var behavior = RepoPaths.ReadSource("Main/Features/Realms/RealmsCampaignBehavior.cs", stripComments: true);

        StringAssert.Matches(module, new System.Text.RegularExpressions.Regex(
            @"new RealmsCampaignBehavior\([\s\S]*r\.Resolve<IOutcomeLog>\(\)\s*\)"));
        StringAssert.Matches(behavior, new System.Text.RegularExpressions.Regex(
            @"IOutcomeLog\?\s+outcomes\s*=\s*null\)\s*=>\s*Realms\s*=\s*new RealmsCampaign\([\s\S]*,\s*outcomes\);"));
    }
}
