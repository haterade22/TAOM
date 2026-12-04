using SandBox.GameComponents;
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
/// Campaign battles: the culture's morale doctrine over <c>SandboxBattleMoraleModel</c>. Two
/// seams, both thin (gamemodels.md rule 4): <c>CanPanicDueToMorale</c>, which
/// <c>CommonAIComponent.CanPanic</c> asks on the worker tick before raising the panic flag
/// (`CommonAIComponent.cs:174-176`), and <c>GetEffectiveInitialMorale</c>, which
/// <c>InitializeMorale</c> asks once per soldier (`:69-75`). Vanilla's own answer is kept as the
/// gate: a soldier vanilla would not let panic (the Loyalty and Honor perk) still cannot, and a
/// culture that never routs makes it false for everyone else. Registered last in
/// <c>SubModule.OnGameStart</c>, so <c>MissionGameModels</c> resolves this one.
/// </summary>
public class TaomBattleMoraleModel : SandboxBattleMoraleModel
{
    private readonly ICultureMoraleService _morale;

    public TaomBattleMoraleModel(ICultureMoraleService morale)
    {
        _morale = morale;
    }

    // Creature Bandits (#692): a creature bandit never panics, whatever its morale. Race Abilities: nor does a
    // soldier while his ability or a hero aura (#1127) holds a morale floor (Berserk, Iron Discipline, Stand Fast and others). Seat of Seeing: nor does the hero
    // while he fights on in the Seat; a refused panic sets morale to 0.01 and carries on (CommonAIComponent.cs:84-93). A story mission
    // hosted in a campaign runs the Long Defeat's waves, which end only when no attacker stands, so its attackers never panic either;
    // the hold is inert outside the mission that armed it.
    public override bool CanPanicDueToMorale(Agent agent)
        => !SeatPresence.RefusesPanic(agent.IsMainAgent) && !LongDefeatMorale.HoldsAttacker(agent) && !CreatureBanditAgents.RefusesMoralePanic(agent)
           && !RaceAbilityHooks.HoldsNerve(agent) && !TroopRoleHooks.HoldsNerve(agent) && base.CanPanicDueToMorale(agent) && _morale.CanPanic(AgentAggressionApplier.CultureOf(agent), TroopTier.Of(agent.Character));

    public override float GetEffectiveInitialMorale(Agent agent, float baseMorale)
        => _morale.InitialMorale(AgentAggressionApplier.CultureOf(agent), TroopTier.Of(agent.Character), base.GetEffectiveInitialMorale(agent, baseMorale));

    /// <summary>
    /// Morale sway (#1652 slices 5 and 6): what a death costs the dying soldier's friends and gives the killer's side, scaled by the two cultures' sway rows,
    /// the dying side's numbers and the killer's terror (#1720). One expression over the engine's answer, gated by Troop Roles only: the Culture Doctrine's switches play no part.
    /// </summary>
    public override (float affectedSideMaxMoraleLoss, float affectorSideMaxMoraleGain) CalculateMaxMoraleChangeDueToAgentIncapacitated(Agent affectedAgent, AgentState affectedAgentState, Agent affectorAgent, in KillingBlow killingBlow)
        => TroopRoleHooks.IncapacitatedMorale(base.CalculateMaxMoraleChangeDueToAgentIncapacitated(affectedAgent, affectedAgentState, affectorAgent, in killingBlow), affectedAgent, affectorAgent);

    /// <summary>Fearless beasts: neither engine death morale nor any fear drain through the model moves his morale.</summary>
    public override float CalculateMoraleChangeToCharacter(Agent agent, float maxMoraleChange)
        => TroopRoleHooks.IsFearless(agent) ? 0f : base.CalculateMoraleChangeToCharacter(agent, maxMoraleChange);
}
