using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.MissionPerf;
using TAOM.Features.TroopRoles.Domain;

// The effects a hit leaves behind (#1690): a hit is posted from any thread, the main thread moves it into the victim's stacks, pays the bleed and the morale drain once a
// second and gives the damage thread the sunder. A plain class stands in for the agent and a fake for the engine's side of it.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class RoleEffectStoreTests
{
    private const float Delta = 0.0001f;

    private static readonly StackTrait Bleed = new StackTrait(1f, 5f, 6f);
    private static readonly StackTrait Sunder = new StackTrait(5f, 25f, 8f);
    private static readonly StackTrait Arrows = new StackTrait(1.5f, 4.5f, 6f);
    private static readonly StackTrait Dread = new StackTrait(1f, 4f, 6f);
    private static readonly StackTrait Slow = new StackTrait(30f, 45f, 5f);
    private static readonly StackTrait Poison = new StackTrait(1.5f, 1.5f, 8f);
    private static readonly UnsteadyTrait Shaken = new UnsteadyTrait(0.25f, 5f, 25f, 10f, 6f);

    private static readonly FakeAgent Foe = new FakeAgent();

    private sealed class FakeAgent
    {
    }

    private sealed class FakeWorld : IRoleEffectWorld<FakeAgent>
    {
        public Dictionary<FakeAgent, float> Health { get; } = new Dictionary<FakeAgent, float>();

        public HashSet<FakeAgent> Gone { get; } = new HashSet<FakeAgent>();

        public HashSet<FakeAgent> Friends { get; } = new HashSet<FakeAgent>();

        public Dictionary<FakeAgent, float> Morale { get; } = new Dictionary<FakeAgent, float>();

        public HashSet<FakeAgent> Walled { get; } = new HashSet<FakeAgent>();

        public HashSet<FakeAgent> Players { get; } = new HashSet<FakeAgent>();

        public HashSet<FakeAgent> NotUnsteady { get; } = new HashSet<FakeAgent>();

        /// <summary>The share of a fear that reaches the man: his rank, his race and his role come to it.</summary>
        public float Share { get; set; } = 1f;

        public int Writes { get; private set; }

        public int MoraleWrites { get; private set; }

        public int MoraleReads { get; private set; }

        public int WallAsks { get; private set; }

        public bool? LastShieldStoppedIt { get; private set; }

        public int SpeedUpdates { get; private set; }

        public int[] UsesByMark { get; } = new int[RoleUseTable.Marks];

        public int TotalUses { get; private set; }

        public FakeAgent? LastUseAttacker { get; private set; }

        public int[] StartsByMark { get; } = new int[RoleUseTable.Marks];

        public int TotalStarts { get; private set; }

        public FakeAgent? LastStartAttacker { get; private set; }

        public bool AreEnemies(FakeAgent attacker, FakeAgent victim) => ReferenceEquals(attacker, Foe) && !Friends.Contains(victim);

        public bool CanAffect(FakeAgent agent) => !Gone.Contains(agent);

        public bool IsPlayer(FakeAgent agent) => Players.Contains(agent);

        public bool CanUnsteady(FakeAgent agent) => !NotUnsteady.Contains(agent);

        public float HealthOf(FakeAgent agent) => Health.TryGetValue(agent, out var health) ? health : 100f;

        /// <summary>The engine's setter rounds a health up to a whole number (Agent.Health, MathF.Ceiling), so the fake does.</summary>
        public void SetHealth(FakeAgent agent, float health)
        {
            Writes++;
            Health[agent] = (float)System.Math.Ceiling(health);
        }

        /// <summary>The player's damage setting, for the one man it is asked of.</summary>
        public Dictionary<FakeAgent, float> WoundShare { get; } = new Dictionary<FakeAgent, float>();

        public float WoundShareOf(FakeAgent agent) => WoundShare.TryGetValue(agent, out var share) ? share : 1f;

        /// <summary>The victim's poison resistance percent (negative is a weakness).</summary>
        public Dictionary<FakeAgent, float> PoisonPercent { get; } = new Dictionary<FakeAgent, float>();

        public float PoisonPercentOf(FakeAgent agent) => PoisonPercent.TryGetValue(agent, out var percent) ? percent : 0f;

        public float MoraleOf(FakeAgent agent)
        {
            MoraleReads++;
            return Morale.TryGetValue(agent, out var morale) ? morale : 50f;
        }

        public float MoraleLossOf(FakeAgent agent, float fear) => fear * Share;

        public void LowerMorale(FakeAgent agent, float by)
        {
            MoraleWrites++;
            Morale[agent] = MoraleOf(agent) - by;
        }

        public bool BehindShieldWall(FakeAgent man, bool shieldStoppedIt)
        {
            WallAsks++;
            LastShieldStoppedIt = shieldStoppedIt;
            return Walled.Contains(man);
        }

        public bool CanSlow(FakeAgent mount) => true;

        public bool CanRebuild(FakeAgent mount) => true;

        public void RebuildSpeed(FakeAgent mount) => SpeedUpdates++;

        public void CountUse(FakeAgent attacker, EffectMark mark)
        {
            UsesByMark[(int)mark]++;
            TotalUses++;
            LastUseAttacker = attacker;
        }

        public void EffectStarted(FakeAgent attacker, EffectMark mark)
        {
            StartsByMark[(int)mark]++;
            TotalStarts++;
            LastStartAttacker = attacker;
        }
    }

    private RoleEffectStore<FakeAgent> _store = null!;
    private readonly HeldEffect[] _heldBuffer = new HeldEffect[HeldEffect.Kinds];
    private FakeWorld _world = null!;

    [TestInitialize]
    public void Setup()
    {
        _store = new RoleEffectStore<FakeAgent>();
        _world = new FakeWorld();
    }

    private void Hit(FakeAgent agent, int index, StackTrait? bleed, StackTrait? sunder, float now)
    {
        Assert.IsTrue(_store.Post(Foe, agent, index, bleed, sunder));
        _store.Frame(now, _world);
    }

    [TestMethod]
    public void Post_NothingHappensUntilTheMainThreadsFrame()
    {
        var a = new FakeAgent();

        Assert.IsTrue(_store.Post(Foe, a, 5, Bleed, Sunder));

        Assert.AreEqual(0f, _store.SunderOf(5, a));
        Assert.AreEqual(1, _store.Hits);
        _store.Frame(10f, _world);
        Assert.AreEqual(5f, _store.SunderOf(5, a), Delta);
    }

    [TestMethod]
    public void Post_AHitThatLeavesNothing_OrAnIndexTheStoreCannotHold_IsRefused()
    {
        var a = new FakeAgent();

        Assert.IsFalse(_store.Post(Foe, a, 5, null, null));
        Assert.IsFalse(_store.Post(Foe, null!, 5, Bleed, null));
        Assert.IsFalse(_store.Post(null!, a, 5, Bleed, null));
        Assert.IsFalse(_store.Post(Foe, a, -1, Bleed, null));
        Assert.IsFalse(_store.Post(Foe, a, EffectStackTable<FakeAgent>.Slots, Bleed, null));

        Assert.AreEqual(0, _store.Hits);
        Assert.AreEqual(0, _store.Dropped);
    }

    [TestMethod]
    public void Post_AFullInbox_DropsTheHitAndCountsIt()
    {
        var a = new FakeAgent();
        for (var i = 0; i < RoleEffectStore<FakeAgent>.InboxSize; i++)
            Assert.IsTrue(_store.Post(Foe, a, 5, Bleed, null));

        Assert.IsFalse(_store.Post(Foe, a, 5, Bleed, null));

        Assert.AreEqual(1, _store.Dropped);
        Assert.AreEqual(RoleEffectStore<FakeAgent>.InboxSize, _store.Hits);
    }

    [TestMethod]
    public void Frame_AVictimTheWorldMayNotTouch_GetsNoStack()
    {
        var player = new FakeAgent();
        _world.Gone.Add(player);

        Hit(player, 5, Bleed, Sunder, 10f);

        Assert.AreEqual(0f, _store.SunderOf(5, player));
        Assert.AreEqual(0, _store.Bleeding);
        Assert.AreEqual(0, _store.BleedVictims);
        Assert.AreEqual(0, _store.SunderVictims);
    }

    [TestMethod]
    public void Frame_AFriendStruckByAStrayBlow_GetsNoStack()
    {
        var friend = new FakeAgent();
        _world.Friends.Add(friend);

        Hit(friend, 5, Bleed, Sunder, 10f);

        Assert.AreEqual(0f, _store.SunderOf(5, friend));
        Assert.AreEqual(0, _store.Bleeding);
    }

    [TestMethod]
    public void HasWork_IsTrueForAWaitingHitAndForABleed_AndFalseForADentAlone()
    {
        var a = new FakeAgent();
        Assert.IsFalse(_store.HasWork);

        _store.Post(Foe, a, 5, null, Sunder);
        Assert.IsTrue(_store.HasWork, "a hit waits");
        _store.Frame(10f, _world);
        Assert.IsFalse(_store.HasWork, "a dent needs no tick");

        Hit(a, 5, Bleed, null, 10f);
        Assert.IsTrue(_store.HasWork, "he bleeds");
    }

    [TestMethod]
    public void Bleed_PaysOnceASecond_TheRateTimesTheSecond()
    {
        var a = new FakeAgent();
        Hit(a, 5, Bleed, null, 10f);
        _store.Frame(10.9f, _world);
        Assert.AreEqual(0, _world.Writes, "a second has not passed");

        _store.Frame(11f, _world);

        Assert.AreEqual(99f, _world.Health[a], Delta);
        Assert.AreEqual(1, _store.BleedTicks);
        Assert.AreEqual(1d, _store.BleedHealth, 0.001);
    }

    [TestMethod]
    public void Bleed_EachHitAddsAStack_SoTheNextSecondCostsMore()
    {
        var a = new FakeAgent();
        Hit(a, 5, Bleed, null, 10f);
        Hit(a, 5, Bleed, null, 10f);
        Hit(a, 5, Bleed, null, 10f);

        _store.Frame(11f, _world);

        Assert.AreEqual(97f, _world.Health[a], Delta);
        Assert.AreEqual(1, _store.BleedVictims, "one man bleeds, whatever the number of hits");
        Assert.AreEqual(3f, _store.MaxBleed, Delta);
    }

    [TestMethod]
    public void Bleed_OneHit_TakesItsRateTimesItsSeconds_ThenStops()
    {
        var a = new FakeAgent();
        Hit(a, 5, Bleed, null, 10f);

        for (var now = 10.1f; now < 30f; now += 0.1f)
            _store.Frame(now, _world);

        Assert.AreEqual(94f, _world.Health[a], Delta, "1 health a second for 6 seconds");
        Assert.AreEqual(0, _store.Bleeding);
    }

    [TestMethod]
    public void Bleed_AFractionTheSetterCannotWrite_IsCarriedToTheNextSecond()
    {
        var a = new FakeAgent();
        Hit(a, 5, new StackTrait(0.5f, 5f, 6f), null, 10f);

        _store.Frame(11f, _world);
        Assert.AreEqual(0, _world.Writes, "half a point: the setter would round it back up");
        _store.Frame(12f, _world);

        Assert.AreEqual(99f, _world.Health[a], Delta);
    }

    [TestMethod]
    public void Bleed_AHitInTheFrameItsStackEnds_DoesNotTakeThePlaceOfWhatHeStillOwes()
    {
        var a = new FakeAgent();
        Hit(a, 5, Bleed, null, 10f);
        for (var now = 11f; now < 16f; now += 1f)
            _store.Frame(now, _world);
        Assert.AreEqual(95f, _world.Health[a], Delta);

        Hit(a, 5, Bleed, null, 16f);

        Assert.AreEqual(94f, _world.Health[a], Delta, "the sixth second is paid before the new stack starts");
        Assert.AreEqual(2, _store.BleedVictims);
        _store.Frame(17f, _world);
        Assert.AreEqual(93f, _world.Health[a], Delta, "the new stack pays its own first second");
    }

    [TestMethod]
    public void Bleed_AManWhoCouldNotBeTouchedForAMoment_BleedsAgainAtHisNextHit_AndPaysNothingForTheGap()
    {
        var a = new FakeAgent();
        Hit(a, 5, new StackTrait(1f, 5f, 60f), null, 10f);
        _world.Gone.Add(a);
        _store.Frame(11f, _world);
        Assert.AreEqual(0, _store.Bleeding);
        _world.Gone.Remove(a);

        Hit(a, 5, new StackTrait(1f, 5f, 60f), null, 15f);
        Assert.AreEqual(1, _store.Bleeding);
        Assert.AreEqual(0, _world.Writes);
        _store.Frame(16f, _world);

        Assert.AreEqual(98f, _world.Health[a], Delta, "one second of his two stacks");
        Assert.AreEqual(1, _store.BleedVictims, "his stack had not run out");
    }

    [TestMethod]
    public void Bleed_NeverTakesTheLastPointOfHealth()
    {
        var a = new FakeAgent();
        _world.Health[a] = 2f;
        Hit(a, 5, new StackTrait(5f, 5f, 6f), null, 10f);

        for (var now = 11f; now < 20f; now += 1f)
            _store.Frame(now, _world);

        Assert.AreEqual(1f, _world.Health[a], Delta);
        Assert.AreEqual(1d, _store.BleedHealth, 0.001, "the health that was really taken");
    }

    [TestMethod]
    public void Bleed_AFrameThatRanLong_PaysForTwoSecondsAtMost()
    {
        var a = new FakeAgent();
        Hit(a, 5, new StackTrait(1f, 5f, 60f), null, 10f);

        _store.Frame(40f, _world);

        Assert.AreEqual(98f, _world.Health[a], Delta);
    }

    [TestMethod]
    public void Bleed_AVictimWhoLeft_IsLetGoWithoutAWrite()
    {
        var a = new FakeAgent();
        Hit(a, 5, Bleed, null, 10f);
        _world.Gone.Add(a);

        _store.Frame(11f, _world);

        Assert.AreEqual(0, _world.Writes);
        Assert.AreEqual(0, _store.Bleeding);
    }

    [TestMethod]
    public void Bleed_AVictimWhoDied_IsLetGoWithoutAWrite()
    {
        foreach (var health in new[] { 0f, float.NaN })
        {
            Setup();
            var a = new FakeAgent();
            Hit(a, 5, Bleed, null, 10f);
            _world.Health[a] = health;

            _store.Frame(11f, _world);

            Assert.AreEqual(0, _world.Writes, "health " + health);
            Assert.AreEqual(0, _store.Bleeding, "health " + health);
        }
    }

    [TestMethod]
    public void Bleed_AnIndexTheEngineHandedOn_NeverBleedsTheNewTenant_AndHisOwnBleedStartsClean()
    {
        var old = new FakeAgent();
        var tenant = new FakeAgent();
        Hit(old, 5, new StackTrait(5f, 5f, 6f), null, 10f);
        _world.Gone.Add(old);

        Hit(tenant, 5, Bleed, null, 10.5f);
        _store.Frame(11.5f, _world);

        Assert.IsFalse(_world.Health.ContainsKey(old));
        Assert.AreEqual(99f, _world.Health[tenant], Delta, "one second of his own one point");
        Assert.AreEqual(1, _store.Bleeding, "one entry for one index");
        Assert.AreEqual(2, _store.BleedVictims);
    }

    [TestMethod]
    public void Bleed_ManyVictims_EachPaysAtHisOwnSecond_AndLeavesAlone()
    {
        var a = new FakeAgent();
        var b = new FakeAgent();
        var c = new FakeAgent();
        Hit(a, 1, Bleed, null, 10f);
        Hit(b, 2, Bleed, null, 10.5f);
        Hit(c, 3, Bleed, null, 10.5f);

        _store.Frame(11f, _world);
        Assert.AreEqual(1, _world.Writes, "only the first man's second has passed");
        _world.Gone.Add(a);
        _store.Frame(12f, _world);

        Assert.AreEqual(2, _store.Bleeding);
        Assert.AreEqual(99f, _world.Health[b], Delta);
        Assert.AreEqual(99f, _world.Health[c], Delta);
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(-1f)]
    public void Bleed_AWoundShareThatIsNoNumber_TakesNothing_AndTheNextPaymentCounts(float share)
    {
        var man = new FakeAgent();
        _world.WoundShare[man] = share;
        _store.Post(Foe, man, 3, new StackTrait(3f, 3f, 6f), null);
        _store.Frame(0f, _world);
        _store.Frame(1f, _world);
        Assert.AreEqual(100f, _world.HealthOf(man), Delta, "no payment");

        _world.WoundShare[man] = 1f;
        _store.Frame(2f, _world);

        Assert.AreEqual(97f, _world.HealthOf(man), Delta, "the carried fraction stayed a number");
    }

    [TestMethod]
    public void Bleed_TheManTakesHisShareOfTheWound_AndTheFractionIsCarried()
    {
        var player = new FakeAgent();
        var soldier = new FakeAgent();
        _world.WoundShare[player] = 0.5f;
        _store.Post(Foe, player, 3, new StackTrait(3f, 3f, 4f), null);
        _store.Post(Foe, soldier, 4, new StackTrait(3f, 3f, 4f), null);

        for (var second = 0; second <= 5; second++)
            _store.Frame(second, _world);

        Assert.AreEqual(94f, _world.HealthOf(player), Delta, "3 a second for 4 s, half of it");
        Assert.AreEqual(88f, _world.HealthOf(soldier), Delta);
    }

    [TestMethod]
    public void Held_TellsWhatTheManHas_AsHeTakesIt_AndWhatHisMountHas()
    {
        var man = new FakeAgent();
        var horse = new FakeAgent();
        var held = new HeldEffect[HeldEffect.Kinds];
        _store.Post(Foe, man, 3, Bleed, Sunder, Dread, Slow, horse, 4);
        _store.Frame(10f, _world);
        _store.Post(Foe, man, 3, Bleed, null);
        _store.Frame(12f, _world);

        Assert.AreEqual(3, _store.Held(man, 3, horse, 4, 0.5f, 0.5f, held), "a drain on the morale is not shown");
        Assert.AreEqual((HeldEffectKind.Bleed, 1f, 6f), (held[0].Kind, held[0].Strength, held[0].SecondsLeft), "two hits of 1, half of it, for 6 s from the second");
        Assert.AreEqual((HeldEffectKind.Sunder, 5f, 6f), (held[1].Kind, held[1].Strength, held[1].SecondsLeft));
        Assert.AreEqual((HeldEffectKind.Slow, 30f, 3f), (held[2].Kind, held[2].Strength, held[2].SecondsLeft));

        Assert.AreEqual(2, _store.Held(man, 3, null, -1, 1f, 1f, held), "he left the saddle");
        Assert.AreEqual(0, _store.Held(new FakeAgent(), 3, new FakeAgent(), 4, 1f, 1f, held), "the next tenants of the two indices");
        _store.Frame(20f, _world);
        Assert.AreEqual(0, _store.Held(man, 3, horse, 4, 1f, 1f, held), "all ran out");
    }

    [TestMethod]
    public void Held_ABleedThatEndedBecauseTheManCouldNotBeTouched_IsNotShown()
    {
        var man = new FakeAgent();
        var held = new HeldEffect[HeldEffect.Kinds];
        Hit(man, 5, new StackTrait(1f, 5f, 60f), null, 10f);
        Assert.AreEqual(1, _store.Held(man, 5, null, -1, 1f, 1f, held));
        _world.Gone.Add(man);
        _store.Frame(11f, _world);
        _world.Gone.Remove(man);

        Assert.AreEqual(0, _store.Held(man, 5, null, -1, 1f, 1f, held), "he pays no more, though his stack has time left");
    }

    [TestMethod]
    public void Sunder_StacksForEveryAttacker_AndEndsAtItsTime()
    {
        var a = new FakeAgent();
        for (var i = 0; i < 7; i++)
            Hit(a, 5, null, Sunder, 10f);

        Assert.AreEqual(25f, _store.SunderOf(5, a), Delta);
        Assert.AreEqual(1, _store.SunderVictims);
        Assert.AreEqual(25f, _store.MaxSunder, Delta);
        Assert.AreEqual(0, _store.Bleeding, "a dent needs no tick");

        _store.Frame(17.9f, _world);
        Assert.AreEqual(25f, _store.SunderOf(5, a), Delta);
        _store.Frame(18f, _world);
        Assert.AreEqual(0f, _store.SunderOf(5, a));
    }

    [TestMethod]
    public void Sunder_ForAnotherAgentAtTheIndex_OrNone_IsZero()
    {
        var a = new FakeAgent();
        Assert.AreEqual(0f, _store.SunderOf(5, a), "nothing was posted");
        Hit(a, 5, null, Sunder, 10f);

        Assert.AreEqual(0f, _store.SunderOf(5, new FakeAgent()));
        Assert.AreEqual(0f, _store.SunderOf(5, null));
        Assert.AreEqual(0f, _store.SunderOf(-1, a));
    }

    // ---- the morale drain (slice 2) ----

    private void Frighten(FakeAgent agent, int index, StackTrait trait, float now)
    {
        Assert.IsTrue(_store.Post(Foe, agent, index, null, null, trait));
        _store.Frame(now, _world);
    }

    [TestMethod]
    public void Morale_PaysOnceASecond_TheRateTimesTheSecond_AndTouchesNoHealth()
    {
        var a = new FakeAgent();
        Frighten(a, 5, Arrows, 10f);
        Assert.IsTrue(_store.HasWork);
        Assert.AreEqual(1, _store.Shaken);
        _store.Frame(10.9f, _world);
        Assert.AreEqual(0, _world.MoraleWrites, "a second has not passed");

        _store.Frame(11f, _world);

        Assert.AreEqual(48.5f, _world.Morale[a], Delta);
        Assert.AreEqual((1L, 1L), (_store.MoraleVictims, _store.MoraleTicks));
        Assert.AreEqual(1.5d, _store.MoraleTaken, 0.001);
        Assert.AreEqual(1.5f, _store.MaxMorale, Delta);
        Assert.AreEqual((0, 0), (_world.Writes, _store.Bleeding));
    }

    [TestMethod]
    public void Morale_OneHit_TakesItsRateTimesItsSeconds_ThenStops()
    {
        var a = new FakeAgent();
        Frighten(a, 5, Arrows, 10f);

        for (var now = 10.1f; now < 30f; now += 0.1f)
            _store.Frame(now, _world);

        Assert.AreEqual(41f, _world.Morale[a], 0.01f, "1.5 morale a second for 6 seconds");
        Assert.AreEqual(0, _store.Shaken);
        Assert.IsFalse(_store.HasWork);
    }

    [TestMethod]
    public void Morale_ArrowsAndDreadAreOneStack_AndTheWeakerCapLeavesTheStrongerAlone()
    {
        var a = new FakeAgent();
        for (var i = 0; i < 4; i++)
            Frighten(a, 5, Arrows, 10f);
        Frighten(a, 5, Dread, 10f);
        Assert.AreEqual(4.5f, _store.MaxMorale, Delta);
        Assert.AreEqual(1, _store.MoraleVictims);

        _store.Frame(11f, _world);

        Assert.AreEqual(45.5f, _world.Morale[a], Delta);
        Assert.AreEqual(1, _world.MoraleWrites, "one payment, whatever the number of hits and their kind");
    }

    [TestMethod]
    public void Morale_ADreadBlowKeepsTheArrowsStackAlive()
    {
        var a = new FakeAgent();
        for (var i = 0; i < 4; i++)
            Frighten(a, 5, Arrows, 10f);

        Frighten(a, 5, Dread, 14f);
        _store.Frame(19f, _world);
        Assert.AreEqual(1, _store.Shaken, "the arrows alone end at 16, the blow at 14 holds them to 20");

        _store.Frame(21f, _world);
        Assert.AreEqual(0, _store.Shaken);
        Assert.AreEqual(4.5f, _store.MaxMorale, Delta, "the blow raises nothing");
    }

    [TestMethod]
    public void Morale_WhatTheManLoses_IsTheWorldsAnswerForHim()
    {
        var a = new FakeAgent();
        _world.Share = 0.25f;
        Frighten(a, 5, new StackTrait(4f, 4f, 6f), 10f);

        _store.Frame(11f, _world);

        Assert.AreEqual(49f, _world.Morale[a], Delta, "a veteran loses a quarter");
        Assert.AreEqual(1d, _store.MoraleTaken, 0.001);
    }

    [TestMethod]
    public void Morale_NeverTakesAManUnderTheFloor_SoNoEffectRoutsHimItself()
    {
        var a = new FakeAgent();
        _world.Morale[a] = 12f;
        Frighten(a, 5, new StackTrait(4f, 4f, 6f), 10f);

        for (var now = 11f; now < 20f; now += 1f)
            _store.Frame(now, _world);

        Assert.AreEqual(EffectLimits.MoraleFloor, _world.Morale[a], Delta);
        Assert.AreEqual(1, _world.MoraleWrites, "a man at the floor is not written again");
        Assert.AreEqual(2d, _store.MoraleTaken, 0.001);
        Assert.AreEqual(0, _store.Shaken, "his stack still ends");
    }

    [TestMethod]
    public void Morale_AManAlreadyUnderTheFloor_IsNotRaisedToIt()
    {
        var a = new FakeAgent();
        _world.Morale[a] = 3f;
        Frighten(a, 5, Arrows, 10f);

        _store.Frame(11f, _world);

        Assert.AreEqual(0, _world.MoraleWrites);
        Assert.AreEqual(3f, _world.Morale[a]);
    }

    [TestMethod]
    public void Morale_AHitOnAManWhoAlreadyRuns_ShakesNobody_AndStillBleedsHim()
    {
        foreach (var morale in new[] { -1f, float.NaN })
        {
            Setup();
            var a = new FakeAgent();
            _world.Morale[a] = morale;

            Frighten(a, 5, Arrows, 10f);

            Assert.AreEqual(0, _store.Shaken, "morale " + morale);
            Assert.AreEqual(0L, _store.MoraleVictims, "morale " + morale);
            Assert.AreEqual(0f, _store.MaxMorale, "morale " + morale);
            Assert.IsFalse(_store.HasWork, "morale " + morale);

            Assert.IsTrue(_store.Post(Foe, a, 5, Bleed, null, Arrows));
            _store.Frame(10f, _world);
            Assert.AreEqual((1, 0), (_store.Bleeding, _store.Shaken), "his wounds bleed while he runs");
        }
    }

    [TestMethod]
    public void Morale_AManWhoRunsOrHasNone_IsLetGoWithoutAWrite()
    {
        foreach (var morale in new[] { -1f, float.NaN })
        {
            Setup();
            var a = new FakeAgent();
            Frighten(a, 5, Arrows, 10f);
            _world.Morale[a] = morale;

            _store.Frame(11f, _world);

            Assert.AreEqual(0, _world.MoraleWrites, "morale " + morale);
            Assert.AreEqual(0, _store.Shaken, "morale " + morale);
        }
    }

    [TestMethod]
    public void Morale_ALossThatIsNoLoss_WritesNothing()
    {
        foreach (var share in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
        {
            Setup();
            var a = new FakeAgent();
            _world.Share = share;
            Frighten(a, 5, Arrows, 10f);

            _store.Frame(11f, _world);

            Assert.AreEqual(0, _world.MoraleWrites, "share " + share);
            Assert.AreEqual(1, _store.Shaken, "share " + share);
        }
    }

    [TestMethod]
    public void Morale_AVictimWhoLeft_OrAFriend_LosesNothing()
    {
        var gone = new FakeAgent();
        var friend = new FakeAgent();
        _world.Friends.Add(friend);
        Frighten(gone, 5, Arrows, 10f);
        Frighten(friend, 6, Arrows, 10f);
        Assert.AreEqual(1, _store.Shaken);
        _world.Gone.Add(gone);

        _store.Frame(11f, _world);

        Assert.AreEqual((0, 0), (_world.MoraleWrites, _store.Shaken));
    }

    [TestMethod]
    public void Morale_AndABleedOnOneMan_PayBoth_AndEndApart()
    {
        var a = new FakeAgent();
        Assert.IsTrue(_store.Post(Foe, a, 5, new StackTrait(1f, 5f, 2f), null, Dread));
        _store.Frame(10f, _world);

        _store.Frame(11f, _world);
        Assert.AreEqual((99f, 49f), (_world.Health[a], _world.Morale[a]));
        _store.Frame(12f, _world);

        Assert.AreEqual((0, 1), (_store.Bleeding, _store.Shaken));
    }

    [TestMethod]
    public void ShieldWall_ShutsOutSuppressingMissiles_AndPassesWhetherAShieldStoppedTheMissile()
    {
        var walled = new FakeAgent();
        var open = new FakeAgent();
        _world.Walled.Add(walled);

        Assert.IsTrue(_store.Post(Foe, walled, 5, null, null, Arrows, kind: EffectHitKind.Missile));
        _store.Frame(10f, _world);
        Assert.AreEqual(false, _world.LastShieldStoppedIt);
        Assert.AreEqual((0, 0L, 1L), (_store.Shaken, _store.MoraleVictims, _store.Walled));

        Assert.IsTrue(_store.Post(Foe, walled, 5, null, null, Arrows, kind: EffectHitKind.MissileOnShield));
        _store.Frame(10.5f, _world);
        Assert.AreEqual(true, _world.LastShieldStoppedIt);
        Assert.AreEqual((0, 0L, 2L), (_store.Shaken, _store.MoraleVictims, _store.Walled));

        Assert.IsTrue(_store.Post(Foe, open, 6, null, null, Arrows, kind: EffectHitKind.Missile));
        _store.Frame(11f, _world);
        Assert.AreEqual((1, 1L, 2L), (_store.Shaken, _store.MoraleVictims, _store.Walled));
    }

    [TestMethod]
    public void ShieldWall_LeavesMeleeDemoralizeAlone_AndNeverAsksTheWorld()
    {
        var a = new FakeAgent();
        _world.Walled.Add(a);

        Assert.IsTrue(_store.Post(Foe, a, 5, null, null, Dread, kind: EffectHitKind.Melee));
        _store.Frame(10f, _world);

        Assert.AreEqual(0, _world.WallAsks, "melee demoralize does not ask about a shield wall");
        Assert.AreEqual((1, 1L, 0L), (_store.Shaken, _store.MoraleVictims, _store.Walled));
    }

    [TestMethod]
    public void ShieldWall_AMissileThatWoundsAWalledMan_StillLeavesPunctureAndSlow()
    {
        var a = new FakeAgent();
        var mount = new FakeAgent();
        _world.Walled.Add(a);

        Assert.IsTrue(_store.Post(Foe, a, 5, Bleed, null, Arrows, Slow, mount, 6, EffectHitKind.Missile));
        _store.Frame(10f, _world);

        Assert.AreEqual((0, 1L), (_store.Shaken, _store.Walled));
        Assert.AreEqual((1, 1), (_store.Bleeding, _store.Slowed));
    }

    [TestMethod]
    public void ShieldWall_DoesNotCutShortADrainAlreadyRunning()
    {
        var a = new FakeAgent();
        Assert.IsTrue(_store.Post(Foe, a, 5, null, null, Arrows, kind: EffectHitKind.Missile));
        _store.Frame(10f, _world);
        _world.Walled.Add(a);

        Assert.IsTrue(_store.Post(Foe, a, 5, null, null, Arrows, kind: EffectHitKind.Missile));
        _store.Frame(11f, _world);

        Assert.AreEqual(1L, _store.Walled);
        Assert.AreEqual(1, _store.Shaken, "the drain that already ran is not cut short");
        Assert.AreEqual(1.5f, _store.MaxMorale, Delta, "the walled missile did not raise the stack");
        Assert.AreEqual(48.5f, _world.Morale[a], Delta);
        _store.Frame(16.5f, _world);
        Assert.AreEqual(0, _store.Shaken, "the walled missile at 11 did not extend the stack past 16");
    }

    [TestMethod]
    public void ShieldWall_IsNotAskedForAManWhoAlreadyRuns()
    {
        foreach (var morale in new[] { -1f, float.NaN })
        {
            Setup();
            var a = new FakeAgent();
            _world.Morale[a] = morale;
            _world.Walled.Add(a);

            Assert.IsTrue(_store.Post(Foe, a, 5, null, null, Arrows, kind: EffectHitKind.Missile));
            _store.Frame(10f, _world);

            Assert.AreEqual(0, _world.WallAsks, "after the existing morale test, morale " + morale);
            Assert.AreEqual(0L, _store.Walled, "morale " + morale);
        }
    }

    [TestMethod]
    public void StandDown_AndClear_LetTheShakenGo_AndClearForgetsTheirCounts()
    {
        var a = new FakeAgent();
        var walled = new FakeAgent();
        _world.Walled.Add(walled);
        Frighten(a, 5, Arrows, 10f);
        Assert.IsTrue(_store.Post(Foe, walled, 6, null, null, Arrows, kind: EffectHitKind.Missile));
        _store.Frame(11f, _world);

        _store.StandDown();
        Assert.AreEqual((0, 1L, 1L), (_store.Shaken, _store.MoraleVictims, _store.Walled));
        Assert.IsFalse(_store.HasWork);

        _store.Clear();
        Assert.AreEqual((0L, 0L, 0d, 0f, 0L), (_store.MoraleVictims, _store.MoraleTicks, _store.MoraleTaken, _store.MaxMorale, _store.Walled));
    }

    [TestMethod]
    public void StandDown_LetsEveryoneGo_KeepsTheCounts_AndTakesNoFurtherHit()
    {
        var a = new FakeAgent();
        Hit(a, 5, Bleed, Sunder, 10f);

        _store.StandDown();

        Assert.IsTrue(_store.StoodDown);
        Assert.AreEqual(0f, _store.SunderOf(5, a));
        Assert.AreEqual(0, _store.Bleeding);
        Assert.AreEqual(1, _store.Hits);
        Assert.IsFalse(_store.Post(Foe, a, 5, Bleed, Sunder));
    }

    [TestMethod]
    public void StandDownAndClear_ForgetTheUnsteadied_AndOnlyClearForgetsTheirCounts()
    {
        var a = new FakeAgent();
        _store.Post(Foe, a, 5, null, null, unsteady: Shaken);
        _store.Frame(10f, _world);
        Assert.AreEqual(25f, _store.UnsteadyFearOf(5, a), Delta);

        _store.StandDown();
        Assert.AreEqual(0f, _store.UnsteadyFearOf(5, a));
        Assert.AreEqual(0f, _store.UnsteadyMeleeOf(5, a));
        Assert.AreEqual(1L, _store.UnsteadyShaken, "the mission's end still writes the count");

        _store.Clear();
        Assert.AreEqual(0L, _store.UnsteadyShaken);
        Assert.AreEqual(0d, _store.UnsteadyMoraleTaken);
    }

    [TestMethod]
    public void Clear_IsANewMission()
    {
        var a = new FakeAgent();
        Hit(a, 5, Bleed, Sunder, 10f);
        _store.Post(Foe, a, 5, Bleed, Sunder);
        _store.StandDown();

        _store.Clear();
        _store.Frame(11f, _world);

        Assert.IsFalse(_store.StoodDown);
        Assert.AreEqual(0f, _store.SunderOf(5, a));
        Assert.AreEqual(0, _store.Bleeding);
        Assert.AreEqual(0, _store.Hits);
        Assert.AreEqual(0, _store.Dropped);
        Assert.AreEqual(0, _store.BleedVictims);
        Assert.AreEqual(0, _store.SunderVictims);
        Assert.AreEqual(0, _store.BleedTicks);
        Assert.AreEqual(0d, _store.BleedHealth);
        Assert.AreEqual(0f, _store.MaxBleed);
        Assert.AreEqual(0f, _store.MaxSunder);
        Assert.AreEqual(0, _world.Writes);
        Assert.IsTrue(_store.Post(Foe, a, 5, Bleed, Sunder));
    }

    [TestMethod]
    public void HitFrameAndRead_AllocateNothing()
    {
        Assert.IsTrue(AllocationCounter.Available, "without the counter this test proves nothing");
        var agents = new FakeAgent[200];
        for (var i = 0; i < agents.Length; i++)
        {
            agents[i] = new FakeAgent();
            _world.Health[agents[i]] = 100f;
            _world.Morale[agents[i]] = 100f;
        }
        Run(agents, 0f);

        // A collection that another thread starts gives back the rest of this thread's 8 KB block, and the counter then counts it. What the path allocates shows in every run.
        var allocated = long.MaxValue;
        for (var run = 1; run <= 5 && allocated != 0; run++)
        {
            foreach (var agent in agents)
                _world.Health[agent] = _world.Morale[agent] = 100f; // a man at one health, or at the morale floor, is never written to, so each run starts from whole men
            var before = AllocationCounter.ReadOrZero();
            Run(agents, run * 100f);
            allocated = System.Math.Min(allocated, AllocationCounter.ReadOrZero() - before);
        }

        Assert.AreEqual(0, allocated, "bytes for 2000 hits, 1000 frames, 4000 reads and 2000 effect lists");
        Assert.IsTrue(_world.SpeedUpdates > 0, "the frames built the speed of slowed mounts too");
    }

    private void Run(FakeAgent[] agents, float from)
    {
        var read = 0f;
        for (var frame = 0; frame < 1000; frame++)
        {
            for (var hit = 0; hit < 2; hit++)
            {
                var i = (frame * 2 + hit) % agents.Length;
                var mount = (i + 1) % agents.Length;
                _store.Post(Foe, agents[i], i, Bleed, Sunder, Arrows, Slow, agents[mount], mount, EffectHitKind.Melee, Shaken);
                read += _store.SunderOf(i, agents[i]) + _store.SlowOf(mount, agents[mount])
                    + _store.UnsteadyFearOf(i, agents[i]) + _store.UnsteadyMeleeOf(i, agents[i])
                    + _store.Held(agents[i], i, agents[mount], mount, 1f, 1f, _heldBuffer);
                if (_store.HasFear(agents[i], i) && _store.TryHeldFear(agents[i], i, 50f, out var mark, out var left))
                    read += left + (int)mark;
            }
            _store.Frame(from + frame * 0.016f, _world);
        }
        Assert.IsTrue(read >= 0f);
    }

    // ---- Unsteadied ----

    [TestMethod]
    public void Unsteady_DropsMoraleOnceThroughMoraleLossOf_ShakesForSixSeconds_CalmsForFour_AndFreesAfterTen()
    {
        var victim = new FakeAgent();
        _world.Morale[victim] = 50f;
        _world.Share = 0.6f;

        Assert.IsTrue(_store.Post(Foe, victim, 5, null, null, null, null, null, -1, EffectHitKind.Melee, Shaken));
        _store.Frame(10f, _world);

        Assert.AreEqual(47f, _world.Morale[victim], Delta, "5 times 0.6 taken once");
        Assert.AreEqual(1, _world.MoraleWrites);
        Assert.AreEqual(1L, _store.UnsteadyShaken);
        Assert.AreEqual(3d, _store.UnsteadyMoraleTaken, Delta);
        Assert.AreEqual(25f, _store.UnsteadyFearOf(5, victim), Delta);
        Assert.AreEqual(10f, _store.UnsteadyMeleeOf(5, victim), Delta);
        Assert.IsFalse(_store.CanBeUnsteadied(5, victim));

        _store.Frame(15.9f, _world);
        Assert.AreEqual(25f, _store.UnsteadyFearOf(5, victim), Delta, "still shaken inside 6 s");
        Assert.AreEqual(10f, _store.UnsteadyMeleeOf(5, victim), Delta);
        Assert.IsFalse(_store.CanBeUnsteadied(5, victim));

        _store.Frame(16f, _world);
        Assert.AreEqual(0f, _store.UnsteadyFearOf(5, victim), Delta, "shaken ended at 6 s");
        Assert.AreEqual(0f, _store.UnsteadyMeleeOf(5, victim), Delta);
        Assert.IsFalse(_store.CanBeUnsteadied(5, victim), "4 calm seconds hold from 16 to 20");

        _store.Frame(19.9f, _world);
        Assert.IsFalse(_store.CanBeUnsteadied(5, victim));

        _store.Frame(20f, _world);
        Assert.IsTrue(_store.CanBeUnsteadied(5, victim), "free again after 6 + 4 s");
    }

    [TestMethod]
    public void Unsteady_SecondHitInsideShakenOrCalmSeconds_ChangesNothing()
    {
        var victim = new FakeAgent();
        var stronger = new UnsteadyTrait(0.25f, 8f, 40f, 18f, 9f);
        _world.Morale[victim] = 50f;

        _store.Post(Foe, victim, 5, null, null, null, null, null, -1, EffectHitKind.Melee, Shaken);
        _store.Post(Foe, victim, 5, null, null, null, null, null, -1, EffectHitKind.Melee, stronger);
        _store.Frame(10f, _world);

        Assert.AreEqual(45f, _world.Morale[victim], Delta, "second hit in same frame did nothing");
        Assert.AreEqual(25f, _store.UnsteadyFearOf(5, victim), Delta);
        Assert.AreEqual(10f, _store.UnsteadyMeleeOf(5, victim), Delta);
        Assert.AreEqual(1L, _store.UnsteadyShaken);

        _store.Post(Foe, victim, 5, null, null, null, null, null, -1, EffectHitKind.Melee, stronger);
        _store.Frame(13f, _world);
        Assert.AreEqual(45f, _world.Morale[victim], Delta, "second hit while shaken did nothing");
        Assert.AreEqual(1L, _store.UnsteadyShaken);

        _store.Post(Foe, victim, 5, null, null, null, null, null, -1, EffectHitKind.Melee, stronger);
        _store.Frame(17f, _world);
        Assert.AreEqual(45f, _world.Morale[victim], Delta, "second hit during calm seconds did nothing");
        Assert.AreEqual(0f, _store.UnsteadyFearOf(5, victim), Delta);
        Assert.AreEqual(1L, _store.UnsteadyShaken);

        _store.Post(Foe, victim, 5, null, null, null, null, null, -1, EffectHitKind.Melee, stronger);
        _store.Frame(20f, _world);
        Assert.AreEqual(37f, _world.Morale[victim], Delta, "free at 20 s: now the second hit shakes him");
        Assert.AreEqual(40f, _store.UnsteadyFearOf(5, victim), Delta);
        Assert.AreEqual(18f, _store.UnsteadyMeleeOf(5, victim), Delta);
        Assert.AreEqual(2L, _store.UnsteadyShaken);
    }

    [TestMethod]
    public void Unsteady_NeverTakesMoraleBelowFloor_AndNeverRaisesBelowFloor()
    {
        var near = new FakeAgent();
        var below = new FakeAgent();
        _world.Morale[near] = 12f;
        _world.Morale[below] = 7f;

        _store.Post(Foe, near, 5, null, null, null, null, null, -1, EffectHitKind.Melee, Shaken);
        _store.Post(Foe, below, 6, null, null, null, null, null, -1, EffectHitKind.Melee, Shaken);
        _store.Frame(10f, _world);

        Assert.AreEqual(EffectLimits.MoraleFloor, _world.Morale[near], Delta);
        Assert.AreEqual(7f, _world.Morale[below], Delta, "already under floor: untouched");
        Assert.AreEqual(1, _world.MoraleWrites);
        Assert.AreEqual(2d, _store.UnsteadyMoraleTaken, Delta);
        Assert.AreEqual(2L, _store.UnsteadyShaken);
        Assert.AreEqual(10f, _store.UnsteadyMeleeOf(6, below), Delta);
    }

    [TestMethod]
    public void Unsteady_RefusesFriendGonePanickedAndNonEligible()
    {
        var friend = new FakeAgent();
        var gone = new FakeAgent();
        var panicked = new FakeAgent();
        var mounted = new FakeAgent();
        _world.Friends.Add(friend);
        _world.Gone.Add(gone);
        _world.Morale[panicked] = -1f;
        _world.NotUnsteady.Add(mounted);

        _store.Post(Foe, friend, 1, null, null, null, null, null, -1, EffectHitKind.Melee, Shaken);
        _store.Post(Foe, gone, 2, null, null, null, null, null, -1, EffectHitKind.Melee, Shaken);
        _store.Post(Foe, panicked, 3, null, null, null, null, null, -1, EffectHitKind.Melee, Shaken);
        _store.Post(Foe, mounted, 4, null, null, null, null, null, -1, EffectHitKind.Melee, Shaken);
        _store.Frame(10f, _world);

        Assert.AreEqual(0L, _store.UnsteadyShaken);
        Assert.AreEqual(0, _world.MoraleWrites);
        Assert.AreEqual(0f, _store.UnsteadyMeleeOf(1, friend));
        Assert.AreEqual(0f, _store.UnsteadyMeleeOf(2, gone));
        Assert.AreEqual(0f, _store.UnsteadyMeleeOf(3, panicked));
        Assert.AreEqual(0f, _store.UnsteadyMeleeOf(4, mounted));
    }

    [TestMethod]
    public void Unsteady_PlayerOnFoot_IsShakenWithoutAskingOrWritingMorale_AndShowsInHeld()
    {
        var player = new FakeAgent();
        _world.Players.Add(player);
        Assert.AreEqual(5, HeldEffect.Kinds);
        Assert.AreEqual(4, (int)HeldEffectKind.Unsteady, "Unsteady is the last value of HeldEffectKind");

        _store.Post(Foe, player, 7, null, null, null, null, null, -1, EffectHitKind.Melee, Shaken);
        _store.Frame(10f, _world);

        Assert.AreEqual(0, _world.MoraleReads, "asks no morale of the player");
        Assert.AreEqual(0, _world.MoraleWrites, "writes no morale for the player");
        Assert.AreEqual(1L, _store.UnsteadyShaken);
        Assert.AreEqual(10f, _store.UnsteadyMeleeOf(7, player), Delta);
        Assert.IsFalse(_store.CanBeUnsteadied(7, player));

        var held = new HeldEffect[HeldEffect.Kinds];
        var count = _store.Held(player, 7, null, -1, 1f, 1f, held);
        Assert.AreEqual(1, count);
        Assert.AreEqual(HeldEffectKind.Unsteady, held[0].Kind);
        Assert.AreEqual(10f, held[0].Strength, Delta);
        Assert.AreEqual(6f, held[0].SecondsLeft, Delta);

        _store.Frame(16f, _world);
        Assert.AreEqual(0, _store.Held(player, 7, null, -1, 1f, 1f, held), "calm seconds are not shown as shaken");
        Assert.IsFalse(_store.CanBeUnsteadied(7, player), "calm seconds still hold for the player");

        _store.Frame(20f, _world);
        Assert.IsTrue(_store.CanBeUnsteadied(7, player));
    }

    [TestMethod]
    public void UnsteadyTable_ConcurrentReadsAndWrites_NeverReturnGarbage()
    {
        var table = new UnsteadyTable<FakeAgent>();
        var a = new FakeAgent();
        var b = new FakeAgent();
        var stop = 0;
        var bad = 0;
        var reads = 0;
        using var started = new ManualResetEventSlim();

        var reader = Task.Run(() =>
        {
            while (Volatile.Read(ref stop) == 0)
            {
                var fear = table.ReadFear(5, a, 12f);
                var melee = table.ReadMelee(5, a, 12f);
                reads++;
                started.Set();
                if ((fear != 0f && fear != 25f) || (melee != 0f && melee != 10f))
                    Interlocked.Increment(ref bad);
            }
        });

        Assert.IsTrue(started.Wait(10000), "the reader runs before the first write");
        for (var i = 0; i < 20000; i++)
        {
            table.Set(5, a, 25f, 10f, 6f, 10f);
            if (i % 2 == 0)
                table.Clear();
            table.Set(5, b, 50f, 20f, 6f, 10f);
        }
        Volatile.Write(ref stop, 1);
        reader.Wait();

        Assert.AreEqual(0, bad, "a's question never gets b's percent, also across a clear");
        Assert.IsTrue(reads > 1, "the reader read while the writer wrote");
        table.Clear();
        Assert.AreEqual(0f, table.ReadFear(5, a, 12f));
    }

    // ---- poison: migrated PoisonStoreTests cases and interaction with bleed ----

    private void HitPoison(FakeAgent victim, int index, StackTrait poison, float at)
    {
        Assert.IsTrue(_store.Post(Foe, victim, index, null, null, poison: poison));
        _store.Frame(at, _world);
    }

    [TestMethod]
    public void Poison_TakesWholePoints_CarriesTheFraction_RoundsTheLastPayment_AndNeverUnderOneHealth()
    {
        var a = new FakeAgent();
        _world.Health[a] = 100f;
        HitPoison(a, 5, Poison, 10f);

        _store.Frame(11f, _world);
        Assert.AreEqual(99f, _world.HealthOf(a), Delta, "1.5 floors to 1 and carries 0.5");
        _store.Frame(12f, _world);
        Assert.AreEqual(97f, _world.HealthOf(a), Delta, "1.5 + 0.5 pays 2");

        for (var t = 13f; t <= 18f; t += 1f)
            _store.Frame(t, _world);
        Assert.AreEqual(88f, _world.HealthOf(a), Delta, "1.5 x 8 = 12 in all");
        Assert.AreEqual(0, _store.Poisoned);
        Assert.AreEqual(1L, _store.PoisonVictims);
        Assert.AreEqual(12d, _store.PoisonHealth, Delta);
        Assert.AreEqual(1.5f, _store.MaxPoison, Delta);

        var fractional = new FakeAgent();
        _world.Health[fractional] = 100f;
        HitPoison(fractional, 6, new StackTrait(0.6f, 0.6f, 3f), 20f);
        _store.Frame(21f, _world);
        Assert.AreEqual(100f, _world.HealthOf(fractional), Delta, "0.6 floors to 0");
        _store.Frame(22f, _world);
        Assert.AreEqual(99f, _world.HealthOf(fractional), Delta, "1.2 pays 1 and carries 0.2");
        _store.Frame(23f, _world);
        Assert.AreEqual(98f, _world.HealthOf(fractional), Delta, "last payment 0.8 rounds to 1");

        var low = new FakeAgent();
        _world.Health[low] = 3f;
        HitPoison(low, 7, new StackTrait(10f, 10f, 4f), 30f);
        _store.Frame(31f, _world);
        Assert.AreEqual(1f, _world.HealthOf(low), Delta, "never under 1 health");
        _store.Frame(32f, _world);
        Assert.AreEqual(1f, _world.HealthOf(low), Delta, "stays at 1 health");
    }

    [TestMethod]
    public void Poison_NeverStacks_RenewsLongerTimeAndStrongerRate_AndWeakPoisonDoesNotRenewStrongOne()
    {
        var a = new FakeAgent();
        _world.Health[a] = 100f;
        HitPoison(a, 5, new StackTrait(2f, 2f, 5f), 10f);

        HitPoison(a, 5, new StackTrait(2f, 2f, 5f), 12f);
        Assert.AreEqual(1L, _store.PoisonVictims, "renewal is not a second victim");
        Assert.AreEqual(2f, _store.MaxPoison, Delta, "rate does not stack");
        _store.Frame(13f, _world);
        Assert.AreEqual(94f, _world.HealthOf(a), Delta, "2 a second for 3 s, not 4");

        HitPoison(a, 5, new StackTrait(4f, 4f, 3f), 14f);
        Assert.AreEqual(4f, _store.MaxPoison, Delta, "stronger rate stands");
        var held = new HeldEffect[HeldEffect.Kinds];
        Assert.AreEqual(1, _store.Held(a, 5, null, -1, 1f, 1f, held));
        Assert.AreEqual(4f, held[0].Strength, Delta);
        Assert.AreEqual(3f, held[0].SecondsLeft, Delta, "14+3=17 matches existing end 12+5=17");

        HitPoison(a, 5, new StackTrait(1f, 1f, 20f), 15f);
        _store.Frame(15f, _world);
        Assert.AreEqual(1, _store.Held(a, 5, null, -1, 1f, 1f, held));
        Assert.AreEqual(4f, held[0].Strength, Delta, "1 is under 0.75 of 4: refused");
        Assert.AreEqual(2f, held[0].SecondsLeft, Delta, "weak hit does not extend the strong poison");

        HitPoison(a, 5, new StackTrait(3f, 3f, 10f), 16f);
        Assert.AreEqual(1, _store.Held(a, 5, null, -1, 1f, 1f, held));
        Assert.AreEqual(4f, held[0].Strength, Delta, "3 is at 0.75 of 4: keeps stronger rate 4");
        Assert.AreEqual(10f, held[0].SecondsLeft, Delta, "and extends the duration");
    }

    [TestMethod]
    public void Poison_AppliesResistanceWeaknessAndPlayersWoundShare()
    {
        var resistant = new FakeAgent();
        var weak = new FakeAgent();
        var player = new FakeAgent();
        _world.Health[resistant] = 100f;
        _world.Health[weak] = 100f;
        _world.Health[player] = 100f;
        _world.PoisonPercent[resistant] = 50f;
        _world.PoisonPercent[weak] = -100f;
        _world.WoundShare[player] = 0.5f;
        _world.PoisonPercent[player] = 50f;

        var trait = new StackTrait(4f, 4f, 4f);
        HitPoison(resistant, 1, trait, 10f);
        HitPoison(weak, 2, trait, 10f);
        HitPoison(player, 3, trait, 10f);
        for (var t = 11f; t <= 14f; t += 1f)
            _store.Frame(t, _world);

        Assert.AreEqual(92f, _world.HealthOf(resistant), Delta, "4 x 0.5 x 4 = 8");
        Assert.AreEqual(68f, _world.HealthOf(weak), Delta, "4 x 2.0 x 4 = 32");
        Assert.AreEqual(96f, _world.HealthOf(player), Delta, "4 x 0.5 share x 0.5 resist x 4 = 4");
    }

    [TestMethod]
    public void Poison_AnotherManAtTheSameIndex_StartsFreshWithNoCarriedFraction()
    {
        var first = new FakeAgent();
        var second = new FakeAgent();
        _world.Health[first] = 100f;
        _world.Health[second] = 100f;
        HitPoison(first, 9, new StackTrait(1.8f, 1.8f, 8f), 10f);
        _store.Frame(11f, _world);
        Assert.AreEqual(99f, _world.HealthOf(first), Delta, "carries 0.8");

        HitPoison(second, 9, new StackTrait(1.2f, 1.2f, 4f), 11.5f);
        _store.Frame(12.5f, _world);

        Assert.AreEqual(99f, _world.HealthOf(second), Delta, "fresh carry 0, so 1.2 floors to 1 instead of 2");
        Assert.AreEqual(2L, _store.PoisonVictims);
        Assert.AreEqual(1, _store.Poisoned);
    }

    [TestMethod]
    public void Poison_ThreeHundredMenPoisonedAtOnce_EachPaysOnHisOwnSecond()
    {
        var victims = new FakeAgent[300];
        for (var i = 0; i < victims.Length; i++)
        {
            victims[i] = new FakeAgent();
            _world.Health[victims[i]] = 100f;
        }
        for (var i = 0; i < 150; i++)
            Assert.IsTrue(_store.Post(Foe, victims[i], i, null, null, poison: new StackTrait(2f, 2f, 2f)));
        _store.Frame(10f, _world);
        for (var i = 150; i < 300; i++)
            Assert.IsTrue(_store.Post(Foe, victims[i], i, null, null, poison: new StackTrait(2f, 2f, 2f)));
        _store.Frame(10.5f, _world);

        Assert.AreEqual(300, _store.Poisoned);
        Assert.AreEqual(300L, _store.PoisonVictims);

        _store.Frame(11f, _world);
        Assert.AreEqual(98f, _world.HealthOf(victims[0]), Delta, "first cohort paid at t=11");
        Assert.AreEqual(100f, _world.HealthOf(victims[150]), Delta, "second cohort waits for t=11.5");

        _store.Frame(11.5f, _world);
        Assert.AreEqual(98f, _world.HealthOf(victims[150]), Delta, "second cohort paid at t=11.5");

        _store.Frame(12f, _world);
        _store.Frame(12.5f, _world);
        Assert.AreEqual(0, _store.Poisoned);
        Assert.AreEqual(600L, _store.PoisonTicks);
        Assert.AreEqual(1200d, _store.PoisonHealth, Delta);
    }

    [TestMethod]
    public void Poison_StandDownAndClear_StopAndResetEverything()
    {
        var a = new FakeAgent();
        _world.Health[a] = 100f;
        HitPoison(a, 5, Poison, 10f);
        _store.Frame(11f, _world);

        _store.StandDown();
        Assert.IsTrue(_store.StoodDown);
        Assert.AreEqual(0, _store.Poisoned);
        Assert.IsFalse(_store.HasWork);
        Assert.IsFalse(_store.Post(Foe, a, 5, null, null, poison: Poison));
        Assert.AreEqual(1L, _store.PoisonVictims, "counts survive StandDown for the check line");
        Assert.AreEqual(1L, _store.PoisonTicks);

        _store.Clear();
        Assert.IsFalse(_store.StoodDown);
        Assert.AreEqual(0L, _store.PoisonVictims);
        Assert.AreEqual(0L, _store.PoisonTicks);
        Assert.AreEqual(0d, _store.PoisonHealth, Delta);
        Assert.AreEqual(0f, _store.MaxPoison, Delta);
        Assert.IsTrue(_store.Post(Foe, a, 5, null, null, poison: Poison));
    }

    [TestMethod]
    public void BleedAndPoison_Together_BothPayAndKeepOneHealth()
    {
        var a = new FakeAgent();
        _world.Health[a] = 10f;
        Assert.IsTrue(_store.Post(Foe, a, 5, new StackTrait(3f, 3f, 4f), null, poison: new StackTrait(2f, 2f, 4f)));
        _store.Frame(10f, _world);

        _store.Frame(11f, _world);
        Assert.AreEqual(5f, _world.HealthOf(a), Delta, "3 bleed + 2 poison = 5 taken");
        _store.Frame(12f, _world);
        Assert.AreEqual(1f, _world.HealthOf(a), Delta, "3 bleed leaves 2, then 2 poison stops at 1");
        _store.Frame(13f, _world);
        Assert.AreEqual(1f, _world.HealthOf(a), Delta, "neither takes the last point");
        Assert.IsTrue(_store.BleedTicks > 0 && _store.PoisonTicks > 0);
    }

    [TestMethod]
    public void Held_IncludesPoisonScaledByPoisonShare_AndDropsWhenManLeaves()
    {
        var man = new FakeAgent();
        var held = new HeldEffect[HeldEffect.Kinds];
        Assert.IsTrue(_store.Post(Foe, man, 5, Bleed, null, poison: new StackTrait(2f, 2f, 8f)));
        _store.Frame(10f, _world);
        _store.Frame(12f, _world);

        var count = _store.Held(man, 5, null, -1, woundShare: 0.5f, poisonShare: 0.25f, held);
        Assert.AreEqual(2, count);
        Assert.AreEqual((HeldEffectKind.Bleed, 0.5f, 4f), (held[0].Kind, held[0].Strength, held[0].SecondsLeft));
        Assert.AreEqual((HeldEffectKind.Poison, 0.5f, 6f), (held[1].Kind, held[1].Strength, held[1].SecondsLeft));

        _world.Gone.Add(man);
        _store.Frame(13f, _world);
        _world.Gone.Remove(man);
        Assert.AreEqual(0, _store.Held(man, 5, null, -1, 1f, 1f, held));
    }

    [TestMethod]
    public void Poison_RefusesFriendAndGoneAtDrain()
    {
        var friend = new FakeAgent();
        var gone = new FakeAgent();
        _world.Friends.Add(friend);
        _world.Gone.Add(gone);

        Assert.IsTrue(_store.Post(Foe, friend, 1, null, null, poison: Poison));
        Assert.IsTrue(_store.Post(Foe, gone, 2, null, null, poison: Poison));
        _store.Frame(10f, _world);

        Assert.AreEqual(0, _store.Poisoned);
        Assert.AreEqual(0L, _store.PoisonVictims);
    }

    // ---- use counts for the battle board report ----

    [TestMethod]
    public void UseCounts_BleedSunderSlowMoraleAndUnsteady_CountStartsAndRenewals_NotPayments()
    {
        var man = new FakeAgent();
        var mount = new FakeAgent();

        Assert.IsTrue(_store.Post(Foe, man, 5, Bleed, Sunder, Dread, Slow, mount, 6, EffectHitKind.Melee, Shaken));
        _store.Frame(10f, _world);
        Assert.AreEqual(1, _world.UsesByMark[(int)EffectMark.Bleed]);
        Assert.AreEqual(1, _world.UsesByMark[(int)EffectMark.Sunder]);
        Assert.AreEqual(1, _world.UsesByMark[(int)EffectMark.Demoralize]);
        Assert.AreEqual(1, _world.UsesByMark[(int)EffectMark.Slow]);
        Assert.AreEqual(1, _world.UsesByMark[(int)EffectMark.Unsteady]);
        Assert.AreSame(Foe, _world.LastUseAttacker);

        Assert.IsTrue(_store.Post(Foe, man, 5, Bleed, Sunder, Dread, Slow, mount, 6, EffectHitKind.Melee, Shaken));
        _store.Frame(11f, _world);
        Assert.AreEqual(2, _world.UsesByMark[(int)EffectMark.Bleed], "renewal counts");
        Assert.AreEqual(2, _world.UsesByMark[(int)EffectMark.Sunder], "renewal counts");
        Assert.AreEqual(2, _world.UsesByMark[(int)EffectMark.Demoralize], "renewal counts");
        Assert.AreEqual(2, _world.UsesByMark[(int)EffectMark.Slow], "renewal counts");
        Assert.AreEqual(1, _world.UsesByMark[(int)EffectMark.Unsteady], "unsteady refused while busy");
        Assert.AreEqual((1L, 1L, 1L, 1L, 1L),
            (_store.BleedVictims, _store.SunderVictims, _store.MoraleVictims, _store.SlowVictims, _store.UnsteadyShaken),
            "every existing victim count stays started-only");

        for (var t = 12f; t <= 16f; t += 1f)
            _store.Frame(t, _world);
        Assert.AreEqual(2, _world.UsesByMark[(int)EffectMark.Bleed], "bleed payment ticks never count");
        Assert.AreEqual(2, _world.UsesByMark[(int)EffectMark.Demoralize], "morale payment ticks never count");
    }

    [TestMethod]
    public void UseCounts_PunctureCountsAsPuncture_NeverAsBleed()
    {
        var man = new FakeAgent();
        var puncture = new StackTrait(0.5f, 1f, 6f);

        Assert.IsTrue(_store.Post(Foe, man, 5, puncture, null, kind: EffectHitKind.Missile, isPuncture: true));
        _store.Frame(10f, _world);
        Assert.IsTrue(_store.Post(Foe, man, 5, puncture, null, kind: EffectHitKind.Melee, isPuncture: true));
        _store.Frame(11f, _world);

        Assert.AreEqual(2, _world.UsesByMark[(int)EffectMark.Puncture]);
        Assert.AreEqual(0, _world.UsesByMark[(int)EffectMark.Bleed]);
        Assert.AreEqual(1L, _store.BleedVictims);
    }

    [TestMethod]
    public void UseCounts_Poison_CountsTheFirstAndARenewingHit_NotAWeakOneAgainstAStrongPoison()
    {
        var man = new FakeAgent();
        var strong = new StackTrait(3f, 3f, 8f);
        var weak = new StackTrait(1.5f, 1.5f, 8f);

        Assert.IsTrue(_store.Post(Foe, man, 5, null, null, poison: strong));
        _store.Frame(10f, _world);
        Assert.IsTrue(_store.Post(Foe, man, 5, null, null, poison: strong));
        _store.Frame(10.5f, _world);
        Assert.IsTrue(_store.Post(Foe, man, 5, null, null, poison: weak));
        _store.Frame(10.8f, _world);

        Assert.AreEqual(2, _world.UsesByMark[(int)EffectMark.Poison]);
        Assert.AreEqual(2, _world.TotalUses);
        Assert.AreEqual(1L, _store.PoisonVictims);
        Assert.AreEqual(3f, _store.MaxPoison);
    }

    [TestMethod]
    public void Poison_AManWhoCouldNotBeTouchedForAMoment_PaysHisStrongPoisonAgain_AfterAHitTooWeakToRenewIt()
    {
        var man = new FakeAgent();
        _world.Health[man] = 100f;
        HitPoison(man, 5, new StackTrait(3f, 3f, 60f), 10f);
        _world.Gone.Add(man);
        _store.Frame(11f, _world);
        Assert.AreEqual(0, _store.Poisoned);
        _world.Gone.Remove(man);

        HitPoison(man, 5, new StackTrait(1.5f, 1.5f, 8f), 15f);
        Assert.AreEqual(1, _store.Poisoned, "he is on the pay list again");
        _store.Frame(16f, _world);

        Assert.AreEqual(97f, _world.Health[man], Delta, "one second of the strong poison, nothing for the gap");
        Assert.AreEqual(1, _world.UsesByMark[(int)EffectMark.Poison], "the weak hit is no use");
        Assert.AreEqual(1L, _store.PoisonVictims);
    }

    [TestMethod]
    public void UseCounts_RefusedWeakerCap_DoesNotCountForAnyStackEffect()
    {
        var man = new FakeAgent();
        var mount = new FakeAgent();
        var strong = new StackTrait(20f, 25f, 8f);
        var weak = new StackTrait(1f, 5f, 8f);

        Assert.IsTrue(_store.Post(Foe, man, 5, strong, strong, strong, strong, mount, 6, EffectHitKind.Melee));
        _store.Frame(10f, _world);
        Assert.IsTrue(_store.Post(Foe, man, 5, weak, weak, weak, weak, mount, 6, EffectHitKind.Melee));
        _store.Frame(11f, _world);

        Assert.AreEqual(1, _world.UsesByMark[(int)EffectMark.Bleed]);
        Assert.AreEqual(1, _world.UsesByMark[(int)EffectMark.Sunder]);
        Assert.AreEqual(1, _world.UsesByMark[(int)EffectMark.Demoralize]);
        Assert.AreEqual(1, _world.UsesByMark[(int)EffectMark.Slow]);
        Assert.AreEqual(4, _world.TotalUses);
    }

    [TestMethod]
    public void UseCounts_SuppressCountsMissilesAndShieldHits_NotShieldWall_AndNotMelee()
    {
        var open = new FakeAgent();
        var walled = new FakeAgent();
        _world.Walled.Add(walled);

        _store.Post(Foe, open, 5, null, null, Arrows, kind: EffectHitKind.Missile);
        _store.Post(Foe, open, 5, null, null, Arrows, kind: EffectHitKind.MissileOnShield);
        _store.Post(Foe, walled, 6, null, null, Arrows, kind: EffectHitKind.Missile);
        _store.Post(Foe, walled, 6, null, null, Arrows, kind: EffectHitKind.MissileOnShield);
        _store.Frame(10f, _world);

        Assert.AreEqual(2, _world.UsesByMark[(int)EffectMark.Suppress]);
        Assert.AreEqual(0, _world.UsesByMark[(int)EffectMark.Demoralize]);
        Assert.AreEqual(2L, _store.Walled);
    }

    [TestMethod]
    public void UseCounts_FriendGonePanickedIneligibleAndFullInbox_CountNothing()
    {
        var friend = new FakeAgent();
        var gone = new FakeAgent();
        var panicked = new FakeAgent();
        var noUnsteady = new FakeAgent();
        _world.Friends.Add(friend);
        _world.Gone.Add(gone);
        _world.Morale[panicked] = -1f;
        _world.NotUnsteady.Add(noUnsteady);

        _store.Post(Foe, friend, 1, Bleed, Sunder, Dread, Slow, new FakeAgent(), 2, EffectHitKind.Melee, Shaken);
        _store.Post(Foe, gone, 3, Bleed, Sunder, Dread, Slow, new FakeAgent(), 4, EffectHitKind.Melee, Shaken);
        _store.Post(Foe, panicked, 5, null, null, Arrows, kind: EffectHitKind.Missile, unsteady: Shaken);
        _store.Post(Foe, noUnsteady, 6, null, null, null, null, null, -1, EffectHitKind.Melee, Shaken);
        _store.Frame(10f, _world);

        Assert.AreEqual(0, _world.TotalUses);

        var victim = new FakeAgent();
        for (var i = 0; i < RoleEffectStore<FakeAgent>.InboxSize; i++)
            Assert.IsTrue(_store.Post(Foe, victim, 7, Bleed, null));
        Assert.IsFalse(_store.Post(Foe, victim, 7, Bleed, null), "full inbox drops");
        _store.Frame(11f, _world);

        Assert.AreEqual(RoleEffectStore<FakeAgent>.InboxSize, _world.UsesByMark[(int)EffectMark.Bleed]);
    }

    [TestMethod]
    public void EffectStarted_FiresOncePerMarkOnFirstHit_NeverOnRenewalOrBusyUnsteady()
    {
        var man = new FakeAgent();
        var mount = new FakeAgent();

        Assert.IsTrue(_store.Post(Foe, man, 5, Bleed, Sunder, Dread, Slow, mount, 6, EffectHitKind.Melee, Shaken, poison: Poison));
        _store.Frame(10f, _world);
        Assert.AreEqual(1, _world.StartsByMark[(int)EffectMark.Bleed]);
        Assert.AreEqual(1, _world.StartsByMark[(int)EffectMark.Poison]);
        Assert.AreEqual(1, _world.StartsByMark[(int)EffectMark.Sunder]);
        Assert.AreEqual(1, _world.StartsByMark[(int)EffectMark.Demoralize]);
        Assert.AreEqual(1, _world.StartsByMark[(int)EffectMark.Slow]);
        Assert.AreEqual(1, _world.StartsByMark[(int)EffectMark.Unsteady]);
        Assert.AreEqual(6, _world.TotalStarts);
        Assert.AreSame(Foe, _world.LastStartAttacker);

        Assert.IsTrue(_store.Post(Foe, man, 5, Bleed, Sunder, Dread, Slow, mount, 6, EffectHitKind.Melee, Shaken, poison: Poison));
        _store.Frame(11f, _world);
        Assert.AreEqual(6, _world.TotalStarts, "renewals and busy Unsteady never fire EffectStarted");
        Assert.AreEqual(2, _world.UsesByMark[(int)EffectMark.Bleed], "CountUse still counts renewals");

        var pierced = new FakeAgent();
        var puncture = new StackTrait(0.5f, 1f, 6f);
        Assert.IsTrue(_store.Post(Foe, pierced, 7, puncture, null, kind: EffectHitKind.Missile, isPuncture: true));
        _store.Frame(12f, _world);
        Assert.IsTrue(_store.Post(Foe, pierced, 7, puncture, null, kind: EffectHitKind.Melee, isPuncture: true));
        _store.Frame(13f, _world);
        Assert.AreEqual(1, _world.StartsByMark[(int)EffectMark.Puncture]);
        Assert.AreEqual(1, _world.StartsByMark[(int)EffectMark.Bleed]);

        var suppressed = new FakeAgent();
        Assert.IsTrue(_store.Post(Foe, suppressed, 8, null, null, Arrows, kind: EffectHitKind.Missile));
        _store.Frame(14f, _world);
        Assert.IsTrue(_store.Post(Foe, suppressed, 8, null, null, Arrows, kind: EffectHitKind.MissileOnShield));
        _store.Frame(15f, _world);
        Assert.AreEqual(1, _world.StartsByMark[(int)EffectMark.Suppress]);
        Assert.AreEqual(1, _world.StartsByMark[(int)EffectMark.Demoralize]);
        Assert.AreEqual(8, _world.TotalStarts);
    }

    [TestMethod]
    public void EffectStarted_NeverFiresOnWeakerCapFriendGoneOrShieldWall()
    {
        var man = new FakeAgent();
        var mount = new FakeAgent();
        var strong = new StackTrait(20f, 25f, 8f);
        var weak = new StackTrait(1f, 5f, 8f);
        Assert.IsTrue(_store.Post(Foe, man, 5, strong, strong, strong, strong, mount, 6, EffectHitKind.Melee, poison: strong));
        _store.Frame(10f, _world);
        Assert.AreEqual(5, _world.TotalStarts);

        Assert.IsTrue(_store.Post(Foe, man, 5, weak, weak, weak, weak, mount, 6, EffectHitKind.Melee, poison: weak));
        var friend = new FakeAgent();
        var gone = new FakeAgent();
        var walled = new FakeAgent();
        _world.Friends.Add(friend);
        _world.Gone.Add(gone);
        _world.Walled.Add(walled);
        _store.Post(Foe, friend, 1, Bleed, Sunder, Dread, Slow, new FakeAgent(), 2, EffectHitKind.Melee, Shaken, poison: Poison);
        _store.Post(Foe, gone, 3, Bleed, Sunder, Dread, Slow, new FakeAgent(), 4, EffectHitKind.Melee, Shaken, poison: Poison);
        _store.Post(Foe, walled, 7, null, null, Arrows, kind: EffectHitKind.Missile);
        _store.Post(Foe, walled, 7, null, null, Arrows, kind: EffectHitKind.MissileOnShield);
        _store.Frame(11f, _world);

        Assert.AreEqual(5, _world.TotalStarts);
        Assert.AreEqual(0, _world.StartsByMark[(int)EffectMark.Suppress]);
    }

    [TestMethod]
    public void EffectStarted_FiresAgainAfterStackExpires()
    {
        var man = new FakeAgent();
        var mount = new FakeAgent();
        Assert.IsTrue(_store.Post(Foe, man, 5, Bleed, Sunder, Dread, Slow, mount, 6, EffectHitKind.Melee, Shaken, poison: Poison));
        _store.Frame(10f, _world);
        Assert.AreEqual(6, _world.TotalStarts);

        Assert.IsTrue(_store.Post(Foe, man, 5, Bleed, Sunder, Dread, Slow, mount, 6, EffectHitKind.Melee, Shaken, poison: Poison));
        _store.Frame(25f, _world);

        Assert.AreEqual(2, _world.StartsByMark[(int)EffectMark.Bleed]);
        Assert.AreEqual(2, _world.StartsByMark[(int)EffectMark.Poison]);
        Assert.AreEqual(2, _world.StartsByMark[(int)EffectMark.Sunder]);
        Assert.AreEqual(2, _world.StartsByMark[(int)EffectMark.Demoralize]);
        Assert.AreEqual(2, _world.StartsByMark[(int)EffectMark.Slow]);
        Assert.AreEqual(2, _world.StartsByMark[(int)EffectMark.Unsteady]);
        Assert.AreEqual(12, _world.TotalStarts);
    }

    [TestMethod]
    public void TryHeldFear_TracksSuppressAndDemoralize_UpdatesOnRenewal_KeepsOnRefused_AndClearsOnExpiryAndForget()
    {
        var man = new FakeAgent();
        Assert.IsFalse(_store.HasFear(man, 5));
        Assert.IsFalse(_store.TryHeldFear(man, 5, 50f, out _, out _));

        Assert.IsTrue(_store.Post(Foe, man, 5, null, null, Arrows, kind: EffectHitKind.Missile));
        _store.Frame(10f, _world);
        Assert.IsTrue(_store.HasFear(man, 5));
        Assert.IsTrue(_store.TryHeldFear(man, 5, 50f, out var mark, out var left));
        Assert.AreEqual(EffectMark.Suppress, mark);
        Assert.AreEqual(6f, left, Delta);

        Assert.IsTrue(_store.Post(Foe, man, 5, null, null, Dread, kind: EffectHitKind.Melee));
        _store.Frame(12f, _world);
        Assert.IsTrue(_store.HasFear(man, 5));
        Assert.IsTrue(_store.TryHeldFear(man, 5, 50f, out mark, out left));
        Assert.AreEqual(EffectMark.Demoralize, mark, "melee renewal switches the stored mark");
        Assert.AreEqual(6f, left, Delta);

        var weak = new StackTrait(1f, 1f, 6f);
        Assert.IsTrue(_store.Post(Foe, man, 5, null, null, weak, kind: EffectHitKind.Missile));
        _store.Frame(13f, _world);
        Assert.IsTrue(_store.HasFear(man, 5));
        Assert.IsTrue(_store.TryHeldFear(man, 5, 50f, out mark, out left));
        Assert.AreEqual(EffectMark.Demoralize, mark, "refused weaker hit keeps the stored mark");
        Assert.AreEqual(5f, left, Delta);

        _world.Gone.Add(man);
        _store.Frame(14f, _world);
        _world.Gone.Remove(man);
        Assert.IsFalse(_store.HasFear(man, 5), "unlisted while gone");
        Assert.IsFalse(_store.TryHeldFear(man, 5, 50f, out _, out _));

        Assert.IsTrue(_store.Post(Foe, man, 5, null, null, weak, kind: EffectHitKind.Missile));
        _store.Frame(15f, _world);
        Assert.IsTrue(_store.HasFear(man, 5), "refused hit relists the live stack");
        Assert.IsTrue(_store.TryHeldFear(man, 5, 50f, out mark, out left));
        Assert.AreEqual(EffectMark.Demoralize, mark, "refused relist keeps the old mark");
        Assert.AreEqual(3f, left, Delta);

        _store.Frame(18f, _world);
        Assert.IsFalse(_store.HasFear(man, 5), "stack ended");
        Assert.IsFalse(_store.TryHeldFear(man, 5, 50f, out _, out _));

        Assert.IsTrue(_store.Post(Foe, man, 5, null, null, Arrows, kind: EffectHitKind.MissileOnShield));
        _store.Frame(20f, _world);
        Assert.IsTrue(_store.HasFear(man, 5));
        Assert.IsTrue(_store.TryHeldFear(man, 5, 50f, out mark, out _));
        Assert.AreEqual(EffectMark.Suppress, mark);
        _store.StandDown();
        Assert.IsFalse(_store.HasFear(man, 5), "StandDown forgets");
        Assert.IsFalse(_store.TryHeldFear(man, 5, 50f, out _, out _));

        _store.Clear();
        Assert.IsTrue(_store.Post(Foe, man, 5, null, null, Dread, kind: EffectHitKind.Melee));
        _store.Frame(25f, _world);
        Assert.IsTrue(_store.HasFear(man, 5));
        _store.Clear();
        Assert.IsFalse(_store.HasFear(man, 5), "Clear forgets");
        Assert.IsFalse(_store.TryHeldFear(man, 5, 50f, out _, out _));
    }

    [TestMethod]
    public void TryHeldFear_WhileAnotherManHasADrain_RefusesAManWithoutOne_AnotherAgentAtTheIndex_AndABadIndex()
    {
        var man = new FakeAgent();
        var other = new FakeAgent();
        Assert.IsTrue(_store.Post(Foe, other, 7, null, null, Arrows, kind: EffectHitKind.Missile));
        _store.Frame(10f, _world);
        Assert.IsTrue(_store.HasFear(other, 7));

        Assert.IsFalse(_store.HasFear(man, 5), "a man with no drain");
        Assert.IsFalse(_store.HasFear(man, 7), "another agent at the drained index");
        Assert.IsFalse(_store.HasFear(other, -1), "an index under the table");
        Assert.IsFalse(_store.HasFear(other, int.MaxValue), "an index past the table");
        Assert.IsFalse(_store.TryHeldFear(man, 7, 50f, out var mark, out var left), "another agent at the drained index");
        Assert.AreEqual(default(EffectMark), mark);
        Assert.AreEqual(0f, left);
        Assert.IsFalse(_store.TryHeldFear(other, -1, 50f, out mark, out left), "an index under the table");
        Assert.AreEqual(default(EffectMark), mark);
        Assert.AreEqual(0f, left);

        Assert.IsTrue(_store.Post(Foe, man, 5, null, null, Arrows, kind: EffectHitKind.Missile));
        _store.Frame(11f, _world);
        _world.Gone.Add(man);
        _store.Frame(13f, _world);
        _world.Gone.Remove(man);
        Assert.IsTrue(_store.HasFear(other, 7), "the other drain still runs");
        Assert.IsFalse(_store.HasFear(man, 5), "his stack has time left, but he left the list while gone");
        Assert.IsFalse(_store.TryHeldFear(man, 5, 50f, out mark, out left));
        Assert.AreEqual(default(EffectMark), mark);
        Assert.AreEqual(0f, left);
    }

    [TestMethod]
    public void TryHeldFear_RefusesAManWhoRunsOrHasNoMorale_AndShowsTheDrainAtAndUnderTheFloor()
    {
        var man = new FakeAgent();
        Assert.IsTrue(_store.Post(Foe, man, 5, null, null, Arrows, kind: EffectHitKind.Missile));
        _store.Frame(10f, _world);
        Assert.IsTrue(_store.HasFear(man, 5));

        foreach (var morale in new[] { -1f, -0.01f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            Assert.IsFalse(_store.TryHeldFear(man, 5, morale, out _, out _), "morale " + morale);

        foreach (var morale in new[] { 0f, 9.9f, 10f, 10.1f, 100f })
        {
            Assert.IsTrue(_store.TryHeldFear(man, 5, morale, out var mark, out var left), "the engine gives back morale at the floor and the drain takes it: morale " + morale);
            Assert.AreEqual(EffectMark.Suppress, mark);
            Assert.AreEqual(6f, left, Delta);
        }
    }
}
