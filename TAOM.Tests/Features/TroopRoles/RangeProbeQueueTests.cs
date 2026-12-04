using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.MissionPerf;
using TAOM.Features.TroopRoles.Domain;

// The queue of longbowmen built after the Troop Roles gate whose range the #1680 check line can still read. Soldiers and troops are strings and the engine
// is a fake world, so each guard of Offer and each branch of Tick is reached without a game.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class RangeProbeQueueTests
{
    private const string Dale = "dale_longbowman";
    private const string Mirkwood = "mirkwood_sentinels";

    private sealed class FakeWorld : IRangeProbeWorld<string>
    {
        public bool Wanted { get; set; } = true;
        public HashSet<string> Gone { get; } = new();
        public HashSet<string> BowInHand { get; } = new();
        public List<string> Probed { get; } = new();
        public int WantedReads { get; private set; }

        bool IRangeProbeWorld<string>.Wanted
        {
            get
            {
                WantedReads++;
                return Wanted;
            }
        }

        public bool IsAlive(string agent) => !Gone.Contains(agent);

        public bool IsReady(string agent) => BowInHand.Contains(agent);

        public void Probe(string agent) => Probed.Add(agent);
    }

    /// <summary>A queue with each soldier offered as the only one of his own troop.</summary>
    private static RangeProbeQueue<string> Queue(params string[] soldiers)
    {
        var queue = new RangeProbeQueue<string>();
        foreach (var soldier in soldiers)
            Assert.IsTrue(Offer(queue, soldier, soldier), soldier);
        return queue;
    }

    private static bool Offer(RangeProbeQueue<string> queue, string soldier, string troop) => queue.Offer(soldier, troop, live: true, rangePercent: 12f, wanted: true);

    [TestMethod]
    public void Offer_ALongbowmanBuiltWhileTheGateIsOpen_IsQueued()
    {
        var queue = new RangeProbeQueue<string>();

        Assert.IsTrue(Offer(queue, "dale 1", Dale));

        Assert.AreEqual(1, queue.Count);
    }

    [TestMethod]
    public void Offer_BeforeTheGateIsLive_QueuesNoOne_BecauseTheGateRefreshReadsTheSoldiersOnTheFieldWithTheirBowInHand()
    {
        var queue = new RangeProbeQueue<string>();

        Assert.IsFalse(queue.Offer("dale 1", Dale, live: false, rangePercent: 12f, wanted: true));

        Assert.AreEqual(0, queue.Count);
    }

    [DataTestMethod]
    [DataRow(0f)]
    [DataRow(-5f)]
    [DataRow(float.NaN)]
    public void Offer_ASoldierWithNoRangePercent_IsNotQueued(float rangePercent)
    {
        var queue = new RangeProbeQueue<string>();

        Assert.IsFalse(queue.Offer("lorien 1", "lorien_gl_archer", live: true, rangePercent: rangePercent, wanted: true));

        Assert.AreEqual(0, queue.Count);
    }

    [TestMethod]
    public void Offer_AfterARangeHasGrown_QueuesNoOne()
    {
        var queue = new RangeProbeQueue<string>();

        Assert.IsFalse(queue.Offer("dale 1", Dale, live: true, rangePercent: 12f, wanted: false));

        Assert.AreEqual(0, queue.Count);
    }

    [TestMethod]
    public void Offer_ANullSoldierOrANullTroop_IsNotQueued()
    {
        var queue = new RangeProbeQueue<string>();

        Assert.IsFalse(queue.Offer(null!, Dale, live: true, rangePercent: 12f, wanted: true), "no soldier");
        Assert.IsFalse(queue.Offer("dale 1", null!, live: true, rangePercent: 12f, wanted: true), "no troop");

        Assert.AreEqual(0, queue.Count);
    }

    [TestMethod]
    public void Offer_UpToTheCapacity_KeepsOneSoldierOfEachTroop_AndRefusesTheNextTroop()
    {
        var queue = Queue("a", "b", "c", "d");

        Assert.AreEqual(RangeProbeQueue<string>.Capacity, queue.Count);
        Assert.IsFalse(Offer(queue, "e", "e"), "a full queue takes no more");
        Assert.AreEqual(RangeProbeQueue<string>.Capacity, queue.Count);
    }

    [TestMethod]
    public void Offer_ASecondSoldierOfATroopThatWaits_IsNotQueued_SoFourOfOneTroopCannotKeepAnotherTroopOut()
    {
        var queue = new RangeProbeQueue<string>();
        Assert.IsTrue(Offer(queue, "mirkwood 1", Mirkwood));

        Assert.IsFalse(Offer(queue, "mirkwood 2", Mirkwood), "a troop on its bow's speed floor takes one place");
        Assert.IsFalse(Offer(queue, "mirkwood 1", Mirkwood), "one soldier is read once");
        Assert.IsTrue(Offer(queue, "dale 1", Dale), "the Dale longbowman built in the same spawn still finds a place");

        Assert.AreEqual(2, queue.Count);
    }

    [TestMethod]
    public void Tick_OnAnEmptyQueue_AsksTheWorldNothing()
    {
        var world = new FakeWorld();

        new RangeProbeQueue<string>().Tick(world);

        Assert.AreEqual(0, world.WantedReads);
        Assert.AreEqual(0, world.Probed.Count);
    }

    [TestMethod]
    public void Tick_WhenNoReadingIsWantedAnyMore_EmptiesTheQueue_AndProbesNoOne()
    {
        var queue = Queue("a", "b");
        var world = new FakeWorld { Wanted = false };
        world.BowInHand.Add("a");

        queue.Tick(world);

        Assert.AreEqual(0, queue.Count);
        Assert.AreEqual(0, world.Probed.Count);
    }

    [TestMethod]
    public void Tick_DropsASoldierWhoIsGone_ProbesTheFirstOneWithHisBowInHand_AndDropsHim_OneProbeATick()
    {
        var queue = Queue("gone", "sword", "bow1", "bow2");
        var world = new FakeWorld();
        world.Gone.Add("gone");
        world.BowInHand.Add("bow1");
        world.BowInHand.Add("bow2");

        queue.Tick(world);

        CollectionAssert.AreEqual(new[] { "bow1" }, world.Probed, "two stat updates a probe: one soldier a frame");
        Assert.AreEqual(2, queue.Count, "the dead soldier and the one probed are dropped; the swordsman and bow2 wait");

        queue.Tick(world);

        CollectionAssert.AreEqual(new[] { "bow1", "bow2" }, world.Probed);
        Assert.AreEqual(1, queue.Count);
    }

    [TestMethod]
    public void Tick_ASoldierWithoutHisBowInHand_StaysUntilHeDrawsIt()
    {
        var queue = Queue("a");
        var world = new FakeWorld();

        queue.Tick(world);

        Assert.AreEqual(0, world.Probed.Count);
        Assert.AreEqual(1, queue.Count);

        world.BowInHand.Add("a");
        queue.Tick(world);

        CollectionAssert.AreEqual(new[] { "a" }, world.Probed);
        Assert.AreEqual(0, queue.Count);
    }

    [TestMethod]
    public void Tick_AProbeFreesItsPlaceAndItsTroop_SoALongbowmanBuiltLaterCanBeQueued()
    {
        var queue = new RangeProbeQueue<string>();
        Assert.IsTrue(Offer(queue, "dale 1", Dale));
        Assert.IsTrue(Offer(queue, "b", "b"));
        Assert.IsTrue(Offer(queue, "c", "c"));
        Assert.IsTrue(Offer(queue, "d", "d"));
        var world = new FakeWorld();
        world.BowInHand.Add("dale 1");

        queue.Tick(world);

        Assert.IsTrue(Offer(queue, "dale 2", Dale), "a reinforcement of the troop just read");
        Assert.AreEqual(RangeProbeQueue<string>.Capacity, queue.Count);
    }

    [TestMethod]
    public void StandDown_EmptiesTheQueue_RefusesEverySoldierForTheMission_AndClearLiftsIt()
    {
        var queue = Queue("a", "b");

        queue.StandDown();

        Assert.AreEqual(0, queue.Count);
        Assert.IsTrue(queue.StoodDown);
        Assert.IsFalse(Offer(queue, "c", "c"), "nothing is queued that no probe drains");

        queue.Clear();

        Assert.IsFalse(queue.StoodDown);
        Assert.IsTrue(Offer(queue, "c", "c"), "the next mission queues again");
    }

    [TestMethod]
    public void Clear_EmptiesTheQueue_ForTheNextMission()
    {
        var queue = Queue("a", "b");

        queue.Clear();

        Assert.AreEqual(0, queue.Count);
        var world = new FakeWorld();
        world.BowInHand.Add("a");
        queue.Tick(world);
        Assert.AreEqual(0, world.Probed.Count);
        Assert.IsTrue(Offer(queue, "a", "a"), "a cleared queue holds no troop either");
    }

    [TestMethod]
    public void OfferAndTick_AllocateNothing()
    {
        Assert.IsTrue(AllocationCounter.Available, "without the counter this test proves nothing");
        var soldiers = new[] { "a", "b", "c", "d", "e" };
        var world = new FakeWorld(); // no bow in hand: the steady case of four who wait all battle
        var queue = new RangeProbeQueue<string>();
        foreach (var soldier in soldiers)
            Offer(queue, soldier, soldier);
        queue.Tick(world);
        queue.Clear();

        // A collection that another thread starts gives back the rest of this thread's 8 KB block, and the counter then counts it. What the path allocates shows in every run.
        var allocated = long.MaxValue;
        for (var run = 1; run <= 5 && allocated != 0; run++)
        {
            queue.Clear();
            var before = AllocationCounter.ReadOrZero();
            foreach (var soldier in soldiers)
                Offer(queue, soldier, soldier);
            for (var frame = 0; frame < 1000; frame++)
                queue.Tick(world);
            allocated = System.Math.Min(allocated, AllocationCounter.ReadOrZero() - before);
        }

        Assert.AreEqual(0, allocated, "bytes for 5 offers and 1000 frames of four soldiers who wait");
        Assert.AreEqual(RangeProbeQueue<string>.Capacity, queue.Count);
    }
}
