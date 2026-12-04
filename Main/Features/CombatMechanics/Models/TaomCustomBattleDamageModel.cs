using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TAOM.Features.CombatMechanics.Hooks;
using TAOM.Features.CreatureBandits.Hooks;
using TAOM.Features.CreatureSiegeRole.Hooks;
using TAOM.Features.FordsOfWar.Hooks;
using TAOM.Features.LongDefeat.Hooks;
using TAOM.Features.RaceAbilities.Hooks;
using TAOM.Features.SignatureStrikes;
using TAOM.Features.SignatureStrikes.Hooks;
using TAOM.Features.TroopRoles.Hooks;

namespace TAOM.Features.CombatMechanics.Models;

// Custom Battle's twin of TaomCombatMechanicsModel (#788). Custom Battle installs the engine's CustomAgentApplyDamageModel (CustomGame.InitializeGameModels) and the
// campaign model derives from SandboxAgentApplyDamageModel, which throws on a mounted hit outside a campaign (it reads Campaign.Current for the riding penalty), so
// this extends the Custom Battle base and carries every rule that does not need a hero or a party: the same hooks, the same facade and the same order of calls as
// the campaign model, base first wherever the campaign model is. SubModule.RegisterCustomBattleModels adds it on a BasicGameStarter; no feature module declares this
// slot, because the module step runs after that one and the last model added wins.
//
// Campaign-only, so absent here: the career passives (TaomAgentApplyDamageModel reads heroes, which Custom Battle does not have) and the Refuge reduction (reads the
// defender's party). Only here: the Fords of War army upgrades, hero factors and pierce rule against cavalry, and the Long Defeat damage factors (the wave's, and
// the boons' damage and damage taken), each a Custom Game mode's own and inert in any other battle. Where the Custom Battle base answers differently from SandBox's
// (the stagger threshold, the crush-through flag test, the shield damage factor and the missile flags), TAOM's delegate sits on the Custom Battle answer, as the
// campaign's sits on SandBox's: docs/features/combat-mechanics.md, "Custom Battle".
public class TaomCustomBattleDamageModel : CustomAgentApplyDamageModel
{
    private readonly CombatMechanicsHooks _combat;
    private readonly ISignatureStrikeService _signatureStrikes;
    private readonly ISignatureAgentRoster _signatureRoster;

    public TaomCustomBattleDamageModel(
        CombatMechanicsHooks combat,
        ISignatureStrikeService signatureStrikes = null,
        ISignatureAgentRoster signatureRoster = null)
    {
        _combat = combat;
        _signatureStrikes = signatureStrikes;
        _signatureRoster = signatureRoster;
    }

    // Creature Bandits (#692, #694) then hero auras and hero-ability buffs, after the engine's banner reductions; inert for every other victim. Then the race table's damage-taken row (the trolls' 0.5).
    public override float ApplyDamageReductions(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseDamage)
    {
        var result = base.ApplyDamageReductions(in attackInformation, in collisionData, baseDamage);

        result = CreatureBanditDamage.Reduce(in attackInformation, in collisionData, result);

        result = _combat.RaceDamageTaken(in attackInformation, in collisionData, RaceAbilityHooks.ReduceDamage(in attackInformation, in collisionData, result));

        return LongDefeatCombatHooks.Reduce(in attackInformation, in collisionData, FordsUpgradeHooks.Reduce(in attackInformation, in collisionData, result));
    }

    // Hero auras and hero-ability buffs: melee and ranged hits. The engine's Custom Battle model reads no driven-property damage bonus (banner effects only), which is why
    // the damage bonus rides this model rather than the stat bag.
    public override float ApplyDamageAmplifications(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseDamage)
        => TroopRoleHooks.ScaleDamage(in attackInformation, in collisionData,
            LongDefeatCombatHooks.Amplify(in attackInformation, in collisionData, FordsUpgradeHooks.Amplify(in attackInformation, in collisionData,
                RaceAbilityHooks.AmplifyDamage(in attackInformation, in collisionData,
                    base.ApplyDamageAmplifications(in attackInformation, in collisionData, baseDamage)))));

    /// <summary>Troop Roles (#1649): a shield-bearer's missile ward. The Custom Battle base ignores nothing (CustomAgentApplyDamageModel.cs:13-16).</summary>
    public override bool IsDamageIgnored(in AttackInformation attackInformation, in AttackCollisionData collisionData) => base.IsDamageIgnored(in attackInformation, in collisionData) || TroopRoleHooks.WardsMissile(in attackInformation, in collisionData);

    /// <summary>Troop Roles (#1652 slice 10): a still spearman's chance to rear a charging mount, after the engine's own WideGrip rule.</summary>
    public override bool DecideMountRearedByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, WeaponComponentData attackerWeapon, in Blow blow) => base.DecideMountRearedByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow) || TroopRoleHooks.SetSpearRears(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);

    /// <summary>Troop Roles (#1652 slice 10): a polearm thrust with a reach may push a man back, after the engine's own rule (CustomAgentApplyDamageModel.cs:172-187).</summary>
    public override bool CanWeaponKnockback(Agent attackerAgent, WeaponComponentData attackerWeapon, in Blow blow, in AttackCollisionData collisionData) => base.CanWeaponKnockback(attackerAgent, attackerWeapon, in blow, in collisionData) || TroopRoleHooks.ReachAllowsKnockback(attackerAgent, attackerWeapon, in blow, in collisionData);

    /// <summary>Troop Roles (#1652 slice 10): the reach's penetration on top of the engine's, which is 0 here (CustomAgentApplyDamageModel.cs:226-229), for a polearm thrust that hit with the tip.</summary>
    public override float GetKnockBackPenetration(Agent attackerAgent, WeaponComponentData attackerWeapon, in Blow blow, in AttackCollisionData collisionData) => TroopRoleHooks.ReachPenetration(attackerAgent, attackerWeapon, in blow, in collisionData, base.GetKnockBackPenetration(attackerAgent, attackerWeapon, in blow, in collisionData));

    // Creature Siege Role: a creature's melee blow on a castle gate is multiplied after base. Then Troll Strikes: a listed troll's strike on a body is the rolled fixed damage, before the victim's reductions.
    public override float ApplyDamageScaling(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseDamage)
        => TroopRoleHooks.RecklessDamage(in attackInformation, in collisionData, _combat.TrollStrikeDamage(in attackInformation, in collisionData,
            CreatureSiegeHooks.ScaleGateDamage(in attackInformation, in collisionData, base.ApplyDamageScaling(in attackInformation, in collisionData, baseDamage))));

    // Hero Abilities (#1361): the shield-pierce floor, as in the campaign model. The Custom Battle base returns its input (CustomAgentApplyDamageModel.cs:106-109),
    // so every other hit keeps its damage.
    public override float ApplyGeneralDamageModifiers(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseDamage)
        => _combat.ShieldPierceFloor(in attackInformation, in collisionData, base.ApplyGeneralDamageModifiers(in attackInformation, in collisionData, baseDamage));

    // A held block (#1727) around the frenzy, the combat rules and the engine's own: Custom Battle's base crushes through only for a CanCrushThrough weapon swung overhead with
    // energy above 58 (x1.2 against a shield); a combat rule that answers wins.
    public override bool DecideCrushedThrough(Agent attackerAgent, Agent defenderAgent, float totalAttackEnergy, Agent.UsageDirection attackDirection, StrikeType strikeType, WeaponComponentData defendItem, bool isPassiveUsageHit)
        => TroopRoleHooks.HoldBlock(attackerAgent, defenderAgent, TroopRoleHooks.FrenzyCrush(attackerAgent, strikeType, isPassiveUsageHit)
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

    // Base = the engine's stagger check (which asks our CalculateStaggerThresholdDamage through the registered model); then creature unstoppability; then hero
    // auras and hero-ability buffs: a soldier carrying ShrugOffBlows does not flinch at a weapon or missile hit.
    public override bool DecideAgentShrugOffBlow(Agent victimAgent, in AttackCollisionData collisionData, in Blow blow)
        => base.DecideAgentShrugOffBlow(victimAgent, in collisionData, in blow)
           || _combat.IsUnstoppable(victimAgent, in collisionData)
           || RaceAbilityHooks.ShrugsOff(victimAgent);

    // The per-race multiplier scales Custom Battle's flat managed-parameter threshold, where the campaign scales SandBox's perk-adjusted one.
    public override float CalculateStaggerThresholdDamage(Agent defenderAgent, in Blow blow)
        => TroopRoleHooks.StaggerThreshold(defenderAgent, _combat.StaggerThreshold(defenderAgent, base.CalculateStaggerThresholdDamage(defenderAgent, in blow)));

    // SignatureStrikes (#605) first, then a troop role's charge (#1649) and stun (#1690), the charge rules (horse charges only), Hammerhand (#895, a shield bash or kick), Troll Strikes (a listed troll's hard weapon hit), then the engine's.
    public override bool DecideAgentKnockedDownByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, WeaponComponentData attackerWeapon, in Blow blow)
        => SignatureStrikeVerdicts.Decide(_signatureStrikes, _signatureRoster, attackerAgent, victimAgent, in collisionData, in blow, knockdown: true)
           ?? TroopRoleHooks.Knockdown(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow)
           ?? _combat.ChargeKnockdown(attackerAgent, victimAgent, in collisionData, in blow)
           ?? _combat.ShieldBashKnockdown(attackerAgent, victimAgent, in collisionData, attackerWeapon)
           ?? _combat.TrollStrikeKnockDown(attackerAgent, victimAgent, in collisionData, in blow)
           ?? base.DecideAgentKnockedDownByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);

    // The two trues this adds: a signature strike whose profile sets knockBack and a Troll Strikes blow; every other hit is the engine's.
    public override bool DecideAgentKnockedBackByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, WeaponComponentData attackerWeapon, in Blow blow)
        => SignatureStrikeVerdicts.Decide(_signatureStrikes, _signatureRoster, attackerAgent, victimAgent, in collisionData, in blow, knockdown: false)
           ?? _combat.TrollStrikeKnockBack(attackerAgent, victimAgent, in collisionData, in blow)
           ?? base.DecideAgentKnockedBackByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);

    // The engine asks about a rider's seat in place of a knock-back or knockdown (Mission.cs:5619-5623, v1.5.7), so Troll Strikes unhorses a rider here; every other hit is the engine's.
    public override bool DecideAgentDismountedByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, WeaponComponentData attackerWeapon, in Blow blow)
        => _combat.TrollStrikeDismount(attackerAgent, victimAgent, in collisionData, in blow) ?? base.DecideAgentDismountedByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);

    // The Custom Battle base grants no flag (it has no Impale perk), so the shield-penetration lists start from the weapon's own.
    public override void DecideMissileWeaponFlags(Agent attackerAgent, in MissionWeapon missileWeapon, ref WeaponFlags missileWeaponFlags)
    {
        base.DecideMissileWeaponFlags(attackerAgent, in missileWeapon, ref missileWeaponFlags);
        missileWeaponFlags = _combat.PenetrationFlags(attackerAgent, in missileWeapon, missileWeaponFlags);
    }

    // The Custom Battle base multiplies by 1.25 and applies the banner reduction; the runtime correction rides on that result.
    public override float CalculateShieldDamage(in AttackInformation attackInformation, float baseDamage)
        => TroopRoleHooks.ShieldDamage(in attackInformation, _combat.ShieldDamage(in attackInformation, base.CalculateShieldDamage(in attackInformation, baseDamage)));

    // Master off = the engine's own value (0.4 in Custom Battle too): the gate and its reason are in CombatMechanicsHooks.HorseChargePenetration.
    public override float GetHorseChargePenetration()
        => _combat.HorseChargePenetration() ?? base.GetHorseChargePenetration();
}
