using TAOM.Adapters;
using TAOM.Features.CreatureBandits.Hooks;
using TAOM.Features.CultureDoctrine.Hooks;
using TAOM.Features.LongDefeat.Hooks;
using TAOM.Features.RaceAbilities.Hooks;
using TAOM.Features.SeatOfSeeing;
using TAOM.Features.TroopRoles.Hooks;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.CultureDoctrine.Models;

/// <summary>
/// Custom Battle (and the editor's test battle): the same two seams as
/// <see cref="TaomBattleMoraleModel"/> over <c>CustomBattleMoraleModel</c>, so the A/B in Custom
/// Battle measures the morale doctrine too. <c>CustomGame</c> adds its models before calling
/// the submodules' <c>OnGameStart</c> (the same shape as <c>EditorGame.cs:17-19</c>), where this
/// one is added after them.
/// </summary>
public class TaomCustomBattleMoraleModel : CustomBattleMoraleModel
{
    private readonly ICultureMoraleService _morale;

    public TaomCustomBattleMoraleModel(ICultureMoraleService morale)
    {
        _morale = morale;
    }

    // Creature Bandits (#692): a creature bandit never panics, whatever its morale. Hero auras (#1127) and hero-ability
    // buffs (#1359): nor does a soldier while an aura or buff holds a morale floor. A Long Defeat attacker never panics either (#1079). Nor does the hero while he fights
    // on in the Seat of Seeing.
    public override bool CanPanicDueToMorale(Agent agent)
        => !SeatPresence.RefusesPanic(agent.IsMainAgent) && !LongDefeatMorale.HoldsAttacker(agent) && !CreatureBanditAgents.RefusesMoralePanic(agent)
           && !RaceAbilityHooks.HoldsNerve(agent) && !TroopRoleHooks.HoldsNerve(agent) && base.CanPanicDueToMorale(agent) && _morale.CanPanic(AgentAggressionApplier.CultureOf(agent), TroopTier.Of(agent.Character));

    public override float GetEffectiveInitialMorale(Agent agent, float baseMorale)
        => _morale.InitialMorale(AgentAggressionApplier.CultureOf(agent), TroopTier.Of(agent.Character), base.GetEffectiveInitialMorale(agent, baseMorale));

    /// <summary>
    /// Morale sway (#1652 slices 5 and 6): what a death costs the dying soldier's friends and gives the killer's side, scaled by the two cultures' sway rows
    /// and the dying side's numbers. One expression over the engine's answer, gated by Troop Roles only: the Culture Doctrine's switches play no part.
    /// </summary>
    public override (float affectedSideMaxMoraleLoss, float affectorSideMaxMoraleGain) CalculateMaxMoraleChangeDueToAgentIncapacitated(Agent affectedAgent, AgentState affectedAgentState, Agent affectorAgent, in KillingBlow killingBlow)
        => TroopRoleHooks.IncapacitatedMorale(base.CalculateMaxMoraleChangeDueToAgentIncapacitated(affectedAgent, affectedAgentState, affectorAgent, in killingBlow), affectedAgent, affectorAgent);

    /// <summary>Fearless beasts: neither engine death morale nor any fear drain through the model moves his morale.</summary>
    public override float CalculateMoraleChangeToCharacter(Agent agent, float maxMoraleChange)
        => TroopRoleHooks.IsFearless(agent) ? 0f : base.CalculateMoraleChangeToCharacter(agent, maxMoraleChange);
}
