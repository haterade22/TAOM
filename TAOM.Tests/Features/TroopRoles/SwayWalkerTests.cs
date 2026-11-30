using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;

// The sway walker (#1652 slices 5 and 6): which soldiers of which teams a frame visits. It holds indexes and counts, never an agent, so a
// team that shrinks between frames costs nothing. At most 64 visits a frame over all teams together; a drift pass over a team starts once
// every two seconds and visits each soldier once; a chieftain pass is a one-shot pass of the same kind that takes the same budget.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SwayWalkerTests
{
    private const float Delta = 0.0001f;

    private readonly SwayWalker _sut = new SwayWalker();
    private readonly SwayVisit[] _visits = new SwayVisit[SwayWalker.MaxVisitsPerFrame];

    private List<SwayVisit> Frame(float now, params int[] counts)
    {
        var n = _sut.Plan(now, counts.Length, counts, _visits);
        return _visits.Take(n).ToList();
    }

    [TestMethod]
    public void TheBudget_IsSixtyFourVisitsAFrame_AndAPassEveryTwoSeconds()
    {
        Assert.AreEqual(64, SwayWalker.MaxVisitsPerFrame, "the cap the standing rule asks for");
        Assert.AreEqual(2f, SwayWalker.IntervalSeconds);
        Assert.AreEqual(4f, SwayMath.MaxElapsedSeconds);
    }

    [TestMethod]
    public void Plan_TheFirstFrame_OnlyNotesTheTime_AndVisitsNobody()
    {
        Assert.AreEqual(0, Frame(0f, 100, 100).Count);
    }

    [TestMethod]
    public void Plan_BeforeTheInterval_VisitsNobody()
    {
        Frame(0f, 100);

        Assert.AreEqual(0, Frame(1.99f, 100).Count);
    }

    [TestMethod]
    public void Plan_AtTheInterval_StartsAPassAndVisitsFromTheFirstSoldier()
    {
        Frame(0f, 100);

        var visits = Frame(2f, 100);

        Assert.AreEqual(SwayWalker.MaxVisitsPerFrame, visits.Count);
        Assert.IsTrue(visits.Select((v, i) => v.Index == i && v.Team == 0 && v.Kind == SwayVisitKind.Drift).All(b => b));
    }

    [TestMethod]
    public void Walker_CapsVisitsPerFrame_AndCoversATeamRoundRobin()
    {
        var seen = new Dictionary<(int, int), int>();
        var largest = 0;
        for (var frame = 0; frame <= 90; frame++)
        {
            var visits = Frame(frame / 30f, 100, 100, 100);
            largest = System.Math.Max(largest, visits.Count);
            foreach (var v in visits)
            {
                var key = (v.Team, v.Index);
                seen[key] = seen.TryGetValue(key, out var n) ? n + 1 : 1;
            }
        }

        Assert.AreEqual(SwayWalker.MaxVisitsPerFrame, largest, "a frame with work uses the whole budget and no more");
        Assert.AreEqual(300, seen.Count, "every soldier of every team");
        Assert.IsTrue(seen.Values.All(n => n == 1), "each one once in a pass");
    }

    [TestMethod]
    public void Walker_APassTakesAsManyFramesAsTheBudgetNeeds()
    {
        Frame(0f, 1000);
        var frames = 0;
        var total = 0;
        for (var frame = 60; frame < 200 && total < 1000; frame++)
        {
            var n = Frame(frame / 30f, 1000).Count;
            if (n > 0)
                frames++;
            total += n;
        }

        Assert.AreEqual(1000, total);
        Assert.AreEqual(16, frames, "1000 soldiers at 64 a frame is 16 frames: a quarter of a second at 60 frames a second");
    }

    [TestMethod]
    public void Walker_TheNextPassStartsTwoSecondsAfterTheLastStarted()
    {
        Frame(0f, 10);
        Assert.AreEqual(10, Frame(2f, 10).Count, "first pass");
        Assert.AreEqual(0, Frame(3f, 10).Count, "between passes");
        Assert.AreEqual(0, Frame(3.99f, 10).Count);
        Assert.AreEqual(10, Frame(4f, 10).Count, "second pass");
    }

    [TestMethod]
    public void Walker_ElapsedIsTheTimeSinceTheLastPassStartedCappedAtFour()
    {
        Frame(0f, 5);

        var first = Frame(2f, 5);
        var stalled = Frame(10f, 5);
        var after = Frame(12f, 5);

        Assert.IsTrue(first.All(v => System.Math.Abs(v.Elapsed - 2f) < Delta), "the first pass follows the two seconds of the baseline");
        Assert.IsTrue(stalled.All(v => System.Math.Abs(v.Elapsed - SwayMath.MaxElapsedSeconds) < Delta), "a stall of eight seconds gives the cap");
        Assert.IsTrue(after.All(v => System.Math.Abs(v.Elapsed - 2f) < Delta), "and the pass after it two seconds again");
    }

    [TestMethod]
    public void Walker_APassStillRunning_IsNotRestarted()
    {
        Frame(0f, 200);
        Assert.AreEqual(64, Frame(2f, 200).Count);
        Assert.AreEqual(64, Frame(2.1f, 200).Count);
        Assert.AreEqual(64, Frame(4.5f, 200).Count, "a late frame carries on where the pass stopped");

        var last = Frame(4.6f, 200);

        Assert.AreEqual(8, last.Count, "the pass ends with the soldiers left");
        Assert.AreEqual(192, last[0].Index);
        Assert.AreEqual(199, last[last.Count - 1].Index);
    }

    [TestMethod]
    public void Walker_ANewPassAfterALatePass_CarriesTheTimeSinceTheLastStartUpToTheCap()
    {
        Frame(0f, 200);
        Frame(2f, 200);
        Frame(2.1f, 200);
        Frame(4.5f, 200);
        Frame(4.6f, 200);

        var next = Frame(4.7f, 200);

        Assert.AreEqual(64, next.Count);
        Assert.IsTrue(next.All(v => System.Math.Abs(v.Elapsed - 2.7f) < Delta), "2.7 s since the last pass started at 2.0");
    }

    [TestMethod]
    public void Walker_TeamShrinksBetweenFrames_NoThrow()
    {
        Frame(0f, 100);
        Assert.AreEqual(64, Frame(2f, 100).Count);

        var after = Frame(2.1f, 10);

        Assert.AreEqual(0, after.Count, "the cursor is past the new end: the pass is over");
        Assert.AreEqual(0, Frame(2.2f, 0).Count, "an empty team");
        Assert.AreEqual(0, Frame(3f, 0).Count);
    }

    [TestMethod]
    public void Walker_ATeamThatGrowsMidPass_IsWalkedToItsNewEnd()
    {
        Frame(0f, 70);
        Assert.AreEqual(64, Frame(2f, 70).Count);

        var rest = Frame(2.1f, 80);

        Assert.AreEqual(16, rest.Count);
        Assert.AreEqual(79, rest[rest.Count - 1].Index);
    }

    [TestMethod]
    public void Walker_EveryVisitIsInsideTheCountOfTheFrameItWasPlannedIn()
    {
        Frame(0f, 90, 30);
        var rnd = new System.Random(7);
        for (var frame = 1; frame < 400; frame++)
        {
            var counts = new[] { rnd.Next(0, 120), rnd.Next(0, 120) };
            var n = _sut.Plan(frame / 30f, 2, counts, _visits);
            for (var i = 0; i < n; i++)
                Assert.IsTrue(_visits[i].Index >= 0 && _visits[i].Index < counts[_visits[i].Team], "frame " + frame);
        }
    }

    [TestMethod]
    public void Walker_TheTeamsGrow_StateFollows()
    {
        Frame(0f, 5);

        var visits = Frame(2f, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5);

        Assert.IsTrue(visits.Count <= SwayWalker.MaxVisitsPerFrame);
        Assert.IsTrue(visits.All(v => v.Team == 0), "the nine new teams were seen for the first time on this frame: baseline only");
    }

    [TestMethod]
    public void Walker_NoTeams_NothingToDo()
    {
        Assert.AreEqual(0, _sut.Plan(2f, 0, new int[0], _visits));
        Assert.AreEqual(0, _sut.Plan(float.NaN, 1, new[] { 50 }, _visits), "a time that is not a number selects nothing");
    }

    [TestMethod]
    public void Walker_ATimeGoingBackwardsOrNaN_StartsNoPass()
    {
        Frame(10f, 20);

        Assert.AreEqual(0, Frame(5f, 20).Count);
        Assert.AreEqual(0, Frame(float.NaN, 20).Count);
    }

    [TestMethod]
    public void Walker_AShortVisitsBuffer_LimitsTheFrame()
    {
        var small = new SwayVisit[5];
        _sut.Plan(0f, 1, new[] { 100 }, small);

        Assert.AreEqual(5, _sut.Plan(2f, 1, new[] { 100 }, small));
    }

    [TestMethod]
    public void Walker_TheTeamServedFirstRotatesEachFrame_SoNoTeamStarves()
    {
        Frame(0f, 200, 200, 200);
        var firstTeams = new List<int>();
        for (var i = 0; i < 6; i++)
        {
            var visits = Frame(2f + i * 0.01f, 200, 200, 200);
            if (visits.Count > 0)
                firstTeams.Add(visits[0].Team);
        }

        Assert.IsTrue(firstTeams.Distinct().Count() >= 2, "teams: " + string.Join(",", firstTeams));
    }

    // The chieftain pass.

    [TestMethod]
    public void Pass_RunsOncePerTeam()
    {
        Assert.IsTrue(_sut.StartLeaderPass(0));
        Assert.IsFalse(_sut.StartLeaderPass(0), "a second start while it runs");
        var visits = new List<SwayVisit>();
        for (var f = 0; f < 5; f++)
            visits.AddRange(Frame(f * 0.1f, 100, 100));
        var leader = visits.Where(v => v.Kind == SwayVisitKind.Leader).ToList();

        Assert.AreEqual(100, leader.Count, "one visit for each soldier of team 0");
        Assert.IsTrue(leader.All(v => v.Team == 0));
        Assert.AreEqual(100, leader.Select(v => v.Index).Distinct().Count());
        Assert.IsFalse(_sut.StartLeaderPass(0), "never again in the mission, once it has run");
        Assert.IsTrue(_sut.StartLeaderPass(1), "another team has its own");
    }

    [TestMethod]
    public void Pass_RunsFromTheFirstFrame_WithoutWaitingForTheDriftBaseline()
    {
        _sut.StartLeaderPass(0);

        var visits = Frame(0f, 30);

        Assert.AreEqual(30, visits.Count);
        Assert.IsTrue(visits.All(v => v.Kind == SwayVisitKind.Leader && v.Elapsed == 0f));
    }

    [TestMethod]
    public void Pass_TakesTheSameBudgetAsTheDriftPasses()
    {
        _sut.StartLeaderPass(0);
        _sut.StartLeaderPass(1);
        var counts = new[] { 200, 200 };
        var total = 0;
        for (var f = 0; f < 10; f++)
        {
            var n = _sut.Plan(f * 0.03f, 2, counts, _visits);
            Assert.IsTrue(n <= SwayWalker.MaxVisitsPerFrame);
            total += n;
        }

        Assert.AreEqual(400, total, "both teams, 200 soldiers each");
    }

    [TestMethod]
    public void Pass_ForATeamWithNoSlot_IsRefused()
    {
        Assert.IsFalse(_sut.StartLeaderPass(-1));
        Assert.IsFalse(_sut.StartLeaderPass(SwayWalker.MaxTeams));
    }

    [TestMethod]
    public void Pass_TeamShrinksBetweenFrames_NoThrow()
    {
        _sut.StartLeaderPass(0);
        Assert.AreEqual(64, Frame(0f, 100).Count);

        Assert.AreEqual(0, Frame(0.03f, 20).Count);
    }
}
