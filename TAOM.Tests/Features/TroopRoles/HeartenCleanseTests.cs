using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.MissionPerf;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// Early-removal and cleanse rules for Hearten (#1760): per-slot seqlock expiry, paid stack removal without refunding
// health or morale already lost, slow cancellation with engine speed rebuild, unsteady shaken end keeping the 4 s calm
// window, and RoleEffectStore.Cleanse across all six bad-effect slots.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class HeartenCleanseTests
{
    private const float Delta = 0.0001f;

    private static readonly StackTrait Bleed = new StackTrait(1f, 5f, 6f);
    private static readonly StackTrait Puncture = new StackTrait(0.5f, 1.5f, 6f);
    private static readonly StackTrait Poison = new StackTrait(1.5f, 1.5f, 8f);
    private static readonly StackTrait Sunder = new StackTrait(5f, 25f, 8f);
    private static readonly StackTrait Suppress = new StackTrait(1.5f, 4.5f, 6f);
    private static readonly StackTrait Demoralize = new StackTrait(1f, 4f, 6f);
    private static readonly StackTrait Slow = new StackTrait(30f, 45f, 5f);
    private static readonly UnsteadyTrait Shaken = new UnsteadyTrait(0.25f, 5f, 25f, 10f, 6f);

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

        public Dictionary<FakeAgent, float> Health { get; } = new Dictionary<FakeAgent, float>();

        public Dictionary<FakeAgent, float> Morale { get; } = new Dictionary<FakeAgent, float>();

        public List<(FakeAgent Mount, float Percent)> SpeedUpdates { get; } = new List<(FakeAgent, float)>();

        public int HealthWrites { get; private set; }

        public int MoraleWrites { get; private set; }

        public bool CanAffect(FakeAgent agent) => true;

        public bool AreEnemies(FakeAgent attacker, FakeAgent victim) => ReferenceEquals(attacker, Foe);

        public bool IsPlayer(FakeAgent agent) => false;

        public bool CanUnsteady(FakeAgent agent) => true;

        public float HealthOf(FakeAgent agent) => Health.TryGetValue(agent, out var h) ? h : 100f;

        public void SetHealth(FakeAgent agent, float health)
        {
            HealthWrites++;
            Health[agent] = (float)Math.Ceiling(health);
        }

        public float WoundShareOf(FakeAgent agent) => 1f;

        public float PoisonPercentOf(FakeAgent agent) => 0f;

        public float MoraleOf(FakeAgent agent) => Morale.TryGetValue(agent, out var m) ? m : 50f;

        public float MoraleLossOf(FakeAgent agent, float fear) => fear;

        public void LowerMorale(FakeAgent agent, float by)
        {
            MoraleWrites++;
            Morale[agent] = MoraleOf(agent) - by;
        }

        public bool BehindShieldWall(FakeAgent man, bool shieldStoppedIt) => false;

        public bool CanSlow(FakeAgent mount) => true;

        public bool CanRebuild(FakeAgent mount) => true;

        public void RebuildSpeed(FakeAgent mount) => SpeedUpdates.Add((mount, _store.SlowOf(mount.Index, mount)));

        public void CountUse(FakeAgent attacker, EffectMark mark)
        {
        }

        public void EffectStarted(FakeAgent attacker, EffectMark mark)
        {
        }
    }

    private RoleEffectStore<FakeAgent> _store = null!;
    private FakeWorld _world = null!;
    private readonly HeldEffect[] _held = new HeldEffect[HeldEffect.Kinds];

    [TestInitialize]
    public void Setup()
    {
        _store = new RoleEffectStore<FakeAgent>();
        _world = new FakeWorld(_store);
    }

    [TestMethod]
    public void EffectStackTable_Expire_ClearsActiveSlotUnderSeqlock_KeepsOwnerForPeek_AndIgnoresOtherAgentOrExpired()
    {
        var table = new EffectStackTable<FakeAgent>();
        var a = new FakeAgent(5);
        var b = new FakeAgent(5);
        table.Add(5, a, 10f, 25f, 8f, 10f);

        Assert.IsFalse(table.Expire(5, b, 12f), "different agent at same slot is untouched");
        Assert.IsFalse(table.Expire(-1, a, 12f));
        Assert.IsFalse(table.Expire(EffectStackTable<FakeAgent>.Slots, a, 12f));
        Assert.AreEqual(10f, table.Read(5, a, 12f), Delta);

        Assert.IsTrue(table.Expire(5, a, 12f));
        Assert.AreEqual(0f, table.Read(5, a, 12f), Delta);
        Assert.IsFalse(table.TryHeld(5, a, 12f, out _, out _));
        Assert.AreSame(a, table.Peek(5, out var value, out var until), "owner stays for SlowStacks.Refresh");
        Assert.AreEqual(0f, value, Delta);
        Assert.IsFalse(12f < until);
        Assert.IsFalse(table.Expire(5, a, 12f), "already expired returns false");
    }

    [TestMethod]
    public void PaidStacks_Remove_StopsFutureBleedAndPoisonTicks_ZeroesCarry_AndDoesNotRefundHealth()
    {
        var man = new FakeAgent(5);
        _store.Post(Foe, man, 5, new StackTrait(0.5f, 5f, 6f), null, poison: new StackTrait(1.5f, 1.5f, 8f));
        _store.Frame(10f, _world);
        _store.Frame(11f, _world);
        Assert.AreEqual(99f, _world.HealthOf(man), Delta, "bleed carried 0.5 and poison paid 1, carrying 0.5");
        var writesBefore = _world.HealthWrites;

        Assert.AreEqual(2, _store.Cleanse(man, 5, null, -1, int.MaxValue, _ => 0));

        Assert.AreEqual(0, _store.Bleeding);
        Assert.AreEqual(0, _store.Poisoned);
        Assert.AreEqual(0, _store.Held(man, 5, null, -1, 1f, 1f, _held));
        Assert.AreEqual(99f, _world.HealthOf(man), Delta, "past HP loss is not refunded");

        _store.Frame(12f, _world);
        _store.Frame(13f, _world);
        Assert.AreEqual(writesBefore, _world.HealthWrites, "no further ticks after cleanse");

        _store.Post(Foe, man, 5, new StackTrait(0.5f, 5f, 6f), null);
        _store.Frame(14f, _world);
        _store.Frame(15f, _world);
        Assert.AreEqual(writesBefore, _world.HealthWrites, "stale 0.5 carry was zeroed, so fresh 0.5 does not write on its first second");
    }

    [TestMethod]
    public void MoraleStacks_Remove_StopsFutureSuppressOrDemoralizeTicks_ClearsFearQuery_AndDoesNotRefundMorale()
    {
        var man = new FakeAgent(5);
        _store.Post(Foe, man, 5, null, null, Suppress, kind: EffectHitKind.Missile);
        _store.Frame(10f, _world);
        _store.Frame(11f, _world);
        Assert.AreEqual(48.5f, _world.MoraleOf(man), Delta);
        Assert.IsTrue(_store.HasFear(man, 5));
        Assert.IsTrue(_store.TryHeldFear(man, 5, 48.5f, out var mark, out _));
        Assert.AreEqual(EffectMark.Suppress, mark);
        var writesBefore = _world.MoraleWrites;

        Assert.AreEqual(1, _store.Cleanse(man, 5, null, -1, 1, _ => 0));

        Assert.AreEqual(0, _store.Shaken);
        Assert.IsFalse(_store.HasFear(man, 5));
        Assert.IsFalse(_store.TryHeldFear(man, 5, 48.5f, out _, out _));
        Assert.AreEqual(48.5f, _world.MoraleOf(man), Delta, "morale already drained stays drained");

        _store.Frame(12f, _world);
        _store.Frame(13f, _world);
        Assert.AreEqual(writesBefore, _world.MoraleWrites);
    }

    [TestMethod]
    public void SlowStacks_Cancel_ImmediatelyZeroesSlowOf_AndRebuildsSpeedOnNextRefresh()
    {
        var rider = new FakeAgent(5);
        var mount = new FakeAgent(6);
        _store.Post(Foe, rider, 5, null, null, null, Slow, mount, 6);
        _store.Frame(10f, _world);
        Assert.AreEqual(1, _world.SpeedUpdates.Count);
        Assert.AreEqual(30f, _store.SlowOf(6, mount), Delta);
        _world.SpeedUpdates.Clear();

        Assert.AreEqual(1, _store.Cleanse(rider, 5, mount, 6, 1, _ => 0));

        Assert.AreEqual(0f, _store.SlowOf(6, mount), Delta);
        Assert.AreEqual(0, _store.Held(rider, 5, mount, 6, 1f, 1f, _held));
        Assert.AreEqual(1, _store.Slowed, "mount stays listed until Refresh rebuilds its engine speed");

        _store.Frame(10.1f, _world);
        Assert.AreEqual(1, _world.SpeedUpdates.Count);
        Assert.AreSame(mount, _world.SpeedUpdates[0].Mount);
        Assert.AreEqual(0f, _world.SpeedUpdates[0].Percent, Delta);
        Assert.AreEqual(0, _store.Slowed);
    }

    [TestMethod]
    public void SlowStacks_Cancel_BeforeFirstBuild_LeavesTheMountForRefresh_WhichRebuildsAndLetsItGo()
    {
        var r1 = new FakeAgent(10);
        var m1 = new FakeAgent(11);
        var r2 = new FakeAgent(20);
        var m2 = new FakeAgent(21);
        var r3 = new FakeAgent(30);
        var m3 = new FakeAgent(31);
        _store.Post(Foe, r1, 10, null, null, null, Slow, m1, 11);
        _store.Post(Foe, r2, 20, null, null, null, Slow, m2, 21);
        _store.Post(Foe, r3, 30, null, null, null, Slow, m3, 31);
        _store.Frame(10f, _world);
        Assert.AreEqual(2, _world.SpeedUpdates.Count, "RefreshesAFrame = 2 leaves the third mount Unbuilt");
        Assert.AreEqual(3, _store.Slowed);
        _world.SpeedUpdates.Clear();

        Assert.AreEqual(1, _store.Cleanse(r3, 30, m3, 31, 1, _ => 0));

        Assert.AreEqual(3, _store.Slowed, "a cancelled slow waits for its rebuild");
        _store.Frame(10.1f, _world);
        Assert.IsTrue(_world.SpeedUpdates.Exists(u => ReferenceEquals(u.Mount, m3) && u.Percent == 0f), "the cancelled mount gets its whole speed back");
        Assert.AreEqual(2, _store.Slowed);
    }

    [TestMethod]
    public void UnsteadyTable_EndShaken_ImmediatelyClearsFearAndMeleePenalties_AndPreservesCalmWindow()
    {
        var table = new UnsteadyTable<FakeAgent>();
        var man = new FakeAgent(5);
        Assert.IsTrue(table.Set(5, man, fearPercent: 25f, meleePercent: 10f, seconds: 6f, now: 10f));

        Assert.IsTrue(table.EndShaken(5, man, 12f));

        Assert.AreEqual(0f, table.ReadFear(5, man, 12f), Delta);
        Assert.AreEqual(0f, table.ReadMelee(5, man, 12f), Delta);
        Assert.IsFalse(table.TryHeld(5, man, 12f, out _, out _));
        Assert.IsTrue(table.IsBusy(5, man, 12f), "4 s calm window starts at cleanse time");
        Assert.IsTrue(table.IsBusy(5, man, 15.9f));
        Assert.IsFalse(table.IsBusy(5, man, 16f), "calm window ends after 4 s");
        Assert.IsFalse(table.EndShaken(5, man, 13f), "cannot cleanse a calm window");
    }

    [TestMethod]
    public void RoleEffectStore_Cleanse_RemovesExactCount_OneTwoOrAll_AcrossAllSixSlots()
    {
        void ApplyAllSix(FakeAgent man, FakeAgent mount)
        {
            _store.Post(Foe, man, man.Index, Bleed, Sunder, Suppress, Slow, mount, mount.Index, EffectHitKind.Missile, Shaken, isPuncture: false, poison: Poison);
            _store.Frame(10f, _world);
        }

        int CountActive(FakeAgent man, FakeAgent mount) =>
            _store.Held(man, man.Index, mount, mount.Index, 1f, 1f, _held) + (_store.HasFear(man, man.Index) ? 1 : 0);

        var clean = new FakeAgent(1);
        Assert.AreEqual(0, _store.Cleanse(clean, 1, null, -1, int.MaxValue, _ => 0));

        var m1 = new FakeAgent(10);
        var h1 = new FakeAgent(11);
        ApplyAllSix(m1, h1);
        Assert.AreEqual(6, CountActive(m1, h1));
        Assert.AreEqual(1, _store.Cleanse(m1, 10, h1, 11, 1, _ => 0));
        Assert.AreEqual(5, CountActive(m1, h1));

        var m2 = new FakeAgent(20);
        var h2 = new FakeAgent(21);
        ApplyAllSix(m2, h2);
        Assert.AreEqual(2, _store.Cleanse(m2, 20, h2, 21, 2, _ => 0));
        Assert.AreEqual(4, CountActive(m2, h2));

        var m3 = new FakeAgent(30);
        var h3 = new FakeAgent(31);
        ApplyAllSix(m3, h3);
        Assert.AreEqual(6, _store.Cleanse(m3, 30, h3, 31, int.MaxValue, _ => 0));
        Assert.AreEqual(0, CountActive(m3, h3));
    }

    [TestMethod]
    public void RoleEffectStore_Cleanse_PicksByNextInt_SwapsThePickedSlotOut_AndClampsAnOutOfRangeDraw()
    {
        FakeAgent Struck(int index)
        {
            var man = new FakeAgent(index);
            _store.Post(Foe, man, index, Bleed, Sunder, poison: Poison);
            return man;
        }

        var a = Struck(5);
        var b = Struck(6);
        var c = Struck(7);
        _store.Frame(10f, _world);
        Assert.AreEqual(3, _store.Bleeding);
        Assert.AreEqual(3, _store.Poisoned);

        Assert.AreEqual(1, _store.Cleanse(a, 5, null, -1, 1, n => n - 1), "the last of bleed, poison, sunder");
        Assert.AreEqual(0f, _store.SunderOf(5, a), Delta);
        Assert.AreEqual(3, _store.Bleeding);
        Assert.AreEqual(3, _store.Poisoned);

        Assert.AreEqual(2, _store.Cleanse(b, 6, null, -1, 2, n => n - 1), "sunder, then bleed swapped into its place");
        Assert.AreEqual(0f, _store.SunderOf(6, b), Delta);
        Assert.AreEqual(2, _store.Bleeding);
        Assert.AreEqual(3, _store.Poisoned, "poison stays");

        Assert.AreEqual(1, _store.Cleanse(c, 7, null, -1, 1, n => n + 5), "a draw out of range takes the first slot");
        Assert.AreEqual(1, _store.Bleeding);
        Assert.IsTrue(_store.SunderOf(7, c) > 0f);

        Assert.AreEqual(0, _store.Cleanse(c, 7, null, -1, 0, _ => 0));
        Assert.AreEqual(0, _store.Cleanse(c, 7, null, -1, 2, null!));
        Assert.AreEqual(0, _store.Cleanse(null!, 7, null, -1, 2, _ => 0));
    }

    [TestMethod]
    public void RoleEffectStore_Cleanse_OfAManMovedInThePayingList_UnlistsHimAndNotTheManAtHisOldPlace()
    {
        var a = new FakeAgent(1);
        var b = new FakeAgent(2);
        var c = new FakeAgent(3);
        var d = new FakeAgent(4);
        foreach (var man in new[] { a, b, c })
            _store.Post(Foe, man, man.Index, Bleed, null);
        _store.Frame(10f, _world);
        Assert.AreEqual(1, _store.Cleanse(a, 1, null, -1, int.MaxValue, _ => 0), "c fills a's place");
        _store.Post(Foe, d, 4, Bleed, null);
        _store.Frame(11f, _world);
        Assert.AreEqual(3, _store.Bleeding);

        Assert.AreEqual(1, _store.Cleanse(c, 3, null, -1, int.MaxValue, _ => 0));
        Assert.AreEqual(2, _store.Bleeding);
        var bHealth = _world.HealthOf(b);
        var cHealth = _world.HealthOf(c);
        var dHealth = _world.HealthOf(d);
        _store.Frame(12f, _world);
        _store.Frame(13f, _world);
        _store.Frame(14f, _world);

        Assert.IsTrue(_world.HealthOf(d) < dHealth, "d still bleeds");
        Assert.IsTrue(_world.HealthOf(b) < bHealth, "b still bleeds");
        Assert.AreEqual(cHealth, _world.HealthOf(c), Delta, "c stopped bleeding");
        Assert.AreEqual(1, _store.Cleanse(d, 4, null, -1, int.MaxValue, _ => 0));
        Assert.AreEqual(1, _store.Cleanse(b, 2, null, -1, int.MaxValue, _ => 0));
        Assert.AreEqual(0, _store.Bleeding);
    }

    [TestMethod]
    public void Cleanse_AndSchedulerSelectDue_AllocateNothing()
    {
        Assert.IsTrue(AllocationCounter.Available, "without the counter this test proves nothing");
        Func<int, int> next = max => max - 1;
        var men = new FakeAgent[200];
        var mounts = new FakeAgent[200];
        for (var i = 0; i < men.Length; i++)
        {
            men[i] = new FakeAgent(100 + i);
            mounts[i] = new FakeAgent(1000 + i);
        }
        var scheduler = new HeartenScheduler<FakeAgent>();
        var due = new List<FakeAgent>(256);
        for (var i = 0; i < men.Length; i++)
            scheduler.Add(men[i], 0f, 30f);
        scheduler.Restart(0f);

        // A collection that another thread starts gives back the rest of this thread's 8 KB block, and the counter then counts it.
        var allocated = long.MaxValue;
        for (var run = 1; run <= 5 && allocated != 0; run++)
        {
            var start = run * 1000f;
            for (var i = 0; i < men.Length; i++)
                _store.Post(Foe, men[i], men[i].Index, Bleed, Sunder, Suppress, Slow, mounts[i], mounts[i].Index, EffectHitKind.Missile, Shaken, isPuncture: false, poison: Poison);
            _store.Frame(start, _world);
            var before = AllocationCounter.ReadOrZero();
            for (var i = 0; i < men.Length; i++)
                _store.Cleanse(men[i], men[i].Index, mounts[i], mounts[i].Index, 1 + i % 6, next);
            for (var t = 0; t < 400; t++)
            {
                var now = start + t * 0.25f;
                if (scheduler.IsDue(now))
                    scheduler.SelectDue(now, due);
            }
            allocated = Math.Min(allocated, AllocationCounter.ReadOrZero() - before);
        }

        Assert.AreEqual(0, allocated, "bytes for 200 cleanses and 400 scheduler frames");
    }

    [TestMethod]
    public void RoleEffectStore_Cleanse_BleedAndPunctureShareOneSlot_AndSuppressAndDemoralizeShareOneSlot()
    {
        var man = new FakeAgent(5);
        _store.Post(Foe, man, 5, Bleed, null, Demoralize, kind: EffectHitKind.Melee, isPuncture: false);
        _store.Post(Foe, man, 5, Puncture, null, Suppress, kind: EffectHitKind.Missile, isPuncture: true);
        _store.Frame(10f, _world);

        var removed = _store.Cleanse(man, 5, null, -1, 2, _ => 0);

        Assert.AreEqual(2, removed);
        Assert.AreEqual(0, _store.Held(man, 5, null, -1, 1f, 1f, _held));
        Assert.IsFalse(_store.HasFear(man, 5));
    }

    [TestMethod]
    public void RoleEffectStore_Cleanse_ConcurrentSunderAndUnsteadyReads_NeverSeeTornValues()
    {
        var a = new FakeAgent(5);
        var b = new FakeAgent(5);
        var wrong = 0;
        var reads = 0;
        var stop = false;
        using var started = new ManualResetEventSlim();

        var reader = Task.Run(() =>
        {
            started.Set();
            while (!Volatile.Read(ref stop))
            {
                Interlocked.Increment(ref reads);
                var sunder = _store.SunderOf(5, a);
                if (float.IsNaN(sunder) || sunder < 0f || (sunder != 0f && Math.Abs(sunder - 5f) > 0.001f))
                    Interlocked.Increment(ref wrong);
                var fear = _store.UnsteadyFearOf(5, a);
                var melee = _store.UnsteadyMeleeOf(5, a);
                if (float.IsNaN(fear) || fear < 0f || (fear != 0f && Math.Abs(fear - 25f) > 0.001f))
                    Interlocked.Increment(ref wrong);
                if (float.IsNaN(melee) || melee < 0f || (melee != 0f && Math.Abs(melee - 10f) > 0.001f))
                    Interlocked.Increment(ref wrong);
            }
        });

        Assert.IsTrue(started.Wait(5000), "the reader started");
        for (var i = 0; i < 50_000; i++)
        {
            var now = 10f + i * 20f;
            _store.Post(Foe, a, 5, null, Sunder, unsteady: Shaken);
            _store.Frame(now, _world);
            _store.Cleanse(a, 5, null, -1, int.MaxValue, _ => 0);
            _store.Post(Foe, b, 5, null, new StackTrait(20f, 20f, 8f), unsteady: new UnsteadyTrait(0.5f, 5f, 40f, 15f, 6f));
            _store.Frame(now + 1f, _world);
        }

        Volatile.Write(ref stop, true);
        reader.Wait();
        Assert.IsTrue(reads > 0, "the reader read while the writer ran");
        Assert.AreEqual(0, wrong);
    }
}
