using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Domain;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.CareerSystem.Abilities;
using TAOM.Features.CareerSystem.Hooks;
using TAOM.Features.CombatMechanics;
using TAOM.Features.CombatMechanics.Hooks;
using TAOM.Features.CoopInterop;
using TAOM.Features.CoopInterop.Missions;
using TAOM.Features.CultureDoctrine.Hooks;
using TAOM.Features.DreadAura;
using TAOM.Features.Stamina.Hooks;
using TAOM.Features.TrollSkills;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TAOM.Tests.Infrastructure;

// Wheel knockdown (#1719): pure geometry and chance rules, allocation-free scheduler and cooldowns with fakes,
// data loading/validation/merge/build, check line and telemetry, and engine-boundary source pins.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class WheelsKnockdownTests
{
    private const float Delta = 0.0001f;
    private static readonly IReadOnlyDictionary<string, int> NoRaces = new Dictionary<string, int>();

    private readonly WheelsKnockdownService _service = new WheelsKnockdownService();

    private static WheelsRow ValidRow(float chance = 0.4f) => new WheelsRow
    {
        Chance = chance,
        MinSpeed = 5f,
        Near = 0.7f,
        Far = 1.6f,
        Length = 0.9f,
        Damage = 3f,
        CooldownSeconds = 3f,
    };

    private static WheelsTrait ValidTrait(float chance = 0.4f, float damage = 3f, float cooldown = 3f) =>
        new WheelsTrait(chance, 5f, 0.7f, 1.6f, 0.9f, damage, cooldown);

    // ---- speed gate and strip geometry ----

    /// <summary>One look of a cart that drove 2 m along +x in 0.2 s (10 m/s) and has its axle at the origin now.</summary>
    private bool Sweep(out CartSweep sweep, float fromX = -2f, float elapsed = 0.2f, float minSpeed = 5f) =>
        _service.TryBuildSweep(fromX, 0f, 0f, elapsed, 0f, 0f, 0f, 1f, 0f, minSpeed, 0.7f, 1.6f, 0.9f, out sweep);

    [DataTestMethod]
    [DataRow(0.69f, false, DisplayName = "inside near edge on left")]
    [DataRow(0.70f, true, DisplayName = "on near edge on left")]
    [DataRow(1.60f, true, DisplayName = "on far edge on left")]
    [DataRow(1.61f, false, DisplayName = "outside far edge on left")]
    [DataRow(-0.69f, false, DisplayName = "inside near edge on right")]
    [DataRow(-0.70f, true, DisplayName = "on near edge on right")]
    [DataRow(-1.60f, true, DisplayName = "on far edge on right")]
    [DataRow(-1.61f, false, DisplayName = "outside far edge on right")]
    public void StripEdges_BothSides_MatchNearAndFarInclusively(float sideOffset, bool expected)
    {
        Assert.IsTrue(Sweep(out var sweep));

        foreach (var along in new[] { 0.5f, -1.5f }) // beside the wheels now, and beside the way they made
        {
            Assert.AreEqual(expected, _service.TryInStrip(in sweep, along, sideOffset, 0f, out var awayX, out var awayY), $"along {along}");
            if (!expected)
                continue;
            Assert.AreEqual(0f, awayX, Delta);
            Assert.AreEqual(sideOffset > 0f ? 1f : -1f, awayY, Delta, "the blow throws the man outward, away from the wheel");
        }
    }

    [DataTestMethod]
    [DataRow(0.9f, 0f, true, DisplayName = "at the wheel's front edge")]
    [DataRow(0.91f, 0f, false, DisplayName = "before the wheels, beside the team")]
    [DataRow(-2f, 0f, true, DisplayName = "where the axle was at the last look")]
    [DataRow(-2.89f, 0f, true, DisplayName = "beside the rear of the wheel as it stood at the last look")]
    [DataRow(-2.91f, 0f, false, DisplayName = "behind the wheels of the last look")]
    [DataRow(0f, 1.5f, true, DisplayName = "at vertical tolerance above")]
    [DataRow(0f, -1.5f, true, DisplayName = "at vertical tolerance below")]
    [DataRow(0f, 1.51f, false, DisplayName = "above vertical tolerance")]
    [DataRow(0f, -1.51f, false, DisplayName = "below vertical tolerance")]
    public void Strip_StandsAroundTheAxle_AndAlongTheWayItMade(float along, float z, bool expected)
    {
        Assert.IsTrue(Sweep(out var sweep));

        Assert.AreEqual(expected, _service.TryInStrip(in sweep, along, 1.3f, z, out _, out _));
    }

    [TestMethod]
    public void SweptWay_OverALongFrame_CatchesAManPassedBetweenTwoLooks()
    {
        Assert.IsTrue(_service.TryBuildSweep(0f, 0f, 0f, 0.4f, 4.8f, 0f, 1f, 1f, 0f, 5f, 0.7f, 1.6f, 0.9f, out var sweep), "12 m/s up a slope");

        Assert.IsTrue(_service.TryInStrip(in sweep, 0.6f, 1.2f, 0.1f, out _, out var left));
        Assert.AreEqual(1f, left, Delta);
        Assert.IsTrue(_service.TryInStrip(in sweep, 0.6f, -1.2f, 0.1f, out _, out var right));
        Assert.AreEqual(-1f, right, Delta);
        Assert.IsFalse(_service.TryInStrip(in sweep, 0.6f, 1.2f, 1.7f, out _, out _), "inside the box, but above the slope at that place");
    }

    [DataTestMethod]
    [DataRow(-0.99f, 0.2f, false, DisplayName = "4.95 m/s, below the least speed")]
    [DataRow(-1.0f, 0.2f, true, DisplayName = "5 m/s, the least speed")]
    [DataRow(0f, 0.2f, false, DisplayName = "stuck: the team gallops and the cart stands")]
    [DataRow(2f, 0.2f, false, DisplayName = "reversing")]
    [DataRow(-2f, 0.5f, false, DisplayName = "the same way in a longer time")]
    [DataRow(-2f, 0f, false, DisplayName = "no time between two looks")]
    [DataRow(-6f, 0.2f, true, DisplayName = "30 m/s, the most a way may be")]
    [DataRow(-100f, 0.2f, false, DisplayName = "set down 100 m away: no way")]
    public void SpeedGate_ReadsTheWayTheCartMade(float fromX, float elapsed, bool expected) =>
        Assert.AreEqual(expected, Sweep(out _, fromX, elapsed));

    [TestMethod]
    public void SpeedGate_ASidewaysSlide_IsNoForwardWay() =>
        Assert.IsFalse(_service.TryBuildSweep(0f, -2f, 0f, 0.2f, 0f, 0f, 0f, 1f, 0f, 5f, 0.7f, 1.6f, 0.9f, out _));

    // ---- chance, cap, resistances, shield wall, set spear and non-lethal damage ----

    [TestMethod]
    public void EffectiveChance_CapsBaseAtSeventyFivePercent_AndAppliesEachResistanceAndDefence()
    {
        Assert.AreEqual(0.75f, _service.EffectiveChance(0.95f, 0f, 1f, shieldedWall: false, hasSetSpear: false), Delta, "base chance capped at 0.75");
        Assert.AreEqual(0.48f, _service.EffectiveChance(0.60f, 20f, 1f, shieldedWall: false, hasSetSpear: false), Delta, "heavy resist.knockdownPercent 20 leaves 0.8");
        Assert.AreEqual(0f, _service.EffectiveChance(0.60f, 100f, 1f, shieldedWall: false, hasSetSpear: false), Delta, "extra_heavy resist 100 blocks wheels");
        Assert.AreEqual(0.24f, _service.EffectiveChance(0.60f, 0f, 2.5f, shieldedWall: false, hasSetSpear: false), Delta, "dwarf race multiplier 2.5 divides chance");
        Assert.AreEqual(0.30f, _service.EffectiveChance(0.60f, 0f, 1f, shieldedWall: true, hasSetSpear: false), Delta, "shield wall halves chance");
        Assert.AreEqual(0.30f, _service.EffectiveChance(0.60f, 0f, 1f, shieldedWall: false, hasSetSpear: true), Delta, "setSpear halves chance");
        Assert.AreEqual(0.30f, _service.EffectiveChance(0.60f, 0f, 1f, shieldedWall: true, hasSetSpear: true), Delta, "shield wall or setSpear applies once");
        Assert.AreEqual(0.096f, _service.EffectiveChance(0.60f, 20f, 2.5f, shieldedWall: true, hasSetSpear: false), Delta, "heavy dwarf in shield wall");
    }

    [DataTestMethod]
    [DataRow(3f, 1f, 100f, 3)]
    [DataRow(3f, 1f, 4f, 3, DisplayName = "4 health less 3 leaves 1")]
    [DataRow(3f, 1f, 3.9f, 2, DisplayName = "less health, less damage: 1.9 stays")]
    [DataRow(3f, 1f, 2f, 1, DisplayName = "the engine drops a blow of 0 and its fall, so 1 is the least")]
    [DataRow(3f, 0.5f, 10f, 2)]
    [DataRow(3f, 0.25f, 10f, 1)]
    [DataRow(1f, 0.25f, 10f, 1, DisplayName = "a quarter of 1 is still a blow")]
    public void TryBlowDamage_IsAtLeastOne_AndNeverTakesTheLastHealthPoint(float damage, float share, float health, int expected)
    {
        Assert.IsTrue(_service.TryBlowDamage(damage, share, health, out var dealt));
        Assert.AreEqual(expected, dealt);
    }

    [DataTestMethod]
    [DataRow(1.9f)]
    [DataRow(1f)]
    [DataRow(0.5f)]
    public void TryBlowDamage_AManWithLessThanTwoHealth_IsLeftAlone(float health) =>
        Assert.IsFalse(_service.TryBlowDamage(3f, 1f, health, out _));

    // ---- NaN and infinity in every engine number ----

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    public void NonFiniteEngineNumbers_FailClosedEverywhere(float bad)
    {
        var good = new[] { -2f, 0f, 0f, 0.2f, 0f, 0f, 0f, 1f, 0f, 5f, 0.7f, 1.6f, 0.9f };
        bool Build(float[] a, out CartSweep s) => _service.TryBuildSweep(a[0], a[1], a[2], a[3], a[4], a[5], a[6], a[7], a[8], a[9], a[10], a[11], a[12], out s);
        for (var i = 0; i < good.Length; i++)
        {
            var one = (float[])good.Clone();
            one[i] = bad;
            Assert.IsFalse(Build(one, out _), $"argument {i}");
        }

        Assert.IsTrue(Build(good, out var sweep));
        Assert.IsFalse(_service.TryInStrip(in sweep, bad, 1.2f, 0f, out _, out _));
        Assert.IsFalse(_service.TryInStrip(in sweep, -1f, bad, 0f, out _, out _));
        Assert.IsFalse(_service.TryInStrip(in sweep, -1f, 1.2f, bad, out _, out _));

        Assert.AreEqual(0f, _service.EffectiveChance(bad, 0f, 1f, false, false));
        Assert.AreEqual(0f, _service.EffectiveChance(0.5f, bad, 1f, false, false));
        Assert.AreEqual(0f, _service.EffectiveChance(0.5f, 0f, bad, false, false));
        Assert.IsFalse(_service.RollWins(bad, 0.1f));
        Assert.IsFalse(_service.RollWins(0.5f, bad));
        Assert.IsFalse(_service.TryBlowDamage(bad, 1f, 100f, out _));
        Assert.IsFalse(_service.TryBlowDamage(3f, bad, 100f, out _));
        Assert.IsFalse(_service.TryBlowDamage(3f, 1f, bad, out _));
    }

    // ---- runner schedule, cooldowns and fakes ----

    private sealed class FakeAgent
    {
        public string Name = "";
        public bool Alive = true;
        public bool WarMachine = true;
        public float X;
        public float Y;
        public float Z;
        public float FwdX = 1f;
        public float FwdY;
        public float Health = 100f;
        public float WoundShare = 1f;
        public float KdResist;
        public float RaceMult = 1f;
        public bool ShieldWall;
        public bool SetSpear;
        public bool Immune;
        public bool CanDeliverTarget = true;
    }

    private sealed class FakeWorld : IWheelsWorld<FakeAgent>
    {
        public readonly List<FakeAgent> Enemies = new List<FakeAgent>();
        public readonly List<(FakeAgent Driver, FakeAgent Victim, int Damage, float AwayX, float AwayY)> Blows =
            new List<(FakeAgent, FakeAgent, int, float, float)>();
        public readonly List<FakeAgent> InspectedCarts = new List<FakeAgent>();
        public readonly List<FakeAgent> UseDrivers = new List<FakeAgent>();
        public float FixedRoll = 0.1f;
        public int WorldCalls;

        public bool IsDriverAlive(FakeAgent driver)
        {
            WorldCalls++;
            return driver.Alive;
        }

        public bool TryReadCart(FakeAgent driver, out float x, out float y, out float z, out float fwdX, out float fwdY)
        {
            WorldCalls++;
            InspectedCarts.Add(driver);
            if (!driver.WarMachine)
            {
                x = y = z = fwdX = fwdY = 0f;
                return false;
            }
            x = driver.X;
            y = driver.Y;
            z = driver.Z;
            fwdX = driver.FwdX;
            fwdY = driver.FwdY;
            return true;
        }

        public void GatherCandidates(FakeAgent driver, in WheelSweepBox box, List<WheelCandidate<FakeAgent>> into)
        {
            WorldCalls++;
            foreach (var enemy in Enemies)
                if (enemy.Alive && box.Contains(enemy.X, enemy.Y, enemy.Z))
                    into.Add(new WheelCandidate<FakeAgent>(enemy, enemy.X, enemy.Y, enemy.Z));
        }

        public bool TryReadVictim(FakeAgent victim, out float health, out float woundShare, out float knockdownResistPercent,
            out float raceKnockdownMultiplier, out bool shieldedWall, out bool hasSetSpear, out bool immune)
        {
            WorldCalls++;
            health = victim.Health;
            woundShare = victim.WoundShare;
            knockdownResistPercent = victim.KdResist;
            raceKnockdownMultiplier = victim.RaceMult;
            shieldedWall = victim.ShieldWall;
            hasSetSpear = victim.SetSpear;
            immune = victim.Immune;
            return victim.Alive;
        }

        public bool CanDeliver(FakeAgent driver, FakeAgent victim, out float health)
        {
            health = victim.Health;
            return driver.Alive && victim.Alive && victim.CanDeliverTarget;
        }

        public float NextRoll() => FixedRoll;

        public void DeliverBlow(FakeAgent driver, FakeAgent victim, int damage, float awayX, float awayY)
        {
            victim.Health -= damage;
            Blows.Add((driver, victim, damage, awayX, awayY));
        }

        public void CountUse(FakeAgent driver) => UseDrivers.Add(driver);
    }

    [TestMethod]
    public void Store_WithNoCarts_DoesZeroWork()
    {
        var store = new WheelsStore<FakeAgent>();
        var world = new FakeWorld();

        Assert.IsFalse(store.HasCarts);
        store.Frame(1f, world);

        Assert.AreEqual(0, world.WorldCalls);
    }

    /// <summary>Drives the cart past <paramref name="victim"/>: a look 2 m before it that only stores the place, then one with the axle at the origin 0.2 s later.</summary>
    private static void Pass(WheelsStore<FakeAgent> store, FakeWorld world, FakeAgent cart, float at)
    {
        cart.X = -2f;
        store.Frame(at - 0.2f, world);
        cart.X = 0f;
        store.Frame(at, world);
    }

    [TestMethod]
    public void Store_TheFirstLookOnlyStoresThePlace_AndAStuckCartFloorsNobody()
    {
        var store = new WheelsStore<FakeAgent>();
        var world = new FakeWorld { FixedRoll = 0.1f };
        // Far from the origin: a first look that took the empty slot for a place would see a way of 4 m past the man.
        var cart = new FakeAgent { Name = "c1", X = 4f };
        world.Enemies.Add(new FakeAgent { Name = "v1", X = 2f, Y = 1.2f });
        world.Enemies.Add(new FakeAgent { Name = "v2", X = 4.5f, Y = 1.2f });
        store.Register(cart, ValidTrait());

        for (var i = 0; i < 10; i++)
            store.Frame(1f + 0.25f * i, world);

        Assert.AreEqual(1L, store.CartsSeen);
        Assert.AreEqual(0L, store.Rolls, "the cart has not moved");

        cart.X = 6f;
        store.Frame(3.5f, world);

        Assert.AreEqual(1L, store.Rolls, "2 m in 0.25 s");
        Assert.AreEqual(1, world.Blows.Count);
    }

    [TestMethod]
    public void Store_AfterALongGap_TheOldPlaceIsNoWay()
    {
        var store = new WheelsStore<FakeAgent>();
        var world = new FakeWorld { FixedRoll = 0.1f };
        var cart = new FakeAgent { Name = "c1", X = -20f };
        world.Enemies.Add(new FakeAgent { Name = "v1", X = -5f, Y = 1.2f });
        store.Register(cart, ValidTrait());

        store.Frame(1f, world);
        cart.X = 0f;
        store.Frame(2.1f, world);

        Assert.AreEqual(0L, store.Rolls, "1.1 s is over the second that a way may take");
    }

    [TestMethod]
    public void Store_Cooldown_BlocksRepeatRollAfterBothHitAndMiss_AndAfterHorseCharge()
    {
        var store = new WheelsStore<FakeAgent>();
        var world = new FakeWorld { FixedRoll = 0.1f };
        var cart = new FakeAgent { Name = "c1" };
        var hitVictim = new FakeAgent { Name = "v1", X = -1f, Y = 1.2f };
        var missVictim = new FakeAgent { Name = "v2", X = -1.5f, Y = 1.2f };
        var chargedVictim = new FakeAgent { Name = "v3", X = -0.5f, Y = 1.2f };
        store.Register(cart, ValidTrait(chance: 0.4f, cooldown: 3f));

        world.Enemies.Add(hitVictim);
        Pass(store, world, cart, 1f);
        Assert.AreEqual((1L, 1L), (store.Rolls, store.Floored));
        Pass(store, world, cart, 3.9f);
        Assert.AreEqual(1L, store.Rolls, "still within 3 s after a hit");
        Pass(store, world, cart, 4.4f);
        Assert.AreEqual(2L, store.Rolls, "over since 1 + 3 = 4 s");

        world.Enemies.Clear();
        world.Enemies.Add(missVictim);
        world.FixedRoll = 0.9f;
        Pass(store, world, cart, 5f);
        Assert.AreEqual((3L, 1L), (store.Rolls, store.Resisted));
        world.FixedRoll = 0.1f;
        Pass(store, world, cart, 7.9f);
        Assert.AreEqual(3L, store.Rolls, "still within 3 s after a miss");
        Pass(store, world, cart, 8.4f);
        Assert.AreEqual(4L, store.Rolls, "over since 5 + 3 = 8 s");

        world.Enemies.Clear();
        world.Enemies.Add(chargedVictim);
        store.PostChargeHit(cart, chargedVictim);
        Pass(store, world, cart, 10f);
        Assert.AreEqual(4L, store.Rolls, "the cart's own animals just struck him");
        Pass(store, world, cart, 13f);
        Assert.AreEqual(5L, store.Rolls, "over since 9.8 + 3 = 12.8 s");
    }

    [TestMethod]
    public void Store_Schedule_LooksAtFiveHertz_AtMostTwoCartsAFrame()
    {
        var store = new WheelsStore<FakeAgent>();
        var world = new FakeWorld();
        var carts = Enumerable.Range(0, 5).Select(i => new FakeAgent { Name = "c" + i }).ToArray();
        foreach (var c in carts)
            store.Register(c, ValidTrait());

        store.Frame(1.00f, world);
        Assert.AreEqual(2, world.InspectedCarts.Count, "frame 1 inspects at most 2 carts");
        store.Frame(1.02f, world);
        Assert.AreEqual(4, world.InspectedCarts.Count, "frame 2 inspects next 2 carts");
        store.Frame(1.04f, world);
        Assert.AreEqual(5, world.InspectedCarts.Count, "frame 3 inspects the 5th cart");
        CollectionAssert.AreEquivalent(carts, world.InspectedCarts);
        store.Frame(1.19f, world);
        Assert.AreEqual(5, world.InspectedCarts.Count, "no cart due before 0.2 s (5 Hz)");
        store.Frame(1.21f, world);
        Assert.AreEqual(7, world.InspectedCarts.Count, "first 2 carts due again at +0.2 s");
        Assert.AreEqual(5L, store.CartsSeen);
    }

    [TestMethod]
    public void Store_BlowCap_DeliversAtMostFourBlowsAFrame_AndDefersTheRestToNextFrame()
    {
        var store = new WheelsStore<FakeAgent>();
        var world = new FakeWorld { FixedRoll = 0.05f };
        var cart = new FakeAgent { Name = "c1" };
        store.Register(cart, ValidTrait(chance: 0.75f));
        for (var i = 0; i < 6; i++)
            world.Enemies.Add(new FakeAgent { Name = "v" + i, X = -0.3f * i, Y = 1.2f });

        Pass(store, world, cart, 1f);
        Assert.AreEqual(6L, store.Rolls);
        Assert.AreEqual(4, world.Blows.Count, "at most 4 blows in one frame");

        world.Enemies[4].CanDeliverTarget = false; // he fell before the next frame: refused, and takes no place
        store.Frame(1.02f, world);
        Assert.AreEqual(5, world.Blows.Count, "the one left is paid on the next frame");
        Assert.AreEqual((5L, 1L), (store.Floored, store.Resisted));
    }

    [TestMethod]
    public void Store_ImmuneMonster_IsNeverFloored_AndStolenHorseDoesNotSweep()
    {
        var store = new WheelsStore<FakeAgent>();
        var world = new FakeWorld { FixedRoll = 0.01f };
        var thief = new FakeAgent { Name = "thief", WarMachine = false };
        var cart = new FakeAgent { Name = "cart" };
        world.Enemies.Add(new FakeAgent { Name = "troll", X = -1f, Y = 1.2f, Immune = true });
        store.Register(thief, ValidTrait(chance: 0.75f));
        store.Register(cart, ValidTrait(chance: 0.75f));

        Pass(store, world, cart, 1f);

        Assert.AreEqual(1L, store.CartsSeen, "a stolen horse is no cart");
        Assert.AreEqual(0, world.Blows.Count);
        Assert.AreEqual((0L, 1L), (store.Floored, store.Resisted));
    }

    [DataTestMethod]
    [DataRow(64, 60)]
    [DataRow(64, 25)]
    [DataRow(64, 12)]
    [DataRow(3, 60)]
    public void Store_Schedule_EveryCartKeepsItsLooks_AtAnyFrameRate(int carts, int framesPerSecond)
    {
        var store = new WheelsStore<FakeAgent>();
        var world = new FakeWorld { FixedRoll = 0.99f };
        var drivers = new List<FakeAgent>();
        for (var i = 0; i < carts; i++)
        {
            // Each cart has its own lane with one man beside it, so a roll can be his alone.
            var driver = new FakeAgent { Name = "c" + i, Y = i * 10f };
            drivers.Add(driver);
            store.Register(driver, ValidTrait());
        }

        for (var frame = 0; frame < framesPerSecond * 4; frame++)
        {
            var now = 1f + frame / (float)framesPerSecond;
            foreach (var driver in drivers)
                driver.X = (now - 1f) * 8f;
            store.Frame(now, world);
        }

        for (var i = 0; i < carts; i++)
        {
            var looks = world.InspectedCarts.Count(c => ReferenceEquals(c, drivers[i]));
            Assert.IsTrue(looks >= 13, $"cart {i} looked {looks} times in 4 s; at least 13 keep its way far under the second that a way may take");
        }
    }

    [TestMethod]
    public void Store_DriversWithoutACart_TakeNoLookFromTheOthers()
    {
        var store = new WheelsStore<FakeAgent>();
        var world = new FakeWorld();
        for (var i = 0; i < 3; i++)
            store.Register(new FakeAgent { Name = "afoot" + i, WarMachine = false }, ValidTrait());
        store.Register(new FakeAgent { Name = "cart" }, ValidTrait());

        store.Frame(1f, world);

        Assert.AreEqual(1L, store.CartsSeen, "the cart behind three drivers on foot looks in the first frame");
    }

    [TestMethod]
    public void Store_TwoCartsAtOneMan_NeverTakeHisLastPoint()
    {
        var store = new WheelsStore<FakeAgent>();
        var world = new FakeWorld { FixedRoll = 0.1f };
        var left = new FakeAgent { Name = "left" };
        var right = new FakeAgent { Name = "right" };
        var victim = new FakeAgent { Name = "v", X = 0.5f, Y = 1.2f, Health = 5f };
        world.Enemies.Add(victim);
        store.Register(left, ValidTrait());
        store.Register(right, ValidTrait());

        left.X = right.X = -2f;
        store.Frame(0.8f, world);
        left.X = right.X = 0f;
        store.Frame(1f, world);

        Assert.AreEqual(2L, store.Rolls, "each cart rolls him once");
        Assert.AreEqual(1f, victim.Health, "3 of his 5, then the 1 that leaves him one");
    }

    [TestMethod]
    public void Store_AManWhoLostHisHealthWhileTheBlowWaited_IsLeftAlone()
    {
        var store = new WheelsStore<FakeAgent>();
        var world = new FakeWorld { FixedRoll = 0.1f };
        var cart = new FakeAgent { Name = "c" };
        store.Register(cart, ValidTrait());
        for (var i = 0; i < 5; i++)
            world.Enemies.Add(new FakeAgent { Name = "v" + i, X = -0.3f * i, Y = 1.2f });

        Pass(store, world, cart, 1f);
        var last = world.Enemies.Single(v => world.Blows.All(b => !ReferenceEquals(b.Victim, v)));
        last.Health = 1f;
        store.Frame(1.02f, world);

        Assert.AreEqual(4, world.Blows.Count);
        Assert.AreEqual((4L, 1L), (store.Floored, store.Resisted));
    }

    [TestMethod]
    public void Store_TheSixtyFifthDriver_IsRefusedAndCounted_AndTheSameDriverTakesOnePlace()
    {
        var store = new WheelsStore<FakeAgent>();
        var first = new FakeAgent { Name = "c0" };
        store.Register(first, ValidTrait());
        store.Register(first, ValidTrait());
        for (var i = 1; i <= WheelsStore<FakeAgent>.MaxCarts; i++)
            store.Register(new FakeAgent { Name = "c" + i }, ValidTrait());

        Assert.AreEqual(1L, store.Refused);

        store.Clear();
        Assert.AreEqual(0L, store.Refused);
    }

    [TestMethod]
    public void Store_ADeadDriver_LeavesTheStore()
    {
        var store = new WheelsStore<FakeAgent>();
        var world = new FakeWorld { FixedRoll = 0.1f };
        var dead = new FakeAgent { Name = "dead" };
        var living = new FakeAgent { Name = "living" };
        store.Register(dead, ValidTrait());
        store.Register(living, ValidTrait());
        world.Enemies.Add(new FakeAgent { Name = "v", X = 0.5f, Y = 1.2f });

        dead.Alive = false;
        Pass(store, world, living, 1f);
        Assert.IsTrue(store.HasCarts);
        Assert.AreEqual(1L, store.Rolls, "the living one alone");
        CollectionAssert.DoesNotContain(world.InspectedCarts, dead);

        living.Alive = false;
        store.Frame(2f, world);
        Assert.IsFalse(store.HasCarts, "an empty store costs one flag test a frame");
    }

    [TestMethod]
    public void Store_StandDown_StopsIt_AndClearBringsItBackForTheNextMission()
    {
        var store = new WheelsStore<FakeAgent>();
        var world = new FakeWorld { FixedRoll = 0.1f };
        var cart = new FakeAgent { Name = "c" };
        world.Enemies.Add(new FakeAgent { Name = "v", X = 0.5f, Y = 1.2f });
        store.Register(cart, ValidTrait());
        Pass(store, world, cart, 1f);

        store.StandDown();
        var calls = world.WorldCalls;
        Pass(store, world, cart, 6f);
        Assert.IsTrue(store.StoodDown);
        Assert.IsFalse(store.HasCarts);
        Assert.AreEqual(calls, world.WorldCalls);

        store.Clear();
        Assert.IsFalse(store.StoodDown);
        Assert.AreEqual((0L, 0L, 0L, 0L), (store.CartsSeen, store.Rolls, store.Floored, store.Resisted));
        store.Frame(7f, world);
        Assert.AreEqual(calls, world.WorldCalls, "no cart of the old mission is left");

        store.Register(cart, ValidTrait());
        Pass(store, world, cart, 1f);
        Assert.AreEqual(1L, store.Floored);
    }

    [TestMethod]
    public void Store_UseCounts_CountFloors_AndSkipLostRollsImmuneAndRefusedDeliveries()
    {
        var store = new WheelsStore<FakeAgent>();
        var world = new FakeWorld { FixedRoll = 0.1f };
        var cart = new FakeAgent { Name = "c" };
        var floored = new FakeAgent { Name = "floored", X = -1f, Y = 1.2f };
        var immune = new FakeAgent { Name = "immune", X = -0.8f, Y = 1.2f, Immune = true };
        var gone = new FakeAgent { Name = "gone", X = -0.6f, Y = 1.2f, CanDeliverTarget = false };
        world.Enemies.AddRange(new[] { floored, immune, gone });
        store.Register(cart, ValidTrait(chance: 0.5f));

        Pass(store, world, cart, 1f);
        Assert.AreEqual(1, world.UseDrivers.Count);
        Assert.AreSame(cart, world.UseDrivers[0]);
        Assert.AreEqual(1L, store.Floored);

        world.Enemies.Clear();
        world.Enemies.Add(new FakeAgent { Name = "missed", X = -1f, Y = 1.2f });
        world.FixedRoll = 0.99f;
        Pass(store, world, cart, 5f);
        Assert.AreEqual(1, world.UseDrivers.Count, "a lost roll does not count");
        Assert.AreEqual(1L, store.Floored);
    }

    // ---- trait loader, validator, merge and builder ----

    [TestMethod]
    public void ConfigProvider_LoadsWheelsRow_AndSkipsARowOutsideItsLimits()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "TAOM_Wheels_" + Path.GetRandomFileName());
        try
        {
            Directory.CreateDirectory(Path.Combine(tempDir, "troop_roles"));
            var pathService = Substitute.For<IPathService>();
            pathService.ModuleDataPath.Returns(tempDir);
            var provider = new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>());
            File.WriteAllText(Path.Combine(tempDir, "troop_roles", "troop_roles.json"),
                "{ \"functions\": { \"charioteer\": { \"wheels\": { \"chance\": 0.4, \"minSpeed\": 5, \"near\": 0.7, \"far\": 1.6, \"length\": 0.9, \"damage\": 3, \"cooldownSeconds\": 3 } },"
                + " \"machinery\": { \"wheels\": { \"chance\": 0.4, \"minSpeed\": 5, \"near\": 1.6, \"far\": 0.7, \"length\": 0.9, \"damage\": 3, \"cooldownSeconds\": 3 } } } }");

            var config = provider.GetConfig();

            Assert.AreEqual(1, config.SkippedRows, "far below near");
            Assert.IsFalse(config.Functions.TryGetValue(TroopRoleFunction.Machinery, out var machinery) && machinery.Wheels != null);
            var w = config.Functions[TroopRoleFunction.Charioteer].Wheels!;
            Assert.AreEqual((0.4f, 5f, 0.7f, 1.6f, 0.9f, 3f, 3f), (w.Chance, w.MinSpeed, w.Near, w.Far, w.Length, w.Damage, w.CooldownSeconds));
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    [TestMethod]
    public void TraitValidator_ChecksEveryWheelsFieldRangeAndRelation_AndDynamicRefusesIt()
    {
        Assert.IsNull(TraitValidator.Problem(new TraitSet { Wheels = ValidRow() }));
        Assert.IsNotNull(TraitValidator.DynamicProblem(new TraitSet { Wheels = ValidRow() }));

        void Bad(Action<WheelsRow> mutate, string expectedField)
        {
            var row = ValidRow();
            mutate(row);
            var problem = TraitValidator.Problem(new TraitSet { Wheels = row });
            Assert.IsNotNull(problem, expectedField);
            StringAssert.Contains(problem, expectedField);
        }

        Bad(r => r.Chance = 0f, "wheels.chance");
        Bad(r => r.Chance = 1.1f, "wheels.chance");
        Bad(r => r.Chance = float.NaN, "wheels.chance");
        Bad(r => r.MinSpeed = 0f, "wheels.minSpeed");
        Bad(r => r.MinSpeed = 25f, "wheels.minSpeed");
        Bad(r => r.Near = -0.1f, "wheels.near");
        Bad(r => r.Near = 6f, "wheels.near");
        Bad(r => r.Far = 0.7f, "wheels.far");
        Bad(r => r.Far = 11f, "wheels.far");
        Bad(r => r.Length = 0f, "wheels.length");
        Bad(r => r.Length = 11f, "wheels.length");
        Bad(r => r.Damage = 0.9f, "wheels.damage");
        Bad(r => r.Damage = 51f, "wheels.damage");
        Bad(r => r.CooldownSeconds = 0.5f, "wheels.cooldownSeconds");
        Bad(r => r.CooldownSeconds = 31f, "wheels.cooldownSeconds");
    }

    [TestMethod]
    public void MergeAndBuilder_ScaleOnlyChance_AndCapAtSeventyFivePercent()
    {
        var merged = TraitMerge.Combine(new TraitSet { Wheels = ValidRow(0.4f) }, 1.5f, null, 1f).Wheels!;
        Assert.AreEqual(0.6f, merged.Chance, Delta);
        Assert.AreEqual((5f, 0.7f, 1.6f, 0.9f, 3f, 3f), (merged.MinSpeed, merged.Near, merged.Far, merged.Length, merged.Damage, merged.CooldownSeconds));

        var capped = TroopTraitsBuilder.Build(new TraitSet { Wheels = ValidRow(0.9f) }, NoRaces).Wheels!;
        Assert.AreEqual(0.75f, capped.Chance, Delta);
    }

    // ---- check line ----

    [TestMethod]
    public void Checks_WheelsLine_CoversIdPassSkipAndFailBranches()
    {
        Assert.IsTrue(OutcomeLog.IsValidId(TroopRoleChecks.WheelsId));
        Assert.AreEqual("taom.troop-roles.wheels", TroopRoleChecks.WheelsId);

        var log = Substitute.For<IOutcomeLog>();
        TroopRoleChecks.Wheels(log, "m1", new TroopRoleSnapshot { WheelsStoodDown = true, WheelCarts = 2, WheelRolls = 4, WheelFloored = 1, WheelResisted = 3 });
        TroopRoleChecks.Wheels(log, "m2", new TroopRoleSnapshot { EffectsOn = true, WheelCarts = 2, WheelRolls = 3, WheelFloored = 4, WheelResisted = 0 });
        TroopRoleChecks.Wheels(log, "m3", new TroopRoleSnapshot { EffectsOn = false, WheelCarts = 2 });
        TroopRoleChecks.Wheels(log, "m4", new TroopRoleSnapshot { EffectsOn = true, WheelCarts = 0 });
        TroopRoleChecks.Wheels(log, "m5", new TroopRoleSnapshot { EffectsOn = true, WheelCarts = 2, WheelRolls = 0 });
        TroopRoleChecks.Wheels(log, "m6", new TroopRoleSnapshot { EffectsOn = true, WheelCarts = 2, WheelRolls = 5, WheelFloored = 0, WheelResisted = 5 });
        TroopRoleChecks.Wheels(log, "m7", new TroopRoleSnapshot { EffectsOn = true, WheelCarts = 2, WheelRolls = 5, WheelFloored = 2, WheelResisted = 3 });
        TroopRoleChecks.Wheels(log, "m8", new TroopRoleSnapshot { EffectsOn = true, WheelCarts = 64, WheelsRefused = 6, WheelRolls = 5, WheelFloored = 2, WheelResisted = 3 });
        TroopRoleChecks.Wheels(log, "m9", new TroopRoleSnapshot { EffectsOn = false, WheelCarts = 2, WheelRolls = 5, WheelFloored = 2, WheelResisted = 3 });

        log.Received(1).Fail(TroopRoleChecks.WheelsId, "m1", "reason=stood-down carts=2 rolls=4 floored=1 resisted=3");
        log.Received(1).Fail(TroopRoleChecks.WheelsId, "m2", "carts=2 rolls=3 floored=4 resisted=0");
        log.Received(1).Skip(TroopRoleChecks.WheelsId, "m3", "reason=effects-off");
        log.Received(1).Skip(TroopRoleChecks.WheelsId, "m4", "reason=no-carts");
        log.Received(1).Skip(TroopRoleChecks.WheelsId, "m5", "reason=no-rolls carts=2 rolls=0 floored=0 resisted=0");
        log.Received(1).Skip(TroopRoleChecks.WheelsId, "m6", "reason=none-floored carts=2 rolls=5 floored=0 resisted=5");
        log.Received(1).Pass(TroopRoleChecks.WheelsId, "m7", "carts=2 rolls=5 floored=2 resisted=3");
        log.Received(1).Pass(TroopRoleChecks.WheelsId, "m8", "carts=64 rolls=5 floored=2 resisted=3 refused=6");
        log.Received(1).Pass(TroopRoleChecks.WheelsId, "m9", "carts=2 rolls=5 floored=2 resisted=3");
    }

    // ---- boundary wiring pins ----

    [TestMethod]
    public void WheelsRunner_ScansEnemyActiveAgentsWithoutNearbyLock_AndUsesExpectedHelpers()
    {
        var source = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/WheelsRunner.cs", stripComments: true);

        StringAssert.Contains(source, "if (!_runtime.EffectsLive || !_runtime.Wheels.HasCarts)");
        StringAssert.Contains(source, "team.ActiveAgents");
        Assert.IsFalse(source.Contains("GetNearbyEnemyAgents"), "no process-wide proximity lock");
        StringAssert.Contains(source, "EffectVictims.CanAffect(victim)");
        StringAssert.Contains(source, "EffectVictims.WoundShareOf(victim)");
        StringAssert.Contains(source, "Agent.ActionCodeType.Fall");
        StringAssert.Contains(source, "_runtime.IsKnockdownImmuneMonster(");
        StringAssert.Contains(source, "_runtime.PersonalKnockDownFactorOf(victim)");
        StringAssert.Contains(source, "immune = personal == null ||");
        StringAssert.Contains(source, "&& victim.GetCurrentActionType(0) != Agent.ActionCodeType.Fall");
        StringAssert.Contains(source, "RoleEffectRunner.BehindShieldWall(");
        StringAssert.Contains(source, "CustomAttacksUtils.TakeDirectedDamage(");
        StringAssert.Contains(source, "DamageTypes.Blunt");
        StringAssert.Contains(source, "knockDown: true");
        StringAssert.Contains(source, "void IWheelsWorld<Agent>.CountUse(Agent driver) => _runtime.CountUse(driver, EffectMark.Knockdown);");
    }

    [TestMethod]
    public void Wiring_ConnectsTickerHitHookMissionEndAndTrollSkillImmunity()
    {
        StringAssert.Contains(RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TeamBattleTicker.cs", stripComments: true), "_wheels.Tick(mission, now);");
        StringAssert.Contains(RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleRuntime.cs", stripComments: true), "Wheels.Register(agent, own.Wheels);");
        StringAssert.Contains(RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleHooks.Poison.cs", stripComments: true), "if (collision.IsHorseCharge)");
        StringAssert.Contains(RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleHooks.Effects.cs", stripComments: true), "|| runtime.ProfileOf(driver.Character).Traits.Wheels == null)");
        StringAssert.Contains(RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleHooks.Effects.cs", stripComments: true), "runtime.Wheels.PostChargeHit(driver, victim);");
        var end = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleMissionEnd.cs", stripComments: true);
        foreach (var line in new[] { "WheelCarts = runtime.Wheels.CartsSeen;", "WheelsRefused = runtime.Wheels.Refused;", "WheelRolls = runtime.Wheels.Rolls;", "WheelFloored = runtime.Wheels.Floored;", "WheelResisted = runtime.Wheels.Resisted;", "WheelsStoodDown = runtime.Wheels.StoodDown;" })
            StringAssert.Contains(end, "snapshot." + line);
        StringAssert.Contains(RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleRuntime.cs", stripComments: true), "Wheels.Clear();");
        var module = RepoPaths.ReadSource("Main/Features/TroopRoles/TroopRolesModule.cs", stripComments: true);
        StringAssert.Contains(module, "RaceAbilityHooks.IsShruggingOff(victim)");
        StringAssert.Contains(module, "ShouldShrugOffBlow(");
        StringAssert.Contains(module, "CareerTroopHooks.KnockDownResistance(careers.Value, victim, RaceAbilityHooks.KnockDownResistance(victim, 1f))");

        var previous = (TroopRoleHooks.Runtime, StaminaHooks.RoleMultipliers, StaminaHooks.RegenBoost, CareerTroopHooks.VictimFearFactor, SpawnAssignmentHooks.Runtime, FormationRoutingHooks.FunctionOf, CombatMechanicsHooks.ShieldWallHoldsCharge);
        try
        {
            using var container = new Container();
            container.RegisterInstance(Substitute.For<IPathService>());
            container.RegisterInstance(Substitute.For<IRaceManager>());
            container.RegisterInstance(Substitute.For<IModLogger>());
            container.RegisterInstance(Substitute.For<IRaceCombatModifiersResolver>());
            container.RegisterInstance(Substitute.For<ICareerAgentStatService>());
            container.RegisterInstance(Substitute.For<IDreadRegistry>());
            container.RegisterInstance(Substitute.For<ICoopSessionProvider>());
            container.RegisterInstance(Substitute.For<IDedicatedServerProvider>());
            var trollConfig = Substitute.For<ITrollSkillsConfigProvider>();
            trollConfig.GetConfig().Returns(new TrollSkillsConfig { KnockdownImmuneMonsterIds = new List<string> { "cave_troll" } });
            var trollSettings = Substitute.For<ITrollSkillsSettingsProvider>();
            container.RegisterInstance(new TrollSkillService(trollConfig, trollSettings));

            var troopRoles = new TroopRolesModule();
            troopRoles.RegisterServices(container);
            troopRoles.InitializeStatics(container);

            var runtime = container.Resolve<TroopRoleRuntime>();
            Assert.IsTrue(runtime.IsKnockdownImmuneMonster("cave_troll"));
            Assert.IsFalse(runtime.IsKnockdownImmuneMonster("human"));
        }
        finally
        {
            (TroopRoleHooks.Runtime, StaminaHooks.RoleMultipliers, StaminaHooks.RegenBoost, CareerTroopHooks.VictimFearFactor, SpawnAssignmentHooks.Runtime, FormationRoutingHooks.FunctionOf, CombatMechanicsHooks.ShieldWallHoldsCharge) = previous;
        }
    }
}
