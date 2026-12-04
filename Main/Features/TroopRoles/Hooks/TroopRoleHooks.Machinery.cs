using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// The war machine's ram (#1670 slice 3). A horse charge reaches the damage model from <c>Mission.ChargeDamageCallback</c> (Mission.cs:6095-6128, v1.5.7), which
/// always asks <c>GetAttackCollisionResults</c> once its invulnerable and friendly gates pass (Mission.cs:6101); only <c>CalculateDamage</c> inside it waits for a
/// charge damage above zero (Mission.cs:6534). The charge's attacker is the mount, and
/// <c>AttackInformation.AttackerRiderAgentCharacter</c> is the mount's rider (AttackInformation.cs:357-361). Both the ram and the mount weakness also need the
/// mount itself to stand on a war machine's item (review L5-1), so they follow the chariot and not the man. <see cref="ScaleDamage"/> sends every horse charge
/// here before its decline. A horse charge never reaches the weapon traits, because the decline still holds it: <see cref="ChargeKnockdown"/> and
/// <see cref="WardsMissile"/> share that decline, so a ram adds no knockdown roll of its own and no ward.
/// <para>
/// The ram is the first TAOM step a horse charge meets after the amplifications before it: in the campaign the Sandbox amplifications (the riding perks on a horse
/// charge), the career amplification and RaceAbilityHooks.AmplifyDamage, which skips a horse charge; in Custom Battle the base banner effects on a charge
/// (IncreasedChargeDamage, DecreasedChargeDamage), RaceAbilityHooks.AmplifyDamage, the Fords of War and Long Defeat amplifications. The steps after it, which act on the larger
/// number, in the campaign model (TaomCombatMechanicsModel): Scaling, where the Sandbox sally-out factor is for siege weapons only, CreatureSiegeHooks.ScaleGateDamage
/// acts on a gate alone and TrollStrikeDamage skips a horse charge; Reductions, where the Sandbox reductions read the rider's character for a mount victim (the
/// SureFooted and Braced perks on a horse charge), then the career reduction, RefugeDamageHooks.Reduce,
/// CreatureBanditDamage.Reduce, RaceAbilityHooks.ReduceDamage (it skips a mount victim) and RaceDamageTaken (a troll takes half); then the general modifiers, the
/// Sandbox DamageMultiplierBonus of the attacker agent (the mount, for a charge), and ShieldPierceFloor, which acts on a shield-blocked missile alone. In the
/// Custom Battle model (TaomCustomBattleDamageModel): the same Scaling, then Reductions (the base ranged banner for consumables, CreatureBanditDamage, RaceAbilityHooks.ReduceDamage,
/// RaceDamageTaken, FordsUpgradeHooks.Reduce and LongDefeatCombatHooks.Reduce), then the base general modifiers and ShieldPierceFloor. The engine then clamps the
/// damage at zero. After the model, the callback asks <c>DecideAgentKnockedBackByBlow</c> (Mission.cs:6114) and <c>DecideAgentKnockedDownByBlow</c> (Mission.cs:6122):
/// Signature Strikes and <see cref="ChargeKnockdown"/> decline a horse charge, and the charge rules' ChargeKnockdownService reads the blow's damage, so a ram makes
/// its weight branch floor a man more often.
/// </para>
/// <para>
/// The mount weakness is the other blow this slice raises: a missile at a mount takes it in <see cref="ScaleDamage"/>, the last step of
/// ApplyDamageAmplifications in both models. The steps after it, in the campaign model: Scaling, where the Sandbox sally-out factor is for siege weapons only,
/// CreatureSiegeHooks.ScaleGateDamage acts on a gate alone and TrollStrikeDamage skips a missile (CombatMechanicsHooks.cs:275-276); Reductions, where the Sandbox
/// reductions read the rider's character for a mount victim (SandboxAgentApplyDamageModel.cs:354, v1.5.7: the ranged perks and the DecreasedRangedAttackDamage banner
/// for a consumable), then the career reduction, whose victim is the rider (TaomAgentApplyDamageModel.GetVictimAgent), RefugeDamageHooks.Reduce (the rider's origin),
/// CreatureBanditDamage.Reduce, RaceAbilityHooks.ReduceDamage (it skips a mount victim, RaceAbilityService.Reduce) and RaceDamageTaken, which reads the victim agent's
/// own character, the mount's (CombatMechanicsHooks.cs:323); then the general modifiers, the Sandbox DamageMultiplierBonus of the shooter (and his throwing bonus for
/// a thrown weapon, SandboxAgentApplyDamageModel.cs:445-468), and ShieldPierceFloor, which acts on a shield-blocked missile alone, a blow the hook declines. In the
/// Custom Battle model: the same Scaling, then Reductions (the base DecreasedRangedAttackDamage banner and the naval AI arrow factor for a consumable, CustomAgentApplyDamageModel.cs:77-104,
/// CreatureBanditDamage, RaceAbilityHooks.ReduceDamage, RaceDamageTaken, FordsUpgradeHooks.Reduce with the rider's defence and FordsPierceHooks.Factor, and
/// LongDefeatCombatHooks.Reduce with the rider's factor), then the base general modifiers, which return their input, and ShieldPierceFloor. Each of these steps
/// multiplies the damage it is given, so the raised number keeps its share to the end. The one exception is FordsUpgradeHooks.Reduce, which sets a Fords tower's
/// shot at its own side to 0 (FordsUpgradeHooks.cs:102-106).
/// </para>
/// </summary>
public static partial class TroopRoleHooks
{
    /// <summary>
    /// The ram of a horse charge: unchanged for a charge that hit no agent, was blocked with a shield, came from no mount, whose mount's rider has no ram, or whose
    /// mount is no war machine's (review L5-1). The attacker agent of a horse charge is the mount itself (AttackInformation.cs:163, 334), so its item is read only
    /// after the rider's ram, once per such charge. Only a war machine's charge is counted.
    /// </summary>
    internal static float RamCharge(TroopRoleRuntime runtime, in AttackInformation attack, in AttackCollisionData collision, float damage)
    {
        if (attack.IsVictimAgentNull || collision.AttackBlockedWithShield || !attack.IsAttackerAgentMount)
            return damage;
        var rider = runtime.ProfileOf(attack.AttackerRiderAgentCharacter).Traits;
        if (!(rider.RamChargePercent > 0f))
            return damage;
        var warMachine = runtime.IsWarMachineMount(attack.AttackerAgent);
        var scaled = runtime.Service.RamDamage(rider, warMachine, damage);
        if (warMachine)
            runtime.Telemetry.CountBlow(DamageRules.Ram, scaled != damage);
        return scaled;
    }
}
