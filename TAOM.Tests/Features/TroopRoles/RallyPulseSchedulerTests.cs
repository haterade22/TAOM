using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;

// The rally aura's clock (#1649): which sources pulse on a frame. It touches no engine type, so the interval, the
// per-frame budget, the catch-up bound and the pruning are plain tests. Sources here are strings, held by reference.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class RallyPulseSchedulerTests
{
    private const float Delta = 0.0001f;

    private readonly RallyPulseScheduler<object> _sut = new RallyPulseScheduler<object>();
    private readonly List<RallyPulseScheduler<object>.Due> _due = new List<RallyPulseScheduler<object>.Due>();

    private static List<object> Sources(int count) => Enumerable.Range(0, count).Select(i => new object()).ToList();

    private void AddAll(IEnumerable<object> sources, float now)
    {
        foreach (var source in sources)
            _sut.Add(source, now);
    }

    [TestMethod]
    public void Scheduler_PulsesEachSourceOncePerSecond()
    {
        var sources = Sources(3);
        AddAll(sources, now: 0f);
        var pulses = sources.ToDictionary(s => s, s => 0);

        // 10 seconds at 20 frames a second.
        for (var frame = 1; frame <= 200; frame++)
        {
            _sut.SelectDue(frame * 0.05f, _due);
            foreach (var due in _due)
                pulses[due.Source]++;
        }

        foreach (var pair in pulses)
            Assert.AreEqual(10, pair.Value, 1, "a source pulses once a second, give or take the one at the edge of the run");
    }

    [TestMethod]
    public void Scheduler_NothingIsDueBeforeItsFirstOffset_AndEverySourceByTheEndOfTheInterval()
    {
        var sources = Sources(2);
        AddAll(sources, now: 5f);

        _sut.SelectDue(5.8f, _due);
        Assert.AreEqual(0, _due.Count, "the second source's offset is a tenth of a second: it is due at 5.9, not before");
        _sut.SelectDue(5.95f, _due);
        Assert.AreEqual(1, _due.Count);
        Assert.AreSame(sources[1], _due[0].Source);
        _sut.SelectDue(6f, _due);
        Assert.AreEqual(1, _due.Count, "the first source has no offset, so it waits the whole interval");
        Assert.AreSame(sources[0], _due[0].Source);
    }

    [TestMethod]
    public void Scheduler_SourcesRegisteredTogether_FallDueInDifferentFrames()
    {
        AddAll(Sources(9), now: 0f);
        var framesWithAPulse = 0;
        var mostInOneFrame = 0;

        // One second at 20 frames a second: nine sources would all land on the last frame without an offset.
        for (var frame = 1; frame <= 21; frame++)
        {
            _sut.SelectDue(frame * 0.05f, _due);
            if (_due.Count > 0)
                framesWithAPulse++;
            mostInOneFrame = System.Math.Max(mostInOneFrame, _due.Count);
        }

        Assert.IsTrue(framesWithAPulse >= 8, "the nine sources fall due in at least eight different frames, not one: " + framesWithAPulse);
        Assert.IsTrue(mostInOneFrame <= 2, "no frame carries more than two of them: " + mostInOneFrame);
    }

    [TestMethod]
    public void Scheduler_NoSourceWaitsLongerThanTheInterval_ForItsFirstPulseOrAfter()
    {
        var sources = Sources(20);
        AddAll(sources, now: 0f);
        var last = sources.ToDictionary(s => s, s => 0f);
        var worstGap = 0f;
        var maxPerFrame = 0;

        for (var frame = 1; frame <= 100; frame++)
        {
            var now = frame * 0.05f;
            _sut.SelectDue(now, _due);
            maxPerFrame = System.Math.Max(maxPerFrame, _due.Count);
            foreach (var due in _due)
            {
                worstGap = System.Math.Max(worstGap, now - last[due.Source]);
                last[due.Source] = now;
            }
        }

        Assert.IsTrue(worstGap <= RallyPulseScheduler<object>.IntervalSeconds + 0.05f + 0.001f,
            "the longest wait, from registering or from the last pulse, is the interval plus one frame: " + worstGap);
        Assert.IsTrue(last.Values.All(t => t > 3.9f), "every source kept pulsing through the five seconds");
        Assert.IsTrue(maxPerFrame <= RallyPulseScheduler<object>.MaxQueriesPerFrame);
    }

    [TestMethod]
    public void Scheduler_AFirstPulse_CarriesOnlyTheTimeSinceTheSourceRegistered()
    {
        var sources = Sources(3);
        AddAll(sources, now: 10f);

        _sut.SelectDue(10.95f, _due);

        Assert.AreEqual(2, _due.Count, "the second and third sources are due at 10.9 and 10.8");
        foreach (var due in _due)
            Assert.IsTrue(due.Elapsed < 1f - 0.04f, "an early first pulse is not given a whole second of rally: " + due.Elapsed);
        Assert.AreEqual(0.95f, _due.Single(d => ReferenceEquals(d.Source, sources[1])).Elapsed, 0.001f);
    }

    [TestMethod]
    public void Scheduler_ASourceRegisteredLater_GetsTheNextOffsetNotTheFirst()
    {
        var first = new object();
        var second = new object();
        _sut.Add(first, 0f);
        _sut.SelectDue(1f, _due);
        _sut.Add(second, 1f);

        _sut.SelectDue(1.95f, _due);

        Assert.AreEqual(1, _due.Count);
        Assert.AreSame(second, _due[0].Source, "it took the second offset, so it is due 0.9 s on");
    }

    [TestMethod]
    public void Scheduler_CapsQueriesPerFrame()
    {
        var sources = Sources(20);
        AddAll(sources, now: 0f);

        _sut.SelectDue(1f, _due);

        Assert.AreEqual(RallyPulseScheduler<object>.MaxQueriesPerFrame, _due.Count);
        Assert.AreEqual(8, RallyPulseScheduler<object>.MaxQueriesPerFrame);
    }

    [TestMethod]
    public void Scheduler_CapsQueriesPerFrame_AndServesTheRestOnTheNextFramesInTurn()
    {
        var sources = Sources(20);
        AddAll(sources, now: 0f);
        var seen = new List<object>();

        for (var frame = 0; frame < 3; frame++)
        {
            _sut.SelectDue(1f + frame * 0.01f, _due);
            seen.AddRange(_due.Select(d => d.Source));
        }

        Assert.AreEqual(20, seen.Count, "8, then 8, then the last 4");
        Assert.AreEqual(20, seen.Distinct().Count(), "no source twice, none missed");
    }

    [TestMethod]
    public void Scheduler_CapsElapsedAtOneSecond()
    {
        var source = new object();
        _sut.Add(source, now: 0f);

        _sut.SelectDue(30f, _due);

        Assert.AreEqual(1, _due.Count);
        Assert.AreEqual(1f, _due[0].Elapsed, Delta, "a long gap is one second of rally, not thirty");
    }

    [TestMethod]
    public void Scheduler_AFrameThatHitsTheIntervalExactly_CarriesOneSecond()
    {
        _sut.Add(new object(), now: 0f);
        _sut.SelectDue(1f, _due);

        Assert.AreEqual(1f, _due[0].Elapsed, Delta);
        _sut.SelectDue(1.9f, _due);
        Assert.AreEqual(0, _due.Count, "a source that pulsed at 1 waits until 2");
        _sut.SelectDue(2.4f, _due);
        Assert.AreEqual(1f, _due[0].Elapsed, Delta, "1.4 s since its pulse, capped");
    }

    [TestMethod]
    public void Scheduler_PrunesRemovedSources()
    {
        var gone = new object();
        var kept = new object();
        _sut.Add(gone, 0f);
        _sut.Add(kept, 0f);

        var removed = _sut.RemoveWhere(s => ReferenceEquals(s, gone));
        _sut.SelectDue(1f, _due);

        Assert.AreEqual(1, removed);
        Assert.AreEqual(1, _sut.Count);
        Assert.AreEqual(1, _due.Count);
        Assert.AreSame(kept, _due[0].Source);
    }

    [TestMethod]
    public void Scheduler_PruningEverySource_LeavesNothingDue()
    {
        AddAll(Sources(3), 0f);

        Assert.AreEqual(3, _sut.RemoveWhere(s => true));
        _sut.SelectDue(5f, _due);

        Assert.AreEqual(0, _due.Count);
        Assert.AreEqual(0, _sut.Count);
    }

    [TestMethod]
    public void Scheduler_ASourceAddedTwice_IsOneSource()
    {
        var source = new object();

        Assert.IsTrue(_sut.Add(source, 0f));
        Assert.IsFalse(_sut.Add(source, 0f));
        Assert.IsFalse(_sut.Add(null!, 0f));

        Assert.AreEqual(1, _sut.Count);
    }

    [TestMethod]
    public void Scheduler_NaNTime_SelectsNothing()
    {
        AddAll(Sources(2), now: 0f);

        _sut.SelectDue(float.NaN, _due);

        Assert.AreEqual(0, _due.Count);
    }

    [TestMethod]
    public void Scheduler_TimeThatRanBackwards_SelectsNothing()
    {
        AddAll(Sources(2), now: 10f);

        _sut.SelectDue(3f, _due);

        Assert.AreEqual(0, _due.Count);
    }

    [TestMethod]
    public void Scheduler_Clear_ForgetsEverySource()
    {
        AddAll(Sources(2), 0f);

        _sut.Clear();
        _sut.SelectDue(5f, _due);

        Assert.AreEqual(0, _sut.Count);
        Assert.AreEqual(0, _due.Count);
    }

    [TestMethod]
    public void Round_StartsAtTheFirstPulse_AndAgainAfterASecond()
    {
        Assert.IsTrue(_sut.StartsRound(5f), "the first pulse opens a round");
        Assert.IsFalse(_sut.StartsRound(5.4f));
        Assert.IsFalse(_sut.StartsRound(5.99f));
        Assert.IsTrue(_sut.StartsRound(6f), "a second on, the next round");
        Assert.IsFalse(_sut.StartsRound(6.5f));
    }

    [TestMethod]
    public void Round_NaNTime_StartsARound()
    {
        // The set of allies already rallied is then cleared, which is the safe side: it can only lift the skip.
        Assert.IsTrue(_sut.StartsRound(float.NaN));
    }

    [TestMethod]
    public void Restart_SourcesAddedTogetherBeforeTheBattle_FallDueOneAFrameAcrossTheFirstSecond()
    {
        var scheduler = new RallyPulseScheduler<object>();
        for (var i = 0; i < 9; i++)
            scheduler.Add(new object(), 0f);
        var due = new List<RallyPulseScheduler<object>.Due>();

        scheduler.Restart(4.4f);

        scheduler.SelectDue(4.45f, due);
        Assert.AreEqual(0, due.Count, "nobody pulses in the battle's first frame");
        var total = 0;
        for (var tenth = 2; tenth <= 10; tenth++)
        {
            scheduler.SelectDue(4.4f + tenth * 0.1f + 0.01f, due);
            Assert.AreEqual(1, due.Count, "one source at " + tenth + " tenths");
            total += due.Count;
        }
        Assert.AreEqual(9, total);
    }
}
