using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TAOM.Tests.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The war machine's two traits in the damage hook (#1670 slice 3): a chariot horse's charge takes its crew's ram, and a missile at a chariot horse takes
// the crew's mount weakness. These build engine structs and characters, so they are tagged RequiresGame (tests.md "Test categories"). The ids are invented.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class MachineryHooksTests
{
    private const float Delta = 0.0001f;

    private TroopRoleRuntime? _previous;

    [TestInitialize]
    public void Remember()
    {
        _previous = TroopRoleHooks.Runtime;
        _mountItem = ChariotItem;
    }

    [TestCleanup]
    public void Restore() => TroopRoleHooks.Runtime = _previous;

    private static BasicCharacterObject Troop(string id) =>
        new BasicCharacterObject { StringId = id, Race = HumanRaceId, Culture = new BasicCultureObject { StringId = "c" } };

    /// <summary>A charioteer (ram 100, mount weakness 200, and a charge for his weapon), a lancer with a charge and no ram, and an archer with missile might.</summary>
    private static TroopRoleRuntime Arm()
    {
        var config = OneTroop("charioteer", TroopRoleWeight.Medium, TroopRoleFunction.Machinery);
        config.Troops["lancer"] = new TroopRoleRow(TroopRoleWeight.Heavy, TroopRoleFunction.ShockCavalry);
        config.Troops["archer"] = new TroopRoleRow(TroopRoleWeight.Light, TroopRoleFunction.Bowman);
        var machinery = Charge(30f, 0f, minSpeed: 5f, fullSpeed: 10f);
        machinery.RamCharge = new RamChargeRow { DamagePercent = 100f };
        machinery.MountWeakness = new MountWeaknessRow { MissilePercent = 200f };
        config.Functions[TroopRoleFunction.Machinery] = machinery;
        config.Functions[TroopRoleFunction.ShockCavalry] = Charge(30f, 0f, minSpeed: 5f, fullSpeed: 10f);
        config.Functions[TroopRoleFunction.Bowman] = new TraitSet { Might = new MightRow { MissilePercent = 10f } };
        config.WarMachineMounts.Add(ChariotItem);
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(), Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        runtime.MountItemOf = _ => _mountItem;
        runtime.Live = true;
        TroopRoleHooks.Runtime = runtime;
        return runtime;
    }

    private const string ChariotItem = "test_chariot";

    /// <summary>The item the mount of the blow stands on: a chariot unless a test puts the crewman on a plain horse. No test builds an agent, so the runtime's seam answers.</summary>
    private static string? _mountItem = ChariotItem;

    /// <summary>A mount's horse charge into a man on foot, the mount's rider the given troop.</summary>
    private static AttackInformation HorseCharge(string? rider)
    {
        var attack = default(AttackInformation);
        attack.IsAttackerAgentMount = true;
        attack.AttackerRiderAgentCharacter = rider == null ? null : Troop(rider);
        attack.VictimAgentCharacter = Troop("footman");
        return attack;
    }

    /// <summary>A blow at a mount whose rider is the given troop, from a man of the given troop.</summary>
    private static AttackInformation AtTheMount(string? rider, string attacker = "footman")
    {
        var attack = default(AttackInformation);
        attack.AttackerAgentCharacter = Troop(attacker);
        attack.IsVictimAgentMount = true;
        attack.VictimRiderAgentCharacter = rider == null ? null : Troop(rider);
        return attack;
    }

    private static float Scale(in AttackInformation attack, in AttackCollisionData collision) => TroopRoleHooks.ScaleDamage(in attack, in collision, 100f);

    // ---- the ram ----

    [TestMethod]
    public void ScaleDamage_TheHorseChargeOfAChariot_TakesItsCrewsRam_AndCountsARamAndACall_NeverACharge()
    {
        var runtime = Arm();
        var attack = HorseCharge("charioteer");
        var collision = CollisionDataFixture.With(chargeVelocity: 6f, isColliderAgent: true);

        Assert.AreEqual(200f, Scale(in attack, in collision), Delta);
        var counts = runtime.Telemetry.Snapshot();
        Assert.AreEqual(1, counts.Calls);
        Assert.AreEqual(1, counts.Ram);
        Assert.AreEqual(1, counts.Scaled);
        Assert.AreEqual(0, counts.Charge, "the ram is not the weapon charge: charge= counts the weapon's alone");
    }

    [TestMethod]
    public void ScaleDamage_AShieldBlockedHorseCharge_IsUnchanged()
    {
        var runtime = Arm();
        var attack = HorseCharge("charioteer");
        var collision = CollisionDataFixture.With(chargeVelocity: 6f, isColliderAgent: true, attackBlockedWithShield: true);

        Assert.AreEqual(100f, Scale(in attack, in collision), Delta);
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().Ram);
    }

    [TestMethod]
    public void ScaleDamage_AHorseChargeWithNoVictimAgent_IsUnchanged()
    {
        var runtime = Arm();
        var attack = HorseCharge("charioteer");
        attack.IsVictimAgentNull = true;
        attack.VictimAgentCharacter = null;
        var collision = CollisionDataFixture.With(chargeVelocity: 6f, isColliderAgent: true);

        Assert.AreEqual(100f, Scale(in attack, in collision), Delta);
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().Ram);
    }

    [TestMethod]
    public void ScaleDamage_AHorseChargeWhoseAttackerIsNoMount_IsUnchanged()
    {
        var runtime = Arm();
        var attack = HorseCharge("charioteer");
        attack.IsAttackerAgentMount = false;
        var collision = CollisionDataFixture.With(chargeVelocity: 6f, isColliderAgent: true);

        Assert.AreEqual(100f, Scale(in attack, in collision), Delta, "the rider field holds a ram, so only the mount guard keeps the damage");
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().Ram);
    }

    [TestMethod]
    public void ScaleDamage_TheHorseChargeOfARiderWithNoRam_IsUnchanged_WhateverHisCharge()
    {
        var runtime = Arm();
        var lancer = HorseCharge("lancer");
        var riderless = HorseCharge(null);
        var collision = CollisionDataFixture.With(chargeVelocity: 6f, isColliderAgent: true);

        Assert.AreEqual(100f, Scale(in lancer, in collision), Delta, "a shock cavalryman's charge is for his weapon, never his horse's body");
        Assert.AreEqual(100f, Scale(in riderless, in collision), Delta, "a riderless horse");
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().Ram);
        Assert.AreEqual(2, runtime.Telemetry.Snapshot().Calls);
    }

    [TestMethod]
    public void ScaleDamage_TheHorseChargeOfACrewmanOnAPlainHorse_TakesNoRam()
    {
        var runtime = Arm();
        _mountItem = "plain_horse";
        var attack = HorseCharge("charioteer");
        var collision = CollisionDataFixture.With(chargeVelocity: 6f, isColliderAgent: true);

        Assert.AreEqual(100f, Scale(in attack, in collision), Delta, "the ram is the chariot's: a crewman whose chariot fell and who took a free horse has none");
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().Scaled);
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().Ram, "ram= counts the blows of a war machine's horse only");
    }

    [TestMethod]
    public void ScaleDamage_TheHorseChargeOfAMountWithNoItem_TakesNoRam()
    {
        Arm();
        _mountItem = null;
        var attack = HorseCharge("charioteer");
        var collision = CollisionDataFixture.With(chargeVelocity: 6f, isColliderAgent: true);

        Assert.AreEqual(100f, Scale(in attack, in collision), Delta);
    }

    [TestMethod]
    public void ScaleDamage_AChariotCrewmansWeaponBlow_TakesHisWeaponCharge_NotTheRam()
    {
        Arm();
        var attack = default(AttackInformation);
        attack.AttackerAgentCharacter = Troop("charioteer");
        attack.DoesAttackerHaveMountAgent = true;
        attack.AttackerAgentMovementVelocity = new TaleWorlds.Library.Vec2(0f, 10f);
        attack.VictimAgentCharacter = Troop("footman");
        var collision = CollisionDataFixture.With(isColliderAgent: true);

        Assert.AreEqual(130f, Scale(in attack, in collision), Delta, "the machinery row's charge of 30 at full speed");
    }

    // ---- the mount weakness ----

    [TestMethod]
    public void ScaleDamage_AMissileAtAChariotHorse_TakesTheCrewsWeakness_AndCountsIt()
    {
        var runtime = Arm();
        var attack = AtTheMount("charioteer");
        var collision = CollisionDataFixture.With(isColliderAgent: true, isMissile: true);

        Assert.AreEqual(300f, Scale(in attack, in collision), Delta);
        Assert.AreEqual(1, runtime.Telemetry.Snapshot().MountWeak);
    }

    [TestMethod]
    public void ScaleDamage_AMissileAtAPlainHorseACrewmanRides_TakesNoWeakness()
    {
        var runtime = Arm();
        _mountItem = "plain_horse";
        var attack = AtTheMount("charioteer");
        var collision = CollisionDataFixture.With(isColliderAgent: true, isMissile: true);

        Assert.AreEqual(100f, Scale(in attack, in collision), Delta, "the weakness is the chariot horse's, not every horse a crewman sits on");
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().MountWeak);
    }

    [TestMethod]
    public void ScaleDamage_AnArchersMissileAtAChariotHorse_TakesHisMightAndTheWeakness()
    {
        Arm();
        var attack = AtTheMount("charioteer", attacker: "archer");
        var collision = CollisionDataFixture.With(isColliderAgent: true, isMissile: true);

        Assert.AreEqual(330f, Scale(in attack, in collision), Delta);
    }

    [TestMethod]
    public void ScaleDamage_AMeleeBlowAtAChariotHorse_IsUnchanged()
    {
        var runtime = Arm();
        var attack = AtTheMount("charioteer");
        var collision = CollisionDataFixture.With(isColliderAgent: true, collisionResult: CombatCollisionResult.StrikeAgent);

        Assert.AreEqual(100f, Scale(in attack, in collision), Delta);
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().MountWeak);
    }

    [TestMethod]
    public void ScaleDamage_AMissileAtTheCrewmanHimself_IsUnchanged()
    {
        var runtime = Arm();
        var attack = default(AttackInformation);
        attack.AttackerAgentCharacter = Troop("footman");
        attack.VictimAgentCharacter = Troop("charioteer");
        attack.DoesVictimHaveMountAgent = true;
        var collision = CollisionDataFixture.With(isColliderAgent: true, isMissile: true);

        Assert.AreEqual(100f, Scale(in attack, in collision), Delta);
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().MountWeak);
    }

    [TestMethod]
    public void ScaleDamage_AMissileAtARiderlessHorse_OrAnotherRidersHorse_IsUnchanged()
    {
        var runtime = Arm();
        var riderless = AtTheMount(null);
        var lancers = AtTheMount("lancer");
        var collision = CollisionDataFixture.With(isColliderAgent: true, isMissile: true);

        Assert.AreEqual(100f, Scale(in riderless, in collision), Delta);
        Assert.AreEqual(100f, Scale(in lancers, in collision), Delta);
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().MountWeak);
    }

    [TestMethod]
    public void ScaleDamage_AShieldBlockedMissileAtAChariotHorse_IsUnchanged()
    {
        Arm();
        var attack = AtTheMount("charioteer");
        var collision = CollisionDataFixture.With(isColliderAgent: true, isMissile: true, attackBlockedWithShield: true);

        Assert.AreEqual(100f, Scale(in attack, in collision), Delta);
    }
}
