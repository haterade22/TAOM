using TAOM.Features.CombatMechanics;
using TAOM.Features.CombatMechanics.Hooks;
using TAOM.Features.CreatureBandits.Hooks;
using TAOM.Features.CreatureSiegeRole.Hooks;
using TAOM.Features.CultureDoctrine.Hooks;
using TAOM.Features.HeroAbilities.Hooks;
using TAOM.Features.LongDefeat.Hooks;
using TAOM.Features.RaceAbilities.Hooks;
using TAOM.Features.Stamina.Hooks;
using TAOM.Features.WeaponChoice.Hooks;
using TAOM.Features.TroopRoles.Hooks;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.CultureDoctrine.Models;

/// <summary>
/// Custom Battle: the culture's aggression profile as a post-pass on
/// <c>CustomBattleAgentStatCalculateModel.UpdateAgentStats</c>. The campaign's slot is
/// <c>TaomAgentStatCalculateModel</c> (CareerSystem), which carries the same post-pass beside
/// the career and creature rules; this one exists so the Custom Battle A/B measures the melee
/// tier too. The #892 horse-stand polearm favour is a second post-pass here, right after the
/// aggression one, for the same reason. It also carries the per-culture mount charge multiplier (#610), so a Custom Battle
/// cavalry smoke sees the same numbers a campaign battle does.
///
/// The multiplier rides <c>InitializeAgentStats</c>, not <c>UpdateAgentStats</c>: the Custom
/// Battle base writes <c>MountChargeDamage</c> once, at spawn, in <c>InitializeAgentStats</c>
/// (v1.5.3 <c>CustomBattleAgentStatCalculateModel.cs:48</c>) and its <c>UpdateHorseStats</c>
/// never rewrites it, so a multiply on every update would compound. The Sandbox model rewrites
/// the property on every call (<c>SandboxAgentStatCalculateModel.cs:1280</c>), which is why the
/// campaign model multiplies from <c>UpdateAgentStats</c> instead. Consequence here: the factor
/// follows the rider the horse spawned with; a mid-battle remount by another culture keeps it.
/// </summary>
public class TaomCustomBattleAgentStatCalculateModel : CustomBattleAgentStatCalculateModel
{
    private readonly ICultureAggressionService _aggression;
    private readonly IChargeDamageService? _chargeDamage;

    public TaomCustomBattleAgentStatCalculateModel(ICultureAggressionService aggression, IChargeDamageService? chargeDamage = null)
    {
        _aggression = aggression;
        _chargeDamage = chargeDamage;
    }

    public override void InitializeAgentStats(Agent agent, Equipment spawnEquipment, AgentDrivenProperties agentDrivenProperties, AgentBuildData agentBuildData)
    {
        base.InitializeAgentStats(agent, spawnEquipment, agentDrivenProperties, agentBuildData);
        if (_chargeDamage != null)
            MountChargeDamageApplier.Apply(agent, agentDrivenProperties, _chargeDamage);
        // The Long Defeat's hide affix raises an attacker's armour once, here at spawn; inert outside its armed mission.
        LongDefeatStatHooks.InitializeArmour(agent, agentDrivenProperties, agentBuildData);
    }

    public override void UpdateAgentStats(Agent agent, AgentDrivenProperties agentDrivenProperties)
    {
        base.UpdateAgentStats(agent, agentDrivenProperties);
        AgentAggressionApplier.Apply(agentDrivenProperties, _aggression.Profile(AgentAggressionApplier.CultureOf(agent)));
        StandWeaponFavor.Apply(agent, agentDrivenProperties, _aggression.StandPolearmFavor);
        WeaponChoiceHooks.ApplyStats(agent, agentDrivenProperties);
        TroopRoleHooks.ApplyStats(agent, agentDrivenProperties);
        // Race Abilities: the same post-pass as the campaign slot, so a Custom Battle shows the live ability.
        RaceAbilityHooks.ApplyStats(agent, agentDrivenProperties);
        // Stamina (#1497): the same post-pass as the campaign slot; without it stamina does nothing in a Custom Battle.
        StaminaHooks.ApplyStats(agent, agentDrivenProperties);
        // Long Defeat: the wave's stat affixes, applied on top of the abilities' result; inert outside its armed mission.
        LongDefeatStatHooks.UpdateStats(agent, agentDrivenProperties);
        // Hero Abilities (#1361): a ranged hero's zero aim error, last so no later multiply or write undoes it; inert for
        // any agent the gated host has not listed.
        HeroRangedHooks.ApplyStats(agent, agentDrivenProperties);
    }

    // Race Abilities: a live ability's knockdown, knock-back and dismount resistance, as in the campaign slot, then a troop role's (#1652 slice 4).
    public override float GetKnockDownResistance(Agent agent, StrikeType strikeType = StrikeType.Invalid)
        => TroopRoleHooks.KnockDownResistance(agent, RaceAbilityHooks.KnockDownResistance(agent, base.GetKnockDownResistance(agent, strikeType)));

    public override float GetKnockBackResistance(Agent agent)
        => TroopRoleHooks.KnockBackResistance(agent, RaceAbilityHooks.KnockBackResistance(agent, base.GetKnockBackResistance(agent)));

    public override float GetDismountResistance(Agent agent)
        => TroopRoleHooks.DismountResistance(agent, RaceAbilityHooks.DismountResistance(agent, base.GetDismountResistance(agent)));

    // Creature Siege Role: the same +Infinity detachment cost as the campaign slot, so a Custom Battle siege keeps its creatures
    // off the siege engines, ladders and towers too. Neither engine base overrides it (banner bearers: 10, else 1).
    public override float GetDetachmentCostMultiplierOfAgent(Agent agent, IDetachment detachment)
        => CreatureSiegeHooks.DetachmentCost(agent, base.GetDetachmentCostMultiplierOfAgent(agent, detachment));

    // Creature Bandits (#692): a riderless creature is nobody's mount. AI soldiers look for loose mounts to ride and
    // ask this first (v1.5.3 HumanAIComponent.cs:302). The campaign slot locks creatures by Monster
    // (TaomAgentStatCalculateModel); this slot had no lock, and the creature spikes run in Custom Battle.
    public override bool CanAgentRideMount(Agent agent, Agent targetMount)
        => !CreatureBanditAgents.RefusesRider(targetMount) && base.CanAgentRideMount(agent, targetMount);
}
