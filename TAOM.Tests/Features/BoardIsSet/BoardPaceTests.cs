using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Tests.Features.BoardIsSet;

/// <summary>
/// The pace and the balance of the board, measured on matches the AI plays with armies of the shipped troops. The goals are the table at the top of
/// docs/features/the-board-is-set/rules.md; a change of a rule, a role or a price that leaves them fails here. The seeds are fixed, so a run gives the same answer twice.
/// </summary>
[TestClass]
public class BoardPaceTests
{
    private const int Matches = 240;

    private static List<PlayedMatch> _played = new();

    public TestContext TestContext { get; set; } = null!;

    [ClassInitialize]
    public static void PlayAll(TestContext context)
    {
        var cultures = ShippedRoster.ByCulture.Keys.OrderBy(c => c, StringComparer.Ordinal).ToList();
        var draft = new ArmyDraft(MusterRules.Default, BoardRules.Default.SquadsPerSide);
        var dice = new BoardDice(1721);
        _played = new List<PlayedMatch>();
        for (var i = 0; i < Matches; i++)
        {
            var west = draft.Draw(ShippedRoster.ByCulture[cultures[i % cultures.Count]], dice);
            var east = draft.Draw(ShippedRoster.ByCulture[cultures[(i * 7 + 3) % cultures.Count]], dice);
            _played.Add(PlayedMatch.Play(west, east, (uint)(i + 1), i % 2 == 0 ? BoardSide.West : BoardSide.East));
        }

        Report(context, cultures);
    }

    [TestMethod]
    public void Pace_ArchersShootInTheFirstTwoRounds() => AssertMedian(p => p.FirstShotRound, 1, 2, "first shot");

    [TestMethod]
    public void Pace_HorsemenFightInRoundTwo() => AssertMedian(p => p.FirstMountedFightRound, 2, 2, "first fight of horsemen");

    [TestMethod]
    public void Pace_FootFightInRoundThreeOrFour() => AssertMedian(p => p.FirstFootFightRound, 3, 4, "first fight on foot");

    [TestMethod]
    public void Pace_AMatchTakesSixToEightRounds() => AssertMedian(p => p.Match.Round, 6, 8, "length");

    [TestMethod]
    public void Balance_TheFirstTurnWinsNoMoreThanFiftySevenPercent()
    {
        var decided = _played.Where(p => p.Match.Result!.Winner != null).ToList();

        var share = (double)decided.Count(p => p.Match.Result!.Winner == p.Match.FirstSide) / decided.Count;

        Assert.IsTrue(share is > 0.43 and < 0.57, $"the side with the first turn won {share:P0} of {decided.Count} matches");
    }

    /// <summary>A role that many armies have must be worth its price: what its squads take less what they lose, as a share of what they cost.</summary>
    [TestMethod]
    public void Balance_EveryCommonRole_IsWorthItsPrice()
    {
        const int Common = 60;
        const double Most = 0.20;
        var off = _played.SelectMany(p => p.Match.Pieces.Select(s => (Role: s.Stats.RoleId, s.Stats.Cost, Worked: p.Worked.TryGetValue(s.Id, out var w) ? w : 0.0)))
            .GroupBy(s => s.Role).Where(g => g.Count() >= Common)
            .Select(g => (Role: g.Key, Share: g.Sum(s => s.Worked) / g.Sum(s => s.Cost))).Where(r => Math.Abs(r.Share) > Most)
            .Select(r => $"{r.Role} {r.Share:F2}");

        Assert.AreEqual("", string.Join(", ", off));
    }

    /// <summary>
    /// No kingdom may be a poor or a sure choice: each meets every other six times in each half and must win 35 to 65 percent. The draft seed is not the one the kingdom prices were
    /// measured on, so the gate sees armies the measure did not.
    /// </summary>
    [TestMethod]
    public void Balance_EveryKingdom_WinsThirtyFiveToSixtyFivePercent()
    {
        const int EachPairing = 6;
        var cultures = ShippedRoster.ByCulture.Keys.OrderBy(c => c, StringComparer.Ordinal).ToList();
        var draft = new ArmyDraft(MusterRules.Default, BoardRules.Default.SquadsPerSide);
        var dice = new BoardDice(1725);
        var jobs = new List<(IReadOnlyList<PieceStats> West, IReadOnlyList<PieceStats> East, string W, string E)>();
        foreach (var w in cultures)
            foreach (var e in cultures.Where(e => e != w))
                for (var k = 0; k < EachPairing; k++)
                    jobs.Add((draft.Draw(ShippedRoster.ByCulture[w], dice), draft.Draw(ShippedRoster.ByCulture[e], dice), w, e));

        var winners = new BoardSide?[jobs.Count];
        var worked = new (double West, double East)[jobs.Count];
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(4, Environment.ProcessorCount / 4) }, i =>
        {
            var played = PlayedMatch.Play(jobs[i].West, jobs[i].East, (uint)(i + 1), i % 2 == 0 ? BoardSide.West : BoardSide.East);
            double Of(BoardSide side) => played.Match.Pieces.Where(q => q.Side == side).Sum(q => played.Worked.TryGetValue(q.Id, out var w) ? w : 0.0);
            winners[i] = played.Match.Result!.Winner;
            worked[i] = (Of(BoardSide.West), Of(BoardSide.East));
        });

        var shares = cultures.Select(c =>
        {
            var mine = Enumerable.Range(0, jobs.Count).Where(i => jobs[i].W == c || jobs[i].E == c).ToList();
            var cost = mine.Sum(i => (jobs[i].W == c ? jobs[i].West : jobs[i].East).Sum(s => s.Cost));
            return (Kingdom: c, Share: (double)mine.Count(i => winners[i] == (jobs[i].W == c ? BoardSide.West : BoardSide.East)) / mine.Count,
                Worth: mine.Sum(i => jobs[i].W == c ? worked[i].West : worked[i].East) / cost);
        }).OrderBy(s => s.Share).ToList();
        // The worth is what the kingdom's squads took less what they lost, as a share of their cost: to measure PieceCost.KingdomShare again, multiply each share by 1 + worth / 2.
        foreach (var (kingdom, share, worth) in shares)
            TestContext.WriteLine("{0,-16} won {1:P1}  worth {2:+0.00;-0.00}", kingdom, share, worth);

        Assert.AreEqual("", string.Join(", ", shares.Where(s => s.Share is < 0.35 or > 0.65).Select(s => $"{s.Kingdom} {s.Share:P1}")));
    }

    /// <summary>The calls must be worth having and must not decide a match alone.</summary>
    [TestMethod]
    public void Calls_ASideWithThem_WinsFiftyFiveToSixtyFivePercentAgainstOneWithout() => AssertWorth("calls", 1722, (west, east, seed, first, with) =>
        PlayedMatch.Play(west, east, seed, first, westCalls: with == BoardSide.West, eastCalls: with == BoardSide.East));

    /// <summary>The ground must be worth a look and must not decide a match alone: one side of the pair weighs the blows as if all ground were open. Both walk the real steps and take the real dice.</summary>
    [TestMethod]
    public void Ground_ASideThatWeighsIt_WinsFiftyFiveToSixtyFivePercentAgainstOneThatDoesNot() => AssertWorth("an eye for the ground", 1723, (west, east, seed, first, with) =>
        PlayedMatch.Play(west, east, seed, first, westSees: with == BoardSide.West, eastSees: with == BoardSide.East));

    private void AssertWorth(string what, uint draftSeed, Func<IReadOnlyList<PieceStats>, IReadOnlyList<PieceStats>, uint, BoardSide, BoardSide, PlayedMatch> play)
    {
        var cultures = ShippedRoster.ByCulture.Keys.OrderBy(c => c, StringComparer.Ordinal).ToList();
        var draft = new ArmyDraft(MusterRules.Default, BoardRules.Default.SquadsPerSide);
        var dice = new BoardDice(draftSeed);
        int won = 0, decided = 0;
        for (var i = 0; i < Matches; i++)
        {
            var west = draft.Draw(ShippedRoster.ByCulture[cultures[i % cultures.Count]], dice);
            var east = draft.Draw(ShippedRoster.ByCulture[cultures[(i * 7 + 3) % cultures.Count]], dice);
            // The same two armies twice, so neither the army nor the side is the reason.
            foreach (var with in new[] { BoardSide.West, BoardSide.East })
            {
                if (play(west, east, (uint)(i + 1), i % 2 == 0 ? BoardSide.West : BoardSide.East, with).Match.Result!.Winner is not { } winner)
                    continue;

                decided++;
                won += winner == with ? 1 : 0;
            }
        }

        var share = (double)won / decided;
        TestContext.WriteLine("{0}: won {1} of {2}, {3:P1}", what, won, decided, share);
        Assert.IsTrue(share is >= 0.55 and <= 0.65, $"the side with {what} won {share:P1} of {decided} matches");
    }

    private static void AssertMedian(Func<PlayedMatch, int> read, int least, int most, string what)
    {
        var values = _played.Select(read).Where(v => v > 0).OrderBy(v => v).ToList();

        var median = values[values.Count / 2];

        Assert.IsTrue(median >= least && median <= most, $"{what}: the median round is {median}, the goal is {least} to {most} ({values.Count} matches)");
    }

    private static void Report(TestContext context, IReadOnlyList<string> cultures)
    {
        void Line(string text) => context.WriteLine("{0}", text);
        string Spread(Func<PlayedMatch, int> read) => string.Join(" ", _played.Select(read).GroupBy(v => v).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}"));

        var calls = _played.SelectMany(p => p.Events.OfType<CallSpent>()).GroupBy(c => c.Call).OrderBy(g => g.Key).Select(g => $"{g.Key}:{(double)g.Count() / _played.Count:F1}");
        var volleys = _played.SelectMany(p => p.Events.OfType<StrikeRolled>().Where(s => s.Missile && s.Kind == StrikeKind.Attack)).ToList();
        Line($"calls a match {string.Join(" ", calls)}, pinned {_played.Average(p => p.Events.OfType<SquadPinned>().Count()):F1}, pushed {_played.Average(p => p.Events.OfType<SquadPushed>().Count()):F1}, "
            + $"watch strikes {_played.Average(p => p.Events.OfType<StrikeRolled>().Count(s => s.Kind == StrikeKind.Watch)):F1}, volleys {(double)volleys.Count / _played.Count:F1}");
        Line($"cultures {cultures.Count}, matches {_played.Count}, orders a match {_played.Average(p => p.Orders):F0}, strikes {_played.Average(p => p.Events.OfType<StrikeRolled>().Count()):F0}");
        Line("length        " + Spread(p => p.Match.Round));
        Line("first shot    " + Spread(p => p.FirstShotRound));
        Line("first mounted " + Spread(p => p.FirstMountedFightRound));
        Line("first on foot " + Spread(p => p.FirstFootFightRound));
        Line("end           " + string.Join(" ", _played.GroupBy(p => p.Match.Result!.Reason).Select(g => $"{g.Key}:{g.Count()}")));
        Line($"first side won {_played.Count(p => p.Match.Result!.Winner == p.Match.FirstSide)}, other {_played.Count(p => p.Match.Result!.Winner == p.Match.FirstSide.Other())}, drawn {_played.Count(p => p.Match.Result!.Winner == null)}");
        Line($"broke {_played.Average(p => p.Events.OfType<SquadBroke>().Count()):F1} fell {_played.Average(p => p.Events.OfType<SquadFell>().Count()):F1} a match");

        var all = _played.SelectMany(p => p.Match.Pieces.Select(q => (Piece: q, Worked: p.Worked.TryGetValue(q.Id, out var w) ? w : 0.0, Won: p.Match.Result!.Winner == q.Side ? 1.0 : 0.0))).ToList();
        foreach (var role in all.GroupBy(x => ShippedRoster.Profiles[x.Piece.Stats.TroopId].Function).OrderByDescending(g => g.Average(x => x.Worked / x.Piece.Stats.Cost)))
            Line($"{role.Key,-18} squads {role.Count(),5}  cost {role.Average(x => x.Piece.Stats.Cost),5:F0}  won less lost, share of cost {role.Average(x => x.Worked / x.Piece.Stats.Cost),6:F2}  on the winning side {role.Average(x => x.Won),4:P0}");

        foreach (var culture in cultures)
        {
            var roster = ShippedRoster.ByCulture[culture];
            Line($"{culture,-18} troops {roster.Count,3}  cost {roster.Min(s => s.Cost)}..{roster.Max(s => s.Cost)}");
        }
    }
}
