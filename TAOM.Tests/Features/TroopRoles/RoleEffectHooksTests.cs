using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features;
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
    private float _resistance;
    private float _raceFactor;
    private int _resistanceAsked;

    [TestInitialize]
    public void Remember()
    {
        _previous = TroopRoleHooks.Runtime;
        _roll = 0f;
        _resistance = 0.5f;
        _raceFactor = 1f;
        _resistanceAsked = 0;
    }

    [TestCleanup]
    public void Restore() => TroopRoleHooks.Runtime = _previous;

    private sealed class World : IRoleEffectWorld<Agent>
    {
        public bool CanAffect(Agent agent) => true;

        public bool AreEnemies(Agent attacker, Agent victim) => true;

        public float HealthOf(Agent agent) => agent.Health;

        public void SetHealth(Agent agent, float health) => agent.Health = health;

        public float MoraleOf(Agent agent) => 50f;

        public float MoraleLossOf(Agent agent, float fear) => fear;

        public void LowerMorale(Agent agent, float by)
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

    private TroopRoleRuntime Arm(TaomSettings? settings = null)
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
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(settings ?? new TaomSettings()), Substitute.For<IModLogger>(),
            new TroopRoleTelemetry())
        {
            RollOf = () => _roll,
            KnockDownResistanceOf = (_, _) =>
            {
                _resistanceAsked++;
                return _resistance;
            },
            RaceKnockDownFactorOf = race => race == HumanRaceId ? _raceFactor : float.NaN,
        };
        runtime.GoLive();
        TroopRoleHooks.Runtime = runtime;
        return runtime;
    }

    private static void Hit(Agent victim, Agent attacker, AttackCollisionData collision = default, bool blocked = false, bool siege = false, float damage = 20f) =>
        TroopRoleHooks.NoteScoreHit(victim, attacker, blocked, siege, in collision, damage);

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
    public void TheRunner_LessensAFearByTheMansOwnFactors_BeforeTheMoraleHeHasLimitsIt()
    {
        var runtime = Arm();
        runtime.MoraleLossOf = (_, fear) => Math.Min(fear, 25f);
        IRoleEffectWorld<Agent> world = new RoleEffectRunner(runtime);

        Assert.AreEqual(20f, world.MoraleLossOf(Man("steady", 7), 40f), Delta, "half of 40: the limit of 25 morale is not halved with it");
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
}
