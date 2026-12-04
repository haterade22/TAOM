using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;

// The slow of #1690 slice 3: a hit on a rider or on his mount takes speed from the mount, and a frame asks the engine for the stat update that writes it. A plain class
// stands in for the agent. The fake engine keeps for each mount the percent that its last stat update read, as the real one does: between two updates nothing changes.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class RoleEffectSlowTests
{
    private static readonly StackTrait Spear = new StackTrait(30f, 45f, 5f);
    private static readonly StackTrait Javelin = new StackTrait(30f, 30f, 4f);
    private static readonly StackTrait Bleed = new StackTrait(0.5f, 1f, 6f);

    private static readonly FakeAgent Foe = new FakeAgent(-1);

    private sealed class FakeAgent
    {
        public FakeAgent(int index) => Index = index;

        public int Index { get; }
    }

    private sealed class FakeWorld : IRoleEffectWorld<FakeAgent>
    {
        private readonly RoleEffectStore<FakeAgent> _store;

        public FakeWorld(RoleEffectStore<FakeAgent> store) => _store = store;

        public HashSet<FakeAgent> Gone { get; } = new HashSet<FakeAgent>();

        public HashSet<FakeAgent> Friends { get; } = new HashSet<FakeAgent>();

        public HashSet<FakeAgent> Heavy { get; } = new HashSet<FakeAgent>();

        /// <summary>What each stat update of this frame read, in their order.</summary>
        public List<(FakeAgent Mount, float Percent)> Updates { get; } = new List<(FakeAgent, float)>();

        public bool CanAffect(FakeAgent agent) => !Gone.Contains(agent);

        public bool AreEnemies(FakeAgent attacker, FakeAgent victim) => !Friends.Contains(victim);

        public bool IsPlayer(FakeAgent agent) => false;

        public bool CanUnsteady(FakeAgent agent) => true;

        public float HealthOf(FakeAgent agent) => 100f;

        public void SetHealth(FakeAgent agent, float health)
        {
        }

        public float WoundShareOf(FakeAgent agent) => 1f;

        public float PoisonPercentOf(FakeAgent agent) => 0f;

        public float MoraleOf(FakeAgent agent) => 50f;

        public float MoraleLossOf(FakeAgent agent, float fear) => fear;

        public void LowerMorale(FakeAgent agent, float by)
        {
        }

        public bool BehindShieldWall(FakeAgent man, bool shieldStoppedIt) => false;

        public bool CanSlow(FakeAgent mount) => CanRebuild(mount) && !Heavy.Contains(mount);

        public bool CanRebuild(FakeAgent mount) => !Gone.Contains(mount);

        public void RebuildSpeed(FakeAgent mount) => Updates.Add((mount, _store.SlowOf(mount.Index, mount)));

        public void CountUse(FakeAgent attacker, EffectMark mark)
        {
        }

        public void EffectStarted(FakeAgent attacker, EffectMark mark)
        {
        }
    }

    private RoleEffectStore<FakeAgent> _store = null!;
    private FakeWorld _world = null!;

    [TestInitialize]
    public void Setup()
    {
        _store = new RoleEffectStore<FakeAgent>();
        _world = new FakeWorld(_store);
    }

    /// <summary>A rider and his mount, as the engine numbers them: the rider first.</summary>
    private static (FakeAgent Rider, FakeAgent Mount) Pair(int index) => (new FakeAgent(index), new FakeAgent(index + 1));

    private bool PostOnRider((FakeAgent Rider, FakeAgent Mount) pair, StackTrait slow, StackTrait? bleed = null) =>
        _store.Post(Foe, pair.Rider, pair.Rider.Index, bleed, null, null, slow, pair.Mount, pair.Mount.Index);

    /// <summary>One frame. What its stat updates read, in their order.</summary>
    private float[] Frame(float now)
    {
        _world.Updates.Clear();
        _store.Frame(now, _world);
        return _world.Updates.Select(update => update.Percent).ToArray();
    }

    [TestMethod]
    public void AHitOnARider_SlowsHisMount_InTheFrameThatTakesIt()
    {
        var pair = Pair(5);

        Assert.IsTrue(PostOnRider(pair, Spear));

        Assert.AreEqual(0f, _store.SlowOf(6, pair.Mount), "nothing before the main thread's frame");
        CollectionAssert.AreEqual(new[] { 30f }, Frame(10f), "the stat update of that same frame reads the slow");
        Assert.AreSame(pair.Mount, _world.Updates.Single().Mount);
        Assert.AreEqual(30f, _store.SlowOf(6, pair.Mount));
        Assert.AreEqual(0f, _store.SlowOf(5, pair.Rider), "the rider has no slow");
        Assert.IsTrue(_store.HasWork, "its end must still be built");
    }

    [TestMethod]
    public void FurtherHits_RaiseIt_ToTheCap_AndOneThatRaisesNothingAsksForNoUpdate()
    {
        var pair = Pair(5);
        PostOnRider(pair, Spear);
        Frame(10f);

        PostOnRider(pair, Spear);
        CollectionAssert.AreEqual(new[] { 45f }, Frame(11f), "30 and 30 are held to the cap of 45");
        PostOnRider(pair, Spear);
        Assert.AreEqual(0, Frame(12f).Length, "a hit at the cap keeps the slow and changes no speed");

        Assert.AreEqual(45f, _store.SlowOf(6, pair.Mount));
        Assert.AreEqual((1L, 2L, 45f), (_store.SlowVictims, _store.SlowRefreshes, _store.MaxSlow));
    }

    [TestMethod]
    public void WhenItsTimeRunsOut_TheSpeedIsBuiltOnceMore_AndTheMountLeavesTheList()
    {
        var pair = Pair(5);
        PostOnRider(pair, Spear);
        Frame(10f);

        Assert.AreEqual(0, Frame(14.9f).Length);
        CollectionAssert.AreEqual(new[] { 0f }, Frame(15f), "the update at the end reads no slow, so the engine's own speed stands");

        Assert.AreEqual(0, _store.Slowed);
        Assert.IsFalse(_store.HasWork);
        Assert.AreEqual(0, Frame(16f).Length);
    }

    [TestMethod]
    public void ManyMountsInOneFrame_GetTwoUpdatesAFrame_UntilEachIsBuilt_AndSoDoTheirEnds()
    {
        var pairs = Enumerable.Range(0, 5).Select(i => Pair(10 * i)).ToArray();
        foreach (var pair in pairs)
            PostOnRider(pair, Spear);

        var started = new List<FakeAgent>();
        foreach (var expected in new[] { 2, 2, 1, 0 })
        {
            Assert.AreEqual(expected, Frame(10f + started.Count * 0.01f).Length);
            started.AddRange(_world.Updates.Select(update => update.Mount));
        }
        CollectionAssert.AreEquivalent(pairs.Select(pair => pair.Mount).ToArray(), started, "each mount once");

        var ended = new List<FakeAgent>();
        foreach (var expected in new[] { 2, 2, 1, 0 })
        {
            Assert.AreEqual(expected, Frame(20f + ended.Count * 0.01f).Length);
            Assert.IsTrue(_world.Updates.All(update => update.Percent == 0f));
            ended.AddRange(_world.Updates.Select(update => update.Mount));
        }
        CollectionAssert.AreEquivalent(pairs.Select(pair => pair.Mount).ToArray(), ended, "no mount stays slow");
        Assert.AreEqual(0, _store.Slowed);
    }

    [TestMethod]
    public void AMountThatWaitedForItsStart_UntilItsTimeRanOut_IsLetGo()
    {
        var pairs = Enumerable.Range(0, 3).Select(i => Pair(10 * i)).ToArray();
        foreach (var pair in pairs)
            PostOnRider(pair, Spear);
        Frame(10f);

        CollectionAssert.AreEqual(new[] { 0f, 0f }, Frame(30f), "the one that waited gets its end too, though its start was never built");
        CollectionAssert.AreEqual(new[] { 0f }, Frame(30.01f));
        Assert.AreEqual(0, _store.Slowed);
    }

    [TestMethod]
    public void TheEnd_IsBuilt_ThoughTheRiderIsDead()
    {
        var pair = Pair(5);
        PostOnRider(pair, Spear);
        Frame(10f);
        _world.Gone.Add(pair.Rider);

        CollectionAssert.AreEqual(new[] { 0f }, Frame(15f), "the mount lives, and another man can ride it");
    }

    [TestMethod]
    public void AMountThatIsGone_GetsNoUpdate_AndTakesNoneFromTheOthers()
    {
        var pairs = Enumerable.Range(0, 3).Select(i => Pair(10 * i)).ToArray();
        foreach (var pair in pairs)
            PostOnRider(pair, Spear);
        Frame(10f);
        Frame(10.01f);
        _world.Gone.Add(pairs[0].Mount);

        Assert.AreEqual(2, Frame(15.01f).Length, "both that live, in one frame");

        Assert.IsFalse(_world.Updates.Any(update => ReferenceEquals(update.Mount, pairs[0].Mount)));
        Assert.AreEqual(0, _store.Slowed);
    }

    [TestMethod]
    public void AMountAtTheIndexOfADeadOne_HasNoSlow_AndItsOwnHitIsBuilt()
    {
        var first = Pair(5);
        PostOnRider(first, Javelin);
        Frame(10f);
        _world.Gone.Add(first.Mount);
        var second = Pair(5);
        Assert.AreEqual(0f, _store.SlowOf(6, second.Mount), "the slow is the dead mount's");

        PostOnRider(second, Javelin);

        CollectionAssert.AreEqual(new[] { 30f }, Frame(11f), "the same percent as the dead mount had, and this one was never built with it");
        Assert.AreSame(second.Mount, _world.Updates.Single().Mount);
        Assert.AreEqual(1, _store.Slowed, "one place in the list for one index");
        Assert.AreEqual(2L, _store.SlowVictims);
    }

    [TestMethod]
    public void AMountWhoseRiderIsGone_AFriendsMount_AndAHeavyOne_AreNotSlowed()
    {
        var gone = Pair(0);
        var friend = Pair(10);
        var chariot = Pair(20);
        _world.Gone.Add(gone.Rider);
        _world.Friends.Add(friend.Rider);
        _world.Heavy.Add(chariot.Mount);

        foreach (var pair in new[] { gone, friend, chariot })
            PostOnRider(pair, Spear, Bleed);

        Assert.AreEqual(0, Frame(10f).Length);
        Assert.AreEqual((0, 0L), (_store.Slowed, _store.SlowVictims));
        Assert.AreEqual(1, _store.Bleeding, "the rider of the heavy mount bleeds as ever");
    }

    [TestMethod]
    public void ASlowWithNoMount_IsNoHit_AndTheOtherEffectsStand()
    {
        var man = new FakeAgent(5);

        Assert.IsFalse(_store.Post(Foe, man, 5, null, null, null, Spear));
        Assert.IsFalse(_store.Post(Foe, man, 5, null, null, null, Spear, new FakeAgent(-1), -1));
        Assert.IsFalse(_store.Post(Foe, man, 5, null, null, null, Spear, new FakeAgent(0), EffectStackTable<FakeAgent>.Slots));
        Assert.AreEqual((0L, 0L), (_store.Hits, _store.Dropped));

        Assert.IsTrue(_store.Post(Foe, man, 5, Bleed, null, null, Spear));
        Frame(10f);
        Assert.AreEqual((1, 0), (_store.Bleeding, _store.Slowed));
    }

    [TestMethod]
    public void StandDown_LetsEveryMountGo_AndKeepsTheCounts_AndClearForgetsThem()
    {
        var pair = Pair(5);
        PostOnRider(pair, Spear);
        Frame(10f);

        _store.StandDown();

        Assert.AreEqual(0f, _store.SlowOf(6, pair.Mount));
        Assert.AreEqual((0, 1L, 1L, 30f), (_store.Slowed, _store.SlowVictims, _store.SlowRefreshes, _store.MaxSlow));

        _store.Clear();
        Assert.AreEqual((0L, 0L, 0f), (_store.SlowVictims, _store.SlowRefreshes, _store.MaxSlow));

        PostOnRider(pair, Spear);
        CollectionAssert.AreEqual(new[] { 30f }, Frame(1f), "the next mission starts from nothing");
    }
}
