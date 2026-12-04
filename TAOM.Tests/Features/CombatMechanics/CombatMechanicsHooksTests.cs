using System;
using System.Runtime.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Features.CareerSystem.Abilities;
using TAOM.Features.CombatMechanics;
using TAOM.Features.CombatMechanics.Domain;
using TAOM.Features.CombatMechanics.Hooks;
using TAOM.Tests.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Tests.Features.CombatMechanics;

/// <summary>
/// The boundary the campaign and Custom Battle damage models hand their combat seams to (#737, #788). A live <c>Agent</c> cannot be built outside the
/// game, so these pin what each seam gives its service when the engine hands it no agent, and that the service's answer,
/// or the vanilla value when it has none, comes back. The collision and blow carry a non-default value for each field a seam
/// maps from them, so a dropped or swapped field fails. With no agents, both sides of a context builder read the same
/// neutral defaults, so these cannot see two agents swapped inside a builder; the builders moved byte-identical from HEAD. Which agent reaches which seam is pinned on
/// the model's source (<c>CombatMechanicsModelInvariantsTests</c>); the decisions are the services' own tests. Reading an
/// engine struct's getter runs engine code, hence the category.
/// </summary>
[TestClass]
[TestCategory("RequiresGame")]
public class CombatMechanicsHooksTests
{
    private ICrushThroughService _crush = null!;
    private IChargeKnockdownService _charge = null!;
    private ICreatureCombatService _creature = null!;
    private IShieldPenetrationService _shield = null!;
    private IShieldBashKnockdownService _bash = null!;
    private ICareerAgentStatService _career = null!;
    private ICombatMechanicsSettingsProvider _settings = null!;
    private ICleavingBlowService _cleave = null!;
    private TAOM.Features.BlowDiagnostics.IBlowDiagnosticService _diag = null!;
    private ITrollStrikeService _troll = null!;
    private IRaceCombatModifiersResolver _race = null!;
    private CombatMechanicsHooks _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _crush = Substitute.For<ICrushThroughService>();
        _charge = Substitute.For<IChargeKnockdownService>();
        _creature = Substitute.For<ICreatureCombatService>();
        _shield = Substitute.For<IShieldPenetrationService>();
        _bash = Substitute.For<IShieldBashKnockdownService>();
        _career = Substitute.For<ICareerAgentStatService>();
        _settings = Substitute.For<ICombatMechanicsSettingsProvider>();
        _cleave = Substitute.For<ICleavingBlowService>();
        _diag = Substitute.For<TAOM.Features.BlowDiagnostics.IBlowDiagnosticService>();
        _troll = Substitute.For<ITrollStrikeService>();
        _race = Substitute.For<IRaceCombatModifiersResolver>();
        _sut = new CombatMechanicsHooks(_crush, _charge, _creature, _shield, _bash, _career, _settings, _cleave, _diag, _troll, _race);
        _savedPierce = CombatMechanicsHooks.ShooterPiercesShields;
        CombatMechanicsHooks.ShooterPiercesShields = null;
        _savedChargeHeld = CombatMechanicsHooks.ShieldWallHoldsCharge;
        CombatMechanicsHooks.ShieldWallHoldsCharge = null;
    }

    private Func<Agent, bool>? _savedPierce;
    private Func<Agent, Agent, int, bool>? _savedChargeHeld;

    [TestCleanup]
    public void Cleanup()
    {
        CombatMechanicsHooks.ShooterPiercesShields = _savedPierce;
        CombatMechanicsHooks.ShieldWallHoldsCharge = _savedChargeHeld;
    }

    // No native side: only the grant delegate sees it, by reference.
    private static Agent BareAgent() => (Agent)FormatterServices.GetUninitializedObject(typeof(Agent));

    [TestMethod]
    public void CrushThrough_NoAgents_AsksWithTheSwingAndNeutralFighters()
    {
        CrushThroughContext seen = default;
        _crush.DecideCrushThrough(Arg.Do<CrushThroughContext>(c => seen = c)).Returns(true);

        var verdict = _sut.CrushThrough(null!, null!, 42f, Agent.UsageDirection.AttackUp, StrikeType.Swing, null!, isPassiveUsageHit: true);

        Assert.AreEqual(true, verdict);
        Assert.AreEqual(42f, seen.TotalAttackEnergy);
        Assert.IsTrue(seen.IsSwing);
        Assert.IsTrue(seen.IsOverhead);
        Assert.IsTrue(seen.IsPassiveUsage);
        Assert.IsFalse(seen.HasMeleeWeapon);
        Assert.IsFalse(seen.DefendItemIsShield);
        Assert.AreEqual(0, seen.AttackerWeaponSkill);
        Assert.AreEqual(0, seen.DefenderWeaponSkill);
        Assert.IsNull(seen.AttackerRaceId);
        Assert.IsNull(seen.DefenderRaceId);
        Assert.IsNull(seen.AttackerMonsterId);
        Assert.IsFalse(seen.IsAiControlled);
        Assert.IsTrue(seen.RandomRoll >= 0f && seen.RandomRoll <= 1f, $"roll {seen.RandomRoll}");
    }

    [TestMethod]
    public void CrushThrough_ThrustFromBelowAndServiceHasNoOpinion_AsksWithNoSwingAndReturnsNull()
    {
        CrushThroughContext seen = default;
        _crush.DecideCrushThrough(Arg.Do<CrushThroughContext>(c => seen = c)).Returns((bool?)null);

        Assert.IsNull(_sut.CrushThrough(null!, null!, 1f, Agent.UsageDirection.AttackDown, StrikeType.Thrust, null!, false));
        Assert.IsFalse(seen.IsSwing);
        Assert.IsFalse(seen.IsOverhead);
        Assert.IsFalse(seen.IsPassiveUsage);
    }

    [TestMethod]
    public void CleaveMomentum_NoAttacker_AsksWithoutAMonsterId()
    {
        _creature.CalculateCleaveMomentum(null!, 5f, true).Returns(2f);

        Assert.AreEqual(2f, _sut.CleaveMomentum(null!, 5f, CollisionDataFixture.With(isColliderAgent: true)));
    }

    [TestMethod]
    public void CleaveMomentum_ServiceHasNoOpinion_ReturnsNull()
    {
        _creature.CalculateCleaveMomentum(Arg.Any<string>(), Arg.Any<float>(), Arg.Any<bool>()).Returns((float?)null);

        Assert.IsNull(_sut.CleaveMomentum(null!, 5f, default));
    }

    [TestMethod]
    public void CollisionReaction_ServiceForcesTheCleave_SlicesThrough()
    {
        _creature.ShouldForceSliceThrough(null!, 3f, true, 25).Returns(true);

        Assert.AreEqual(MeleeCollisionReaction.SlicedThrough,
            _sut.CollisionReaction(null!, 3f, default, CollisionDataFixture.With(inflictedDamage: 25, isColliderAgent: true), MeleeCollisionReaction.Bounced));
    }

    [TestMethod]
    public void CollisionReaction_ServiceDeclines_KeepsTheVanillaReaction()
    {
        _creature.ShouldForceSliceThrough(Arg.Any<string>(), Arg.Any<float>(), Arg.Any<bool>(), Arg.Any<int>()).Returns(false);

        Assert.AreEqual(MeleeCollisionReaction.Bounced, _sut.CollisionReaction(null!, 3f, default, default, MeleeCollisionReaction.Bounced));
    }

    [TestMethod]
    public void IsUnstoppable_NoVictim_AsksWithoutAMonsterIdAndWithTheDamage()
    {
        _creature.IsUnstoppable(null!, 12).Returns(true);

        Assert.IsTrue(_sut.IsUnstoppable(null!, CollisionDataFixture.With(inflictedDamage: 12)));
    }

    [TestMethod]
    public void StaggerThreshold_NoDefender_AsksWithNoRace()
    {
        _creature.ApplyStaggerThresholdMultiplier(null, 7f).Returns(10.5f);

        Assert.AreEqual(10.5f, _sut.StaggerThreshold(null!, 7f));
    }

    [TestMethod]
    public void ChargeKnockdown_HorseChargeWithoutAgents_AsksWithTheChargeAndNeutralWeightsAndResistance()
    {
        ChargeKnockdownContext seen = default;
        _charge.DecideChargeKnockdown(Arg.Do<ChargeKnockdownContext>(c => seen = c)).Returns(false);
        var blow = default(Blow);
        blow.BlowFlag = BlowFlags.ShrugOff;

        var verdict = _sut.ChargeKnockdown(null!, null!, CollisionDataFixture.With(chargeVelocity: 6f, inflictedDamage: 30), blow);

        Assert.AreEqual(false, verdict);
        Assert.IsTrue(seen.IsHorseCharge);
        Assert.AreEqual(6f, seen.ChargeVelocity);
        Assert.AreEqual(30f, seen.InflictedDamage);
        Assert.IsTrue(seen.HasShrugOffFlag);
        Assert.IsFalse(seen.HasKnockBackFlag);
        Assert.AreEqual(1, seen.ChargerWeight);
        Assert.AreEqual(0, seen.RiderWeight);
        Assert.AreEqual(1, seen.VictimWeight);
        Assert.IsNull(seen.VictimRaceId);
        Assert.AreEqual(1f, seen.VictimMaxHealth);
        Assert.AreEqual(1f, seen.VictimKnockDownResistance, "a null victim reads no stat model");
        Assert.AreEqual(float.MaxValue, seen.ChargerSpeedLimitForCharge);
        Assert.IsNull(seen.HoldsAgainstCharge, "no seam wired means no delegate in the context");
    }

    [TestMethod]
    public void ChargeKnockdown_WithShieldWallSeamSet_PassesCachedDelegateWithoutPerHitAllocation()
    {
        Agent? seenCharger = null;
        Agent? seenVictim = null;
        int seenWeight = -1;
        CombatMechanicsHooks.ShieldWallHoldsCharge = (c, v, w) =>
        {
            seenCharger = c;
            seenVictim = v;
            seenWeight = w;
            return true;
        };
        ChargeKnockdownContext first = default;
        ChargeKnockdownContext second = default;
        _charge.DecideChargeKnockdown(Arg.Do<ChargeKnockdownContext>(c => { if (first.HoldsAgainstCharge == null) first = c; else second = c; })).Returns(true);

        _sut.ChargeKnockdown(null!, null!, CollisionDataFixture.With(chargeVelocity: 6f), default);
        _sut.ChargeKnockdown(null!, null!, CollisionDataFixture.With(chargeVelocity: 6f), default);

        Assert.IsNotNull(first.HoldsAgainstCharge);
        Assert.AreSame(first.HoldsAgainstCharge, second.HoldsAgainstCharge, "cached static delegate avoids per-hit allocation");
        var charger = BareAgent();
        var victim = BareAgent();
        Assert.IsTrue(first.HoldsAgainstCharge!(charger, victim, 480));
        Assert.AreSame(charger, seenCharger);
        Assert.AreSame(victim, seenVictim);
        Assert.AreEqual(480, seenWeight);
    }

    // The service's Branch B needs the knock-back flag, so a dropped mapping would switch it off without a sound.
    [TestMethod]
    public void ChargeKnockdown_KnockBackBlow_CarriesTheKnockBackFlagOnly()
    {
        ChargeKnockdownContext seen = default;
        _charge.DecideChargeKnockdown(Arg.Do<ChargeKnockdownContext>(c => seen = c)).Returns(true);
        var blow = default(Blow);
        blow.BlowFlag = BlowFlags.KnockBack;

        _sut.ChargeKnockdown(null!, null!, CollisionDataFixture.With(chargeVelocity: 6f), blow);

        Assert.IsTrue(seen.HasKnockBackFlag);
        Assert.IsFalse(seen.HasShrugOffFlag);
    }

    [TestMethod]
    public void ChargeKnockdown_ServiceHasNoOpinion_ReturnsNull()
    {
        _charge.DecideChargeKnockdown(Arg.Any<ChargeKnockdownContext>()).Returns((bool?)null);

        Assert.IsNull(_sut.ChargeKnockdown(null!, null!, CollisionDataFixture.With(chargeVelocity: 6f), default));
    }

    // Not a charge: no context is built, so neither its stat-model resistance read nor the service runs.
    [TestMethod]
    public void ChargeKnockdown_NotAHorseCharge_NeverAsks()
    {
        Assert.IsNull(_sut.ChargeKnockdown(null!, null!, CollisionDataFixture.With(inflictedDamage: 30), default));
        _charge.DidNotReceiveWithAnyArgs().DecideChargeKnockdown(default);
    }

    // IsHorseCharge is ChargeVelocity > 0f, so a NaN velocity is no charge, as the model routed it before #737.
    [TestMethod]
    public void ChargeKnockdown_NaNChargeVelocity_IsNoChargeAndNeverAsks()
    {
        Assert.IsNull(_sut.ChargeKnockdown(null!, null!, CollisionDataFixture.With(chargeVelocity: float.NaN), default));
        _charge.DidNotReceiveWithAnyArgs().DecideChargeKnockdown(default);
    }

    // Hammerhand (#895). A live Agent cannot be built here, so the context mapping (the Athletics reads, the immunity sources, the
    // race, the roll) is not reachable; ShieldBashWiringTests pins the facade and builder on the source. A bash that arrives
    // without fighters (unreachable in the engine) declines instead of reading a skill off null.
    [TestMethod]
    public void ShieldBashKnockdown_KickWithoutAgents_DeclinesWithoutAsking()
    {
        _bash.Decide(default).ReturnsForAnyArgs(true);

        Assert.IsNull(_sut.ShieldBashKnockdown(null!, null!, CollisionDataFixture.With(isAlternativeAttack: true), null!));
        _bash.DidNotReceiveWithAnyArgs().Decide(default);
    }

    [DataTestMethod]
    [DataRow(WeaponClass.SmallShield, true)]
    [DataRow(WeaponClass.LargeShield, true)]
    [DataRow(WeaponClass.OneHandedSword, false)]
    [DataRow(WeaponClass.Mace, false)]
    [DataRow(WeaponClass.Undefined, false)]
    public void IsShieldClass_OnlyTheTwoShieldClassesPass(WeaponClass weaponClass, bool expected)
    {
        var weapon = new WeaponComponentData(null!, weaponClass, 0);

        Assert.AreEqual(expected, CombatMechanicsHooks.IsShieldClass(weapon));
    }

    [TestMethod]
    public void PenetrationFlags_EmptyMissile_AsksWithNoItemAndHandsBackTheServiceFlags()
    {
        _shield.ApplyPenetrationFlags(null!, null!, (ulong)WeaponFlags.MeleeWeapon)
            .Returns((ulong)(WeaponFlags.MeleeWeapon | WeaponFlags.CanPenetrateShield));

        var flags = _sut.PenetrationFlags(null, default, WeaponFlags.MeleeWeapon);

        Assert.AreEqual(WeaponFlags.MeleeWeapon | WeaponFlags.CanPenetrateShield, flags);
    }

    // The hero grant (#1361, decision R7) rides after the service and outside its MCM switch. A shooter the delegate
    // does not name keeps exactly the service's flags.
    [TestMethod]
    public void PenetrationFlags_NullShooter_KeepsServiceFlags()
    {
        CombatMechanicsHooks.ShooterPiercesShields = _ => true;
        _shield.ApplyPenetrationFlags(null!, null!, (ulong)WeaponFlags.MeleeWeapon).Returns((ulong)WeaponFlags.MeleeWeapon);

        Assert.AreEqual(WeaponFlags.MeleeWeapon, _sut.PenetrationFlags(null, default, WeaponFlags.MeleeWeapon));
    }

    [TestMethod]
    public void PenetrationFlags_NoDelegate_KeepsServiceFlags()
    {
        CombatMechanicsHooks.ShooterPiercesShields = null;
        _shield.ApplyPenetrationFlags(null!, null!, (ulong)WeaponFlags.MeleeWeapon).Returns((ulong)WeaponFlags.MeleeWeapon);

        Assert.AreEqual(WeaponFlags.MeleeWeapon, _sut.PenetrationFlags(BareAgent(), default, WeaponFlags.MeleeWeapon));
    }

    [TestMethod]
    public void PenetrationFlags_DelegateDeclines_KeepsServiceFlags()
    {
        CombatMechanicsHooks.ShooterPiercesShields = _ => false;
        _shield.ApplyPenetrationFlags(null!, null!, (ulong)WeaponFlags.MeleeWeapon).Returns((ulong)WeaponFlags.MeleeWeapon);

        Assert.AreEqual(WeaponFlags.MeleeWeapon, _sut.PenetrationFlags(BareAgent(), default, WeaponFlags.MeleeWeapon));
    }

    [TestMethod]
    public void PenetrationFlags_GrantedShooter_AddsCanPenetrateShieldOnly_AfterTheService()
    {
        var hero = BareAgent();
        CombatMechanicsHooks.ShooterPiercesShields = a => ReferenceEquals(a, hero);
        _shield.ApplyPenetrationFlags(null!, null!, (ulong)WeaponFlags.MeleeWeapon).Returns((ulong)WeaponFlags.MeleeWeapon);

        var flags = _sut.PenetrationFlags(hero, default, WeaponFlags.MeleeWeapon);

        Assert.AreEqual(WeaponFlags.MeleeWeapon | WeaponFlags.CanPenetrateShield, flags);
        Assert.AreEqual((WeaponFlags)0, flags & WeaponFlags.MultiplePenetration, "one shield, never a second body");
    }

    [DataTestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    public void ShieldPierceFloor_NotBlockedOrNotMissile_ReturnsInput(bool isMissile, bool blocked)
    {
        CombatMechanicsHooks.ShooterPiercesShields = _ => true;
        var info = new AttackInformation { AttackerAgent = BareAgent() };
        var collision = CollisionDataFixture.With(isMissile: isMissile, attackBlockedWithShield: blocked);

        Assert.AreEqual(12f, _sut.ShieldPierceFloor(in info, in collision, 12f));
    }

    [TestMethod]
    public void ShieldPierceFloor_NoAttacker_ReturnsInput()
    {
        CombatMechanicsHooks.ShooterPiercesShields = _ => true;
        var info = new AttackInformation();
        var collision = CollisionDataFixture.With(isMissile: true, attackBlockedWithShield: true);

        Assert.AreEqual(12f, _sut.ShieldPierceFloor(in info, in collision, 12f));
    }

    [TestMethod]
    public void ShieldPierceFloor_NoDelegateOrDeclined_ReturnsInput()
    {
        var info = new AttackInformation { AttackerAgent = BareAgent() };
        var collision = CollisionDataFixture.With(isMissile: true, attackBlockedWithShield: true);

        CombatMechanicsHooks.ShooterPiercesShields = null;
        Assert.AreEqual(12f, _sut.ShieldPierceFloor(in info, in collision, 12f));

        CombatMechanicsHooks.ShooterPiercesShields = _ => false;
        Assert.AreEqual(12f, _sut.ShieldPierceFloor(in info, in collision, 12f));
    }

    // A granted shooter whose victim holds no shield in the offhand (AttackInformation.cs:187-194 leaves it Invalid).
    [TestMethod]
    public void ShieldPierceFloor_GrantedButNoVictimShield_ReturnsInput()
    {
        CombatMechanicsHooks.ShooterPiercesShields = _ => true;
        var info = new AttackInformation { AttackerAgent = BareAgent(), VictimShield = MissionWeapon.Invalid };
        var collision = CollisionDataFixture.With(isMissile: true, attackBlockedWithShield: true);

        Assert.AreEqual(12f, _sut.ShieldPierceFloor(in info, in collision, 12f));
    }

    [TestMethod]
    public void ShieldDamage_UnarmedAttacker_AsksWithNoItemAndNoStaticFlag()
    {
        _shield.ApplyRuntimeFlagCorrection(null!, null!, false, 12f).Returns(6f);

        Assert.AreEqual(6f, _sut.ShieldDamage(default, 12f));
    }

    [TestMethod]
    public void HorseChargePenetration_FeatureOn_IsTheSetting()
    {
        _settings.ChargeKnockdownEnabled.Returns(true);
        _settings.ChargeHorsePenetration.Returns(0.55f);

        Assert.AreEqual(0.55f, _sut.HorseChargePenetration());
    }

    [TestMethod]
    public void HorseChargePenetration_FeatureOff_IsNullSoTheModelKeepsVanilla()
    {
        _settings.ChargeKnockdownEnabled.Returns(false);
        _settings.ChargeHorsePenetration.Returns(0.55f);

        Assert.IsNull(_sut.HorseChargePenetration());
    }

    // ---- Cleaving Blows ----

    [TestMethod]
    public void CleavingBlowMomentum_CrushThroughCall_NeverAsks()
    {
        var weapon = default(MissionWeapon);
        var blow = default(Blow);
        var collision = CollisionDataFixture.With(isColliderAgent: true);

        Assert.IsNull(_sut.CleavingBlowMomentum(1f, in blow, in collision, BareAgent(), BareAgent(), in weapon, isCrushThrough: true));

        _cleave.DidNotReceiveWithAnyArgs().CalculateMomentum(default, default);
    }

    [TestMethod]
    public void CleavingBlowMomentum_NoAttacker_NeverAsks()
    {
        var weapon = default(MissionWeapon);
        var blow = default(Blow);
        var collision = CollisionDataFixture.With(isColliderAgent: true);

        Assert.IsNull(_sut.CleavingBlowMomentum(1f, in blow, in collision, null!, BareAgent(), in weapon, isCrushThrough: false));

        _cleave.DidNotReceiveWithAnyArgs().CalculateMomentum(default, default);
    }

    [TestMethod]
    public void CleavingBlowReaction_NoAttacker_KeepsTheVanillaReaction()
    {
        var weapon = default(MissionWeapon);
        var blow = default(Blow);
        var collision = CollisionDataFixture.With(isColliderAgent: true);

        Assert.AreEqual(MeleeCollisionReaction.Stuck,
            _sut.CleavingBlowReaction(in blow, in collision, null!, BareAgent(), in weapon, 0.4f, MeleeCollisionReaction.Stuck));

        _cleave.DidNotReceiveWithAnyArgs().ShouldSliceThrough(default, default);
    }

    [TestMethod]
    public void CleavingBlowReaction_NoMomentumLeft_KeepsTheVanillaReaction()
    {
        var weapon = default(MissionWeapon);
        var blow = default(Blow);
        var collision = CollisionDataFixture.With(isColliderAgent: true);

        Assert.AreEqual(MeleeCollisionReaction.Stuck,
            _sut.CleavingBlowReaction(in blow, in collision, BareAgent(), BareAgent(), in weapon, 0f, MeleeCollisionReaction.Stuck));

        _cleave.DidNotReceiveWithAnyArgs().ShouldSliceThrough(default, default);
    }

    // The cheap gates run before the context is built: a declined kind never reaches the bone lookup or the skill reads.
    [DataTestMethod]
    [DataRow(CleaveAttackerKind.None, true, true, false)]
    [DataRow(CleaveAttackerKind.Player, true, false, true)]
    [DataRow(CleaveAttackerKind.Player, false, true, false)]
    [DataRow(CleaveAttackerKind.Ai, true, false, false)]
    [DataRow(CleaveAttackerKind.Ai, false, true, true)]
    public void CleaveKindMayApply_FollowsTheFoldedSettings(CleaveAttackerKind kind, bool enabled, bool aiEnabled, bool expected)
    {
        _settings.CleavingBlowsEnabled.Returns(enabled);
        _settings.CleavingBlowsAiEnabled.Returns(aiEnabled);

        Assert.AreEqual(expected, _sut.CleaveKindMayApply(kind));
    }

    // ---- Troll Strikes (2026-11-23) ----

    [TestMethod]
    public void TrollStrikeMomentum_AttackerIsNoListedTroll_NeverAsks()
    {
        var blow = default(Blow);
        blow.InflictedDamage = 40;

        Assert.IsNull(_sut.TrollStrikeMomentum(1f, in blow, CollisionDataFixture.With(isColliderAgent: true), null!, null!, isCrushThrough: false));

        _troll.DidNotReceiveWithAnyArgs().CalculateMomentum(default, default);
    }

    [TestMethod]
    public void TrollStrikeMomentum_AfterAHit_AsksWithTheCollisionAndTheBlowsDamage()
    {
        TrollStrikeMomentumContext seen = default;
        _troll.Applies(null).Returns(true);
        _troll.CalculateMomentum(Arg.Do<TrollStrikeMomentumContext>(c => seen = c), 0.9f).Returns(0.81f);
        var blow = default(Blow);
        blow.InflictedDamage = 40;

        var result = _sut.TrollStrikeMomentum(0.9f, in blow, CollisionDataFixture.With(isColliderAgent: true, attackBlockedWithShield: true), null!, null!, isCrushThrough: false);

        Assert.AreEqual(0.81f, result);
        Assert.IsFalse(seen.IsCrushThrough);
        Assert.IsFalse(seen.DefendItemIsShield);
        Assert.IsTrue(seen.IsColliderAgent);
        Assert.IsFalse(seen.IsAlternativeAttack);
        Assert.IsTrue(seen.BlockedByShield);
        Assert.AreEqual(40, seen.InflictedDamage);
        Assert.IsNull(seen.AttackerIdentity);
        Assert.IsNull(seen.AttackerMonsterId);
    }

    [TestMethod]
    public void TrollStrikeMomentum_CrushThroughCall_CarriesTheFlag_AndNoVictimMeansNoShield()
    {
        TrollStrikeMomentumContext seen = default;
        _troll.Applies(null).Returns(true);
        _troll.CalculateMomentum(Arg.Do<TrollStrikeMomentumContext>(c => seen = c), 1f).Returns(1f);
        var blow = default(Blow);

        _sut.TrollStrikeMomentum(1f, in blow, CollisionDataFixture.With(isAlternativeAttack: true), null!, null!, isCrushThrough: true);

        Assert.IsTrue(seen.IsCrushThrough);
        Assert.IsFalse(seen.DefendItemIsShield);
        Assert.IsFalse(seen.IsColliderAgent);
        Assert.IsTrue(seen.IsAlternativeAttack);
        Assert.AreEqual(0, seen.InflictedDamage);
    }

    [TestMethod]
    public void TrollStrikeMomentum_ServiceHasNoOpinion_ReturnsNull()
    {
        _troll.Applies(null).Returns(true);
        _troll.CalculateMomentum(Arg.Any<TrollStrikeMomentumContext>(), Arg.Any<float>()).Returns((float?)null);
        var blow = default(Blow);

        Assert.IsNull(_sut.TrollStrikeMomentum(1f, in blow, default, null!, null!, isCrushThrough: false));
    }

    [TestMethod]
    public void TrollStrikeVerdicts_AttackerIsNoListedTroll_NeverAsk()
    {
        var blow = default(Blow);
        var collision = CollisionDataFixture.With(inflictedDamage: 40, isColliderAgent: true);

        Assert.IsNull(_sut.TrollStrikeKnockBack(null!, BareAgent(), in collision, in blow));
        Assert.IsNull(_sut.TrollStrikeKnockDown(null!, BareAgent(), in collision, in blow));
        Assert.IsNull(_sut.TrollStrikeDismount(null!, BareAgent(), in collision, in blow));

        _troll.DidNotReceiveWithAnyArgs().DecideKnockBack(default);
        _troll.DidNotReceiveWithAnyArgs().DecideKnockDown(default);
        _troll.DidNotReceiveWithAnyArgs().DecideDismount(default);
    }

    // Unreachable per the engine's contract (Mission.CreateMeleeBlow dereferences the victim first); guarded all the same.
    [TestMethod]
    public void TrollStrikeVerdicts_NoVictim_NeverAsk()
    {
        _troll.Applies(null).Returns(true);
        var blow = default(Blow);
        var collision = CollisionDataFixture.With(inflictedDamage: 40, isColliderAgent: true);

        Assert.IsNull(_sut.TrollStrikeKnockBack(null!, null!, in collision, in blow));
        Assert.IsNull(_sut.TrollStrikeKnockDown(null!, null!, in collision, in blow));
        Assert.IsNull(_sut.TrollStrikeDismount(null!, null!, in collision, in blow));

        _troll.DidNotReceiveWithAnyArgs().DecideKnockDown(default);
    }

    [TestMethod]
    public void CollisionReaction_TrollStrikeSweep_SlicesThrough_WithTheShieldBlockPassedOn()
    {
        _creature.ShouldForceSliceThrough(Arg.Any<string>(), Arg.Any<float>(), Arg.Any<bool>(), Arg.Any<int>()).Returns(false);
        _troll.ShouldSliceThrough(null, 0.9f, true, false, 25).Returns(true);

        Assert.AreEqual(MeleeCollisionReaction.SlicedThrough,
            _sut.CollisionReaction(null!, 0.9f, default, CollisionDataFixture.With(inflictedDamage: 25, isColliderAgent: true), MeleeCollisionReaction.Stuck));
        Assert.AreEqual(MeleeCollisionReaction.Bounced,
            _sut.CollisionReaction(null!, 0.9f, default, CollisionDataFixture.With(inflictedDamage: 25, isColliderAgent: true, attackBlockedWithShield: true), MeleeCollisionReaction.Bounced),
            "the troll rule was asked with blockedByShield true, which this substitute does not answer");
    }

    // ---- Troll Strikes: the fixed damage and the shield's share ----

    [TestMethod]
    public void TrollStrikeDamage_AttackerIsNoListedTroll_KeepsTheDamage_AndNeverAsks()
    {
        Assert.AreEqual(12f, _sut.TrollStrikeDamage(new AttackInformation(), CollisionDataFixture.With(inflictedDamage: 12, isColliderAgent: true), 12f));

        _troll.DidNotReceiveWithAnyArgs().StrikeDamage(default, default);
    }

    [TestMethod]
    public void TrollStrikeDamage_AStrikeOnABody_ReturnsTheServicesDamage()
    {
        TrollStrikeDamageContext seen = default;
        _troll.Applies(null).Returns(true);
        _troll.StrikeDamage(Arg.Do<TrollStrikeDamageContext>(c => seen = c), 12f).Returns(60f);
        var attack = new AttackInformation { CombatDifficultyMultiplier = 0.5f };

        Assert.AreEqual(60f, _sut.TrollStrikeDamage(in attack, CollisionDataFixture.With(inflictedDamage: 12, isColliderAgent: true), 12f));
        Assert.AreEqual(0.5f, seen.DifficultyMultiplier);
        Assert.IsTrue(seen.Roll >= 0f && seen.Roll <= 1f);
    }

    [TestMethod]
    public void TrollStrikeDamage_AHitThatIsNoStrikeOnABody_KeepsTheDamage_AndNeverAsks()
    {
        _troll.Applies(null).Returns(true);

        Assert.AreEqual(12f, _sut.TrollStrikeDamage(new AttackInformation(), CollisionDataFixture.With(), 12f), "an entity: a gate, a wall");
        Assert.AreEqual(12f, _sut.TrollStrikeDamage(new AttackInformation(), CollisionDataFixture.With(isColliderAgent: true, attackBlockedWithShield: true), 12f), "the shield's damage");
        Assert.AreEqual(12f, _sut.TrollStrikeDamage(new AttackInformation(), CollisionDataFixture.With(isColliderAgent: true, isMissile: true), 12f), "a thrown rock");
        Assert.AreEqual(12f, _sut.TrollStrikeDamage(new AttackInformation(), CollisionDataFixture.With(isColliderAgent: true, isAlternativeAttack: true), 12f), "a kick");
        Assert.AreEqual(12f, _sut.TrollStrikeDamage(new AttackInformation(), CollisionDataFixture.With(isColliderAgent: true, chargeVelocity: 3f), 12f), "a charge");
        Assert.AreEqual(12f, _sut.TrollStrikeDamage(new AttackInformation { IsVictimAgentNull = true }, CollisionDataFixture.With(isColliderAgent: true), 12f), "no victim");

        _troll.DidNotReceiveWithAnyArgs().StrikeDamage(default, default);
    }

    [TestMethod]
    public void ShieldDamage_AttackerIsNoListedTroll_NeverAsksForTheShieldsShare()
    {
        _shield.ApplyRuntimeFlagCorrection(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>(), 9f).Returns(9f);

        Assert.AreEqual(9f, _sut.ShieldDamage(new AttackInformation(), 9f));
        _troll.DidNotReceiveWithAnyArgs().ShieldDamage(default, default, default);
    }

    // ---- the race table's damage-taken row ----

    [TestMethod]
    public void RaceDamageTaken_ScalesTheHitByTheVictimRacesMultiplier()
    {
        // No victim character: the race reads as null, which the substitute answers for.
        _race.IncomingDamageMultiplier(null).Returns(0.5f);

        Assert.AreEqual(30f, _sut.RaceDamageTaken(new AttackInformation(), CollisionDataFixture.With(isColliderAgent: true), 60f), 0.0001f);
        Assert.AreEqual(30f, _sut.RaceDamageTaken(new AttackInformation(), CollisionDataFixture.With(isMissile: true), 60f), 0.0001f, "a missile is scaled too");
    }

    [TestMethod]
    public void RaceDamageTaken_AHitAShieldStopped_IsTheShieldsDamage_AndIsLeftAlone()
    {
        _race.IncomingDamageMultiplier(Arg.Any<int?>()).Returns(0.5f);

        Assert.AreEqual(60f, _sut.RaceDamageTaken(new AttackInformation(), CollisionDataFixture.With(attackBlockedWithShield: true), 60f));
        _race.DidNotReceiveWithAnyArgs().IncomingDamageMultiplier(default);
    }

    [DataTestMethod]
    [DataRow(0f)]
    [DataRow(-0.5f)]
    [DataRow(float.NaN)]
    public void RaceDamageTaken_AMultiplierThatIsNotPositive_IsNeverApplied(float multiplier)
    {
        _race.IncomingDamageMultiplier(Arg.Any<int?>()).Returns(multiplier);

        Assert.AreEqual(60f, _sut.RaceDamageTaken(new AttackInformation(), default, 60f));
    }
}
