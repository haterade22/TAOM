using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.MissionPerf;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TAOM.Tests.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The role effects of #1690 as the engine calls them. A bare agent has managed fields and no native side, so a hook that made an engine call in the hit callback would
// throw here: the tests that post a hit also prove that the callback reads managed fields alone.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class RoleEffectHooksTests
{
    private const float Delta = 0.0001f;

    private static readonly World Everyone = new World();

    private TroopRoleRuntime? _previous;
    private float _roll;
    private float _unsteadyRoll;
    private float _resistance;
    private float _raceFactor;
    private int _resistanceAsked;

    [TestInitialize]
    public void Remember()
    {
        _previous = TroopRoleHooks.Runtime;
        _roll = 0f;
        _unsteadyRoll = 0f;
        _resistance = 0.5f;
        _raceFactor = 1f;
        _resistanceAsked = 0;
    }

    [TestCleanup]
    public void Restore() => TroopRoleHooks.Runtime = _previous;

    private sealed class World : IRoleEffectWorld<Agent>
    {
        public bool Walled { get; set; }

        public bool? LastShieldStoppedIt { get; private set; }

        public bool CanAffect(Agent agent) => true;

        public bool AreEnemies(Agent attacker, Agent victim) => true;

        public bool IsPlayer(Agent agent) => false;

        public bool CanUnsteady(Agent agent) => true;

        public float HealthOf(Agent agent) => agent.Health;

        public void SetHealth(Agent agent, float health) => agent.Health = health;

        public float WoundShareOf(Agent agent) => 1f;

        public float PoisonPercentOf(Agent agent) => 0f;

        public float MoraleOf(Agent agent) => 50f;

        public float MoraleLossOf(Agent agent, float fear) => fear;

        public void LowerMorale(Agent agent, float by)
        {
        }

        public bool BehindShieldWall(Agent man, bool shieldStoppedIt)
        {
            LastShieldStoppedIt = shieldStoppedIt;
            return Walled;
        }

        public bool CanSlow(Agent mount) => true;

        public bool CanRebuild(Agent mount) => true;

        public void RebuildSpeed(Agent mount)
        {
        }

        public void CountUse(Agent attacker, EffectMark mark)
        {
        }

        public void EffectStarted(Agent attacker, EffectMark mark)
        {
        }
    }

    private static Agent Man(string id, int index, float health = 100f)
    {
        var agent = (Agent)FormatterServices.GetUninitializedObject(typeof(Agent));
        Set(agent, "_character", new BasicCharacterObject { StringId = id, Race = HumanRaceId, Culture = new BasicCultureObject { StringId = "c" } });
        Set(agent, "_health", health);
        Set(agent, "<Index>k__BackingField", index);
        agent.HealthLimit = 100f;
        return agent;
    }

    // FieldInfo.SetValue runs Agent's static constructor, which needs the native animation tables. A stfld emitted here does not (the MountRiderSidesTests pattern).
    private static void Set(Agent agent, string name, object value)
    {
        var field = typeof(Agent).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "Agent." + name + " no longer exists");
        var setter = new DynamicMethod("Set" + name, null, new[] { typeof(Agent), typeof(object) }, typeof(RoleEffectHooksTests).Module, skipVisibility: true);
        var il = setter.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Unbox_Any, field!.FieldType);
        il.Emit(OpCodes.Stfld, field);
        il.Emit(OpCodes.Ret);
        ((Action<Agent, object>)setter.CreateDelegate(typeof(Action<Agent, object>)))(agent, value);
    }

    /// <summary>The man rides it: the engine keeps each in a managed field of the other, so a hit reads them without a native call.</summary>
    private static Agent MountOf(Agent rider, int index)
    {
        var mount = (Agent)FormatterServices.GetUninitializedObject(typeof(Agent));
        Set(mount, "_health", 200f);
        Set(mount, "<Index>k__BackingField", index);
        Set(mount, "_cachedRiderAgent", rider);
        Set(rider, "_cachedMountAgent", mount);
        return mount;
    }

    private static Agent ManOf(BasicCharacterObject character, int index)
    {
        var agent = Man("x", index);
        Set(agent, "_character", character);
        return agent;
    }

    private TroopRoleRuntime Arm(TaomSettings? settings = null, bool open = true)
    {
        var config = OneTroop("berserker", TroopRoleWeight.Medium, TroopRoleFunction.Berserker);
        config.Troops["shock"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Shock);
        config.Troops["swordsman"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Berserker] = new TraitSet { Bleed = new StackRow { Step = 1f, Cap = 5f, Seconds = 6f } };
        config.Functions[TroopRoleFunction.Shock] = new TraitSet
        {
            Sunder = new StackRow { Step = 5f, Cap = 25f, Seconds = 8f },
            Stun = new StunRow { Chance = 0.05f, WeaponClasses = new List<string> { "Mace", "TwoHandedMace" } },
        };
        config.Functions[TroopRoleFunction.Line] = new TraitSet { Might = new MightRow { MeleePercent = 10f } };
        config.Troops["steady"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Spear);
        config.Functions[TroopRoleFunction.Spear] = new TraitSet { Resist = new ResistRow { FearPercent = 50f } };
        config.Troops["bowman"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Bowman);
        config.Functions[TroopRoleFunction.Bowman] = new TraitSet { Suppress = new StackRow { Step = 1.5f, Cap = 4.5f, Seconds = 6f } };
        config.Troops["orc"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Shieldbearer);
        config.Functions[TroopRoleFunction.Shieldbearer] = new TraitSet { Demoralize = new StackRow { Step = 1f, Cap = 4f, Seconds = 6f } };
        config.Troops["pikeman"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Pike);
        config.Functions[TroopRoleFunction.Pike] = new TraitSet { Bleed = new StackRow { Step = 0.5f, Cap = 1f, Seconds = 6f }, Slow = new StackRow { Step = 30f, Cap = 45f, Seconds = 5f } };
        config.Troops["thrower"] = new TroopRoleRow(TroopRoleWeight.Light, TroopRoleFunction.Skirmisher);
        config.Functions[TroopRoleFunction.Skirmisher] = new TraitSet { Slow = new StackRow { Step = 30f, Cap = 30f, Seconds = 4f } };
        config.Troops["spearman"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Outrider);
        config.Functions[TroopRoleFunction.Outrider] = new TraitSet { Puncture = new StackRow { Step = 0.5f, Cap = 1f, Seconds = 6f }, Slow = new StackRow { Step = 30f, Cap = 45f, Seconds = 5f } };
        config.Troops["crossbowman"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Crossbowman);
        config.Functions[TroopRoleFunction.Crossbowman] = new TraitSet
        {
            Puncture = new StackRow { Step = 0.5f, Cap = 1f, Seconds = 6f },
            Sunder = new StackRow { Step = 4f, Cap = 12f, Seconds = 8f },
            Suppress = new StackRow { Step = 1.5f, Cap = 4.5f, Seconds = 6f },
        };
        config.Troops["pointonly"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Support);
        config.Functions[TroopRoleFunction.Support] = new TraitSet { Puncture = new StackRow { Step = 0.5f, Cap = 1f, Seconds = 6f } };
        config.Troops["lancer"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.ShockCavalry);
        config.Functions[TroopRoleFunction.ShockCavalry] = new TraitSet { Unsteady = new UnsteadyRow { Chance = 0.25f, Morale = 5f, FearPercent = 25f, MeleePercent = 10f, Seconds = 6f } };
        config.Troops["wargrider"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.BeastRider);
        config.Functions[TroopRoleFunction.BeastRider] = new TraitSet { Demoralize = new StackRow { Step = 1f, Cap = 4f, Seconds = 6f }, Unsteady = new UnsteadyRow { Chance = 0.2f, Morale = 5f, FearPercent = 25f, MeleePercent = 10f, Seconds = 6f } };
        config.Troops["troll"] = new TroopRoleRow(TroopRoleWeight.ExtraHeavy, TroopRoleFunction.Beast);
        config.Functions[TroopRoleFunction.Beast] = new TraitSet
        {
            Resist = new ResistRow { FearPercent = 50f },
            Reckless = new RecklessRow { KillMorale = 6f, Chance = 0.5f, Seconds = 8f, KillSeconds = 2f, MaxSeconds = 30f, CalmSeconds = 0f, DamagePercent = 5f, SwingPercent = 5f },
        };
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(settings ?? new TaomSettings()), Substitute.For<IModLogger>(),
            new TroopRoleTelemetry())
        {
            RollOf = () => _roll,
            UnsteadyRollOf = () => _unsteadyRoll,
            KnockDownResistanceOf = (_, _) =>
            {
                _resistanceAsked++;
                return _resistance;
            },
            RaceKnockDownFactorOf = race => race == HumanRaceId ? _raceFactor : float.NaN,
        };
        if (open)
            runtime.GoLive();
        TroopRoleHooks.Runtime = runtime;
        return runtime;
    }

    private static void Hit(Agent victim, Agent attacker, AttackCollisionData collision = default, bool blocked = false, bool siege = false, float damage = 20f, DamageTypes? dealt = null) =>
        TroopRoleHooks.NoteScoreHit(victim, attacker, blocked, siege, in collision, damage, dealt ?? (DamageTypes)collision.DamageType);

    // ---- the gate ----

    [TestMethod]
    public void GoLive_OpensTheGate_AndTheEffectsWithIt()
    {
        var runtime = Arm();

        Assert.IsTrue(runtime.Live);
        Assert.IsTrue(runtime.EffectsLive);
    }

    [TestMethod]
    public void GoLive_WithTheOptionOff_OpensTheGate_AndNoEffect()
    {
        var runtime = Arm(new TaomSettings { EnableRoleEffects = false });
        var victim = Man("swordsman", 7);

        Hit(victim, Man("berserker", 3));

        Assert.IsTrue(runtime.Live);
        Assert.IsFalse(runtime.EffectsLive);
        Assert.IsFalse(runtime.Effects.HasWork);
        Assert.IsNull(Stun(Man("shock", 4), victim, WeaponClass.Mace));
    }

    [TestMethod]
    public void GoLive_WithNoEffectInTheData_LeavesTheEffectsOff()
    {
        var config = OneTroop("swordsman", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Line] = new TraitSet { Might = new MightRow { MeleePercent = 10f } };
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(new TaomSettings()), Substitute.For<IModLogger>(), new TroopRoleTelemetry());

        runtime.GoLive();

        Assert.IsTrue(runtime.Live);
        Assert.IsFalse(runtime.EffectsLive);
    }

    [TestMethod]
    public void Clear_TurnsTheEffectsOff_AndLetsEveryManGo()
    {
        var runtime = Arm();
        var victim = Man("swordsman", 7);
        Hit(victim, Man("shock", 4));
        runtime.Effects.Frame(1f, Everyone);

        runtime.Clear();

        Assert.IsFalse(runtime.EffectsLive);
        Assert.AreEqual(0f, runtime.Effects.SunderOf(7, victim));
    }

    // ---- a melee hit ----

    [TestMethod]
    public void NoteScoreHit_ABerserkersMeleeHit_LeavesABleed()
    {
        var runtime = Arm();

        Hit(Man("swordsman", 7), Man("berserker", 3));
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual(1, runtime.Effects.Hits);
        Assert.AreEqual(1, runtime.Effects.Bleeding);
    }

    [TestMethod]
    public void NoteScoreHit_AShockInfantrymansMeleeHits_StackADent_ThatEveryAttackersBlowMeets()
    {
        var runtime = Arm();
        var victim = Man("swordsman", 7);

        Hit(victim, Man("shock", 4));
        Hit(victim, Man("shock", 5));
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual(36f, TroopRoleHooks.SunderArmor(victim, 40f), Delta, "two hits of 5 percent");
        Assert.AreEqual(1, runtime.Telemetry.Snapshot().Sundered);
    }

    [TestMethod]
    public void NoteScoreHit_ATroopWithNoEffect_PostsNothing()
    {
        var runtime = Arm();

        Hit(Man("berserker", 7), Man("swordsman", 3));

        Assert.IsFalse(runtime.Effects.HasWork);
    }

    [TestMethod]
    public void NoteScoreHit_AHitThatIsNoStruckWound_PostsNothing()
    {
        var runtime = Arm();
        var victim = Man("swordsman", 7);
        var berserker = Man("berserker", 3);

        Hit(victim, berserker, blocked: true);
        Hit(victim, berserker, siege: true);
        Hit(victim, berserker, damage: 0f);
        Hit(victim, berserker, damage: float.NaN);
        Hit(Man("swordsman", 8, health: 0f), berserker);
        Hit(victim, berserker, CollisionDataFixture.With(isAlternativeAttack: true));
        Hit(victim, berserker, CollisionDataFixture.With(attackBlockedWithShield: true));
        Hit(victim, berserker, CollisionDataFixture.With(chargeVelocity: 5f));
        Hit(victim, berserker, CollisionDataFixture.With(fallSpeed: 5f));

        Assert.IsFalse(runtime.Effects.HasWork);
        Assert.AreEqual(0, runtime.Effects.Hits);
    }

    [TestMethod]
    public void NoteScoreHit_WithNoVictimNoAttackerOrNoRuntime_DoesNothing()
    {
        var runtime = Arm();

        Hit(null!, Man("berserker", 3));
        Hit(Man("swordsman", 7), null!);
        Assert.IsFalse(runtime.Effects.HasWork);

        TroopRoleHooks.Runtime = null;
        Hit(Man("swordsman", 7), Man("berserker", 3));
    }

    [TestMethod]
    public void NoteScoreHit_AnOrcsMeleeHit_Demoralizes_AndHisMissileDoesNot()
    {
        var runtime = Arm();

        Hit(Man("swordsman", 7), Man("orc", 3), CollisionDataFixture.With(isMissile: true));
        Assert.IsFalse(runtime.Effects.HasWork);
        Hit(Man("swordsman", 7), Man("orc", 3));
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual((1, 0), (runtime.Effects.Shaken, runtime.Effects.Bleeding));
        Assert.AreEqual(0L, runtime.Telemetry.Snapshot().SuppressArrows);
    }

    // ---- a hit on a rider or on his mount ----

    [TestMethod]
    public void NoteScoreHit_APikeInARider_BleedsTheMan_AndSlowsHisMount()
    {
        var runtime = Arm();
        var rider = Man("swordsman", 7);
        var mount = MountOf(rider, 8);

        Hit(rider, Man("pikeman", 3));
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual((1, 1), (runtime.Effects.Bleeding, runtime.Effects.Slowed));
        Assert.AreEqual(30f, runtime.Effects.SlowOf(8, mount), Delta);
    }

    [TestMethod]
    public void NoteScoreHit_APikeInAMount_SlowsIt_AndLeavesItsRiderAlone()
    {
        var runtime = Arm();
        var mount = MountOf(Man("swordsman", 7), 8);

        Hit(mount, Man("pikeman", 3));
        Hit(mount, Man("berserker", 4));
        Hit(mount, Man("orc", 5));
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual((0, 0, 1), (runtime.Effects.Bleeding, runtime.Effects.Shaken, runtime.Effects.Slowed));
        Assert.AreEqual(1, runtime.Effects.Hits, "a berserker's or an orc's blow on a mount leaves nothing, so it is no hit");
    }

    [TestMethod]
    public void NoteScoreHit_APikeInAManOnFoot_OrInAMountWithNoRider_SlowsNothing()
    {
        var runtime = Arm();
        var loose = MountOf(Man("swordsman", 7), 8);
        Set(loose, "_cachedRiderAgent", null!);

        Hit(Man("swordsman", 9), Man("pikeman", 3));
        Hit(loose, Man("pikeman", 3));
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual(0, runtime.Effects.Slowed);
    }

    [TestMethod]
    public void NoteScoreHit_AThrownWeaponThatWoundsARiderOrHisMount_Slows_AndOneThatAShieldStopsDoesNot()
    {
        var runtime = Arm();
        var rider = Man("swordsman", 7);
        var mount = MountOf(rider, 8);

        Hit(rider, Man("thrower", 3), CollisionDataFixture.With(isMissile: true, attackBlockedWithShield: true), blocked: true, damage: 0f);
        Assert.IsFalse(runtime.Effects.HasWork, "the shield took it");
        Hit(mount, Man("thrower", 3), CollisionDataFixture.With(isMissile: true));
        runtime.Effects.Frame(1f, Everyone);
        Assert.AreEqual(30f, runtime.Effects.SlowOf(8, mount), Delta);

        var second = Man("swordsman", 17);
        var his = MountOf(second, 18);
        Hit(second, Man("thrower", 3), CollisionDataFixture.With(isMissile: true));
        runtime.Effects.Frame(2f, Everyone);
        Assert.AreEqual(30f, runtime.Effects.SlowOf(18, his), Delta);

        var counts = runtime.Telemetry.Snapshot();
        Assert.AreEqual((0L, 0L), (counts.SuppressArrows, counts.SuppressShields), "a thrower suppresses nobody");
        Assert.AreEqual(0, runtime.Effects.Shaken);
    }

    [TestMethod]
    public void NoteScoreHit_ABowmansArrowInAMount_SuppressesNobody()
    {
        var runtime = Arm();

        Hit(MountOf(Man("swordsman", 7), 8), Man("bowman", 3), CollisionDataFixture.With(isMissile: true));

        Assert.IsFalse(runtime.Effects.HasWork);
        Assert.AreEqual(0L, runtime.Telemetry.Snapshot().SuppressArrows);
    }

    [TestMethod]
    public void NoteScoreHit_AnAnimalThatNobodyRides_IsNotPosted_AndNoCounterCountsIt()
    {
        var runtime = Arm();
        var loose = Man("swordsman", 7);
        Set(loose, "_character", null!);

        Hit(loose, Man("bowman", 3), CollisionDataFixture.With(isMissile: true));
        Hit(loose, Man("pikeman", 4));

        Assert.IsFalse(runtime.Effects.HasWork);
        Assert.AreEqual(0L, runtime.Effects.Hits);
        Assert.AreEqual(0L, runtime.Telemetry.Snapshot().SuppressArrows);
    }

    [TestMethod]
    public void ALedPikeman_KeepsHisSlow_AndHisHitOnAMountIsNoCareerHit()
    {
        var runtime = Arm();
        var led = Man("pikeman", 4);
        runtime.CareerShareOf = agent => ReferenceEquals(agent, led) ? DentShare() : null;
        runtime.Warm(led);
        var mount = MountOf(Man("swordsman", 7), 8);

        Hit(mount, led);
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual(30f, runtime.Effects.SlowOf(8, mount), Delta);
        Assert.AreEqual(0L, runtime.Telemetry.Snapshot().CareerHits, "the share's dent reaches no mount");
    }

    [TestMethod]
    public void SlowMount_TakesTheSlowOffTheSpeedTheEngineHasJustWritten_AndOnlyFromThatMount()
    {
        var runtime = Arm();
        var mount = MountOf(Man("swordsman", 7), 8);
        Hit(mount, Man("pikeman", 3));
        runtime.Effects.Frame(1f, Everyone);

        float SpeedOf(Agent agent)
        {
            var properties = new AgentDrivenProperties { MountSpeed = 10f, MountManeuver = 5f, TopSpeedReachDuration = 3f };
            TroopRoleHooks.SlowMount(agent, properties);
            Assert.AreEqual((5f, 3f), (properties.MountManeuver, properties.TopSpeedReachDuration), "the speed alone");
            return properties.MountSpeed;
        }

        Assert.AreEqual(7f, SpeedOf(mount), Delta);
        Assert.AreEqual(7f, SpeedOf(mount), Delta, "each stat update starts from the engine's own speed");
        Assert.AreEqual(10f, SpeedOf(MountOf(Man("swordsman", 17), 18)), Delta);
        runtime.Effects.Frame(6f, Everyone);
        Assert.AreEqual(10f, SpeedOf(mount), Delta, "its time ran out");

        Hit(mount, Man("pikeman", 3));
        runtime.Effects.Frame(7f, Everyone);
        runtime.EffectsLive = false;
        Assert.AreEqual(10f, SpeedOf(mount), Delta);
        TroopRoleHooks.Runtime = null;
        Assert.AreEqual(10f, SpeedOf(mount), Delta);
    }

    // ---- a missile hit ----

    [TestMethod]
    public void NoteScoreHit_AnArrowThatWounds_AndOneThatAShieldStops_BothSuppress()
    {
        var runtime = Arm();

        Hit(Man("swordsman", 7), Man("bowman", 3), CollisionDataFixture.With(isMissile: true));
        Hit(Man("swordsman", 8), Man("bowman", 3), CollisionDataFixture.With(isMissile: true, attackBlockedWithShield: true), blocked: true, damage: 0f);
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual(2, runtime.Effects.Shaken);
        var counts = runtime.Telemetry.Snapshot();
        Assert.AreEqual((2L, 1L), (counts.SuppressArrows, counts.SuppressShields));
    }

    private sealed class CampaignSoldier : BasicCharacterObject
    {
        public override float GetMoraleResistance() => 4f;
    }

    [TestMethod]
    public void TheRunner_LessensAFearByTheMansRank_InACustomBattleAsTheCampaignsModelDoes()
    {
        IRoleEffectWorld<Agent> world = new RoleEffectRunner(Arm());
        var custom = Man("swordsman", 7);
        custom.Character.Level = 31;
        var campaign = Man("swordsman", 8);
        Set(campaign, "_character", new CampaignSoldier { StringId = "swordsman", Race = HumanRaceId, Level = 31, Culture = new BasicCultureObject { StringId = "c" } });

        Assert.AreEqual(1f, world.MoraleLossOf(custom, 4f), Delta, "a man of tier 6 whom the engine's model divided by nothing");
        Assert.AreEqual(4f, world.MoraleLossOf(campaign, 4f), Delta, "the engine's model has divided already");
    }

    [TestMethod]
    public void TheRunner_DoesNotMultiplyByTheRolesFearFactor_BecauseMoraleShockAppliesItOnce()
    {
        var runtime = Arm();
        runtime.MoraleLossOf = (_, fear) => Math.Min(fear, 25f);
        IRoleEffectWorld<Agent> world = new RoleEffectRunner(runtime);

        Assert.AreEqual(25f, world.MoraleLossOf(Man("steady", 7), 40f), Delta, "RoleEffectRunner leaves the role factor to CareerTroopHooks.ScaleFearDrain inside MoraleShock.LossOf");
    }

    [TestMethod]
    public void TheRunner_UnsteadiesAManOnFootAlone_AlsoWhenHeMountsBetweenTheHitAndTheFrame()
    {
        IRoleEffectWorld<Agent> world = new RoleEffectRunner(Arm());
        var man = Man("swordsman", 7);
        var horse = MountOf(Man("lancer", 8), 9);

        Assert.IsTrue(world.CanUnsteady(man));
        Assert.IsFalse(world.CanUnsteady(horse), "a mount");
        Assert.IsFalse(world.CanUnsteady(Man("troll", 10)), "a beast");

        MountOf(man, 11);
        Assert.IsFalse(world.CanUnsteady(man), "he sits in a saddle now");
    }

    [TestMethod]
    public void NoteScoreHit_AMissileThatDoesNotSuppress_PostsNothing()
    {
        var runtime = Arm();
        var victim = Man("swordsman", 7);
        var bowman = Man("bowman", 3);
        var arrow = CollisionDataFixture.With(isMissile: true);

        Hit(victim, bowman, arrow, siege: true);
        Hit(victim, bowman, arrow, damage: 0f);
        Hit(victim, bowman, arrow, damage: float.NaN);
        Hit(Man("swordsman", 8, health: 0f), bowman, arrow);
        Hit(victim, Man("swordsman", 4), arrow);
        Hit(victim, Man("berserker", 5), arrow);
        Hit(victim, bowman);

        Assert.IsFalse(runtime.Effects.HasWork, "a ballista, a miss, a dead man, a man with no such role, and the bowman's own sword");
        Assert.AreEqual(0L, runtime.Telemetry.Snapshot().SuppressArrows);
    }

    [TestMethod]
    public void NoteScoreHit_WithTheOptionOff_AnArrowSuppressesNobody()
    {
        var runtime = Arm(new TaomSettings { EnableRoleEffects = false });

        Hit(Man("swordsman", 7), Man("bowman", 3), CollisionDataFixture.With(isMissile: true));

        Assert.IsFalse(runtime.Effects.HasWork);
    }

    // ---- puncture and shield wall ----

    [TestMethod]
    public void NoteScoreHit_ASpearmansEdge_LeavesNoBleed_ButStillSlowsAMount()
    {
        var runtime = Arm();
        var foot = Man("swordsman", 7);
        var rider = Man("swordsman", 8);
        var mount = MountOf(rider, 9);
        var spearman = Man("spearman", 3);

        Hit(foot, spearman, CollisionDataFixture.With(damageType: (int)DamageTypes.Cut));
        Hit(foot, spearman, CollisionDataFixture.With(damageType: (int)DamageTypes.Blunt));
        Assert.IsFalse(runtime.Effects.HasWork, "a cut or blunt hit on foot leaves neither puncture nor slow");

        Hit(rider, spearman, CollisionDataFixture.With(damageType: (int)DamageTypes.Cut));
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual((0, 1), (runtime.Effects.Bleeding, runtime.Effects.Slowed));
        Assert.AreEqual(30f, runtime.Effects.SlowOf(9, mount), Delta);
        var counts = runtime.Telemetry.Snapshot();
        Assert.AreEqual((0L, 0L), (counts.Punctures, counts.PunctureBolts));
    }

    [TestMethod]
    public void NoteScoreHit_ASpearmansThrust_LeavesPuncture_AndCountsItAsMelee()
    {
        var runtime = Arm();
        var rider = Man("swordsman", 7);
        var mount = MountOf(rider, 8);

        Hit(rider, Man("spearman", 3), CollisionDataFixture.With(damageType: (int)DamageTypes.Pierce));
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual((1, 1), (runtime.Effects.Bleeding, runtime.Effects.Slowed));
        Assert.AreEqual(0.5f, runtime.Effects.MaxBleed, Delta);
        Assert.AreEqual(30f, runtime.Effects.SlowOf(8, mount), Delta);
        var counts = runtime.Telemetry.Snapshot();
        Assert.AreEqual((1L, 0L), (counts.Punctures, counts.PunctureBolts));
    }

    [TestMethod]
    public void NoteScoreHit_ACrossbowmansWoundingBolt_PuncturesAndSuppresses()
    {
        var runtime = Arm();

        Hit(Man("swordsman", 7), Man("crossbowman", 3), Bolt());
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual((1, 1), (runtime.Effects.Bleeding, runtime.Effects.Shaken));
        Assert.AreEqual(0.5f, runtime.Effects.MaxBleed, Delta);
        var counts = runtime.Telemetry.Snapshot();
        Assert.AreEqual((1L, 1L, 1L, 0L), (counts.Punctures, counts.PunctureBolts, counts.SuppressArrows, counts.SuppressShields));
    }

    [TestMethod]
    public void NoteScoreHit_ABoltOnAShieldAMountOrADeadMan_LeavesNoPuncture()
    {
        var runtime = Arm();
        var crossbow = Man("crossbowman", 3);
        var rider = Man("swordsman", 7);
        var mount = MountOf(rider, 8);

        Hit(Man("swordsman", 9), crossbow, Bolt(onShield: true), blocked: true, damage: 0f);
        Hit(mount, crossbow, Bolt());
        Hit(Man("swordsman", 10, health: 0f), crossbow, Bolt());
        Hit(Man("swordsman", 11), crossbow, Bolt(), damage: 0f);
        Hit(Man("swordsman", 12), crossbow, Bolt(), damage: float.NaN);
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual((0, 1), (runtime.Effects.Bleeding, runtime.Effects.Shaken), "only the shield hit suppressed; none punctured");
        var counts = runtime.Telemetry.Snapshot();
        Assert.AreEqual((0L, 0L, 1L, 1L), (counts.Punctures, counts.PunctureBolts, counts.SuppressArrows, counts.SuppressShields));
    }

    [TestMethod]
    public void NoteScoreHit_AShooterWithOnlyPuncture_IsNotSkippedByEarlyReturns()
    {
        var runtime = Arm();
        var shooter = Man("pointonly", 3);

        Hit(Man("swordsman", 7), shooter, Bolt(onShield: true), blocked: true, damage: 0f);
        Assert.IsFalse(runtime.Effects.HasWork, "a shield-blocked bolt leaves no puncture");

        Hit(Man("swordsman", 8), shooter, Bolt());
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual((1, 0), (runtime.Effects.Bleeding, runtime.Effects.Shaken));
        var counts = runtime.Telemetry.Snapshot();
        Assert.AreEqual((1L, 1L, 0L), (counts.Punctures, counts.PunctureBolts, counts.SuppressArrows));
    }

    [TestMethod]
    public void NoteScoreHit_AWalledMan_ShutsOutCrossbowSuppress_KeepsPuncture_AndTakesMeleeDemoralize()
    {
        var runtime = Arm();
        var walled = new World { Walled = true };

        Hit(Man("swordsman", 7), Man("crossbowman", 3), Bolt());
        runtime.Effects.Frame(1f, walled);
        Assert.AreEqual(false, walled.LastShieldStoppedIt);
        Assert.AreEqual((1, 0, 1L), (runtime.Effects.Bleeding, runtime.Effects.Shaken, runtime.Effects.Walled));

        Hit(Man("swordsman", 8), Man("crossbowman", 3), Bolt(onShield: true), blocked: true, damage: 0f);
        runtime.Effects.Frame(2f, walled);
        Assert.AreEqual(true, walled.LastShieldStoppedIt);
        Assert.AreEqual((1, 0, 2L), (runtime.Effects.Bleeding, runtime.Effects.Shaken, runtime.Effects.Walled));

        Hit(Man("swordsman", 9), Man("orc", 4));
        runtime.Effects.Frame(3f, walled);
        Assert.AreEqual((1, 2L), (runtime.Effects.Shaken, runtime.Effects.Walled), "melee demoralize is not shut out by a shield wall");
    }

    [TestMethod]
    public void NoteScoreHit_ALedSpearman_PuncturesWithSumOnThrust_AndBleedsWithShareOnEdge()
    {
        var runtime = Arm();
        var led = Man("spearman", 4);
        runtime.CareerShareOf = _ => new TroopTraits { Bleed = new StackTrait(0.2f, 1f, 6f) };
        runtime.Warm(led);

        Hit(Man("swordsman", 7), led, CollisionDataFixture.With(damageType: (int)DamageTypes.Cut));
        runtime.Effects.Frame(1f, Everyone);
        Assert.AreEqual(0.2f, runtime.Effects.MaxBleed, Delta, "an edge leaves the wounds share alone");
        Assert.AreEqual((0L, 1L), (runtime.Telemetry.Snapshot().Punctures, runtime.Telemetry.Snapshot().CareerHits));

        Hit(Man("swordsman", 8), led, CollisionDataFixture.With(damageType: (int)DamageTypes.Pierce));
        runtime.Effects.Frame(2f, Everyone);
        Assert.AreEqual(0.7f, runtime.Effects.MaxBleed, Delta, "a thrust leaves own puncture plus the wounds share");
        Assert.AreEqual((1L, 0L, 2L), (runtime.Telemetry.Snapshot().Punctures, runtime.Telemetry.Snapshot().PunctureBolts, runtime.Telemetry.Snapshot().CareerHits));
    }

    [TestMethod]
    public void NoteScoreHit_ALedCrossbowman_CountsWoundsShareOnWoundingBolt_AndNotOnShield()
    {
        var runtime = Arm();
        var led = Man("crossbowman", 4);
        runtime.CareerShareOf = _ => new TroopTraits { Bleed = new StackTrait(0.2f, 1f, 6f) };
        runtime.Warm(led);

        Hit(Man("swordsman", 7), led, Bolt(onShield: true), blocked: true, damage: 0f);
        Assert.AreEqual((0L, 0L), (runtime.Telemetry.Snapshot().Punctures, runtime.Telemetry.Snapshot().CareerHits), "a shield hit leaves no puncture and takes no wounds share");

        Hit(Man("swordsman", 8), led, Bolt());
        runtime.Effects.Frame(1f, Everyone);
        Assert.AreEqual(0.7f, runtime.Effects.MaxBleed, Delta);
        Assert.AreEqual((1L, 1L, 1L), (runtime.Telemetry.Snapshot().Punctures, runtime.Telemetry.Snapshot().PunctureBolts, runtime.Telemetry.Snapshot().CareerHits));
    }

    private static AttackCollisionData Bolt(bool onShield = false, DamageTypes type = DamageTypes.Pierce) =>
        CollisionDataFixture.With(isMissile: true, attackBlockedWithShield: onShield, damageType: (int)type);

    [TestMethod]
    public void NoteScoreHit_AThrustThatTheEngineDealtAsBlunt_LeavesNoPuncture()
    {
        var runtime = Arm();

        Hit(Man("swordsman", 7), Man("spearman", 3), CollisionDataFixture.With(damageType: (int)DamageTypes.Pierce), dealt: DamageTypes.Blunt);

        Assert.IsFalse(runtime.Effects.HasWork, "the arm hit him, not the point: the collision's type still says pierce");
    }

    [TestMethod]
    public void NoteScoreHit_AThrownEdgeOrABluntBolt_LeavesNoPuncture_AndStillSuppresses()
    {
        var runtime = Arm();

        Hit(Man("swordsman", 7), Man("crossbowman", 3), Bolt(type: DamageTypes.Blunt));
        Hit(Man("swordsman", 8), Man("pointonly", 4), Bolt(type: DamageTypes.Cut));
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual((0, 1), (runtime.Effects.Bleeding, runtime.Effects.Shaken));
        Assert.AreEqual(0L, runtime.Telemetry.Snapshot().Punctures);
    }

    [TestMethod]
    public void NoteScoreHit_AMissileOfARoleWithSunder_DentsRegardlessOfDamageType_AndCountsSunderBolts()
    {
        var runtime = Arm();
        var boltVictim = Man("swordsman", 7);
        var axeVictim = Man("swordsman", 8);
        var bluntVictim = Man("swordsman", 9);

        Hit(boltVictim, Man("crossbowman", 3), Bolt());
        Hit(axeVictim, Man("shock", 4), Bolt(type: DamageTypes.Cut));
        Hit(bluntVictim, Man("shock", 5), Bolt(type: DamageTypes.Blunt));
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual(38.4f, TroopRoleHooks.SunderArmor(boltVictim, 40f), Delta, "crossbowman leaves 4 percent");
        Assert.AreEqual(38f, TroopRoleHooks.SunderArmor(axeVictim, 40f), Delta, "shock thrower with Cut leaves 5 percent, not skipped by early returns");
        Assert.AreEqual(38f, TroopRoleHooks.SunderArmor(bluntVictim, 40f), Delta, "shock thrower with Blunt leaves 5 percent");
        Assert.AreEqual(3L, runtime.Telemetry.Snapshot().SunderBolts);
    }

    [TestMethod]
    public void NoteScoreHit_AMissileOnShieldMountSiegeSyntheticOrDead_LeavesNoSunder()
    {
        var runtime = Arm();
        var crossbow = Man("crossbowman", 3);
        var shock = Man("shock", 4);
        var rider = Man("swordsman", 7);
        var mount = MountOf(rider, 8);
        var shielded = Man("swordsman", 9);
        var siegeTarget = Man("swordsman", 10);
        var syntheticTarget = Man("swordsman", 11);

        Hit(shielded, crossbow, Bolt(onShield: true), blocked: true, damage: 0f);
        Hit(shielded, shock, Bolt(onShield: true), blocked: true, damage: 0f);
        Hit(mount, crossbow, Bolt());
        Hit(mount, shock, Bolt());
        Hit(siegeTarget, crossbow, Bolt(), siege: true);
        using (CustomAttacksUtils.EnterSyntheticBlow())
            Hit(syntheticTarget, crossbow, Bolt());
        Hit(Man("swordsman", 12, health: 0f), crossbow, Bolt());
        Hit(Man("swordsman", 13), crossbow, Bolt(), damage: 0f);
        Hit(Man("swordsman", 14), crossbow, Bolt(), damage: float.NaN);
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual(40f, TroopRoleHooks.SunderArmor(shielded, 40f));
        Assert.AreEqual(40f, TroopRoleHooks.SunderArmor(rider, 40f));
        Assert.AreEqual(40f, TroopRoleHooks.SunderArmor(siegeTarget, 40f));
        Assert.AreEqual(40f, TroopRoleHooks.SunderArmor(syntheticTarget, 40f));
        Assert.AreEqual(0L, runtime.Telemetry.Snapshot().SunderBolts);
    }

    [TestMethod]
    public void NoteScoreHit_ACareerDentShareAlone_DentsWithAMissileAsWithABlade()
    {
        var runtime = Arm();
        var led = Man("swordsman", 4);
        runtime.CareerShareOf = _ => DentShare();
        runtime.Warm(led);
        var shot = Man("swordsman", 7);
        var struck = Man("swordsman", 9);

        Hit(shot, led, Bolt());
        Hit(struck, led);
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual(39.6f, TroopRoleHooks.SunderArmor(shot, 40f), Delta, "the career page promises each hit, so a missile's is one");
        Assert.AreEqual(39.6f, TroopRoleHooks.SunderArmor(struck, 40f), Delta);
        Assert.AreEqual((1L, 2L), (runtime.Telemetry.Snapshot().SunderBolts, runtime.Telemetry.Snapshot().CareerHits));
    }

    [TestMethod]
    public void NoteScoreHit_ALedRoleWithOwnSunder_DentsWithTheSumOnAMissile_AndCountsACareerHit()
    {
        var runtime = Arm();
        var ledCrossbow = Man("crossbowman", 4);
        var ledShock = Man("shock", 5);
        runtime.CareerShareOf = _ => DentShare();
        runtime.Warm(ledCrossbow);
        runtime.Warm(ledShock);
        var victimA = Man("swordsman", 7);
        var victimB = Man("swordsman", 8);

        Hit(Man("swordsman", 9), ledCrossbow, Bolt(onShield: true), blocked: true, damage: 0f);
        Assert.AreEqual((0L, 0L), (runtime.Telemetry.Snapshot().SunderBolts, runtime.Telemetry.Snapshot().CareerHits), "a shield hit leaves no dent and counts no dent career hit");

        Hit(victimA, ledCrossbow, Bolt());
        Hit(victimB, ledShock, Bolt(type: DamageTypes.Cut));
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual(38f, TroopRoleHooks.SunderArmor(victimA, 40f), Delta, "own 4 plus share 1 equals 5 percent");
        Assert.AreEqual(37.6f, TroopRoleHooks.SunderArmor(victimB, 40f), Delta, "own 5 plus share 1 equals 6 percent");
        Assert.AreEqual((2L, 2L), (runtime.Telemetry.Snapshot().SunderBolts, runtime.Telemetry.Snapshot().CareerHits));
    }

    // ---- the armour of a dented man ----

    [TestMethod]
    public void SunderArmor_AManWithNoDent_NoVictim_AndAClosedGate_KeepTheArmour()
    {
        var runtime = Arm();
        var victim = Man("swordsman", 7);
        Hit(victim, Man("shock", 4));
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual(40f, TroopRoleHooks.SunderArmor(Man("swordsman", 8), 40f));
        Assert.AreEqual(40f, TroopRoleHooks.SunderArmor(Man("swordsman", 7), 40f), "another man in his place");
        Assert.AreEqual(40f, TroopRoleHooks.SunderArmor(null, 40f));
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().Sundered);

        runtime.EffectsLive = false;
        Assert.AreEqual(40f, TroopRoleHooks.SunderArmor(victim, 40f), "the effects can stand down while the roles stay live");
    }

    [TestMethod]
    public void SunderArmor_ABlowOnABarePartOfADentedMan_CountsNothing()
    {
        var runtime = Arm();
        var victim = Man("swordsman", 7);
        Hit(victim, Man("shock", 4));
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual(0f, TroopRoleHooks.SunderArmor(victim, 0f));
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().Sundered, "no armour was lost");
    }

    // ---- the stun ----

    private static bool? Stun(Agent? attacker, Agent? victim, WeaponClass weapon, int damage = 20, AttackCollisionData collision = default, BlowFlags flags = BlowFlags.None)
    {
        var blow = new Blow(0) { InflictedDamage = damage, BlowFlag = flags };
        return TroopRoleHooks.StunKnockdown(attacker, victim, in collision, new WeaponComponentData(null!, weapon, WeaponFlags.MeleeWeapon), in blow);
    }

    [TestMethod]
    public void StunKnockdown_AWonRollWithAMace_OnABlowHardEnough_KnocksTheManDown()
    {
        var runtime = Arm();
        _roll = 0.049f;

        Assert.AreEqual(true, Stun(Man("shock", 4), Man("swordsman", 7), WeaponClass.Mace));

        var counts = runtime.Telemetry.Snapshot();
        Assert.AreEqual((1L, 1L, 1L), (counts.StunRolls, counts.StunsWon, counts.Stuns));
    }

    [TestMethod]
    public void StunKnockdown_ALostRoll_HasNoOpinion_AndNeverAsksForTheResistance()
    {
        var runtime = Arm();
        _roll = 0.05f;

        Assert.IsNull(Stun(Man("shock", 4), Man("swordsman", 7), WeaponClass.TwoHandedMace));

        Assert.AreEqual(0, _resistanceAsked, "the stat model is asked only on a won roll");
        Assert.AreEqual((1L, 0L), (runtime.Telemetry.Snapshot().StunRolls, runtime.Telemetry.Snapshot().StunsWon));
    }

    [TestMethod]
    public void StunKnockdown_AWonRollOnAManWhoStandsFast_HasNoOpinion()
    {
        var runtime = Arm();
        _resistance = 2f;

        Assert.IsNull(Stun(Man("shock", 4), Man("swordsman", 7), WeaponClass.Mace, damage: 49), "100 health x 2 x a quarter asks for 50");
        Assert.AreEqual(true, Stun(Man("shock", 4), Man("swordsman", 7), WeaponClass.Mace, damage: 50));
        Assert.AreEqual((2L, 2L, 1L), (runtime.Telemetry.Snapshot().StunRolls, runtime.Telemetry.Snapshot().StunsWon, runtime.Telemetry.Snapshot().Stuns));
    }

    [TestMethod]
    public void StunKnockdown_TheVictimsRace_MultipliesHisResistance()
    {
        Arm();
        _resistance = 1f;
        _raceFactor = 2.5f;

        Assert.IsNull(Stun(Man("shock", 4), Man("swordsman", 7), WeaponClass.Mace, damage: 62), "100 health x 1 x 2.5 x a quarter asks for 62.5");
        Assert.AreEqual(true, Stun(Man("shock", 4), Man("swordsman", 7), WeaponClass.Mace, damage: 63));
    }

    [TestMethod]
    public void StunKnockdown_ABlowThatKills_DrawsNoRoll()
    {
        var runtime = Arm();
        var shock = Man("shock", 4);

        Assert.IsNull(Stun(shock, Man("swordsman", 7, health: 20f), WeaponClass.Mace, damage: 20));
        Assert.IsNull(Stun(shock, Man("swordsman", 7, health: 20.5f), WeaponClass.Mace, damage: 20), "the engine ends a man under one health");
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().StunRolls);

        Assert.AreEqual(true, Stun(shock, Man("swordsman", 7, health: 21f), WeaponClass.Mace, damage: 20));
    }

    [TestMethod]
    public void StunKnockdown_ABlowItDoesNotJudge_DrawsNoRoll()
    {
        var runtime = Arm();
        var shock = Man("shock", 4);
        var victim = Man("swordsman", 7);

        Assert.IsNull(Stun(shock, victim, WeaponClass.OneHandedSword), "not a weapon that stuns");
        Assert.IsNull(Stun(Man("berserker", 3), victim, WeaponClass.Mace), "not a role that stuns");
        Assert.IsNull(Stun(null, victim, WeaponClass.Mace));
        Assert.IsNull(Stun(shock, null, WeaponClass.Mace));
        Assert.IsNull(Stun(shock, victim, WeaponClass.Mace, damage: 0));
        Assert.IsNull(Stun(shock, victim, WeaponClass.Mace, flags: BlowFlags.ShrugOff));
        Assert.IsNull(Stun(shock, victim, WeaponClass.Mace, collision: CollisionDataFixture.With(isMissile: true)));
        Assert.IsNull(Stun(shock, victim, WeaponClass.Mace, collision: CollisionDataFixture.With(isAlternativeAttack: true)));
        Assert.IsNull(Stun(shock, victim, WeaponClass.Mace, collision: CollisionDataFixture.With(attackBlockedWithShield: true)));
        Assert.IsNull(Stun(shock, victim, WeaponClass.Mace, collision: CollisionDataFixture.With(chargeVelocity: 5f)));
        var blow = new Blow(0) { InflictedDamage = 20 };
        Assert.IsNull(TroopRoleHooks.StunKnockdown(shock, victim, default, null, in blow), "a horse charge comes with no weapon");

        Assert.AreEqual(0, runtime.Telemetry.Snapshot().StunRolls);
    }

    // ---- a career's share (#1690 slice 5) ----

    private static TroopTraits DentShare() => new TroopTraits { Sunder = new StackTrait(1f, 5f, 8f) };

    private static BasicCharacterObject Character(string id) => new BasicCharacterObject { StringId = id, Race = HumanRaceId, Culture = new BasicCultureObject { StringId = "c" } };

    [TestMethod]
    public void ALedMan_PostsTheSum_AndAnotherManOfTheSameCharacterDoesNot()
    {
        var runtime = Arm();
        var share = DentShare();
        var kind = Character("swordsman");
        var led = ManOf(kind, 4);
        var other = ManOf(kind, 5);
        runtime.CareerShareOf = agent => ReferenceEquals(agent, led) ? share : null;
        runtime.Warm(led);
        runtime.Warm(other);
        var victim = Man("swordsman", 7);

        Hit(victim, other);
        runtime.Effects.Frame(1f, Everyone);
        Assert.AreEqual(0, runtime.Effects.Hits, "the man with no share and no role leaves nothing");

        Hit(victim, led);
        runtime.Effects.Frame(2f, Everyone);

        Assert.AreEqual(1, runtime.Effects.Hits);
        Assert.AreEqual(39.6f, TroopRoleHooks.SunderArmor(victim, 40f), Delta, "one hit of 1 percent");
    }

    [TestMethod]
    public void AManWithNoRole_WhoIsLed_LeavesTheShare()
    {
        var runtime = Arm();
        var share = DentShare();
        var led = Man("swordsman", 4);
        runtime.CareerShareOf = _ => share;
        runtime.Warm(led);

        Assert.AreSame(share, runtime.EffectTraitsOf(led, out var given), "a might is no effect, so the share is all he has");
        Assert.AreSame(share, given);
    }

    [TestMethod]
    public void AManWithARole_WhoIsLed_LeavesHisRolePlusTheShare()
    {
        var runtime = Arm();
        var led = Man("shock", 4);
        runtime.CareerShareOf = _ => DentShare();
        runtime.Warm(led);

        var traits = runtime.EffectTraitsOf(led, out _);

        Assert.AreEqual(6f, traits.Sunder!.Step, Delta);
        Assert.AreEqual(30f, traits.Sunder.Cap, Delta);
    }

    [TestMethod]
    public void AMissileOfALedMan_LeavesTheSuppressingShare()
    {
        var runtime = Arm();
        var led = Man("swordsman", 4);
        runtime.CareerShareOf = _ => new TroopTraits { Suppress = new StackTrait(0.3f, 0.9f, 6f) };
        runtime.Warm(led);

        Hit(Man("swordsman", 7), led, CollisionDataFixture.With(isMissile: true));
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual(1, runtime.Effects.Shaken);
        var counts = runtime.Telemetry.Snapshot();
        Assert.AreEqual((1L, 1L), (counts.SuppressArrows, counts.CareerHits));
    }

    [TestMethod]
    public void ALedHit_IsCounted_AndAnotherIsNot()
    {
        var runtime = Arm();
        var led = Man("swordsman", 4);
        runtime.CareerShareOf = agent => ReferenceEquals(agent, led) ? DentShare() : null;
        var berserker = Man("berserker", 3);
        runtime.Warm(led);
        runtime.Warm(berserker);

        Hit(Man("swordsman", 7), berserker);
        Assert.AreEqual(0L, runtime.Telemetry.Snapshot().CareerHits, "his own role's hit is no career's");
        Hit(Man("swordsman", 8), led);

        Assert.AreEqual(1L, runtime.Telemetry.Snapshot().CareerHits);
    }

    [TestMethod]
    public void AHitOfAKindTheCareerAddsNothingTo_IsNoCareerHit()
    {
        var runtime = Arm();
        var archer = Man("bowman", 4);
        var berserker = Man("berserker", 5);
        runtime.CareerShareOf = agent => ReferenceEquals(agent, archer) ? new TroopTraits { Demoralize = new StackTrait(0.5f, 2f, 6f) } : new TroopTraits { Suppress = new StackTrait(0.3f, 0.9f, 6f) };
        runtime.Warm(archer);
        runtime.Warm(berserker);

        Hit(Man("swordsman", 7), archer, CollisionDataFixture.With(isMissile: true));
        Hit(Man("swordsman", 8), berserker);
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual(2, runtime.Effects.Hits, "his own arrow and his own blow left an effect");
        Assert.AreEqual(0L, runtime.Telemetry.Snapshot().CareerHits, "a career of dread adds no melee fear to an arrow, and one of volleys nothing to a blow");
    }

    [TestMethod]
    public void AManWarmedBeforeTheGateOpens_IsLed()
    {
        var runtime = Arm(open: false);
        var led = Man("swordsman", 4);
        runtime.CareerShareOf = _ => DentShare();

        runtime.Warm(led);
        runtime.GoLive();
        Hit(Man("swordsman", 7), led);
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual(1, runtime.Effects.Hits, "Open() warms the men on the field before GoLive sets the flag: Warm must not test it");
        Assert.AreEqual((0, 1), (runtime.LedHeroes, runtime.LedTroops));
    }

    private sealed class HeroCharacter : BasicCharacterObject
    {
        public override bool IsHero => true;
    }

    [TestMethod]
    public void ALedHero_IsCountedAsAHero()
    {
        var runtime = Arm();
        runtime.CareerShareOf = _ => DentShare();

        runtime.Warm(ManOf(new HeroCharacter { StringId = "main_hero", Race = HumanRaceId, Culture = new BasicCultureObject { StringId = "c" } }, 4));

        Assert.AreEqual((1, 0), (runtime.LedHeroes, runtime.LedTroops));
    }

    [TestMethod]
    public void WithTheOptionOff_ALedManLeavesNothing()
    {
        var runtime = Arm(new TaomSettings { EnableRoleEffects = false });
        var led = Man("swordsman", 4);
        runtime.CareerShareOf = _ => DentShare();
        runtime.Warm(led);

        Hit(Man("swordsman", 7), led);

        Assert.IsFalse(runtime.EffectsLive);
        Assert.IsFalse(runtime.Effects.HasWork);
    }

    [TestMethod]
    public void TheSecondManOfAKind_ReusesTheSum()
    {
        var runtime = Arm();
        var kind = Character("shock");
        var first = ManOf(kind, 4);
        var second = ManOf(kind, 5);
        var share = DentShare();
        runtime.CareerShareOf = _ => share;

        runtime.Warm(first);
        runtime.Warm(second);

        Assert.AreSame(runtime.EffectTraitsOf(first, out _), runtime.EffectTraitsOf(second, out _));
        Assert.AreEqual(2, runtime.LedTroops);
    }

    [TestMethod]
    public void Warm_TheSameManTwice_CountsHimOnce()
    {
        var runtime = Arm();
        var led = Man("swordsman", 4);
        runtime.CareerShareOf = _ => DentShare();

        runtime.Warm(led);
        runtime.Warm(led);

        Assert.AreEqual(1, runtime.LedTroops);
    }

    [TestMethod]
    public void Clear_ForgetsWhoWasLed()
    {
        var runtime = Arm();
        var led = Man("swordsman", 4);
        runtime.CareerShareOf = _ => DentShare();
        runtime.Warm(led);

        runtime.Clear();

        Assert.AreEqual((0, 0), (runtime.LedHeroes, runtime.LedTroops));
        runtime.EffectTraitsOf(led, out var given);
        Assert.IsNull(given);
    }

    [TestMethod]
    public void ALedHit_AllocatesNothing()
    {
        Assert.IsTrue(AllocationCounter.Available, "without the counter this test proves nothing");
        var runtime = Arm();
        var led = Man("swordsman", 4);
        runtime.CareerShareOf = _ => DentShare();
        runtime.Warm(led);
        var victim = Man("swordsman", 7);
        Hit(victim, led);

        const int batch = 200;
        var allocated = long.MaxValue;
        for (var run = 0; run < 5 && allocated != 0; run++)
        {
            runtime.Effects.Frame(run + 1f, Everyone);
            var before = AllocationCounter.ReadOrZero();
            for (var i = 0; i < batch; i++)
                Hit(victim, led);
            allocated = System.Math.Min(allocated, AllocationCounter.ReadOrZero() - before);
        }

        Assert.AreEqual(0, allocated, "bytes for 200 led hits");
        Assert.AreEqual(0L, runtime.Effects.Dropped, "each hit was taken: a full inbox would measure the refusal");
    }

    // ---- Unsteadied ----

    [TestMethod]
    public void NoteScoreHit_HorseChargeByRiddenMount_WonRollShakesFootman_LostRollPostsNothing()
    {
        var runtime = Arm();
        var rider = Man("lancer", 3);
        var horse = MountOf(rider, 4);
        var victim = Man("swordsman", 7);
        var charge = CollisionDataFixture.With(chargeVelocity: 6f);

        _unsteadyRoll = 0.5f;
        Hit(victim, horse, charge);
        Assert.AreEqual(0L, runtime.Effects.Hits, "lost roll posts nothing");
        Assert.AreEqual((1L, 0L), (runtime.Telemetry.Snapshot().ChargedRolls, runtime.Telemetry.Snapshot().ChargedWon));

        _unsteadyRoll = 0.1f;
        Hit(victim, horse, charge);
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual(1L, runtime.Effects.Hits);
        Assert.AreEqual(1L, runtime.Effects.UnsteadyShaken);
        Assert.AreEqual(25f, runtime.Effects.UnsteadyFearOf(7, victim), Delta);
        Assert.AreEqual(10f, runtime.Effects.UnsteadyMeleeOf(7, victim), Delta);
        Assert.AreEqual((2L, 1L), (runtime.Telemetry.Snapshot().ChargedRolls, runtime.Telemetry.Snapshot().ChargedWon));
    }

    [TestMethod]
    public void NoteScoreHit_HorseChargeByRiderlessMount_OrManOnFoot_DoesNothing()
    {
        var runtime = Arm();
        var loose = MountOf(Man("lancer", 3), 4);
        Set(loose, "_cachedRiderAgent", null!);
        var foot = Man("lancer", 5);
        var victim = Man("swordsman", 7);
        var charge = CollisionDataFixture.With(chargeVelocity: 6f);

        Hit(victim, loose, charge);
        Hit(victim, foot, charge);

        Assert.AreEqual(0L, runtime.Effects.Hits);
        Assert.AreEqual(0L, runtime.Telemetry.Snapshot().ChargedRolls);
    }

    [TestMethod]
    public void NoteScoreHit_MeleeBlowFromSaddle_ShakesFootman_AndDismountedRiderDoesNot()
    {
        var runtime = Arm();
        var dismounted = Man("lancer", 3);
        var mounted = Man("lancer", 4);
        MountOf(mounted, 5);
        var victim = Man("swordsman", 7);

        Hit(victim, dismounted);
        Assert.AreEqual(0L, runtime.Effects.Hits, "dismounted rider does not unsteady");
        Assert.AreEqual(0L, runtime.Telemetry.Snapshot().ChargedRolls);

        Hit(victim, mounted);
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual(1L, runtime.Effects.Hits);
        Assert.AreEqual(1L, runtime.Effects.UnsteadyShaken);
        Assert.AreEqual(10f, runtime.Effects.UnsteadyMeleeOf(7, victim), Delta);
    }

    [TestMethod]
    public void NoteScoreHit_WargRiderMeleeBlow_PostsDemoralizeAndUnsteadyInOneHit()
    {
        var runtime = Arm();
        var rider = Man("wargrider", 3);
        MountOf(rider, 4);
        var victim = Man("swordsman", 7);

        Hit(victim, rider);
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual(1L, runtime.Effects.Hits, "one hit in the inbox, not two");
        Assert.AreEqual(1, runtime.Effects.Shaken);
        Assert.AreEqual(1L, runtime.Effects.UnsteadyShaken);
    }

    [TestMethod]
    public void NoteScoreHit_UnsteadySkipsBusyVictim_AndRefusesRiderMountBeastAndDeclinedHits()
    {
        var runtime = Arm();
        var rider = Man("lancer", 3);
        var horse = MountOf(rider, 4);
        var enemyRider = Man("swordsman", 7);
        var enemyMount = MountOf(enemyRider, 8);
        var troll = Man("troll", 9);
        var foot = Man("swordsman", 10);

        Hit(enemyRider, rider);
        Hit(enemyMount, rider);
        Hit(troll, rider);
        Hit(foot, rider, CollisionDataFixture.With(isMissile: true));
        Hit(foot, rider, CollisionDataFixture.With(isAlternativeAttack: true));
        Hit(foot, rider, CollisionDataFixture.With(attackBlockedWithShield: true));
        Hit(foot, rider, CollisionDataFixture.With(fallSpeed: 5f));
        Hit(foot, rider, blocked: true);
        Hit(foot, rider, siege: true);
        Hit(foot, rider, damage: 0f);
        Hit(Man("swordsman", 11, health: 0f), rider);
        Hit(enemyRider, horse, CollisionDataFixture.With(chargeVelocity: 6f));
        Hit(troll, horse, CollisionDataFixture.With(chargeVelocity: 6f));
        Hit(foot, horse, CollisionDataFixture.With(chargeVelocity: 6f), damage: 0f);
        Hit(foot, horse, CollisionDataFixture.With(chargeVelocity: 6f), damage: float.NaN);
        Hit(Man("swordsman", 12, health: 0f), horse, CollisionDataFixture.With(chargeVelocity: 6f));
        Assert.AreEqual(0L, runtime.Telemetry.Snapshot().ChargedRolls, "none of these draw a roll");

        Hit(foot, rider);
        runtime.Effects.Frame(1f, Everyone);
        Assert.AreEqual(1L, runtime.Telemetry.Snapshot().ChargedRolls);

        Hit(foot, rider);
        Assert.AreEqual(1L, runtime.Telemetry.Snapshot().ChargedRolls, "busy man is checked before drawing a roll");
        runtime.Effects.Frame(8f, Everyone);
        Hit(foot, rider);
        Assert.AreEqual(1L, runtime.Telemetry.Snapshot().ChargedRolls, "calm man is checked before drawing a roll");
    }

    [TestMethod]
    public void ScaleDamage_UnsteadiedAttacker_DealsLessMeleeDamageToAnyVictim_AndMissilesChargeKickUntouched()
    {
        var runtime = Arm();
        var rider = Man("lancer", 3);
        MountOf(rider, 4);
        var plain = Man("plain_unlisted", 7);
        var swordsman = Man("swordsman", 8);
        var victim = Man("plain_unlisted", 9);

        Hit(plain, rider);
        Hit(swordsman, rider);
        runtime.Effects.Frame(1f, Everyone);

        AttackInformation AttackOf(Agent attacker, bool victimIsMount = false)
        {
            var info = default(AttackInformation);
            info.AttackerAgent = attacker;
            info.AttackerAgentCharacter = attacker.Character;
            info.VictimAgent = victim;
            info.VictimAgentCharacter = victimIsMount ? null : victim.Character;
            info.IsVictimAgentMount = victimIsMount;
            return info;
        }

        var melee = CollisionDataFixture.With(isColliderAgent: true, collisionResult: CombatCollisionResult.StrikeAgent);
        var unlanded = CollisionDataFixture.With(isColliderAgent: true);
        var missile = CollisionDataFixture.With(isMissile: true);
        var kick = CollisionDataFixture.With(isAlternativeAttack: true);
        var charge = CollisionDataFixture.With(chargeVelocity: 6f);

        Assert.AreEqual(90f, TroopRoleHooks.ScaleDamage(AttackOf(plain), in melee, 100f), Delta, "plain attacker with no role traits loses 10 percent melee");
        Assert.AreEqual(90f, TroopRoleHooks.ScaleDamage(AttackOf(plain, victimIsMount: true), in melee, 100f), Delta, "any victim, mount included");
        Assert.AreEqual(99f, TroopRoleHooks.ScaleDamage(AttackOf(swordsman), in melee, 100f), Delta, "100 times 1.1 might times 0.9 unsteady");
        Assert.AreEqual(100f, TroopRoleHooks.ScaleDamage(AttackOf(plain), in missile, 100f), Delta, "missile untouched");
        Assert.AreEqual(100f, TroopRoleHooks.ScaleDamage(AttackOf(plain), in kick, 100f), Delta, "kick untouched");
        Assert.AreEqual(100f, TroopRoleHooks.ScaleDamage(AttackOf(plain), in charge, 100f), Delta, "charge untouched");
        Assert.AreEqual(90f, TroopRoleHooks.ScaleDamage(AttackOf(plain), in unlanded, 100f), Delta, "a call that lands no strike (#1735) scales as before");
        Assert.AreEqual(99f, TroopRoleHooks.ScaleDamage(AttackOf(swordsman), in unlanded, 100f), Delta, "also on the path of a troop with traits");
        Assert.AreEqual(3L, runtime.Telemetry.Snapshot().ChargedWeaker, "and is not counted as a weaker blow");
    }

    // ---- poisoned missiles, poisoned blades and spider bites ----

    private TroopRoleRuntime ArmPoison(TaomSettings? settings = null)
    {
        var config = OneTroop("venom_archer", TroopRoleWeight.Medium, TroopRoleFunction.Bowman);
        config.Functions[TroopRoleFunction.Bowman] = new TraitSet { Poison = new PoisonRow { DamagePerSecond = 2f, Seconds = 8f } };
        config.Troops["venom_blade"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Line] = new TraitSet { PoisonBlade = new PoisonRow { DamagePerSecond = 1.5f, Seconds = 8f } };
        config.Troops["brood_spider"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Beast);
        config.TraitOverrides["brood_spider"] = new TraitSet { PoisonBlade = new PoisonRow { DamagePerSecond = 1.5f, Seconds = 8f } };
        config.Troops["plain"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Support);
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(settings ?? new TaomSettings()), Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        runtime.GoLive();
        TroopRoleHooks.Runtime = runtime;
        return runtime;
    }

    [TestMethod]
    public void NoteScoreHit_MissilePoison_AppliesOnlyOnUnblockedWoundingNonSiegeMissileToLiveMan()
    {
        var runtime = ArmPoison();
        var archer = Man("venom_archer", 1);
        var plain = Man("plain", 2);
        var missile = CollisionDataFixture.With(isMissile: true);
        var shieldMissile = CollisionDataFixture.With(isMissile: true, attackBlockedWithShield: true);

        var victim = Man("plain", 10);
        Hit(victim, archer, missile, damage: 12f);
        Hit(Man("plain", 11), archer, missile, damage: 0.5f);
        runtime.Effects.Frame(1f, Everyone);
        Assert.AreEqual(2, runtime.Effects.Poisoned, "unblocked wounding missiles, even 0.5 HP, poison");
        Assert.AreEqual(2L, runtime.Telemetry.Snapshot().PoisonHits);
        Assert.AreEqual(0L, runtime.Telemetry.Snapshot().PoisonBlades);

        var rider = Man("plain", 12);
        var horse = MountOf(rider, 13);
        Hit(rider, archer, missile, damage: 12f);
        Hit(horse, archer, missile, damage: 12f);
        Hit(Man("plain", 14), archer, default, damage: 12f);
        Hit(Man("plain", 15), archer, missile, blocked: true, damage: 12f);
        Hit(Man("plain", 16), archer, shieldMissile, damage: 0f);
        Hit(Man("plain", 17), archer, missile, damage: 0f);
        Hit(Man("plain", 18), archer, missile, damage: -3f);
        Hit(Man("plain", 19), archer, missile, damage: float.NaN);
        Hit(Man("plain", 20), archer, missile, siege: true, damage: 12f);
        Hit(Man("plain", 21, health: 0f), archer, missile, damage: 12f);
        Hit(Man("plain", 22), plain, missile, damage: 12f);
        runtime.Effects.Frame(1.1f, Everyone);

        Assert.AreEqual(3, runtime.Effects.Poisoned, "only the mounted rider joined; mount, melee, blocked, shield, zero/negative/NaN, siege, dead and plain attacker do not");
        Assert.AreEqual(3L, runtime.Telemetry.Snapshot().PoisonHits);
    }

    [TestMethod]
    public void NoteScoreHit_PoisonDoesNothingWhenRoleEffectsAreOff()
    {
        var runtime = ArmPoison(new TaomSettings { EnableRoleEffects = false });

        Hit(Man("plain", 10), Man("venom_archer", 1), CollisionDataFixture.With(isMissile: true), damage: 12f);
        Hit(Man("plain", 11), Man("venom_blade", 2), damage: 12f, dealt: DamageTypes.Cut);
        TroopRoleHooks.NoteBite(Man("plain", 12), Man("brood_spider", 3));

        Assert.IsFalse(runtime.EffectsLive);
        Assert.IsFalse(runtime.Effects.HasWork);
        Assert.AreEqual(0L, runtime.Telemetry.Snapshot().PoisonHits);
        Assert.AreEqual(0L, runtime.Telemetry.Snapshot().PoisonBlades);
    }

    [TestMethod]
    public void NoteScoreHit_PoisonBlade_PoisonsOnCutAndPierce_RefusesBluntMountBlockedDeadSiegeAndSynthetic()
    {
        var runtime = ArmPoison();
        var attacker = Man("venom_blade", 1);
        var cutVictim = Man("plain", 10);
        var pierceVictim = Man("plain", 11);
        var bluntVictim = Man("plain", 12);
        var rider = Man("plain", 13);
        var horse = MountOf(rider, 14);

        Hit(cutVictim, attacker, damage: 10f, dealt: DamageTypes.Cut);
        Hit(pierceVictim, attacker, damage: 10f, dealt: DamageTypes.Pierce);
        Hit(bluntVictim, attacker, damage: 10f, dealt: DamageTypes.Blunt);
        Hit(horse, attacker, damage: 10f, dealt: DamageTypes.Cut);
        Hit(Man("plain", 15), attacker, blocked: true, damage: 10f, dealt: DamageTypes.Cut);
        Hit(Man("plain", 16), attacker, siege: true, damage: 10f, dealt: DamageTypes.Cut);
        Hit(Man("plain", 17), attacker, CollisionDataFixture.With(isAlternativeAttack: true), damage: 10f, dealt: DamageTypes.Cut);
        Hit(Man("plain", 18, health: 0f), attacker, damage: 10f, dealt: DamageTypes.Cut);
        Hit(Man("plain", 19), attacker, CollisionDataFixture.With(isMissile: true), damage: 10f, dealt: DamageTypes.Pierce);
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual(2, runtime.Effects.Poisoned, "only cut and pierce melee hits on men poisoned");
        Assert.AreEqual(2L, runtime.Telemetry.Snapshot().PoisonBlades);
        Assert.AreEqual(0L, runtime.Telemetry.Snapshot().PoisonHits);

        var held = new HeldEffect[HeldEffect.Kinds];
        Assert.AreEqual(1, runtime.Effects.Held(cutVictim, 10, null, -1, 1f, 1f, held));
        Assert.AreEqual(HeldEffectKind.Poison, held[0].Kind);
        Assert.AreEqual(1.5f, held[0].Strength, Delta);
        Assert.AreEqual(1, runtime.Effects.Held(pierceVictim, 11, null, -1, 1f, 1f, held));
        Assert.AreEqual(0, runtime.Effects.Held(bluntVictim, 12, null, -1, 1f, 1f, held));
    }

    [TestMethod]
    public void NoteBite_PoisonsFromRiderOrBroodSpider_AndRefusesMountDeadSelfFallbackAndPlainAttacker()
    {
        var runtime = ArmPoison();
        var riderBiter = Man("venom_blade", 1);
        var broodBiter = Man("brood_spider", 2);
        var plainBiter = Man("plain", 3);
        var victim1 = Man("plain", 10);
        var victim2 = Man("plain", 11);
        var dead = Man("plain", 12, health: 0f);
        var rider = Man("plain", 13);
        var horse = MountOf(rider, 14);
        var looseHorse = (Agent)FormatterServices.GetUninitializedObject(typeof(Agent));
        Set(looseHorse, "_health", 100f);
        Set(looseHorse, "<Index>k__BackingField", 15);

        TroopRoleHooks.NoteBite(victim1, riderBiter);
        TroopRoleHooks.NoteBite(victim2, broodBiter);
        TroopRoleHooks.NoteBite(victim1, victim1);
        TroopRoleHooks.NoteBite(dead, broodBiter);
        TroopRoleHooks.NoteBite(horse, broodBiter);
        TroopRoleHooks.NoteBite(looseHorse, broodBiter);
        TroopRoleHooks.NoteBite(Man("plain", 16), plainBiter);
        TroopRoleHooks.NoteBite(null, broodBiter);
        TroopRoleHooks.NoteBite(Man("plain", 17), null);
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual(2, runtime.Effects.Poisoned);
        Assert.AreEqual(2L, runtime.Telemetry.Snapshot().PoisonBlades);
        var held = new HeldEffect[HeldEffect.Kinds];
        Assert.AreEqual(1, runtime.Effects.Held(victim1, 10, null, -1, 1f, 1f, held));
        Assert.AreEqual(1.5f, held[0].Strength, Delta);
        Assert.AreEqual(1, runtime.Effects.Held(victim2, 11, null, -1, 1f, 1f, held));
        Assert.AreEqual(1.5f, held[0].Strength, Delta);
    }

    [TestMethod]
    public void LedSoldier_KeepsOwnPoisonAndPoisonBlade_BesideTheCareersShare()
    {
        var runtime = ArmPoison();
        var share = new TroopTraits { Demoralize = new StackTrait(0.5f, 2f, 6f), Suppress = new StackTrait(0.3f, 0.9f, 6f) };
        runtime.CareerShareOf = _ => share;
        var archer = Man("venom_archer", 1);
        var blade = Man("venom_blade", 2);
        runtime.Warm(archer);
        runtime.Warm(blade);

        var v1 = Man("plain", 10);
        var v2 = Man("plain", 11);
        Hit(v1, archer, CollisionDataFixture.With(isMissile: true), damage: 10f);
        Hit(v2, blade, damage: 10f, dealt: DamageTypes.Cut);
        runtime.Effects.Frame(1f, Everyone);

        Assert.AreEqual(2, runtime.Effects.Poisoned, "both led men kept their own poison");
        Assert.AreEqual(2, runtime.Effects.Shaken, "and both still posted the career share");
        Assert.AreEqual(1L, runtime.Telemetry.Snapshot().PoisonHits);
        Assert.AreEqual(1L, runtime.Telemetry.Snapshot().PoisonBlades);
    }

    [TestMethod]
    public void NoteScoreHit_SyntheticBlow_DeclinesPoison()
    {
        var runtime = ArmPoison();
        using (CustomAttacksUtils.EnterSyntheticBlow())
        {
            Assert.IsTrue(CustomAttacksUtils.IsRegisteringSyntheticBlow);
            Hit(Man("plain", 10), Man("venom_blade", 1), damage: 10f, dealt: DamageTypes.Cut);
            Hit(Man("plain", 11), Man("venom_archer", 2), CollisionDataFixture.With(isMissile: true), damage: 10f);
        }
        Assert.IsFalse(runtime.Effects.HasWork, "a blow TAOM wrote leaves nothing");
        Hit(Man("plain", 12), Man("venom_blade", 1), damage: 10f, dealt: DamageTypes.Cut);
        Assert.IsTrue(runtime.Effects.HasWork, "the same blow of the engine poisons");
    }

    private sealed class RageWorld : IRecklessWorld<Agent>
    {
        public bool KeepOrders => false;

        public bool CanAffect(Agent agent) => true;

        public bool IsLiveOccupant(Agent agent) => true;

        public bool AreEnemies(Agent killer, Agent victim) => true;

        public float MoraleOf(Agent agent) => 100f;

        public void AddMorale(Agent agent, float amount)
        {
        }

        public bool CanBeInGroup(Agent agent) => false;

        public void SetCanBeInGroup(Agent agent, bool value)
        {
        }

        public void UpdateStats(Agent agent)
        {
        }

        public bool IsOnPlayerTeam(Agent agent) => false;

        public void Announce(Agent agent)
        {
        }
    }

    [TestMethod]
    public void RecklessDamage_RaisesTheMeleeBlowOfTheRagingBeastAlone_AndCountsIt()
    {
        var runtime = Arm();
        var troll = Man("troll", 3);
        var other = Man("troll", 4);
        var victim = Man("swordsman", 5);
        var trait = runtime.ProfileOf(troll.Character).Traits.Reckless;
        Assert.IsNotNull(trait);
        for (var i = 0; i < 400 && runtime.Reckless.DamagePercentOf(3, troll) == 0f; i++) // the roll is the store's own, at one half a kill
        {
            runtime.Reckless.PostKill(troll, 3, victim, trait);
            runtime.Reckless.Frame(1f, new RageWorld());
        }

        AttackInformation Attack(Agent attacker)
        {
            var info = default(AttackInformation);
            info.AttackerAgent = attacker;
            info.AttackerAgentCharacter = attacker.Character;
            info.VictimAgent = victim;
            info.VictimAgentCharacter = victim.Character;
            return info;
        }

        var melee = CollisionDataFixture.With(isColliderAgent: true, collisionResult: CombatCollisionResult.StrikeAgent);
        var missile = CollisionDataFixture.With(isColliderAgent: true, isMissile: true, collisionResult: CombatCollisionResult.StrikeAgent);
        var noBlow = CollisionDataFixture.With(isColliderAgent: true);

        runtime.EffectsLive = false;
        Assert.AreEqual(100f, TroopRoleHooks.RecklessDamage(Attack(troll), in melee, 100f), Delta, "effects off: the raging troll's strike is not raised");
        Assert.AreEqual(0L, runtime.Telemetry.Snapshot().RecklessBlows, "effects off: not counted");
        runtime.EffectsLive = true;
        Assert.AreEqual(105f, TroopRoleHooks.RecklessDamage(Attack(troll), in melee, 100f), Delta);
        Assert.AreEqual(1L, runtime.Telemetry.Snapshot().RecklessBlows);
        Assert.AreEqual(100f, TroopRoleHooks.RecklessDamage(Attack(troll), in noBlow, 100f), Delta, "a crush-through call that lands no blow");
        Assert.AreEqual(1L, runtime.Telemetry.Snapshot().RecklessBlows, "a call that lands no blow is not counted");
        Assert.AreEqual(100f, TroopRoleHooks.RecklessDamage(Attack(other), in melee, 100f), Delta, "a calm troll");
        Assert.AreEqual(100f, TroopRoleHooks.RecklessDamage(Attack(troll), in missile, 100f), Delta, "a missile");
        Assert.AreEqual(0f, TroopRoleHooks.RecklessDamage(Attack(troll), in melee, 0f), Delta);
        Assert.AreEqual(1L, runtime.Telemetry.Snapshot().RecklessBlows);

        var blocked = CollisionDataFixture.With(isColliderAgent: true, attackBlockedWithShield: true, collisionResult: CombatCollisionResult.Blocked);
        var world = CollisionDataFixture.With(collisionResult: CombatCollisionResult.HitWorld);
        var fall = CollisionDataFixture.With(fallSpeed: 5f);
        for (var i = 0; i < 2; i++)
            TroopRoleHooks.RecklessDamage(Attack(troll), in blocked, 100f);
        for (var i = 0; i < 3; i++)
            TroopRoleHooks.RecklessDamage(Attack(troll), in world, 100f);
        TroopRoleHooks.RecklessDamage(Attack(troll), in fall, 100f);
        TroopRoleHooks.RecklessDamage(Attack(other), in noBlow, 100f);
        var s = runtime.Telemetry.Snapshot();
        Assert.AreEqual((1L, 2L, 3L), (s.RageUnlanded, s.RageBlocked, s.RageOther), "the raging troll's calls with no landed strike, each reason its own count; no missile, no fall, no calm troll");
    }

    [TestMethod]
    public void RecklessDamage_ACallWithNoLandedStrike_AllocatesNothing()
    {
        Assert.IsTrue(AllocationCounter.Available, "without the counter this test proves nothing");
        var runtime = Arm();
        var troll = Man("troll", 3);
        var victim = Man("swordsman", 5);
        var trait = runtime.ProfileOf(troll.Character).Traits.Reckless;
        for (var i = 0; i < 400 && runtime.Reckless.DamagePercentOf(3, troll) == 0f; i++)
        {
            runtime.Reckless.PostKill(troll, 3, victim, trait);
            runtime.Reckless.Frame(1f, new RageWorld());
        }
        Assert.IsTrue(runtime.Reckless.DamagePercentOf(3, troll) > 0f, "the troll rages");
        var attack = default(AttackInformation);
        attack.AttackerAgent = troll;
        attack.AttackerAgentCharacter = troll.Character;
        attack.VictimAgent = victim;
        attack.VictimAgentCharacter = victim.Character;
        var blocked = CollisionDataFixture.With(isColliderAgent: true, attackBlockedWithShield: true, collisionResult: CombatCollisionResult.Blocked);
        TroopRoleHooks.RecklessDamage(in attack, in blocked, 100f);

        const int batch = 200;
        var allocated = long.MaxValue;
        for (var run = 0; run < 5 && allocated != 0; run++)
        {
            var before = AllocationCounter.ReadOrZero();
            for (var i = 0; i < batch; i++)
            {
                TroopRoleHooks.RecklessDamage(in attack, in blocked, 100f);
            }
            allocated = System.Math.Min(allocated, AllocationCounter.ReadOrZero() - before);
        }

        Assert.AreEqual(0, allocated, "bytes for 200 blocked calls of a raging troll");
        Assert.IsTrue(runtime.Telemetry.Snapshot().RageBlocked > batch, "each call was counted");
    }

    [DataTestMethod]
    [DataRow(CombatCollisionResult.None, false, RageMiss.Unlanded)]
    [DataRow(CombatCollisionResult.Blocked, false, RageMiss.Other)]
    [DataRow(CombatCollisionResult.Parried, false, RageMiss.Other)]
    [DataRow(CombatCollisionResult.StrikeAgent, true, RageMiss.Blocked)]
    [DataRow(CombatCollisionResult.ChamberBlocked, false, RageMiss.Other)]
    [DataRow(CombatCollisionResult.HitWorld, false, RageMiss.Other)]
    [DataRow(CombatCollisionResult.StrikeAgent, false, RageMiss.Other)]
    public void RageMissOf_TheCollision_NamesWhy(CombatCollisionResult result, bool blockedWithShield, RageMiss expected) =>
        Assert.AreEqual(expected, TroopRoleHooks.RageMissOf(result, blockedWithShield));
}
