using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;

// The poison of #1652 slice 9 as a store: hits are posted from any thread into a fixed inbox, the main thread moves them into 128 entries, and a tick once a
// second lowers each victim's health by his poison, never below one. A plain class stands in for the agent and a fake for the engine's side of it, so every
// rule has a test: the one entry for each victim (found by agent index, verified by reference), the table that replaces the entry with the least time left,
// the engine's setter that rounds a health up (the fraction a tick cannot write is carried), and the entries a dead or replaced agent leaves behind.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class PoisonStoreTests
{
    private const float Delta = 0.0001f;

    private sealed class FakeAgent
    {
    }

    private sealed class FakeWorld : IPoisonWorld<FakeAgent>
    {
        public Dictionary<FakeAgent, float> Health { get; } = new Dictionary<FakeAgent, float>();

        public HashSet<FakeAgent> Gone { get; } = new HashSet<FakeAgent>();

        public Dictionary<FakeAgent, float> Resist { get; } = new Dictionary<FakeAgent, float>();

        public int Writes { get; private set; }

        /// <summary>The engine's setter rounds a health up to a whole number (Agent.cs:1510, MathF.Ceiling), so the fake does.</summary>
        public bool RoundsUp { get; set; } = true;

        public bool IsLive(FakeAgent agent) => !Gone.Contains(agent);

        public float HealthOf(FakeAgent agent) => Health.TryGetValue(agent, out var health) ? health : 100f;

        public Dictionary<FakeAgent, float> WoundShare { get; } = new Dictionary<FakeAgent, float>();

        public float WoundShareOf(FakeAgent agent) => WoundShare.TryGetValue(agent, out var share) ? share : 1f;

        public float ResistPercentOf(FakeAgent agent) => Resist.TryGetValue(agent, out var percent) ? percent : 0f;

        public void SetHealth(FakeAgent agent, float health)
        {
            Writes++;
            Health[agent] = RoundsUp ? (float)System.Math.Ceiling(health) : health;
        }
    }

    private PoisonStore<FakeAgent> _store = null!;
    private FakeWorld _world = null!;

    [TestInitialize]
    public void Setup()
    {
        _store = new PoisonStore<FakeAgent>();
        _world = new FakeWorld();
    }

    private bool Hit(FakeAgent agent, int index, float dps = 2f, float seconds = 10f, float now = 0f)
    {
        var accepted = _store.Post(agent, index, dps, seconds);
        _store.Drain(now);
        return accepted;
    }

    [TestMethod]
    public void Hit_StartsAnEntry()
    {
        var a = new FakeAgent();

        Assert.IsTrue(Hit(a, 5, dps: 2f, seconds: 10f));

        Assert.AreEqual(1, _store.Active);
        Assert.IsTrue(_store.TryGetEntry(5, a, out var dps, out var remaining));
        Assert.AreEqual(2f, dps, Delta);
        Assert.AreEqual(10f, remaining, Delta);
        Assert.AreEqual(1, _store.Hits);
        Assert.AreEqual(1, _store.Victims);
        Assert.AreEqual(0, _store.Dropped);
        Assert.IsTrue(_store.HasWork);
    }

    [TestMethod]
    public void Hit_AnIndexOrNumberTheStoreCannotHold_IsRefusedAndNotCounted()
    {
        var a = new FakeAgent();

        Assert.IsFalse(_store.Post(null!, 5, 2f, 10f), "no agent");
        Assert.IsFalse(_store.Post(a, -1, 2f, 10f));
        Assert.IsFalse(_store.Post(a, PoisonStore<FakeAgent>.IndexSlots, 2f, 10f), "an agent index is at most 2046");
        foreach (var bad in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
        {
            Assert.IsFalse(_store.Post(a, 5, bad, 10f), "dps " + bad);
            Assert.IsFalse(_store.Post(a, 5, 2f, bad), "seconds " + bad);
        }
        _store.Drain(0f);

        Assert.AreEqual(0, _store.Hits);
        Assert.AreEqual(0, _store.Active);
        Assert.IsFalse(_store.HasWork);
    }

    [TestMethod]
    public void Hit_NothingHappensUntilTheMainThreadDrains_ButTheStoreHasWork()
    {
        var a = new FakeAgent();

        _store.Post(a, 5, 2f, 10f);

        Assert.AreEqual(0, _store.Active, "the hit sits in the inbox");
        Assert.IsTrue(_store.HasWork);
        Assert.AreEqual(1, _store.Hits, "a hit is counted when it is accepted");
    }

    [TestMethod]
    public void SecondHit_RefreshesTheEntry_TheHigherRateWinsAndTheTimeIsReset()
    {
        var a = new FakeAgent();
        Hit(a, 5, dps: 2f, seconds: 10f, now: 0f);
        _store.Tick(4f, _world);

        Hit(a, 5, dps: 3f, seconds: 12f, now: 4f);

        Assert.AreEqual(1, _store.Active, "one entry for one victim");
        _store.TryGetEntry(5, a, out var dps, out var remaining);
        Assert.AreEqual(3f, dps, Delta);
        Assert.AreEqual(12f, remaining, Delta);
        Assert.AreEqual(2, _store.Hits);
        Assert.AreEqual(1, _store.Victims, "a refresh starts nobody");
    }

    [TestMethod]
    public void TheSecondsLeft_RunDownBetweenTwoTicks_AndNeverUnderZero()
    {
        var a = new FakeAgent();
        Hit(a, 5, dps: 1f, seconds: 8f, now: 0f);
        _store.Tick(1f, _world);

        _store.Drain(1.5f);
        _store.TryGetEntry(5, a, out _, out var remaining);
        Assert.AreEqual(6.5f, remaining, Delta, "a frame between two ticks tells the time, so the bar does not stand still and jump");
        _store.Drain(20f);
        _store.TryGetEntry(5, a, out _, out remaining);
        Assert.AreEqual(0f, remaining, Delta);
    }

    [TestMethod]
    public void SecondHit_BetweenTwoTicks_HasItsWholeTime()
    {
        var a = new FakeAgent();
        Hit(a, 5, dps: 1f, seconds: 8f, now: 0f);
        _store.Tick(1f, _world);

        Hit(a, 5, dps: 1f, seconds: 8f, now: 1.75f);
        _store.Tick(2f, _world);

        _store.TryGetEntry(5, a, out _, out var remaining);
        Assert.AreEqual(7.75f, remaining, Delta, "the next tick takes the time since the last one, and the part before the hit is not the hit's");
    }

    [TestMethod]
    public void SecondHit_AWeakerOne_NeverLowersTheRateOrShortensTheTimeLeft()
    {
        var a = new FakeAgent();
        Hit(a, 5, dps: 5f, seconds: 30f, now: 0f);
        _store.Tick(2f, _world);

        Hit(a, 5, dps: 1f, seconds: 4f, now: 2f);

        _store.TryGetEntry(5, a, out var dps, out var remaining);
        Assert.AreEqual(5f, dps, Delta);
        Assert.AreEqual(28f, remaining, Delta, "30 seconds less the 2 that passed; the weaker hit's 4 do not cut it");
    }

    [TestMethod]
    public void FullTable_ReplacesTheEntryWithTheLeastTimeLeft_AndCountsItDropped()
    {
        var agents = new FakeAgent[PoisonStore<FakeAgent>.Capacity];
        for (var i = 0; i < agents.Length; i++)
        {
            agents[i] = new FakeAgent();
            Hit(agents[i], i, seconds: 20f + (i == 40 ? -15f : i));
        }
        Assert.AreEqual(PoisonStore<FakeAgent>.Capacity, _store.Active);
        Assert.AreEqual(0, _store.Dropped, "a full table is not a drop until a hit needs the room");
        var newcomer = new FakeAgent();

        Hit(newcomer, 900, seconds: 8f);

        Assert.AreEqual(PoisonStore<FakeAgent>.Capacity, _store.Active);
        Assert.AreEqual(1, _store.Dropped);
        Assert.IsFalse(_store.TryGetEntry(40, agents[40], out _, out _), "the one with 5 seconds left went");
        Assert.IsTrue(_store.TryGetEntry(900, newcomer, out _, out var remaining));
        Assert.AreEqual(8f, remaining, Delta);
        Assert.IsTrue(_store.TryGetEntry(41, agents[41], out _, out _), "every other entry stays");
        Assert.AreEqual(PoisonStore<FakeAgent>.Capacity + 1, _store.Victims);
    }

    [TestMethod]
    public void ARefreshAfterALongFrame_LeavesTheHitsOwnSeconds()
    {
        var a = new FakeAgent();
        Hit(a, 5, dps: 2f, seconds: 8f, now: 0f);

        Hit(a, 5, dps: 2f, seconds: 8f, now: 5f);
        _store.Tick(5f, _world);

        _store.TryGetEntry(5, a, out _, out var remaining);
        Assert.AreEqual(8f, remaining, Delta, "the tick takes at most two seconds at once, so the refresh may add no more");
    }

    [TestMethod]
    public void FullTable_AHitForAnAgentAlreadyInIt_IsARefreshAndDropsNobody()
    {
        var agents = new FakeAgent[PoisonStore<FakeAgent>.Capacity];
        for (var i = 0; i < agents.Length; i++)
        {
            agents[i] = new FakeAgent();
            Hit(agents[i], i);
        }

        Hit(agents[7], 7, dps: 9f);

        Assert.AreEqual(0, _store.Dropped);
        _store.TryGetEntry(7, agents[7], out var dps, out _);
        Assert.AreEqual(9f, dps, Delta);
    }

    [TestMethod]
    public void FullTable_TheReplacedAgentsIndexIsFree_SoANewHitForItStartsAgain()
    {
        var agents = new FakeAgent[PoisonStore<FakeAgent>.Capacity];
        for (var i = 0; i < agents.Length; i++)
        {
            agents[i] = new FakeAgent();
            Hit(agents[i], i, seconds: i == 3 ? 1f : 50f);
        }
        Hit(new FakeAgent(), 900, seconds: 8f);
        Assert.IsFalse(_store.TryGetEntry(3, agents[3], out _, out _));

        Hit(agents[3], 3, dps: 6f, seconds: 9f);

        Assert.IsTrue(_store.TryGetEntry(3, agents[3], out var dps, out var remaining));
        Assert.AreEqual(6f, dps, Delta);
        Assert.AreEqual(9f, remaining, Delta);
        Assert.AreEqual(PoisonStore<FakeAgent>.Capacity, _store.Active);
    }

    [TestMethod]
    public void ReusedIndex_AnotherAgent_NoInheritedPoison()
    {
        var old = new FakeAgent();
        var tenant = new FakeAgent();
        Hit(old, 7, dps: 5f, seconds: 30f);

        Hit(tenant, 7, dps: 1f, seconds: 2f);

        Assert.IsFalse(_store.TryGetEntry(7, old, out _, out _), "the old agent no longer holds the index's entry");
        Assert.IsTrue(_store.TryGetEntry(7, tenant, out var dps, out var remaining));
        Assert.AreEqual(1f, dps, Delta, "the new tenant starts from his own hit, not the old one's rate");
        Assert.AreEqual(2f, remaining, Delta);
        Assert.AreEqual(1, _store.Active);
        Assert.AreEqual(2, _store.Victims);
        Assert.AreEqual(0, _store.Dropped, "a dead agent's entry going is no drop");
    }

    [TestMethod]
    public void ReusedIndex_AskingForAnEntryWithTheWrongObject_FindsNothing()
    {
        Hit(new FakeAgent(), 7);

        Assert.IsFalse(_store.TryGetEntry(7, new FakeAgent(), out _, out _));
    }

    [TestMethod]
    public void Tick_LowersHealthByTheRateTimesTheSeconds_NeverBelowOne()
    {
        var a = new FakeAgent();
        _world.Health[a] = 100f;
        Hit(a, 5, dps: 4f, seconds: 10f, now: 0f);

        _store.Tick(1f, _world);

        Assert.AreEqual(96f, _world.Health[a], Delta);
        Assert.AreEqual(1, _store.Ticks);
        Assert.AreEqual(4.0, _store.HealthRemoved, 0.001);

        _world.Health[a] = 3f;
        _store.Tick(2f, _world);

        Assert.AreEqual(1f, _world.Health[a], Delta, "poison never kills");
        Assert.AreEqual(2, _store.Ticks);
        Assert.AreEqual(6.0, _store.HealthRemoved, 0.001, "the health that was really taken: 4, then 2");
    }

    [TestMethod]
    public void Tick_AVictimAtOneHealth_IsNotWrittenAndNotCounted()
    {
        var a = new FakeAgent();
        _world.Health[a] = 1f;
        Hit(a, 5, dps: 4f);

        _store.Tick(1f, _world);

        Assert.AreEqual(1f, _world.Health[a], Delta);
        Assert.AreEqual(0, _world.Writes);
        Assert.AreEqual(0, _store.Ticks);
        Assert.AreEqual(1, _store.Active, "he is still poisoned; the next real blow kills him");
    }

    [TestMethod]
    public void Tick_AFractionOfAPoint_IsCarriedBecauseTheSetterRoundsHealthUp()
    {
        var a = new FakeAgent();
        _world.Health[a] = 100f;
        Hit(a, 5, dps: 0.5f, seconds: 30f);

        _store.Tick(1f, _world);
        Assert.AreEqual(100f, _world.Health[a], Delta, "half a point is under what the setter can keep: it would round 99.5 back up to 100");
        Assert.AreEqual(0, _world.Writes);
        Assert.AreEqual(0, _store.Ticks);

        _store.Tick(2f, _world);

        Assert.AreEqual(99f, _world.Health[a], Delta, "the two halves are one point");
        Assert.AreEqual(1, _store.Ticks);
        Assert.AreEqual(1.0, _store.HealthRemoved, 0.001);
    }

    [TestMethod]
    public void Tick_TheRemainderOfAWholePoint_StaysForTheNextTick()
    {
        var a = new FakeAgent();
        _world.Health[a] = 100f;
        Hit(a, 5, dps: 1.5f, seconds: 30f);

        _store.Tick(1f, _world);
        Assert.AreEqual(99f, _world.Health[a], Delta, "1.5 is one point and half is kept");

        _store.Tick(2f, _world);
        Assert.AreEqual(97f, _world.Health[a], Delta, "the half and the next 1.5 are two points");
    }

    [TestMethod]
    public void Tick_TheResistScalesTheRate_ANegativeOneRaisesIt()
    {
        var a = new FakeAgent();
        var b = new FakeAgent();
        var c = new FakeAgent();
        _world.Resist[a] = 50f;
        _world.Resist[b] = -100f;
        _world.Resist[c] = 100f;
        Hit(a, 1, dps: 4f);
        Hit(b, 2, dps: 4f);
        Hit(c, 3, dps: 4f);

        _store.Tick(1f, _world);

        Assert.AreEqual(98f, _world.Health[a], Delta, "half the rate");
        Assert.AreEqual(92f, _world.Health[b], Delta, "twice the rate");
        Assert.IsFalse(_world.Health.ContainsKey(c), "a full resistance writes nothing");
        Assert.AreEqual(2, _store.Ticks);
    }

    [TestMethod]
    public void Tick_TheManTakesHisShareOfThePoison()
    {
        var player = new FakeAgent();
        _world.WoundShare[player] = 0.5f;
        Hit(player, 5, dps: 4f, seconds: 10f);

        _store.Tick(1f, _world);
        _store.Tick(2f, _world);

        Assert.AreEqual(96f, _world.HealthOf(player), Delta, "4 a second, half of it, for 2 s");
    }

    [TestMethod]
    public void ResistFactor_IsOneLessThePercent_NeverBelowZero_AndOneForNoNumber()
    {
        Assert.AreEqual(1f, PoisonRules.ResistFactor(0f), Delta);
        Assert.AreEqual(0.5f, PoisonRules.ResistFactor(50f), Delta);
        Assert.AreEqual(4f, PoisonRules.ResistFactor(-300f), Delta);
        Assert.AreEqual(0f, PoisonRules.ResistFactor(100f), Delta);
        Assert.AreEqual(0f, PoisonRules.ResistFactor(500f), Delta);
        Assert.AreEqual(1f, PoisonRules.ResistFactor(float.NaN), Delta);
    }

    [TestMethod]
    public void Tick_AFrameThatRanLong_IsCappedAtTwoSeconds()
    {
        var a = new FakeAgent();
        _world.Health[a] = 100f;
        Hit(a, 5, dps: 1f, seconds: 60f, now: 0f);

        _store.Tick(100f, _world);

        Assert.AreEqual(98f, _world.Health[a], Delta, "two seconds of poison, not a hundred");
        _store.TryGetEntry(5, a, out _, out var remaining);
        Assert.AreEqual(58f, remaining, Delta);
    }

    [TestMethod]
    public void Tick_TwiceAtOneTime_DoesNothingTheSecondTime()
    {
        var a = new FakeAgent();
        _world.Health[a] = 100f;
        Hit(a, 5, dps: 4f, now: 0f);
        _store.Tick(1f, _world);

        _store.Tick(1f, _world);
        _store.Tick(float.NaN, _world);

        Assert.AreEqual(96f, _world.Health[a], Delta);
    }

    [TestMethod]
    public void Tick_AnEntryWhoseTimeRunsOut_IsFreed_AndPaysOnlyForTheTimeItHad()
    {
        var a = new FakeAgent();
        _world.Health[a] = 100f;
        Hit(a, 5, dps: 4f, seconds: 1.5f, now: 0f);

        _store.Tick(2f, _world);

        Assert.AreEqual(94f, _world.Health[a], Delta, "1.5 seconds at 4 a second, not two");
        Assert.AreEqual(0, _store.Active);
        Assert.IsFalse(_store.TryGetEntry(5, a, out _, out _));
        Assert.IsFalse(_store.HasWork);
    }

    [TestMethod]
    public void Tick_ADeadOrReplacedAgent_IsFreedAndNeverWritten()
    {
        var a = new FakeAgent();
        _world.Health[a] = 100f;
        Hit(a, 5, dps: 4f);
        _world.Gone.Add(a);

        _store.Tick(1f, _world);

        Assert.AreEqual(0, _world.Writes);
        Assert.AreEqual(0, _store.Active);
        Assert.AreEqual(0, _store.Ticks);
    }

    [TestMethod]
    public void Tick_AVictimWhoIsDying_IsFreedWithoutAWrite()
    {
        var a = new FakeAgent();
        var b = new FakeAgent();
        _world.Health[a] = 0f;
        _world.Health[b] = float.NaN;
        Hit(a, 5);
        Hit(b, 6);

        _store.Tick(1f, _world);

        Assert.AreEqual(0, _world.Writes);
        Assert.AreEqual(0, _store.Active);
    }

    [TestMethod]
    public void Tick_AFreedEntrysIndex_CanBePoisonedAgain()
    {
        var a = new FakeAgent();
        Hit(a, 5, seconds: 1f);
        _store.Tick(2f, _world);

        Hit(a, 5, dps: 7f, seconds: 3f, now: 2f);

        Assert.IsTrue(_store.TryGetEntry(5, a, out var dps, out _));
        Assert.AreEqual(7f, dps, Delta);
        Assert.AreEqual(2, _store.Victims);
    }

    [TestMethod]
    public void Tick_ANewHitStartsItsClockWhereItWasDrained_NotAtTheLastTick()
    {
        var a = new FakeAgent();
        _world.Health[a] = 100f;
        _store.Tick(10f, _world);

        Hit(a, 5, dps: 4f, seconds: 30f, now: 10.9f);
        _store.Tick(11f, _world);

        Assert.AreEqual(100f, _world.Health[a], Delta, "0.1 second of poison is 0.4, under a whole point");
    }

    [TestMethod]
    public void Clear_AtMissionEnd_EmptiesEverythingAndLetsEveryAgentGo()
    {
        var a = new FakeAgent();
        Hit(a, 5);
        _store.Post(new FakeAgent(), 6, 2f, 10f);

        _store.Clear();

        Assert.AreEqual(0, _store.Active);
        Assert.IsFalse(_store.HasWork);
        Assert.AreEqual(0, _store.Hits);
        Assert.AreEqual(0, _store.Victims);
        Assert.AreEqual(0, _store.Ticks);
        Assert.AreEqual(0, _store.Dropped);
        Assert.AreEqual(0.0, _store.HealthRemoved);
        Assert.IsFalse(_store.TryGetEntry(5, a, out _, out _));
        _store.Drain(0f);
        Assert.AreEqual(0, _store.Active, "the pending hit went too");
        Hit(a, 5);
        Assert.AreEqual(1, _store.Victims, "the index starts clean");
    }

    [TestMethod]
    public void Post_MoreHitsThanTheInboxHoldsBetweenDrains_RefusesTheRestAndCountsThemDropped()
    {
        for (var i = 0; i < PoisonStore<FakeAgent>.Capacity; i++)
            Assert.IsTrue(_store.Post(new FakeAgent(), i, 2f, 10f));

        Assert.IsFalse(_store.Post(new FakeAgent(), 999, 2f, 10f));

        Assert.AreEqual(PoisonStore<FakeAgent>.Capacity, _store.Hits);
        Assert.AreEqual(1, _store.Dropped);
        _store.Drain(0f);
        Assert.AreEqual(PoisonStore<FakeAgent>.Capacity, _store.Active, "what was accepted is all there");
    }

    [TestMethod]
    public void Post_FromManyThreads_LosesNoAcceptedHit()
    {
        var agents = new FakeAgent[PoisonStore<FakeAgent>.Capacity];
        for (var i = 0; i < agents.Length; i++)
            agents[i] = new FakeAgent();
        var accepted = 0;

        System.Threading.Tasks.Parallel.For(0, agents.Length, i =>
        {
            if (_store.Post(agents[i], i, 2f, 10f))
                System.Threading.Interlocked.Increment(ref accepted);
        });
        _store.Drain(0f);

        Assert.AreEqual(agents.Length, accepted);
        Assert.AreEqual(accepted, _store.Active);
        Assert.AreEqual(accepted, _store.Hits);
    }

    [TestMethod]
    public void StandDown_LetsEverySoldierGo_KeepsTheHitCount_AndClearForgetsIt()
    {
        var store = _store;
        Assert.IsTrue(Hit(new FakeAgent(), 5, 1.5f, 8f));

        store.StandDown();

        Assert.IsTrue(store.StoodDown);
        Assert.AreEqual(1, store.Hits, "the check line still says what happened before the throw");
        Assert.IsFalse(store.HasWork);

        store.Clear();

        Assert.IsFalse(store.StoodDown, "the next mission starts clean");
    }
}
