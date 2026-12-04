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

// The two spear traits (#1652 slice 10) where the engine hands them a blow. The three public hooks take an Agent, which a test cannot build, and hand the
// agent's character to an internal twin; these test the twins, and the blow reading that feeds the damage arithmetic. What they cannot reach is the
// native part of the rear hook (the two speeds, the horse's flags and the facing), which is the game run's. They build engine structs and characters, so
// they are tagged RequiresGame (tests.md "Test categories").

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class SpearHooksTests
{
    private const float Delta = 0.0001f;

    private TroopRoleRuntime? _previous;

    [TestInitialize]
    public void Remember() => _previous = TroopRoleHooks.Runtime;

    [TestCleanup]
    public void Restore() => TroopRoleHooks.Runtime = _previous;

    private static BasicCharacterObject Troop(string id) =>
        new BasicCharacterObject { StringId = id, Race = HumanRaceId, Culture = new BasicCultureObject { StringId = "c" } };

    private static TroopRoleRuntime NewRuntime(bool live = true)
    {
        var config = OneTroop("spearman", TroopRoleWeight.Medium, TroopRoleFunction.Spear);
        config.Troops["plain"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Troops["noreach"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Shock);
        config.Functions[TroopRoleFunction.Spear] = new TraitSet
        {
            SetSpear = new SetSpearRow { MountedPercent = 40f, RearChance = 0.35f, MaxOwnSpeed = 0.5f, MinClosingSpeed = 3f },
            Reach = new ReachRow { KnockbackPenetration = 0.08f, NonTipPercent = 100f },
        };
        config.Functions[TroopRoleFunction.Line] = Ward(0.1f);
        config.Functions[TroopRoleFunction.Shock] = Charge(10f, 0.1f);
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(), Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        runtime.Live = live;
        return runtime;
    }

    private static WeaponComponentData Weapon(WeaponClass weaponClass, WeaponFlags flags = 0) => new WeaponComponentData(null!, weaponClass, flags);

    private static Blow Thrust() => new Blow { StrikeType = StrikeType.Thrust };

    private static Blow Swing() => new Blow { StrikeType = StrikeType.Swing };

    private static AttackCollisionData TipThrust(BoneBodyPartType part = BoneBodyPartType.Chest) =>
        CollisionDataFixture.With(isColliderAgent: true, strikeType: 1, thrustTipHit: true, bodyPart: part, collisionResult: CombatCollisionResult.StrikeAgent);

    // ---- the gate ----

    [TestMethod]
    public void Hooks_RuntimeNullOrNotLive_AnswerTheEnginesOwn_AndCountNothing()
    {
        var blow = Thrust();
        var collision = TipThrust();
        var weapon = Weapon(WeaponClass.TwoHandedPolearm);
        foreach (var runtime in new[] { null, NewRuntime(live: false) })
        {
            TroopRoleHooks.Runtime = runtime;

            Assert.AreEqual(0.2f, TroopRoleHooks.ReachPenetrationOf(Troop("spearman"), weapon, in blow, in collision, 0.2f));
            Assert.IsFalse(TroopRoleHooks.ReachAllowsOf(Troop("spearman"), weapon, in blow, in collision));
            Assert.IsNull(TroopRoleHooks.SetSpearOf(Troop("spearman"), weapon, in blow, in collision));
            Assert.IsFalse(TroopRoleHooks.RearRoll(0.9f, 0.1f));
            Assert.IsFalse(TroopRoleHooks.SetSpearRears(null, null, in collision, weapon, in blow));
            Assert.IsFalse(TroopRoleHooks.ReachAllowsKnockback(null, weapon, in blow, in collision));
            Assert.AreEqual(0.2f, TroopRoleHooks.ReachPenetration(null, weapon, in blow, in collision, 0.2f));
        }
    }

    [TestMethod]
    public void Hooks_NoAgentAndNoCharacter_AnswerTheEnginesOwn()
    {
        TroopRoleHooks.Runtime = NewRuntime();
        var blow = Thrust();
        var collision = TipThrust();
        var weapon = Weapon(WeaponClass.TwoHandedPolearm);

        Assert.IsFalse(TroopRoleHooks.SetSpearRears(null, null, in collision, weapon, in blow));
        Assert.IsFalse(TroopRoleHooks.ReachAllowsKnockback(null, weapon, in blow, in collision), "no attacker agent, no character, no trait");
        Assert.AreEqual(0.2f, TroopRoleHooks.ReachPenetration(null, weapon, in blow, in collision, 0.2f));
        Assert.AreEqual(0.2f, TroopRoleHooks.ReachPenetrationOf(null, weapon, in blow, in collision, 0.2f));
    }

    // ---- reach: the knock-back seam ----

    [TestMethod]
    public void ReachAllows_APolearmTipThrustAtTheChest_ByAHolder_IsTrue()
    {
        TroopRoleHooks.Runtime = NewRuntime();
        var blow = Thrust();
        var collision = TipThrust();

        foreach (var weaponClass in new[] { WeaponClass.OneHandedPolearm, WeaponClass.TwoHandedPolearm, WeaponClass.LowGripPolearm })
            Assert.IsTrue(TroopRoleHooks.ReachAllowsOf(Troop("spearman"), Weapon(weaponClass), in blow, in collision), weaponClass.ToString());
    }

    [TestMethod]
    public void ReachAllows_TheEnginesHeadToShouldersSpotsOnly()
    {
        TroopRoleHooks.Runtime = NewRuntime();
        var blow = Thrust();
        var weapon = Weapon(WeaponClass.TwoHandedPolearm);

        foreach (var part in new[] { BoneBodyPartType.Head, BoneBodyPartType.Neck, BoneBodyPartType.Chest, BoneBodyPartType.Abdomen, BoneBodyPartType.ShoulderLeft, BoneBodyPartType.ShoulderRight })
        {
            var collision = TipThrust(part);
            Assert.IsTrue(TroopRoleHooks.ReachAllowsOf(Troop("spearman"), weapon, in blow, in collision), part.ToString());
        }

        foreach (var part in new[] { BoneBodyPartType.ArmLeft, BoneBodyPartType.ArmRight, BoneBodyPartType.Legs, BoneBodyPartType.None })
        {
            var collision = TipThrust(part);
            Assert.IsFalse(TroopRoleHooks.ReachAllowsOf(Troop("spearman"), weapon, in blow, in collision), part.ToString());
        }
    }

    [DataTestMethod]
    [DataRow("a swing")]
    [DataRow("a thrust that missed with the tip")]
    [DataRow("a missile")]
    [DataRow("a sword")]
    [DataRow("a weapon that is not there")]
    [DataRow("a troop with no reach")]
    [DataRow("a character that is not there")]
    public void ReachAllows_EachConditionBrokenAlone_IsFalse_AndTheEngineKeepsItsOwnAnswer(string broken)
    {
        TroopRoleHooks.Runtime = NewRuntime();
        var blow = broken == "a swing" ? Swing() : Thrust();
        var collision = broken == "a thrust that missed with the tip" ? CollisionDataFixture.With(isColliderAgent: true, strikeType: 1, thrustTipHit: false, bodyPart: BoneBodyPartType.Chest)
            : broken == "a missile" ? CollisionDataFixture.With(isColliderAgent: true, isMissile: true, strikeType: 1, thrustTipHit: true, bodyPart: BoneBodyPartType.Chest)
            : TipThrust();
        var weapon = broken == "a sword" ? Weapon(WeaponClass.OneHandedSword)
            : broken == "a weapon that is not there" ? null
            : broken == "a weapon that knocks down by itself" ? Weapon(WeaponClass.TwoHandedPolearm, WeaponFlags.CanKnockDown)
            : Weapon(WeaponClass.TwoHandedPolearm);
        var character = broken == "a troop with no reach" ? Troop("noreach") : broken == "a character that is not there" ? null : Troop("spearman");

        Assert.IsFalse(TroopRoleHooks.ReachAllowsOf(character, weapon, in blow, in collision), broken);
        if (broken != "a weapon that knocks down by itself")
            Assert.AreEqual(0.2f, TroopRoleHooks.ReachPenetrationOf(character, weapon, in blow, in collision, 0.2f), Delta, broken + ": the penetration is asked only after the permission, and takes the same reads");
    }

    [TestMethod]
    public void ReachAllows_AWeaponWithTheKnockDownFlag_StillPushes()
    {
        // Every spear in the game carries CanKnockDown (run 20261129-120123: 279 of 279 polearm asks), and the engine's own rule refuses a
        // knock-back to such a weapon. A reach that copied that refusal never fired, so it does not copy it.
        TroopRoleHooks.Runtime = NewRuntime();
        var blow = Thrust();
        var collision = TipThrust();
        var weapon = Weapon(WeaponClass.TwoHandedPolearm, WeaponFlags.CanKnockDown);

        Assert.IsTrue(TroopRoleHooks.ReachAllowsOf(Troop("spearman"), weapon, in blow, in collision));
        Assert.AreEqual(0.28f, TroopRoleHooks.ReachPenetrationOf(Troop("spearman"), weapon, in blow, in collision, 0.2f), Delta);
    }

    [TestMethod]
    public void ReachPenetration_APolearmTipThrust_AddsThePenetrationToTheEnginesOwn_AndCountsIt()
    {
        var runtime = NewRuntime();
        TroopRoleHooks.Runtime = runtime;
        var blow = Thrust();
        var collision = TipThrust();
        var weapon = Weapon(WeaponClass.TwoHandedPolearm);

        Assert.AreEqual(0.28f, TroopRoleHooks.ReachPenetrationOf(Troop("spearman"), weapon, in blow, in collision, 0.2f), Delta);
        Assert.AreEqual(0.08f, TroopRoleHooks.ReachPenetrationOf(Troop("spearman"), weapon, in blow, in collision, 0f), Delta);

        Assert.AreEqual(2, runtime.Telemetry.Snapshot().ReachKnockbacks);
    }

    [TestMethod]
    public void ReachPenetration_AnEngineValueThatIsNotANumber_PassesThrough_AndIsNotCounted()
    {
        var runtime = NewRuntime();
        TroopRoleHooks.Runtime = runtime;
        var blow = Thrust();
        var collision = TipThrust();

        var result = TroopRoleHooks.ReachPenetrationOf(Troop("spearman"), Weapon(WeaponClass.TwoHandedPolearm), in blow, in collision, float.NaN);

        Assert.IsTrue(float.IsNaN(result));
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().ReachKnockbacks);
    }

    [TestMethod]
    public void ReachPenetration_ATroopWithNoReach_CountsNothing()
    {
        var runtime = NewRuntime();
        TroopRoleHooks.Runtime = runtime;
        var blow = Thrust();
        var collision = TipThrust();

        TroopRoleHooks.ReachPenetrationOf(Troop("plain"), Weapon(WeaponClass.TwoHandedPolearm), in blow, in collision, 0.2f);

        Assert.AreEqual(0, runtime.Telemetry.Snapshot().ReachKnockbacks);
    }

    // ---- reach: the two honest counters ----

    private static ulong Bit(WeaponClass weaponClass) => 1UL << (int)weaponClass;

    private static TroopRoleRuntime ReachRuntime()
    {
        var runtime = NewRuntime();
        TroopRoleHooks.Runtime = runtime;
        return runtime;
    }

    [TestMethod]
    public void ReachAsk_CountsEveryAskForAHolderAndAPolearm_BeforeTheThrustAndTipTests()
    {
        var runtime = ReachRuntime();
        var swing = Swing();
        var thrust = Thrust();
        var missedTip = CollisionDataFixture.With(isColliderAgent: true, strikeType: 1, thrustTipHit: false, bodyPart: BoneBodyPartType.Chest);
        var missile = CollisionDataFixture.With(isColliderAgent: true, isMissile: true, strikeType: 1, thrustTipHit: true, bodyPart: BoneBodyPartType.Chest);
        var polearm = Weapon(WeaponClass.TwoHandedPolearm);

        TroopRoleHooks.ReachPenetrationOf(Troop("spearman"), polearm, in swing, in missedTip, 0.2f);
        TroopRoleHooks.ReachPenetrationOf(Troop("spearman"), polearm, in thrust, in missedTip, 0.2f);
        TroopRoleHooks.ReachPenetrationOf(Troop("spearman"), polearm, in thrust, in missile, 0.2f);
        var tip = TipThrust();
        TroopRoleHooks.ReachPenetrationOf(Troop("spearman"), polearm, in thrust, in tip, 0.2f);

        var s = runtime.Telemetry.Snapshot();
        Assert.AreEqual(4, s.ReachAsks, "every ask for a holder with a polearm, whatever the blow");
        Assert.AreEqual(1, s.ReachKnockbacks, "only the tip thrust raised the penetration");
    }

    [DataTestMethod]
    [DataRow("a sword")]
    [DataRow("a weapon that is not there")]
    [DataRow("a troop with no reach")]
    [DataRow("a character that is not there")]
    public void ReachAsk_EachConditionBrokenAlone_CountsNothing(string broken)
    {
        var runtime = ReachRuntime();
        var blow = Thrust();
        var collision = TipThrust();
        var weapon = broken == "a sword" ? Weapon(WeaponClass.OneHandedSword) : broken == "a weapon that is not there" ? null : Weapon(WeaponClass.TwoHandedPolearm);
        var character = broken == "a troop with no reach" ? Troop("noreach") : broken == "a character that is not there" ? null : Troop("spearman");

        TroopRoleHooks.ReachPenetrationOf(character, weapon, in blow, in collision, 0.2f);

        Assert.AreEqual(0, runtime.Telemetry.Snapshot().ReachAsks, broken);
    }

    [TestMethod]
    public void ReachAsk_AClosedGate_CountsNothing()
    {
        TroopRoleHooks.Runtime = NewRuntime(live: false);
        var blow = Thrust();
        var collision = TipThrust();

        TroopRoleHooks.ReachPenetrationOf(Troop("spearman"), Weapon(WeaponClass.TwoHandedPolearm), in blow, in collision, 0.2f);

        Assert.AreEqual(0, TroopRoleHooks.Runtime!.Telemetry.Snapshot().ReachAsks);
    }

    private static AttackInformation HumanOnFoot()
    {
        var attack = Attack();
        attack.IsVictimAgentHuman = true;
        return attack;
    }

    private static TroopTraits Traits(string id) => TroopRoleHooks.Runtime!.ProfileOf(Troop(id)).Traits;

    [TestMethod]
    public void NoteReachThrust_AMeleePolearmThrustByAHolderOnAManOnFoot_IsCounted_TipHitOrNot()
    {
        var runtime = ReachRuntime();
        var attack = HumanOnFoot();
        var tip = TipThrust();
        var missedTip = CollisionDataFixture.With(isColliderAgent: true, strikeType: 1, thrustTipHit: false, collisionResult: CombatCollisionResult.StrikeAgent);

        foreach (var weaponClass in new[] { WeaponClass.OneHandedPolearm, WeaponClass.TwoHandedPolearm, WeaponClass.LowGripPolearm })
            TroopRoleHooks.NoteReachThrust(runtime, Traits("spearman"), in attack, in tip, Bit(weaponClass));
        TroopRoleHooks.NoteReachThrust(runtime, Traits("spearman"), in attack, in missedTip, Bit(WeaponClass.TwoHandedPolearm));

        Assert.AreEqual(4, runtime.Telemetry.Snapshot().ReachThrusts);
    }

    [DataTestMethod]
    [DataRow("a swing")]
    [DataRow("a missile")]
    [DataRow("a sword")]
    [DataRow("no weapon")]
    [DataRow("a troop with no reach")]
    [DataRow("a horse as the victim")]
    [DataRow("a man on a horse as the victim")]
    [DataRow("a victim that is not human")]
    [DataRow("a call that landed no strike")]
    public void NoteReachThrust_EachConditionBrokenAlone_CountsNothing(string broken)
    {
        var runtime = ReachRuntime();
        var attack = HumanOnFoot();
        attack.IsVictimAgentMount = broken == "a horse as the victim";
        attack.DoesVictimHaveMountAgent = broken == "a man on a horse as the victim";
        attack.IsVictimAgentHuman = broken != "a victim that is not human" && broken != "a horse as the victim";
        var collision = broken == "a swing" ? CollisionDataFixture.With(isColliderAgent: true, strikeType: 0, thrustTipHit: true, collisionResult: CombatCollisionResult.StrikeAgent)
            : broken == "a missile" ? CollisionDataFixture.With(isColliderAgent: true, isMissile: true, strikeType: 1, thrustTipHit: true, collisionResult: CombatCollisionResult.StrikeAgent)
            : broken == "a call that landed no strike" ? CollisionDataFixture.With(isColliderAgent: true, strikeType: 1, thrustTipHit: true)
            : TipThrust();
        var bit = broken == "a sword" ? Bit(WeaponClass.OneHandedSword) : broken == "no weapon" ? 0UL : Bit(WeaponClass.TwoHandedPolearm);

        TroopRoleHooks.NoteReachThrust(runtime, Traits(broken == "a troop with no reach" ? "noreach" : "spearman"), in attack, in collision, bit);

        Assert.AreEqual(0, runtime.Telemetry.Snapshot().ReachThrusts, broken);
    }

    // ---- setSpear: the rear seam ----

    [TestMethod]
    public void SetSpearOf_APolearmTipThrust_ByAHolderWithARearChance_IsTheTrait()
    {
        TroopRoleHooks.Runtime = NewRuntime();
        var blow = Thrust();
        var collision = TipThrust(BoneBodyPartType.None);

        var set = TroopRoleHooks.SetSpearOf(Troop("spearman"), Weapon(WeaponClass.OneHandedPolearm), in blow, in collision);

        Assert.AreEqual(0.35f, set!.RearChance, Delta);
    }

    [DataTestMethod]
    [DataRow("a swing")]
    [DataRow("a thrust that missed with the tip")]
    [DataRow("a missile")]
    [DataRow("a sword")]
    [DataRow("a weapon that is not there")]
    [DataRow("a troop with no setSpear")]
    [DataRow("a character that is not there")]
    public void SetSpearOf_EachConditionBrokenAlone_IsNull(string broken)
    {
        TroopRoleHooks.Runtime = NewRuntime();
        var blow = broken == "a swing" ? Swing() : Thrust();
        var collision = broken == "a thrust that missed with the tip" ? CollisionDataFixture.With(isColliderAgent: true, strikeType: 1, thrustTipHit: false)
            : broken == "a missile" ? CollisionDataFixture.With(isColliderAgent: true, isMissile: true, strikeType: 1, thrustTipHit: true)
            : CollisionDataFixture.With(isColliderAgent: true, strikeType: 1, thrustTipHit: true);
        var weapon = broken == "a sword" ? Weapon(WeaponClass.OneHandedSword) : broken == "a weapon that is not there" ? null : Weapon(WeaponClass.TwoHandedPolearm);
        var character = broken == "a troop with no setSpear" ? Troop("plain") : broken == "a character that is not there" ? null : Troop("spearman");

        Assert.IsNull(TroopRoleHooks.SetSpearOf(character, weapon, in blow, in collision), broken);
    }

    [TestMethod]
    public void CanRear_NeedsTheMountableFlagAndTheCanRearFlag_BothTheEnginesOwn()
    {
        Assert.IsTrue(TroopRoleHooks.CanRear(AgentFlag.Mountable | AgentFlag.CanRear));
        Assert.IsTrue(TroopRoleHooks.CanRear(AgentFlag.Mountable | AgentFlag.CanRear | AgentFlag.CanCharge | AgentFlag.RunsAwayWhenHit));
        Assert.IsFalse(TroopRoleHooks.CanRear(AgentFlag.Mountable), "a mount that cannot rear, as a chariot's is");
        Assert.IsFalse(TroopRoleHooks.CanRear(AgentFlag.CanRear), "not a mount at all");
        Assert.IsFalse(TroopRoleHooks.CanRear(AgentFlag.None));
    }

    [TestMethod]
    public void RearRoll_CountsEveryRoll_AndEveryRollThatRears()
    {
        var runtime = NewRuntime();
        TroopRoleHooks.Runtime = runtime;

        Assert.IsTrue(TroopRoleHooks.RearRoll(0.35f, 0.1f));
        Assert.IsFalse(TroopRoleHooks.RearRoll(0.35f, 0.9f));
        Assert.IsFalse(TroopRoleHooks.RearRoll(0.35f, float.NaN));

        var s = runtime.Telemetry.Snapshot();
        Assert.AreEqual(3, s.RearRolls);
        Assert.AreEqual(1, s.Rears);
    }

    // ---- the blow as the damage arithmetic sees it ----

    private static AttackInformation Attack()
    {
        var attack = default(AttackInformation);
        attack.AttackerAgentCharacter = Troop("spearman");
        attack.VictimAgentCharacter = Troop("plain");
        return attack;
    }

    [TestMethod]
    public void BlowOf_ReadsWhetherTheAttackerIsMounted()
    {
        var attack = Attack();
        var collision = TipThrust();

        Assert.IsFalse(TroopRoleHooks.BlowOf(in attack, in collision, 0UL).AttackerMounted);

        attack.DoesAttackerHaveMountAgent = true;
        Assert.IsTrue(TroopRoleHooks.BlowOf(in attack, in collision, 0UL).AttackerMounted);
    }

    [TestMethod]
    public void BlowOf_TheVictimsSpeed_IsTheForwardSpeedOfTheAgentHit_SignedSoBackingAwayIsNegative()
    {
        var attack = Attack();
        var collision = TipThrust();

        attack.VictimAgentMovementVelocity = new Vec2(2f, 7f);
        Assert.AreEqual(7f, TroopRoleHooks.BlowOf(in attack, in collision, 0UL).VictimSpeed, Delta, "the sideways part is not a charge");

        attack.VictimAgentMovementVelocity = new Vec2(0f, -4f);
        Assert.AreEqual(-4f, TroopRoleHooks.BlowOf(in attack, in collision, 0UL).VictimSpeed, Delta);
    }

    [TestMethod]
    public void BlowOf_ANonTipThrust_IsAThrustThatMissedWithTheTipAndHitWithTheWeapon()
    {
        var attack = Attack();
        var missedTip = CollisionDataFixture.With(isColliderAgent: true, strikeType: 1, thrustTipHit: false);
        var tip = CollisionDataFixture.With(isColliderAgent: true, strikeType: 1, thrustTipHit: true);
        var swing = CollisionDataFixture.With(isColliderAgent: true, strikeType: 0, thrustTipHit: false);
        var missile = CollisionDataFixture.With(isColliderAgent: true, isMissile: true, strikeType: 1, thrustTipHit: false);

        Assert.IsTrue(TroopRoleHooks.BlowOf(in attack, in missedTip, 0UL).NonTipThrust);
        Assert.IsFalse(TroopRoleHooks.BlowOf(in attack, in tip, 0UL).NonTipThrust, "the tip hit");
        Assert.IsFalse(TroopRoleHooks.BlowOf(in attack, in swing, 0UL).NonTipThrust, "a swing");
        Assert.IsFalse(TroopRoleHooks.BlowOf(in attack, in missile, 0UL).NonTipThrust, "a missile");
    }

    [TestMethod]
    public void BlowOf_AThrustThatHitWithAnotherBone_IsNotANonTipThrust_TheEnginesOtherMultiplierTookIt()
    {
        var attack = Attack();
        attack.WeaponAttachBoneIndex = 5;
        var armHit = CollisionDataFixture.With(isColliderAgent: true, strikeType: 1, thrustTipHit: false, attackBoneIndex: 3);
        var weaponHit = CollisionDataFixture.With(isColliderAgent: true, strikeType: 1, thrustTipHit: false, attackBoneIndex: 5);
        var unknownBone = CollisionDataFixture.With(isColliderAgent: true, strikeType: 1, thrustTipHit: false, attackBoneIndex: -1);

        Assert.IsFalse(TroopRoleHooks.BlowOf(in attack, in armHit, 0UL).NonTipThrust, "Helper.cs:687-690: ThrustHitWithArmDamageMultiplier, not the non-tip one");
        Assert.IsTrue(TroopRoleHooks.BlowOf(in attack, in weaponHit, 0UL).NonTipThrust);
        Assert.IsTrue(TroopRoleHooks.BlowOf(in attack, in unknownBone, 0UL).NonTipThrust, "the engine's bone test needs both indices");
    }

    [TestMethod]
    public void BlowOf_TheWeaponClassBit_IsTheOneItWasGiven()
    {
        var attack = Attack();
        var collision = TipThrust();

        Assert.AreEqual(1UL << (int)WeaponClass.TwoHandedPolearm, TroopRoleHooks.BlowOf(in attack, in collision, 1UL << (int)WeaponClass.TwoHandedPolearm).WeaponClassBit);
    }

    [TestMethod]
    public void ScaleDamage_ASpearmanWithABareHand_IsUnchanged_NoWeaponClassIsAPolearm()
    {
        TroopRoleHooks.Runtime = NewRuntime();
        var attack = Attack();
        attack.DoesVictimHaveMountAgent = true;
        attack.VictimAgentMovementVelocity = new Vec2(0f, 8f);
        var collision = CollisionDataFixture.With(isColliderAgent: true, strikeType: 1, thrustTipHit: false);

        Assert.AreEqual(100f, TroopRoleHooks.ScaleDamage(in attack, in collision, 100f), Delta);
    }
}
