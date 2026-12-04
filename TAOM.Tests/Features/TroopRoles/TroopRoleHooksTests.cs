using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TAOM.Tests.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The damage hooks read the engine's blow and answer through the profile cache. These build engine structs and
// characters, so they are tagged RequiresGame (tests.md "Test categories"). What they cannot build is an Agent or a
// weapon item: the knockdown hook's attacker, the weapon class and the shield in hand are read where the engine
// supplies them, and the arithmetic behind each is TroopRoleServiceTests.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class TroopRoleHooksTests
{
    private const float Delta = 0.0001f;

    private TroopRoleRuntime? _previous;

    [TestInitialize]
    public void Remember() => _previous = TroopRoleHooks.Runtime;

    [TestCleanup]
    public void Restore() => TroopRoleHooks.Runtime = _previous;

    private static BasicCharacterObject Troop(string id, int race = HumanRaceId) =>
        new BasicCharacterObject { StringId = id, Race = race, Culture = new BasicCultureObject { StringId = "c" } };

    private static TroopRoleRuntime NewRuntime(TroopRolesConfig config, bool live)
    {
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(), Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        runtime.Live = live;
        return runtime;
    }

    /// <summary>One shock troop "charger" (melee damage up to 40 percent, knockdown chance one) and one "wall" with a ward row of one (built to the cap, <see cref="TraitValidator.MissileWardMax"/>) and the weakness.</summary>
    private static TroopRolesConfig Config()
    {
        var config = OneTroop("charger", TroopRoleWeight.Medium, TroopRoleFunction.Shock);
        config.Troops["wall"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Troops["piercer"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Crossbowman);
        config.Functions[TroopRoleFunction.Shock] = Charge(40, 1f);
        config.Functions[TroopRoleFunction.Line] = new TraitSet
        {
            MissileWard = new ChanceRow { Chance = 1f },
            WeakTo = new System.Collections.Generic.List<WeakToRow> { ThrustWeakness(50, "OneHandedPolearm") },
            BonusVs = new BonusVsRow { MountedPercent = 30 },
        };
        config.Functions[TroopRoleFunction.Crossbowman] = new TraitSet { ArmorPiercing = new ShareRow { Share = 0.25f } };
        return config;
    }

    private static AttackInformation ChargerAttack(float speed = 6f)
    {
        var attack = default(AttackInformation);
        attack.AttackerAgentCharacter = Troop("charger");
        attack.AttackerAgentMovementVelocity = new Vec2(0f, speed);
        attack.VictimAgentCharacter = Troop("wall");
        return attack;
    }

    [TestMethod]
    public void Hooks_RuntimeNullOrNotLive_ReturnInputUnchanged()
    {
        var attack = ChargerAttack();
        var collision = CollisionDataFixture.With(isColliderAgent: true);
        var blow = default(Blow);
        foreach (var runtime in new[] { null, NewRuntime(Config(), live: false) })
        {
            TroopRoleHooks.Runtime = runtime;

            Assert.AreEqual(100f, TroopRoleHooks.ScaleDamage(in attack, in collision, 100f));
            Assert.IsNull(TroopRoleHooks.ChargeKnockdown(null, null, in collision, in blow));
            Assert.IsFalse(TroopRoleHooks.WardsMissile(in attack, in collision));
            Assert.AreEqual(80f, TroopRoleHooks.PierceArmor(Troop("piercer"), 80f));
        }
    }

    [TestMethod]
    public void ScaleDamage_Live_ReadsTheAttackersSpeedAndCharacter()
    {
        TroopRoleHooks.Runtime = NewRuntime(Config(), live: true);
        var attack = ChargerAttack(speed: 6f);
        var collision = CollisionDataFixture.With(isColliderAgent: true);

        Assert.AreEqual(140f, TroopRoleHooks.ScaleDamage(in attack, in collision, 100f), Delta);
    }

    [TestMethod]
    public void ScaleDamage_MountedAttacker_ReadsHisSpeedOffTheMountsDirection()
    {
        TroopRoleHooks.Runtime = NewRuntime(Config(), live: true);
        var attack = ChargerAttack();
        attack.DoesAttackerHaveMountAgent = true;
        attack.AttackerAgentMovementVelocity = new Vec2(4f, 6f);
        var collision = CollisionDataFixture.With(isColliderAgent: true);

        Assert.AreEqual(140f, TroopRoleHooks.ScaleDamage(in attack, in collision, 100f), Delta, "the engine's own reading: the forward speed alone");
    }

    [TestMethod]
    public void ScaleDamage_AttackerIsAMount_ReadsTheRidersCharacter()
    {
        TroopRoleHooks.Runtime = NewRuntime(Config(), live: true);
        var attack = ChargerAttack();
        attack.AttackerAgentCharacter = null;
        attack.AttackerRiderAgentCharacter = Troop("charger");
        attack.IsAttackerAgentMount = true;
        var collision = CollisionDataFixture.With(isColliderAgent: true);

        Assert.AreEqual(140f, TroopRoleHooks.ScaleDamage(in attack, in collision, 100f), Delta);
    }

    [TestMethod]
    public void ScaleDamage_VictimIsAMount_GetsTheMountedBonus()
    {
        TroopRoleHooks.Runtime = NewRuntime(Config(), live: true);
        var attack = default(AttackInformation);
        attack.AttackerAgentCharacter = Troop("wall");
        attack.VictimAgentCharacter = null;
        attack.IsVictimAgentMount = true;
        var collision = CollisionDataFixture.With(isColliderAgent: true);

        Assert.AreEqual(130f, TroopRoleHooks.ScaleDamage(in attack, in collision, 100f), Delta, "the mounted bonus applies to a mount");
    }

    [TestMethod]
    public void ScaleDamage_BlockedFallingChargingOrNoVictimAgent_Unchanged()
    {
        TroopRoleHooks.Runtime = NewRuntime(Config(), live: true);
        var attack = ChargerAttack();
        var noVictim = ChargerAttack();
        noVictim.IsVictimAgentNull = true;

        var blocked = CollisionDataFixture.With(isColliderAgent: true, attackBlockedWithShield: true);
        var falling = CollisionDataFixture.With(isColliderAgent: true, fallSpeed: 5f);
        var horseCharge = CollisionDataFixture.With(isColliderAgent: true, chargeVelocity: 5f);
        var plain = CollisionDataFixture.With(isColliderAgent: true);

        Assert.AreEqual(100f, TroopRoleHooks.ScaleDamage(in attack, in blocked, 100f), "a shield took it");
        Assert.AreEqual(100f, TroopRoleHooks.ScaleDamage(in attack, in falling, 100f), "a fall");
        Assert.AreEqual(100f, TroopRoleHooks.ScaleDamage(in attack, in horseCharge, 100f), "a horse charge");
        Assert.AreEqual(100f, TroopRoleHooks.ScaleDamage(in noVictim, in plain, 100f), "a gate or a siege engine");
    }

    [TestMethod]
    public void ScaleDamage_Missile_GetsNoChargeBonus()
    {
        TroopRoleHooks.Runtime = NewRuntime(Config(), live: true);
        var attack = ChargerAttack();
        var collision = CollisionDataFixture.With(isColliderAgent: true, isMissile: true);

        Assert.AreEqual(100f, TroopRoleHooks.ScaleDamage(in attack, in collision, 100f));
    }

    [TestMethod]
    public void ScaleDamage_TroopsWithNoTraits_Unchanged()
    {
        TroopRoleHooks.Runtime = NewRuntime(Config(), live: true);
        var attack = default(AttackInformation);
        attack.AttackerAgentCharacter = Troop("unlisted");
        attack.VictimAgentCharacter = Troop("unlisted");
        var collision = CollisionDataFixture.With(isColliderAgent: true);

        Assert.AreEqual(100f, TroopRoleHooks.ScaleDamage(in attack, in collision, 100f));
    }

    [TestMethod]
    public void WardsMissile_NoShieldInHand_False_EvenAtTheCap()
    {
        TroopRoleHooks.Runtime = NewRuntime(Config(), live: true);
        var attack = default(AttackInformation);
        attack.VictimAgentCharacter = Troop("wall");
        var collision = CollisionDataFixture.With(isColliderAgent: true, isMissile: true);

        for (var i = 0; i < 32; i++)
        {
            Assert.IsFalse(TroopRoleHooks.WardsMissile(in attack, in collision), "call " + i);
        }
    }

    [TestMethod]
    public void WardsMissile_VictimIsAMountOrNotAMissile_False()
    {
        TroopRoleHooks.Runtime = NewRuntime(Config(), live: true);
        var mount = default(AttackInformation);
        mount.VictimAgentCharacter = Troop("wall");
        mount.IsVictimAgentMount = true;
        var foot = default(AttackInformation);
        foot.VictimAgentCharacter = Troop("wall");
        var missile = CollisionDataFixture.With(isColliderAgent: true, isMissile: true);
        var melee = CollisionDataFixture.With(isColliderAgent: true);

        Assert.IsFalse(TroopRoleHooks.WardsMissile(in mount, in missile));
        Assert.IsFalse(TroopRoleHooks.WardsMissile(in foot, in melee));
    }

    [TestMethod]
    public void ChargeKnockdown_AsksTheChanceBeforeTheSpeedAndTheRoll()
    {
        var source = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleHooks.cs", stripComments: true);
        var start = source.IndexOf("public static bool? ChargeKnockdown", System.StringComparison.Ordinal);
        var body = source.Substring(start);

        var gate = body.IndexOf("if (!runtime.Service.CanKnockDown(traits))", System.StringComparison.Ordinal);
        Assert.IsTrue(gate > 0, "the hook returns before the native speed read when the charge has no chance");
        Assert.IsTrue(gate < body.IndexOf("SpeedOf(soldier!)", System.StringComparison.Ordinal));
        Assert.IsTrue(gate < body.IndexOf("MBRandom.RandomFloat", System.StringComparison.Ordinal));
    }

    [TestMethod]
    public void ChargeKnockdown_NoAttackerAgent_NoOpinion()
    {
        TroopRoleHooks.Runtime = NewRuntime(Config(), live: true);
        var collision = CollisionDataFixture.With(isColliderAgent: true);
        var blow = default(Blow);

        Assert.IsNull(TroopRoleHooks.ChargeKnockdown(null, null, in collision, in blow));
    }

    [TestMethod]
    public void PierceArmor_Live_ReducesByTheAttackersShare()
    {
        TroopRoleHooks.Runtime = NewRuntime(Config(), live: true);

        Assert.AreEqual(75f, TroopRoleHooks.PierceArmor(Troop("piercer"), 100f), Delta);
        Assert.AreEqual(100f, TroopRoleHooks.PierceArmor(Troop("unlisted"), 100f));
        Assert.AreEqual(100f, TroopRoleHooks.PierceArmor(null, 100f), "a mount has no character");
    }

    [TestMethod]
    public void ScaleDamage_Live_CountsTheCall_TheChangedBlow_AndTheRuleThatChangedIt()
    {
        var runtime = NewRuntime(Config(), live: true);
        TroopRoleHooks.Runtime = runtime;
        var attack = ChargerAttack(speed: 6f);
        var collision = CollisionDataFixture.With(isColliderAgent: true, collisionResult: CombatCollisionResult.StrikeAgent);

        TroopRoleHooks.ScaleDamage(in attack, in collision, 100f);

        var s = runtime.Telemetry.Snapshot();
        Assert.AreEqual(1, s.Calls);
        Assert.AreEqual(1, s.Scaled);
        Assert.AreEqual(1, s.Charge);
        Assert.AreEqual(0, s.Bonus);
        Assert.AreEqual(0, s.Weak);
    }

    [TestMethod]
    public void ScaleDamage_AMeleeCallThatLandsNoStrike_ScalesAsBefore_ButCountsOnlyTheCall()
    {
        // #1735: a crush-through contact that touches no agent asks the model (v1.5.7 Mission.cs:5387) and makes no blow (5422); in the troll battles
        // of 2026-12-04 every such call carried CombatCollisionResult.None, the fixture's default.
        var runtime = NewRuntime(Config(), live: true);
        TroopRoleHooks.Runtime = runtime;
        var attack = ChargerAttack(speed: 6f);
        var unlanded = CollisionDataFixture.With(isColliderAgent: true);

        Assert.AreEqual(140f, TroopRoleHooks.ScaleDamage(in attack, in unlanded, 100f), Delta, "the arithmetic is unchanged; the engine throws the result away");

        var s = runtime.Telemetry.Snapshot();
        Assert.AreEqual((1L, 0L, 0L), (s.Calls, s.Scaled, s.Charge));
    }

    [TestMethod]
    public void ScaleDamage_BlockedBlow_CountsTheCallAndNothingElse()
    {
        var runtime = NewRuntime(Config(), live: true);
        TroopRoleHooks.Runtime = runtime;
        var attack = ChargerAttack();
        var blocked = CollisionDataFixture.With(isColliderAgent: true, attackBlockedWithShield: true, collisionResult: CombatCollisionResult.StrikeAgent);

        TroopRoleHooks.ScaleDamage(in attack, in blocked, 100f);

        var s = runtime.Telemetry.Snapshot();
        Assert.AreEqual(1, s.Calls);
        Assert.AreEqual(0, s.Scaled);
    }

    [TestMethod]
    public void ScaleDamage_TroopsWithNoTraits_CountsTheCall_NotAScaledBlow()
    {
        var runtime = NewRuntime(Config(), live: true);
        TroopRoleHooks.Runtime = runtime;
        var attack = default(AttackInformation);
        attack.AttackerAgentCharacter = Troop("unlisted");
        attack.VictimAgentCharacter = Troop("unlisted");
        var collision = CollisionDataFixture.With(isColliderAgent: true);

        TroopRoleHooks.ScaleDamage(in attack, in collision, 100f);

        var s = runtime.Telemetry.Snapshot();
        Assert.AreEqual(1, s.Calls);
        Assert.AreEqual(0, s.Scaled);
    }

    [TestMethod]
    public void ScaleDamage_NotLive_CountsNothing()
    {
        var runtime = NewRuntime(Config(), live: false);
        TroopRoleHooks.Runtime = runtime;
        var attack = ChargerAttack();
        var collision = CollisionDataFixture.With(isColliderAgent: true);

        TroopRoleHooks.ScaleDamage(in attack, in collision, 100f);

        Assert.AreEqual(0, runtime.Telemetry.Snapshot().Calls);
    }

    [TestMethod]
    public void PierceArmor_Live_CountsAPiercedBlow_NotAnUnchangedOne()
    {
        var runtime = NewRuntime(Config(), live: true);
        TroopRoleHooks.Runtime = runtime;

        TroopRoleHooks.PierceArmor(Troop("piercer"), 100f);
        TroopRoleHooks.PierceArmor(Troop("unlisted"), 100f);
        TroopRoleHooks.PierceArmor(null, 100f);

        Assert.AreEqual(1, runtime.Telemetry.Snapshot().Pierced);
    }

    [TestMethod]
    public void PierceArmor_NotLive_CountsNothing()
    {
        var runtime = NewRuntime(Config(), live: false);
        TroopRoleHooks.Runtime = runtime;

        TroopRoleHooks.PierceArmor(Troop("piercer"), 100f);

        Assert.AreEqual(0, runtime.Telemetry.Snapshot().Pierced);
    }

    private static TroopRolesConfig StaminaConfig()
    {
        var config = OneTroop("runner", TroopRoleWeight.Light, TroopRoleFunction.Skirmisher);
        config.Troops["plain"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Skirmisher] = new TraitSet { Stamina = new StaminaRow { Pool = 1.1f, Regen = 0.9f } };
        config.Functions[TroopRoleFunction.Line] = Ward(0.1f);
        return config;
    }

    [TestMethod]
    public void StaminaOf_LiveTroopWithTheTrait_ReturnsItsPoolAndRegen()
    {
        TroopRoleHooks.Runtime = NewRuntime(StaminaConfig(), live: true);

        var role = TroopRoleHooks.StaminaOf(Troop("runner"));

        Assert.IsNotNull(role);
        Assert.AreEqual(1.1f, role!.Value.pool, Delta);
        Assert.AreEqual(0.9f, role.Value.regen, Delta);
    }

    [TestMethod]
    public void StaminaOf_NoTraitNoRowNoCharacterNotLiveNoRuntime_IsNull()
    {
        TroopRoleHooks.Runtime = NewRuntime(StaminaConfig(), live: true);
        Assert.IsNull(TroopRoleHooks.StaminaOf(Troop("plain")), "a role with no stamina trait");
        Assert.IsNull(TroopRoleHooks.StaminaOf(Troop("unlisted")), "a troop with no row");
        Assert.IsNull(TroopRoleHooks.StaminaOf(null), "a mount has no character");

        TroopRoleHooks.Runtime = NewRuntime(StaminaConfig(), live: false);
        Assert.IsNull(TroopRoleHooks.StaminaOf(Troop("runner")), "the gate is not open");

        TroopRoleHooks.Runtime = null;
        Assert.IsNull(TroopRoleHooks.StaminaOf(Troop("runner")), "no runtime");
    }
}
