using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TAOM.Tests.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class RecklessAndFearlessTests
{
    private const float Delta = 0.0001f;

    private static RecklessRow ValidRow() => new RecklessRow
    {
        KillMorale = 6f,
        Chance = 0.4f,
        Seconds = 8f,
        KillSeconds = 2f,
        MaxSeconds = 30f,
        CalmSeconds = 15f,
        DamagePercent = 5f,
        SwingPercent = 5f,
    };

    private static RecklessTrait Trait(float killMorale = 6f, float chance = 0.4f, float seconds = 8f, float killSeconds = 2f,
        float maxSeconds = 30f, float calmSeconds = 15f, float damagePercent = 5f, float swingPercent = 5f) =>
        new RecklessTrait(killMorale, chance, seconds, killSeconds, maxSeconds, calmSeconds, damagePercent, swingPercent);

    private sealed class FakeAgent
    {
        public string Name { get; set; } = "beast";
        public int Index { get; set; }
        public float Morale { get; set; } = 50f;
        public bool CanAffect { get; set; } = true;
        public bool IsLiveOccupant { get; set; } = true;
        public bool CanBeInGroup { get; set; } = true;
        public bool OnPlayerTeam { get; set; } = true;
        public int StatUpdates { get; set; }
        public int FlagWrites { get; set; }
        public bool ThrowOnUpdateStats { get; set; }
        public bool ThrowOnFlagWrite { get; set; }
    }

    private sealed class FakeWorld : IRecklessWorld<FakeAgent>
    {
        public bool Enemies { get; set; } = true;
        public bool KeepOrders { get; set; }
        public List<FakeAgent> Announced { get; } = new List<FakeAgent>();
        public List<(FakeAgent Agent, bool Value)> FlagHistory { get; } = new List<(FakeAgent, bool)>();
        public List<(FakeAgent Agent, float SwingAtUpdate)> UpdateHistory { get; } = new List<(FakeAgent, float)>();
        public RecklessStore<FakeAgent>? Store { get; set; }

        public bool CanAffect(FakeAgent agent) => agent.CanAffect;

        public bool IsLiveOccupant(FakeAgent agent) => agent.IsLiveOccupant;

        public bool AreEnemies(FakeAgent killer, FakeAgent victim) => Enemies;

        public float MoraleOf(FakeAgent agent) => agent.Morale;

        public void AddMorale(FakeAgent agent, float amount) => agent.Morale = Math.Max(0f, Math.Min(100f, agent.Morale + amount));

        public bool CanBeInGroup(FakeAgent agent) => agent.CanBeInGroup;

        public void SetCanBeInGroup(FakeAgent agent, bool value)
        {
            if (agent.ThrowOnFlagWrite)
                throw new InvalidOperationException("flag fault");
            agent.CanBeInGroup = value;
            agent.FlagWrites++;
            FlagHistory.Add((agent, value));
        }

        public void UpdateStats(FakeAgent agent)
        {
            if (agent.ThrowOnUpdateStats)
                throw new InvalidOperationException("stat rebuild fault");
            agent.StatUpdates++;
            UpdateHistory.Add((agent, Store?.SwingPercentOf(agent.Index, agent) ?? 0f));
        }

        public bool IsOnPlayerTeam(FakeAgent agent) => agent.OnPlayerTeam;

        public void Announce(FakeAgent agent) => Announced.Add(agent);
    }

    private static TroopRolesConfigProvider ShippedProvider()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        return new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>());
    }

    private static TroopRoleResolver ShippedResolver() =>
        new TroopRoleResolver(ShippedProvider(), RaceManager(("cave_troll", 11), ("hill_troll", 12)));

    // ---- Store: chance from morale and cap ----

    [TestMethod]
    public void StartChance_ScalesWithMoraleAfterGain_AndCapsAtHalf()
    {
        Assert.AreEqual(0f, RecklessStore<FakeAgent>.StartChance(0.4f, 0f), Delta);
        Assert.AreEqual(0.20f, RecklessStore<FakeAgent>.StartChance(0.4f, 50f), Delta);
        Assert.AreEqual(0.40f, RecklessStore<FakeAgent>.StartChance(0.4f, 100f), Delta);
        Assert.AreEqual(0.50f, RecklessStore<FakeAgent>.StartChance(0.5f, 100f), Delta);
        Assert.AreEqual(0.50f, RecklessStore<FakeAgent>.StartChance(0.8f, 100f), Delta, "held to 0.5");
        Assert.AreEqual(0.50f, RecklessStore<FakeAgent>.StartChance(0.8f, 150f), Delta, "morale above 100 held to 100");
    }

    [TestMethod]
    public void Kill_RaisesMoraleFirst_ThenRollsAgainstMoraleAfterGain_AtExactBorders()
    {
        var rolls = new Queue<float>(new[] { 0.20f, 0.2239f });
        var store = new RecklessStore<FakeAgent>(() => rolls.Dequeue());
        var world = new FakeWorld { Store = store };
        var beast = new FakeAgent { Index = 1, Morale = 44f };
        var enemy = new FakeAgent { Index = 2 };
        var trait = Trait(killMorale: 6f, chance: 0.4f);

        Assert.IsTrue(store.PostKill(beast, beast.Index, enemy, trait));
        store.Frame(10f, world);
        Assert.AreEqual(50f, beast.Morale, Delta, "morale rose from 44 to 50 before roll");
        Assert.AreEqual(0f, store.DamagePercentOf(beast.Index, beast), "roll 0.20 misses chance 0.4 * 0.50 = 0.20");
        Assert.AreEqual((1L, 6.0, 1L, 0L), (store.Kills, store.MoraleGiven, store.Rolls, store.Started));

        Assert.IsTrue(store.PostKill(beast, beast.Index, enemy, trait));
        store.Frame(11f, world);
        Assert.AreEqual(56f, beast.Morale, Delta);
        Assert.AreEqual(5f, store.DamagePercentOf(beast.Index, beast), Delta, "roll 0.2239 wins chance 0.4 * 0.56 = 0.224");
        Assert.AreEqual(5f, store.SwingPercentOf(beast.Index, beast), Delta);
        Assert.IsFalse(beast.CanBeInGroup, "group flag cleared at start");
        Assert.AreEqual(1, beast.StatUpdates);
        Assert.AreEqual(5f, world.UpdateHistory[0].SwingAtUpdate, Delta, "published before UpdateStats");
        Assert.AreEqual((2L, 12.0, 2L, 1L), (store.Kills, store.MoraleGiven, store.Rolls, store.Started));
    }

    [TestMethod]
    public void Kill_AtCapHalf_RollBelowHalfStarts_RollAtHalfMisses()
    {
        var rolls = new Queue<float>(new[] { 0.50f, 0.499f });
        var store = new RecklessStore<FakeAgent>(() => rolls.Dequeue());
        var world = new FakeWorld { Store = store };
        var beast = new FakeAgent { Index = 3, Morale = 100f };
        var enemy = new FakeAgent { Index = 4 };
        var trait = Trait(killMorale: 10.5f, chance: 0.5f, damagePercent: 8.75f, swingPercent: 8.75f);

        store.PostKill(beast, beast.Index, enemy, trait);
        store.Frame(1f, world);
        Assert.AreEqual(0f, store.DamagePercentOf(beast.Index, beast));

        store.PostKill(beast, beast.Index, enemy, trait);
        store.Frame(2f, world);
        Assert.AreEqual(8.75f, store.DamagePercentOf(beast.Index, beast), Delta);
    }

    // ---- Store: time, kill extension, maxSeconds, calmSeconds ----

    [TestMethod]
    public void Time_ExtendsOnKillsUpToMaxSeconds_ThenCalmBlocksRestartWhileMoraleStillRises()
    {
        var store = new RecklessStore<FakeAgent>(() => 0f);
        var world = new FakeWorld { Store = store };
        var beast = new FakeAgent { Index = 5, Morale = 50f };
        var enemy = new FakeAgent { Index = 6 };
        var trait = Trait(killMorale: 6f, chance: 0.4f, seconds: 8f, killSeconds: 2f, maxSeconds: 11f, calmSeconds: 15f);

        store.PostKill(beast, beast.Index, enemy, trait);
        store.Frame(10f, world);
        Assert.AreEqual(5f, store.DamagePercentOf(beast.Index, beast), Delta, "active 10..18");

        store.PostKill(beast, beast.Index, enemy, trait);
        store.Frame(12f, world);
        Assert.AreEqual(1L, store.Extended, "endsAt raised 18 -> 20");

        store.PostKill(beast, beast.Index, enemy, trait);
        store.Frame(13f, world);
        Assert.AreEqual(2L, store.Extended, "endsAt raised 20 -> 21 (capped at 10 + 11)");

        store.PostKill(beast, beast.Index, enemy, trait);
        store.Frame(14f, world);
        Assert.AreEqual(2L, store.Extended, "already at maxSeconds cap: kill adds no time");

        store.Frame(20.9f, world);
        Assert.AreEqual(5f, store.DamagePercentOf(beast.Index, beast), Delta, "still reckless just before cap");

        store.Frame(21f, world);
        Assert.AreEqual(0f, store.DamagePercentOf(beast.Index, beast), "ends at startedAt + maxSeconds");
        Assert.IsTrue(beast.CanBeInGroup, "group flag restored at end");
        Assert.AreEqual(2, beast.StatUpdates);
        Assert.AreEqual(0f, world.UpdateHistory[1].SwingAtUpdate, "cleared before UpdateStats");
        Assert.AreEqual(1L, store.Ended);

        var moraleBeforeCalmKill = beast.Morale;
        store.PostKill(beast, beast.Index, enemy, trait);
        store.Frame(35.9f, world);
        Assert.AreEqual(moraleBeforeCalmKill + 6f, beast.Morale, Delta, "morale still rises during calm seconds");
        Assert.AreEqual(0f, store.DamagePercentOf(beast.Index, beast), "calm seconds block start");
        Assert.AreEqual(1L, store.Rolls, "no roll drawn during calm");

        store.PostKill(beast, beast.Index, enemy, trait);
        store.Frame(36f, world);
        Assert.AreEqual(5f, store.DamagePercentOf(beast.Index, beast), Delta, "calm ended at 21 + 15 = 36");
        Assert.AreEqual(2L, store.Started);
    }

    // ---- Store: 1 start and 1 end per frame ----

    [TestMethod]
    public void TwoStartsInOneFrame_AndTwoEndsInOneFrame_SplitAcrossFrames()
    {
        var store = new RecklessStore<FakeAgent>(() => 0f);
        var world = new FakeWorld { Store = store };
        var a = new FakeAgent { Index = 10, Morale = 50f };
        var b = new FakeAgent { Index = 11, Morale = 50f };
        var enemy = new FakeAgent { Index = 12 };
        var trait = Trait(seconds: 8f);

        store.PostKill(a, a.Index, enemy, trait);
        store.PostKill(b, b.Index, enemy, trait);
        store.Frame(10f, world);
        Assert.AreEqual(5f, store.DamagePercentOf(a.Index, a), Delta, "first starts this frame");
        Assert.AreEqual(0f, store.DamagePercentOf(b.Index, b), "second waits one frame");
        Assert.AreEqual(1, a.StatUpdates);
        Assert.AreEqual(0, b.StatUpdates);
        Assert.AreEqual(1L, store.Started);

        store.Frame(10.1f, world);
        Assert.AreEqual(5f, store.DamagePercentOf(b.Index, b), Delta, "second starts on the next frame");
        Assert.AreEqual(1, b.StatUpdates);
        Assert.AreEqual(2L, store.Started);

        store.Frame(20f, world);
        Assert.AreEqual(0f, store.DamagePercentOf(a.Index, a), "first ends this frame");
        Assert.AreEqual(5f, store.DamagePercentOf(b.Index, b), Delta, "second waits one frame to end");
        Assert.AreEqual(2, a.StatUpdates);
        Assert.AreEqual(1, b.StatUpdates);
        Assert.AreEqual(1L, store.Ended);

        store.Frame(20.1f, world);
        Assert.AreEqual(0f, store.DamagePercentOf(b.Index, b), "second ends on the next frame");
        Assert.AreEqual(2, b.StatUpdates);
        Assert.AreEqual(2L, store.Ended);
    }

    // ---- Store: death in rage, player takeover, flag restore only if held, stand-down, mission end ----

    [TestMethod]
    public void DeathInRage_EndsWithoutTouchingDeadOrReusedSlot()
    {
        var store = new RecklessStore<FakeAgent>(() => 0f);
        var world = new FakeWorld { Store = store };
        var beast = new FakeAgent { Index = 7, Morale = 50f };
        var enemy = new FakeAgent { Index = 8 };
        store.PostKill(beast, beast.Index, enemy, Trait());
        store.Frame(5f, world);
        Assert.AreEqual(1, beast.FlagWrites);
        Assert.AreEqual(1, beast.StatUpdates);

        beast.CanAffect = false;
        beast.IsLiveOccupant = false;
        store.Frame(6f, world);

        Assert.AreEqual(0f, store.DamagePercentOf(beast.Index, beast));
        Assert.AreEqual(1, beast.FlagWrites, "never writes flag on dead/removed agent");
        Assert.AreEqual(1, beast.StatUpdates, "never updates stats on dead/removed agent");
        Assert.AreEqual(1L, store.Ended);
    }

    [TestMethod]
    public void PlayerTakeover_EndsImmediately_AndRestoresFlagAndStatsOnLiveOccupant()
    {
        var store = new RecklessStore<FakeAgent>(() => 0f);
        var world = new FakeWorld { Store = store };
        var beast = new FakeAgent { Index = 9, Morale = 50f, CanBeInGroup = true };
        var enemy = new FakeAgent { Index = 10 };
        store.PostKill(beast, beast.Index, enemy, Trait(seconds: 20f));
        store.Frame(5f, world);
        Assert.IsFalse(beast.CanBeInGroup);

        beast.CanAffect = false;
        beast.IsLiveOccupant = true;
        store.Frame(6f, world);

        Assert.AreEqual(0f, store.DamagePercentOf(beast.Index, beast));
        Assert.IsTrue(beast.CanBeInGroup, "living occupant taken over by player gets flag back");
        Assert.AreEqual(2, beast.StatUpdates, "living occupant taken over by player gets stats back");
        Assert.AreEqual(0f, world.UpdateHistory[1].SwingAtUpdate);
        Assert.AreEqual(1L, store.Ended);
    }

    [TestMethod]
    public void Flag_IsRestoredOnlyIfHeldAtStart_IncludingOnReleaseAllAndStandDown()
    {
        var store = new RecklessStore<FakeAgent>(() => 0f);
        var world = new FakeWorld { Store = store };
        var withFlag = new FakeAgent { Index = 1, Morale = 50f, CanBeInGroup = true };
        var withoutFlag = new FakeAgent { Index = 2, Morale = 50f, CanBeInGroup = false };
        var enemy = new FakeAgent { Index = 3 };

        store.PostKill(withFlag, withFlag.Index, enemy, Trait(seconds: 20f));
        store.Frame(1f, world);
        store.PostKill(withoutFlag, withoutFlag.Index, enemy, Trait(seconds: 20f));
        store.Frame(2f, world);
        Assert.IsFalse(withFlag.CanBeInGroup);
        Assert.IsFalse(withoutFlag.CanBeInGroup);
        Assert.AreEqual(0, withoutFlag.FlagWrites, "never cleared a flag he did not have");

        store.ReleaseAll(world);
        Assert.IsTrue(withFlag.CanBeInGroup, "mission end restores flag to living occupant who had it");
        Assert.IsFalse(withoutFlag.CanBeInGroup, "mission end does not grant flag to one who never had it");
        Assert.AreEqual(0, withoutFlag.FlagWrites);
        Assert.AreEqual(2, withFlag.StatUpdates);
        Assert.AreEqual(2, withoutFlag.StatUpdates);
        Assert.AreEqual(0f, store.DamagePercentOf(withFlag.Index, withFlag));

        store.Clear();
        var faulted = new FakeAgent { Index = 4, Morale = 50f, CanBeInGroup = true };
        var bystander = new FakeAgent { Index = 5, Morale = 50f, CanBeInGroup = true };
        store.PostKill(bystander, bystander.Index, enemy, Trait(seconds: 20f));
        store.Frame(1f, world);
        faulted.ThrowOnUpdateStats = true;
        store.PostKill(faulted, faulted.Index, enemy, Trait(seconds: 20f));
        Assert.ThrowsException<InvalidOperationException>(() => store.Frame(2f, world));
        Assert.IsFalse(faulted.CanBeInGroup, "flag was cleared before UpdateStats threw");

        faulted.ThrowOnUpdateStats = false;
        store.StandDown(world);
        Assert.IsTrue(store.StoodDown);
        Assert.IsTrue(bystander.CanBeInGroup, "stand-down restores bystander flag");
        Assert.IsTrue(faulted.CanBeInGroup, "stand-down restores faulted agent flag");
        Assert.AreEqual(0f, store.DamagePercentOf(bystander.Index, bystander));
        Assert.IsFalse(store.PostKill(bystander, bystander.Index, enemy, Trait()), "stood down refuses further kills");
    }

    // ---- Store: wall battle (KeepOrders) ----

    [TestMethod]
    public void WallBattle_KeepsOrdersFlag_CountsKeptOrders_AndAppliesDamageAndSwing()
    {
        var store = new RecklessStore<FakeAgent>(() => 0f);
        var world = new FakeWorld { Store = store, KeepOrders = true };
        var beast = new FakeAgent { Index = 1, Morale = 50f, CanBeInGroup = true };
        var enemy = new FakeAgent { Index = 2 };

        store.PostKill(beast, beast.Index, enemy, Trait(seconds: 8f));
        store.Frame(1f, world);

        Assert.IsTrue(beast.CanBeInGroup, "wall battle never clears CanBeInGroup");
        Assert.AreEqual(0, beast.FlagWrites);
        Assert.AreEqual(1L, store.KeptOrders);
        Assert.AreEqual(0, world.Announced.Count, "the line says that he obeys no order, and he still does");
        Assert.AreEqual(5f, store.DamagePercentOf(beast.Index, beast), Delta);
        Assert.AreEqual(5f, store.SwingPercentOf(beast.Index, beast), Delta);
        Assert.AreEqual(1, beast.StatUpdates);

        store.Frame(9f, world);
        Assert.AreEqual(0, beast.FlagWrites, "never writes flag at end either");
        Assert.AreEqual(2, beast.StatUpdates);
        Assert.AreEqual(0f, store.DamagePercentOf(beast.Index, beast));
    }

    [TestMethod]
    public void End_ThatThrowsOnTheFlag_LeavesTheBeastForTheStandDown_WhichGivesTheFlagBack()
    {
        var store = new RecklessStore<FakeAgent>(() => 0f);
        var world = new FakeWorld { Store = store };
        var beast = new FakeAgent { Index = 1, Morale = 50f };
        store.PostKill(beast, beast.Index, new FakeAgent { Index = 2 }, Trait(seconds: 8f));
        store.Frame(1f, world);
        Assert.IsFalse(beast.CanBeInGroup);

        beast.ThrowOnFlagWrite = true;
        Assert.ThrowsException<InvalidOperationException>(() => store.Frame(9f, world));
        beast.ThrowOnFlagWrite = false;
        store.StandDown(world);

        Assert.IsTrue(beast.CanBeInGroup, "the stand-down still knew him");
        Assert.AreEqual(0f, store.SwingPercentOf(beast.Index, beast));
    }

    // ---- Store: message throttle & enemy silence ----

    [TestMethod]
    public void Message_PostsOncePerTwentySecondsForPlayerTeam_AndNeverForEnemy()
    {
        var store = new RecklessStore<FakeAgent>(() => 0f);
        var world = new FakeWorld { Store = store };
        var enemyBeast = new FakeAgent { Index = 1, Morale = 50f, OnPlayerTeam = false };
        var allyA = new FakeAgent { Index = 2, Morale = 50f, OnPlayerTeam = true };
        var allyB = new FakeAgent { Index = 3, Morale = 50f, OnPlayerTeam = true };
        var allyC = new FakeAgent { Index = 4, Morale = 50f, OnPlayerTeam = true };
        var victim = new FakeAgent { Index = 5 };

        store.PostKill(enemyBeast, enemyBeast.Index, victim, Trait());
        store.Frame(1f, world);
        Assert.AreEqual(0, world.Announced.Count, "enemy beast gives no message and consumes no cooldown");

        store.PostKill(allyA, allyA.Index, victim, Trait());
        store.Frame(5f, world);
        CollectionAssert.AreEqual(new[] { allyA }, world.Announced);

        store.PostKill(allyB, allyB.Index, victim, Trait());
        store.Frame(24.9f, world);
        Assert.AreEqual(1, world.Announced.Count, "19.9 s later is still inside 20 s cooldown");

        store.PostKill(allyC, allyC.Index, victim, Trait());
        store.Frame(25f, world);
        CollectionAssert.AreEqual(new[] { allyA, allyC }, world.Announced, "at 20.0 s a new line posts");
    }

    // ---- Store: off-thread reads for absent agent and reused index ----

    [TestMethod]
    public void Reads_ReturnZeroForAbsentAgent_AndForNewAgentWithReusedIndex()
    {
        var store = new RecklessStore<FakeAgent>(() => 0f);
        var world = new FakeWorld { Store = store };
        var beast = new FakeAgent { Index = 42, Morale = 50f };
        var stranger = new FakeAgent { Index = 99, Morale = 50f };
        var newcomer = new FakeAgent { Index = 42, Morale = 50f };
        var enemy = new FakeAgent { Index = 7 };

        Assert.AreEqual(0f, store.DamagePercentOf(beast.Index, beast));
        Assert.AreEqual(0f, store.SwingPercentOf(beast.Index, beast));

        store.PostKill(beast, beast.Index, enemy, Trait(damagePercent: 7.5f, swingPercent: 6.5f));
        store.Frame(1f, world);

        Assert.AreEqual(7.5f, store.DamagePercentOf(42, beast), Delta);
        Assert.AreEqual(6.5f, store.SwingPercentOf(42, beast), Delta);
        Assert.AreEqual(0f, store.DamagePercentOf(99, stranger), "agent not in array");
        Assert.AreEqual(0f, store.SwingPercentOf(99, stranger), "agent not in array");
        Assert.AreEqual(0f, store.DamagePercentOf(42, newcomer), "reused index belongs to a different object");
        Assert.AreEqual(0f, store.SwingPercentOf(42, newcomer), "reused index belongs to a different object");
        Assert.AreEqual(0f, store.DamagePercentOf(42, null));
    }

    // ---- Merge, tier, limits, validator ----

    [TestMethod]
    public void Merge_TierAndBuilderLimits_ScaleFourStrengthsNeverTimes_AndClampPostMerge()
    {
        var a = new TraitSet
        {
            Fearless = true,
            Reckless = new RecklessRow { KillMorale = 6f, Chance = 0.4f, Seconds = 8f, KillSeconds = 2f, MaxSeconds = 30f, CalmSeconds = 15f, DamagePercent = 5f, SwingPercent = 5f },
        };
        var b = new TraitSet
        {
            Fearless = false,
            Reckless = new RecklessRow { KillMorale = 4f, Chance = 0.2f, Seconds = 10f, KillSeconds = 1f, MaxSeconds = 25f, CalmSeconds = 20f, DamagePercent = 3f, SwingPercent = 4f },
        };

        var combined = TraitMerge.Combine(a, 1.5f, b, 1f);
        Assert.AreEqual(true, combined.Fearless, "any true");
        Assert.AreEqual(13f, combined.Reckless!.KillMorale, Delta, "6 * 1.5 + 4");
        Assert.AreEqual(0.8f, combined.Reckless.Chance, Delta, "0.4 * 1.5 + 0.2");
        Assert.AreEqual(10.5f, combined.Reckless.DamagePercent, Delta, "5 * 1.5 + 3");
        Assert.AreEqual(11.5f, combined.Reckless.SwingPercent, Delta, "5 * 1.5 + 4");
        Assert.AreEqual((10f, 2f, 30f, 20f), (combined.Reckless.Seconds, combined.Reckless.KillSeconds, combined.Reckless.MaxSeconds, combined.Reckless.CalmSeconds), "times take max, never scaled");

        var built = TroopTraitsBuilder.Build(combined, new Dictionary<string, int>());
        Assert.IsTrue(built.Fearless);
        Assert.AreEqual(0.5f, built.Reckless!.Chance, Delta, "post-merge chance cap 0.5");
        Assert.AreEqual(13f, built.Reckless.KillMorale, Delta);
        Assert.AreEqual(10f, built.Reckless.DamagePercent, Delta, "post-merge damage cap 10");
        Assert.AreEqual(10f, built.Reckless.SwingPercent, Delta, "post-merge swing cap 10");
        Assert.AreEqual((10f, 2f, 30f, 20f), (built.Reckless.Seconds, built.Reckless.KillSeconds, built.Reckless.MaxSeconds, built.Reckless.CalmSeconds));

        var extreme = TroopTraitsBuilder.BuildReckless(new RecklessRow
        {
            Chance = 2f,
            KillMorale = 50f,
            DamagePercent = 25f,
            SwingPercent = 25f,
            Seconds = 40f,
            KillSeconds = 20f,
            MaxSeconds = 10f,
            CalmSeconds = 200f,
        })!;
        Assert.AreEqual((0.5f, 20f, 10f, 10f), (extreme.Chance, extreme.KillMorale, extreme.DamagePercent, extreme.SwingPercent));
        Assert.AreEqual((30f, 10f, 30f, 120f), (extreme.Seconds, extreme.KillSeconds, extreme.MaxSeconds, extreme.CalmSeconds), "maxSeconds never below seconds");

        var replaced = TraitMerge.Replace(a, new TraitSet { Fearless = false, Reckless = b.Reckless });
        Assert.AreEqual(false, replaced.Fearless);
        Assert.AreSame(b.Reckless, replaced.Reckless);
    }

    [TestMethod]
    public void Validator_AcceptsValidReckless_RefusesInvalidFields_AndDynamicRefusesBoth()
    {
        Assert.IsNull(TraitValidator.Problem(new TraitSet { Fearless = true, Reckless = ValidRow() }));
        Assert.IsNotNull(TraitValidator.DynamicProblem(new TraitSet { Fearless = true }));
        Assert.IsNotNull(TraitValidator.DynamicProblem(new TraitSet { Reckless = ValidRow() }));

        var badRows = new[]
        {
            new RecklessRow { Chance = 0f, Seconds = 8f, MaxSeconds = 30f },
            new RecklessRow { Chance = 1.1f, Seconds = 8f, MaxSeconds = 30f },
            new RecklessRow { Chance = 0.4f, KillMorale = -1f, Seconds = 8f, MaxSeconds = 30f },
            new RecklessRow { Chance = 0.4f, KillMorale = 21f, Seconds = 8f, MaxSeconds = 30f },
            new RecklessRow { Chance = 0.4f, DamagePercent = 11f, Seconds = 8f, MaxSeconds = 30f },
            new RecklessRow { Chance = 0.4f, SwingPercent = 11f, Seconds = 8f, MaxSeconds = 30f },
            new RecklessRow { Chance = 0.4f, Seconds = 0.5f, MaxSeconds = 30f },
            new RecklessRow { Chance = 0.4f, Seconds = 31f, MaxSeconds = 40f },
            new RecklessRow { Chance = 0.4f, Seconds = 8f, KillSeconds = 11f, MaxSeconds = 30f },
            new RecklessRow { Chance = 0.4f, Seconds = 10f, MaxSeconds = 9f },
            new RecklessRow { Chance = 0.4f, Seconds = 8f, MaxSeconds = 61f },
            new RecklessRow { Chance = 0.4f, Seconds = 8f, MaxSeconds = 30f, CalmSeconds = 121f },
            new RecklessRow { Chance = float.NaN, Seconds = 8f, MaxSeconds = 30f },
            new RecklessRow { Chance = 0.4f, Seconds = float.PositiveInfinity, MaxSeconds = 30f },
        };
        foreach (var bad in badRows)
            Assert.IsNotNull(TraitValidator.Problem(new TraitSet { Reckless = bad }));
    }

    // ---- Shipped beast row ----

    [TestMethod]
    public void ShippedBeastRow_HasBaseAndUniqueTierValues_AndKeepsResistAndTerror()
    {
        var resolver = ShippedResolver();

        var plain = resolver.Resolve("taom_troll_bandit_cave", "wild_trolls", 11);
        Assert.AreEqual(TroopRoleFunction.Beast, plain.Function);
        Assert.IsTrue(plain.Traits.Fearless);
        Assert.AreEqual(50f, plain.Traits.ShockResist!.FearPercent, Delta);
        Assert.AreEqual(100f, plain.Traits.TerrorPercent, Delta);
        Assert.AreEqual((6f, 0.4f, 8f, 2f, 30f, 15f, 5f, 5f),
            (plain.Traits.Reckless!.KillMorale, plain.Traits.Reckless.Chance, plain.Traits.Reckless.Seconds, plain.Traits.Reckless.KillSeconds,
                plain.Traits.Reckless.MaxSeconds, plain.Traits.Reckless.CalmSeconds, plain.Traits.Reckless.DamagePercent, plain.Traits.Reckless.SwingPercent));

        var unique = resolver.Resolve("cave_troll", "mordor", 11);
        Assert.AreEqual(TroopRoleTier.Unique, unique.FunctionTier);
        Assert.IsTrue(unique.Traits.Fearless);
        Assert.AreEqual(0.5f, unique.Traits.Reckless!.Chance, Delta, "0.4 * 1.75 = 0.7 held to 0.5");
        Assert.AreEqual(10.5f, unique.Traits.Reckless.KillMorale, Delta, "6 * 1.75");
        Assert.AreEqual(8.75f, unique.Traits.Reckless.DamagePercent, Delta, "5 * 1.75");
        Assert.AreEqual(8.75f, unique.Traits.Reckless.SwingPercent, Delta, "5 * 1.75");
        Assert.AreEqual((8f, 2f, 30f, 15f), (unique.Traits.Reckless.Seconds, unique.Traits.Reckless.KillSeconds, unique.Traits.Reckless.MaxSeconds, unique.Traits.Reckless.CalmSeconds));
    }

    // ---- Check line & telemetry ----

    [TestMethod]
    public void RecklessCheck_PassesSkipsAndFails_AndTelemetryCountsAndResetsBlows()
    {
        Assert.AreEqual("taom.troop-roles.reckless", TroopRoleChecks.RecklessId);
        Assert.IsTrue(OutcomeLog.IsValidId(TroopRoleChecks.RecklessId));
        var log = Substitute.For<IOutcomeLog>();

        TroopRoleChecks.Reckless(log, "m1", new TroopRoleSnapshot
        {
            RecklessKills = 10, RecklessRolls = 6, RecklessStarted = 2, RecklessExtended = 1, RecklessEnded = 1, RecklessKeptOrders = 1, RecklessBlows = 7,
        });
        TroopRoleChecks.Reckless(log, "m2", new TroopRoleSnapshot());
        TroopRoleChecks.Reckless(log, "m3", new TroopRoleSnapshot { RecklessKills = 4, RecklessRolls = 4 });
        TroopRoleChecks.Reckless(log, "m4", new TroopRoleSnapshot { RecklessStoodDown = true, RecklessKills = 2 });
        TroopRoleChecks.Reckless(log, "m5", new TroopRoleSnapshot { RecklessKills = 2, RecklessRolls = 1, RecklessStarted = 2 });

        log.Received(1).Pass(TroopRoleChecks.RecklessId, "m1", "kills=10 rolls=6 started=2 extended=1 ended=1 kept_orders=1 landed=7");
        log.Received(1).Skip(TroopRoleChecks.RecklessId, "m2", "reason=none");
        log.Received(1).Skip(TroopRoleChecks.RecklessId, "m3", "reason=no-roll-won kills=4 rolls=4 started=0 extended=0 ended=0 kept_orders=0 landed=0");
        log.Received(1).Fail(TroopRoleChecks.RecklessId, "m4", "reason=stood-down kills=2 rolls=0 started=0 extended=0 ended=0 kept_orders=0 landed=0");
        log.Received(1).Fail(TroopRoleChecks.RecklessId, "m5", "kills=2 rolls=1 started=2 extended=0 ended=0 kept_orders=0 landed=0");

        var telemetry = new TroopRoleTelemetry();
        telemetry.CountRecklessBlow();
        telemetry.CountRecklessBlow();
        Assert.AreEqual(2L, telemetry.Snapshot().RecklessBlows);
        telemetry.Reset();
        Assert.AreEqual(0L, telemetry.Snapshot().RecklessBlows);
    }

    // ---- English strings ----

    [TestMethod]
    public void EnglishModuleStrings_RegisterFearlessRecklessAndMessageWordForWord()
    {
        var rows = XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "taom_module_strings.xml"))
            .Descendants("string")
            .ToDictionary(e => (string)e.Attribute("id")!, e => (string)e.Attribute("text")!);

        Assert.AreEqual("{=taom_troop_trait_fearless}Fearless: nothing lowers his morale, and he never routs", rows["taom_troop_trait_fearless"]);
        Assert.AreEqual("{=taom_troop_trait_reckless}Reckless: each kill gives him {MORALE} morale, and the bolder he is, the sooner it makes him reckless for {SECONDS} s: he obeys no order, hits {DAMAGE}% harder and swings {SWING}% faster, and each kill adds {MORE} s, up to {CAP} s in all",
            rows["taom_troop_trait_reckless"]);
        Assert.AreEqual("{=taom_effect_msg_reckless}{TROOP} is reckless: he obeys no order until his rage ends", rows["taom_effect_msg_reckless"]);
    }

    // ---- Wiring pins ----

    [DataTestMethod]
    [DataRow("Main/Features/CultureDoctrine/Models/TaomBattleMoraleModel.cs")]
    [DataRow("Main/Features/CultureDoctrine/Models/TaomCustomBattleMoraleModel.cs")]
    public void BothMoraleModels_ZeroMoraleChangeForFearless(string path)
    {
        var source = RepoPaths.ReadSource(path, stripComments: true);

        StringAssert.Contains(source, "public override float CalculateMoraleChangeToCharacter(Agent agent, float maxMoraleChange)");
        StringAssert.Contains(source, "TroopRoleHooks.IsFearless(agent) ? 0f : base.CalculateMoraleChangeToCharacter(agent, maxMoraleChange)");
    }

    [DataTestMethod]
    [DataRow("Main/Features/CombatMechanics/Models/TaomCombatMechanicsModel.cs")]
    [DataRow("Main/Features/CombatMechanics/Models/TaomCustomBattleDamageModel.cs")]
    public void BothDamageModels_CallRecklessDamageOutermostAroundTrollStrikeDamage(string path)
    {
        var source = RepoPaths.ReadSource(path, stripComments: true);
        var start = source.IndexOf("ApplyDamageScaling(", StringComparison.Ordinal);
        Assert.IsTrue(start >= 0);
        var end = source.IndexOf("public override", start, StringComparison.Ordinal);
        var body = end < 0 ? source.Substring(start) : source.Substring(start, end - start);

        var reckless = body.IndexOf("TroopRoleHooks.RecklessDamage(", StringComparison.Ordinal);
        var troll = body.IndexOf("_combat.TrollStrikeDamage(", StringComparison.Ordinal);
        Assert.IsTrue(reckless >= 0 && troll > reckless, path + ": RecklessDamage must wrap TrollStrikeDamage");
    }

    [TestMethod]
    public void FearlessAndRecklessHooks_AreWiredAtEveryRequiredSite()
    {
        StringAssert.Contains(RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleHooks.cs", stripComments: true), "IsFearless(agent)");
        StringAssert.Contains(RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/SwayRunner.cs", stripComments: true), "TroopRoleHooks.IsFearless(agent)");
        StringAssert.Contains(RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/RoleEffectRunner.cs", stripComments: true), "TroopRoleHooks.IsFearless(agent)");

        var marksman = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleHooks.Marksman.cs", stripComments: true);
        StringAssert.Contains(marksman, "ApplyRecklessSwing(runtime, agent, properties);");

        var beasts = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleHooks.Beasts.cs", stripComments: true);
        StringAssert.Contains(beasts, "runtime.EffectsLive");
        StringAssert.Contains(beasts, "properties.SwingSpeedMultiplier");
        StringAssert.Contains(beasts, "runtime.Reckless.DamagePercentOf(");
        StringAssert.Contains(beasts, "runtime.Reckless.SwingPercentOf(");

        var runner = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/RecklessRunner.cs", stripComments: true);
        StringAssert.Contains(runner, "DreadAgentGate.CanAffect(agent)");
        StringAssert.Contains(runner, "AgentSlotIdentity.IsCurrentOccupant(agent)");
        StringAssert.Contains(runner, "CreatureSiegeSnapshot.Current != null");
        StringAssert.Contains(runner, "AgentFlag.CanBeInGroup");
        StringAssert.Contains(runner, "UpdateAgentProperties()");
        StringAssert.Contains(runner, "InformationManager.DisplayMessage");
        Assert.IsFalse(runner.Contains("MBRandom"), "never use MBRandom");

        var ticker = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TeamBattleTicker.cs", stripComments: true);
        StringAssert.Contains(ticker, "_reckless.Tick(now);");
        StringAssert.Contains(ticker, "_runtime.Reckless.PostKill(");
        var noteStart = ticker.IndexOf("public void NoteRemoved(", StringComparison.Ordinal);
        var noteBody = ticker.Substring(noteStart, ticker.IndexOf("\n    }", noteStart, StringComparison.Ordinal) - noteStart);
        Assert.IsFalse(noteBody.Contains("IsEnemyOf") || noteBody.Contains("IsActive()"), "NoteRemoved runs off main thread");

        var logic = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRolesMissionLogic.cs", stripComments: true);
        var finish = logic.Substring(logic.IndexOf("private void Finish()", StringComparison.Ordinal));
        Assert.IsTrue(finish.IndexOf("_board.Clear();", StringComparison.Ordinal) > 0
            && finish.IndexOf("_board.Clear();", StringComparison.Ordinal) < finish.IndexOf("_runtime.Clear();", StringComparison.Ordinal),
            "Finish must restore reckless flags before clearing runtime");
    }

    [TestMethod]
    public void TheTwoFearsThatWriteMoraleThemselves_PassAFearlessManBy()
    {
        var pulse = RepoPaths.ReadSource("Main/Adapters/LongDefeatEffectsAdapter.cs", stripComments: true);
        StringAssert.Contains(pulse, "!a.IsMainAgent && !TroopRoleHooks.IsFearless(a)", "Winged Terror of The Long Defeat");

        var horn = RepoPaths.ReadSource("Main/Features/CustomBattles/Muster/HornBlowerActions.cs", stripComments: true);
        StringAssert.Contains(horn, "ShockRadius * ShockRadius && !TroopRoleHooks.IsFearless(other))", "the horn call of a Custom Battle");
    }
}

[TestClass]
[TestCategory("RequiresGame")]
public class RecklessAndFearlessGameTests
{
    private const float Delta = 0.0001f;

    private TroopRoleRuntime? _previous;

    [TestInitialize]
    public void Remember() => _previous = TroopRoleHooks.Runtime;

    [TestCleanup]
    public void Restore() => TroopRoleHooks.Runtime = _previous;

    private static BasicCharacterObject Troop(string id) =>
        new BasicCharacterObject { StringId = id, Race = HumanRaceId, Culture = new BasicCultureObject { StringId = "c" } };

    [TestMethod]
    public void Describer_ShowsFearlessAndRecklessWhenOn_SuppressesFearResist_AndRevertsWhenOff()
    {
        var config = OneTroop("t", TroopRoleWeight.ExtraHeavy, TroopRoleFunction.Beast);
        config.Functions[TroopRoleFunction.Beast] = new TraitSet
        {
            Resist = new ResistRow { KnockbackPercent = 50f, FearPercent = 50f },
            Fearless = true,
            Reckless = new RecklessRow { KillMorale = 6f, Chance = 0.4f, Seconds = 8f, KillSeconds = 2f, MaxSeconds = 30f, CalmSeconds = 15f, DamagePercent = 5f, SwingPercent = 5f },
        };
        config.SpecialtyTiers[TroopRoleTier.Unique] = 1.75f;
        config.Cultures["mordor"] = new CultureRow
        {
            Specialties = new SpecialtyRow(new Dictionary<TroopRoleFunction, TroopRoleTier> { [TroopRoleFunction.Beast] = TroopRoleTier.Unique },
                new Dictionary<TroopRoleWeight, TroopRoleTier>()),
        };

        var on = new TroopRoleDescriber(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(new TaomSettings { EnableRoleEffects = true }));
        var subject = new TroopRoleSubject("t", "mordor", HumanRaceId, isHero: false);
        var onLines = on.TraitLines(subject);
        var onTexts = onLines.Select(l => l.ToString()).ToArray();

        Assert.IsTrue(onLines.Any(l => l.GetID() == "taom_troop_trait_fearless"));
        Assert.IsTrue(onLines.Any(l => l.GetID() == "taom_troop_trait_reckless"));
        CollectionAssert.Contains(onTexts, "Fearless: nothing lowers his morale, and he never routs");
        CollectionAssert.Contains(onTexts, "Reckless: each kill gives him 10.5 morale, and the bolder he is, the sooner it makes him reckless for 8 s: he obeys no order, hits 8.75% harder and swings 8.75% faster, and each kill adds 2 s, up to 30 s in all");
        Assert.IsFalse(onTexts.Any(t => t.Contains("Resists fear")), "fearless suppresses the fear resistance line");
        Assert.AreEqual(0, on.Marks(subject).Count, "no effect mark png for fearless or reckless");

        var off = new TroopRoleDescriber(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(new TaomSettings { EnableRoleEffects = false }));
        var offTexts = off.TraitLines(subject).Select(l => l.ToString()).ToArray();

        Assert.IsFalse(offTexts.Any(t => t.StartsWith("Fearless:")));
        Assert.IsFalse(offTexts.Any(t => t.StartsWith("Reckless:")));
        CollectionAssert.Contains(offTexts, "Resists fear: dread drains 75% less of his morale", "option off restores the fear resistance line, at its limit");
    }

    [TestMethod]
    public void Describer_ABeastWithoutAWeapon_ShowsFearlessAlone()
    {
        var config = OneTroop("t", TroopRoleWeight.ExtraHeavy, TroopRoleFunction.Beast);
        config.Functions[TroopRoleFunction.Beast] = new TraitSet
        {
            Fearless = true,
            Reckless = new RecklessRow { KillMorale = 6f, Chance = 0.4f, Seconds = 8f, KillSeconds = 2f, MaxSeconds = 30f, CalmSeconds = 15f, DamagePercent = 5f, SwingPercent = 5f },
        };
        var describer = new TroopRoleDescriber(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(new TaomSettings { EnableRoleEffects = true }));

        var ids = describer.TraitLines(new TroopRoleSubject("t", "mirkwood", HumanRaceId, isHero: false, weaponClasses: 0UL)).Select(l => l.GetID()).ToArray();

        CollectionAssert.Contains(ids, "taom_troop_trait_fearless");
        CollectionAssert.DoesNotContain(ids, "taom_troop_trait_reckless", "a brood spider bites, and it belongs to no formation");
    }

    [TestMethod]
    public void Consumers_OfTheBeasts_HoldTheirGuard()
    {
        StringAssert.Contains(RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/RecklessRunner.cs", stripComments: true), "&& !(agent.CommonAIComponent?.IsRetreating ?? false);", "a beast that retreats does not rage");
        StringAssert.Contains(RepoPaths.ReadSource("Main/Adapters/FellFoesAdapter.cs", stripComments: true), "if (!agent.IsHuman || TroopRoleHooks.IsFearless(agent))", "the cleanup of the last foes waits for a beast that cannot rout");
        StringAssert.Contains(RepoPaths.ReadSource("Main/Features/CustomBattles/Muster/HornBlowerActions.cs", stripComments: true), "a.SetAgentFlags(a.GetAgentFlags() | (b.Flags & AgentFlag.CanWieldWeapon));", "the horn gives back its own bit alone");
    }

    [TestMethod]
    public void Hooks_WithRoleEffectsOff_DoNothing_AndStrikePredicateMatchesMeleeBodyOnly()
    {
        var config = OneTroop("troll", TroopRoleWeight.ExtraHeavy, TroopRoleFunction.Beast);
        config.Troops["plain"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Beast] = new TraitSet
        {
            Fearless = true,
            Reckless = new RecklessRow { KillMorale = 6f, Chance = 0.4f, Seconds = 8f, KillSeconds = 2f, MaxSeconds = 30f, CalmSeconds = 15f, DamagePercent = 5f, SwingPercent = 5f },
        };
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(), Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        runtime.Live = true;
        runtime.EffectsLive = false;
        TroopRoleHooks.Runtime = runtime;

        Assert.IsFalse(TroopRoleHooks.IsFearlessOf(Troop("troll")), "effects off: fearless does not act");
        var meleeBody = CollisionDataFixture.With(isColliderAgent: true, collisionResult: CombatCollisionResult.StrikeAgent);
        var attack = new AttackInformation { AttackerAgentCharacter = Troop("troll") };
        Assert.AreEqual(100f, TroopRoleHooks.RecklessDamage(in attack, in meleeBody, 100f), Delta, "effects off: reckless damage does not act");
        Assert.AreEqual(0L, runtime.Telemetry.Snapshot().RecklessBlows);

        runtime.EffectsLive = true;
        Assert.IsTrue(TroopRoleHooks.IsFearlessOf(Troop("troll")));
        Assert.IsFalse(TroopRoleHooks.IsFearlessOf(Troop("plain")));
        Assert.IsFalse(TroopRoleHooks.IsFearlessOf(null));

        Assert.IsTrue(TroopRoleHooks.IsMeleeBodyStrike(in attack, in meleeBody));
        var mountBody = new AttackInformation { IsVictimAgentMount = true };
        Assert.IsTrue(TroopRoleHooks.IsMeleeBodyStrike(in mountBody, in meleeBody), "a melee strike on a mount body counts");
        Assert.IsFalse(TroopRoleHooks.IsMeleeBodyStrike(in attack, CollisionDataFixture.With(isColliderAgent: true)),
            "a crush-through call with no collision result: the engine registers no blow after it");
        Assert.IsFalse(TroopRoleHooks.IsMeleeBodyStrike(in attack, CollisionDataFixture.With(isColliderAgent: false, collisionResult: CombatCollisionResult.StrikeAgent)), "object");
        const CombatCollisionResult Struck = CombatCollisionResult.StrikeAgent;
        Assert.IsFalse(TroopRoleHooks.IsMeleeBodyStrike(in attack, CollisionDataFixture.With(isColliderAgent: true, attackBlockedWithShield: true, collisionResult: Struck)), "shield");
        Assert.IsFalse(TroopRoleHooks.IsMeleeBodyStrike(in attack, CollisionDataFixture.With(isColliderAgent: true, isMissile: true, collisionResult: Struck)), "missile");
        Assert.IsFalse(TroopRoleHooks.IsMeleeBodyStrike(in attack, CollisionDataFixture.With(isColliderAgent: true, chargeVelocity: 3f, collisionResult: Struck)), "horse charge");
        Assert.IsFalse(TroopRoleHooks.IsMeleeBodyStrike(in attack, CollisionDataFixture.With(isColliderAgent: true, isAlternativeAttack: true, collisionResult: Struck)), "kick");
        Assert.IsFalse(TroopRoleHooks.IsMeleeBodyStrike(in attack, CollisionDataFixture.With(isColliderAgent: true, fallSpeed: 10f, collisionResult: Struck)), "fall");
        var noVictim = new AttackInformation { IsVictimAgentNull = true };
        Assert.IsFalse(TroopRoleHooks.IsMeleeBodyStrike(in noVictim, in meleeBody), "no victim");

        var props = new AgentDrivenProperties { SwingSpeedMultiplier = 1.2f };
        TroopRoleHooks.ScaleRecklessSwing(props, 8.75f);
        Assert.AreEqual(1.2f * 1.0875f, props.SwingSpeedMultiplier, Delta);
        TroopRoleHooks.ScaleRecklessSwing(props, 0f);
        Assert.AreEqual(1.2f * 1.0875f, props.SwingSpeedMultiplier, Delta);
    }
}
