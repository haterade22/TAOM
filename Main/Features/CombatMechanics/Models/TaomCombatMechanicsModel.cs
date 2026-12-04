using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TAOM.Features.CareerSystem.Abilities;
using TAOM.Features.CareerSystem.Hooks;
using TAOM.Features.CareerSystem.Models;
using TAOM.Features.CombatMechanics.Hooks;
using TAOM.Features.CreatureSiegeRole.Hooks;
using TAOM.Features.RaceAbilities.Hooks;
using TAOM.Features.Refuge;
using TAOM.Features.Refuge.Hooks;
using TAOM.Features.SignatureStrikes;
using TAOM.Features.SignatureStrikes.Hooks;
using TAOM.Features.TroopRoles.Hooks;

namespace TAOM.Features.CombatMechanics.Models;

// CombatMechanics feature. Derives from the CareerSystem model so career passives ride along via inheritance: only ONE AgentApplyDamageModel can be registered. Thin boundary per
// gamemodels.md rule 4: each override is base plus one call per feature, in the order that matters; every feature keeps its extraction, and the hits it declines, in its own
// Hooks/ facade (CombatMechanicsHooks for the six combat services, #737).
public class TaomCombatMechanicsModel : TaomAgentApplyDamageModel
{
    private readonly CombatMechanicsHooks _combat;
    private readonly IRefugeDefenseService _refugeDefense;
    private readonly ISignatureStrikeService _signatureStrikes;
    private readonly ISignatureAgentRoster _signatureRoster;

    public TaomCombatMechanicsModel(
        ICareerAgentStatService careerAgentStatService,
        CombatMechanicsHooks combat,
        IRefugeDefenseService refugeDefense = null,
        ISignatureStrikeService signatureStrikes = null,
        ISignatureAgentRoster signatureRoster = null)
        : base(careerAgentStatService)
    {
        _combat = combat;
        _refugeDefense = refugeDefense;
        _signatureStrikes = signatureStrikes;
        _signatureRoster = signatureRoster;
    }

    // Refuge (#507): defenders of a ready refuge take reduced real-time damage. base runs the career-passive reduction chain first (the parent's override), then the refuge
    // factor rides on top: one service, shared with the auto-resolve path, so the two cannot drift. The source module reached this line with a Harmony postfix on the SAME method
    // TAOM's chain overrides, an accidental and untested ordering; the override makes the order explicit.
    public override float ApplyDamageReductions(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseDamage)
    {
        var result = base.ApplyDamageReductions(in attackInformation, in collisionData, baseDamage);

        result = RefugeDamageHooks.Reduce(_refugeDefense, in attackInformation, result);

        // Creature Bandits (#692, #694): the riderless creatures' damage-taken rules and the bandit trolls' 70%; inert for every other victim.
        result = CreatureBandits.Hooks.CreatureBanditDamage.Reduce(in attackInformation, in collisionData, result);

        // Race Abilities: a soldier standing fast takes less; inert unless his ability is live or he carries a hero aura (#1127). Then the race table's damage-taken row (the trolls' 0.5).
        return _combat.RaceDamageTaken(in attackInformation, in collisionData, RaceAbilityHooks.ReduceDamage(in attackInformation, in collisionData, result));
    }

    // Race Abilities: a raging soldier's melee hits, after the career amplification (the parent's override); then the Troop Roles scale (#1649).
    public override float ApplyDamageAmplifications(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseDamage)
        => TroopRoleHooks.ScaleDamage(in attackInformation, in collisionData, RaceAbilityHooks.AmplifyDamage(in attackInformation, in collisionData, base.ApplyDamageAmplifications(in attackInformation, in collisionData, baseDamage)));

    public override bool IsDamageIgnored(in AttackInformation attackInformation, in AttackCollisionData collisionData)
        => base.IsDamageIgnored(in attackInformation, in collisionData) || TroopRoleHooks.WardsMissile(in attackInformation, in collisionData);
    public override bool DecideMountRearedByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, WeaponComponentData attackerWeapon, in Blow blow)
        => base.DecideMountRearedByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow) || TroopRoleHooks.SetSpearRears(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);
    public override bool CanWeaponKnockback(Agent attackerAgent, WeaponComponentData attackerWeapon, in Blow blow, in AttackCollisionData collisionData)
        => base.CanWeaponKnockback(attackerAgent, attackerWeapon, in blow, in collisionData) || TroopRoleHooks.ReachAllowsKnockback(attackerAgent, attackerWeapon, in blow, in collisionData);
    public override float GetKnockBackPenetration(Agent attackerAgent, WeaponComponentData attackerWeapon, in Blow blow, in AttackCollisionData collisionData)
        => TroopRoleHooks.ReachPenetration(attackerAgent, attackerWeapon, in blow, in collisionData, base.GetKnockBackPenetration(attackerAgent, attackerWeapon, in blow, in collisionData));

    // Creature Siege Role: a creature's melee blow on a castle gate is multiplied after base. Then Troll Strikes: a listed troll's strike on a body is the rolled fixed damage, before the victim's reductions.
    public override float ApplyDamageScaling(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseDamage)
        => TroopRoleHooks.RecklessDamage(in attackInformation, in collisionData, _combat.TrollStrikeDamage(in attackInformation, in collisionData, CreatureSiegeHooks.ScaleGateDamage(in attackInformation, in collisionData, base.ApplyDamageScaling(in attackInformation, in collisionData, baseDamage))));

    // Hero Abilities (#1361): a granted hero's shield-blocked arrow is raised above the shield pass-through threshold, after every other damage step; every other hit is base.
    // The reason it sits here: CombatMechanicsHooks.ShieldPierceFloor.
    public override float ApplyGeneralDamageModifiers(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseDamage)
        => _combat.ShieldPierceFloor(in attackInformation, in collisionData, base.ApplyGeneralDamageModifiers(in attackInformation, in collisionData, baseDamage));

    // Race Abilities first: a defender standing fast holds against every crush-through, a raging swing breaks any block; with neither live it has no opinion and the combat rules
    // decide. The crush context (two skill lookups and a roll) is built only when the combat rules are asked. The player's career counter (#769 E10) applies after the whole
    // chain: it can turn any crush-through, a troll's included, into a hold for the leader's own troops, and never turns a hold into a crush.
    public override bool DecideCrushedThrough(Agent attackerAgent, Agent defenderAgent, float totalAttackEnergy, Agent.UsageDirection attackDirection, StrikeType strikeType, WeaponComponentData defendItem, bool isPassiveUsageHit)
        => CareerTroopHooks.ApplyCrushHold(AgentStatService, defenderAgent, RaceAbilityHooks.CrushVerdict(attackerAgent, defenderAgent, strikeType, isPassiveUsageHit)
           ?? _combat.CrushThrough(attackerAgent, defenderAgent, totalAttackEnergy, attackDirection, strikeType, defendItem, isPassiveUsageHit)
           ?? base.DecideCrushedThrough(attackerAgent, defenderAgent, totalAttackEnergy, attackDirection, strikeType, defendItem, isPassiveUsageHit));

    // Troll Strikes first (a listed troll's sweep and crushed blocks), then a listed creature's cleave, then Cleaving Blows for a human's two-handed swing, then the engine's own carry.
    public override float CalculateRemainingMomentum(float originalMomentum, in Blow b, in AttackCollisionData collisionData, Agent attacker, Agent victim, in MissionWeapon attackerWeapon, bool isCrushThrough)
        => _combat.TrollStrikeMomentum(originalMomentum, in b, in collisionData, attacker, victim, isCrushThrough)
           ?? _combat.CleaveMomentum(attacker, originalMomentum, in collisionData)
           ?? _combat.CleavingBlowMomentum(originalMomentum, in b, in collisionData, attacker, victim, in attackerWeapon, isCrushThrough)
           ?? base.CalculateRemainingMomentum(originalMomentum, in b, in collisionData, attacker, victim, in attackerWeapon, isCrushThrough);

    public override void DecideWeaponCollisionReaction(in Blow registeredBlow, in AttackCollisionData collisionData, Agent attacker, Agent defender, in MissionWeapon attackerWeapon, bool isFatalHit, bool isShruggedOff, float momentumRemaining, out MeleeCollisionReaction colReaction)
    {
        base.DecideWeaponCollisionReaction(in registeredBlow, in collisionData, attacker, defender, in attackerWeapon, isFatalHit, isShruggedOff, momentumRemaining, out colReaction);
        colReaction = _combat.CollisionReaction(attacker, momentumRemaining, in registeredBlow, in collisionData, colReaction);
        colReaction = _combat.CleavingBlowReaction(in registeredBlow, in collisionData, attacker, defender, in attackerWeapon, momentumRemaining, colReaction);
    }

    // Base = vanilla stagger threshold (which re-enters our CalculateStaggerThresholdDamage via the registered model) + career shrug-off passives; then creature unstoppability;
    // then Race Abilities: a berserker or a dwarf standing fast does not flinch at a weapon or missile hit while his ability is live (a horse charge never asks, and a kick or
    // bash still knocks back).
    public override bool DecideAgentShrugOffBlow(Agent victimAgent, in AttackCollisionData collisionData, in Blow blow)
        => base.DecideAgentShrugOffBlow(victimAgent, in collisionData, in blow)
           || _combat.IsUnstoppable(victimAgent, in collisionData)
           || RaceAbilityHooks.ShrugsOff(victimAgent);

    public override float CalculateStaggerThresholdDamage(Agent defenderAgent, in Blow blow)
        => TroopRoleHooks.StaggerThreshold(defenderAgent, _combat.StaggerThreshold(defenderAgent, base.CalculateStaggerThresholdDamage(defenderAgent, in blow)));

    // SignatureStrikes (#605) first: a signature hero's slam floors the struck agent regardless of the sweet spot. Then a troop role's charge (#1649) and stun (#1690), then the charge rules,
    // which own horse charges only, then Hammerhand (#895), which adds a knockdown to a shield bash or kick, then Troll Strikes, which floors the man a listed troll's weapon
    // hits hard; every other hit is base. Each facade declines the others' hits, so their order here changes no verdict.
    public override bool DecideAgentKnockedDownByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, WeaponComponentData attackerWeapon, in Blow blow)
        => SignatureStrikeVerdicts.Decide(_signatureStrikes, _signatureRoster, attackerAgent, victimAgent, in collisionData, in blow, knockdown: true)
           ?? TroopRoleHooks.Knockdown(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow)
           ?? _combat.ChargeKnockdown(attackerAgent, victimAgent, in collisionData, in blow)
           ?? _combat.ShieldBashKnockdown(attackerAgent, victimAgent, in collisionData, attackerWeapon)
           ?? _combat.TrollStrikeKnockDown(attackerAgent, victimAgent, in collisionData, in blow)
           ?? base.DecideAgentKnockedDownByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);

    // Vanilla knocks back every kick or bash (MissionCombatMechanicsHelper :63-66) and, when its damage beats the victim's resistance, a head-to-shoulders weapon hit that is a
    // missile, a crush-through or a WideGrip thrust, unless the weapon carries CanKnockDown as Sauron's mace does (v1.5.7 SandboxAgentApplyDamageModel.CanWeaponKnockback
    // :557-572); an ordinary swing never. This override adds two trues: a signature strike whose profile sets knockBack (Sauron's sweep, the Nine's scream) and a Troll Strikes
    // blow. Horse charges and every other hit stay base (the 0.7-dot glancing gate is untouched).
    public override bool DecideAgentKnockedBackByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, WeaponComponentData attackerWeapon, in Blow blow)
        => SignatureStrikeVerdicts.Decide(_signatureStrikes, _signatureRoster, attackerAgent, victimAgent, in collisionData, in blow, knockdown: false)
           ?? _combat.TrollStrikeKnockBack(attackerAgent, victimAgent, in collisionData, in blow)
           ?? base.DecideAgentKnockedBackByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);

    // The engine asks about a rider's seat in place of a knock-back or knockdown (Mission.cs:5619-5623, v1.5.7), so Troll Strikes unhorses a rider here; every other hit is base.
    public override bool DecideAgentDismountedByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, WeaponComponentData attackerWeapon, in Blow blow)
        => _combat.TrollStrikeDismount(attackerAgent, victimAgent, in collisionData, in blow) ?? base.DecideAgentDismountedByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);

    public override void DecideMissileWeaponFlags(Agent attackerAgent, in MissionWeapon missileWeapon, ref WeaponFlags missileWeaponFlags)
    {
        // Base first — preserves the vanilla Javelin + Impale perk grant.
        base.DecideMissileWeaponFlags(attackerAgent, in missileWeapon, ref missileWeaponFlags);
        missileWeaponFlags = _combat.PenetrationFlags(attackerAgent, in missileWeapon, missileWeaponFlags);
    }

    public override float CalculateShieldDamage(in AttackInformation attackInformation, float baseDamage)
        => TroopRoleHooks.ShieldDamage(in attackInformation, _combat.ShieldDamage(in attackInformation, base.CalculateShieldDamage(in attackInformation, baseDamage)));

    // Master off = exactly pre-feature behavior; the gate and its reason: CombatMechanicsHooks.HorseChargePenetration.
    public override float GetHorseChargePenetration()
        => _combat.HorseChargePenetration() ?? base.GetHorseChargePenetration();
}
