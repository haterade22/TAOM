using TAOM.Features.AdvancedCombat;
using TAOM.Features.DreadAura.Hooks;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// Whom a lasting effect or a poison may act on, and how much of its wound he takes: one rule for <see cref="RoleEffectRunner"/> and <see cref="PoisonRunner"/> (docs/features/role-effects.md "The player").
/// Main thread. Boundary code, game-tested (ADR-008).
/// </summary>
internal static class EffectVictims
{
    /// <summary>
    /// The occupant of his slot, mortal, and either this peer's own player or a live man the AI drives here (<see cref="DreadAgentGate.CanAffect"/>): never a co-op puppet, another player's man included.
    /// Nobody in a cutscene, in a conversation or while nobody can die, where the engine takes no health for a blow either (<c>Agent.HandleBlow</c>): a wound that runs ends there.
    /// </summary>
    public static bool CanAffect(Agent agent) =>
        AgentSlotIdentity.IsCurrentOccupant(agent) && (agent.IsMainAgent ? agent.IsActive() : DreadAgentGate.CanAffect(agent)) && agent.CurrentMortalityState == Agent.MortalityState.Mortal && TakesDamage(agent.Mission);

    /// <summary>The share of a bleed or a poison this man takes: what the game's damage settings leave of a blow on him. Less than one for the player and, in a campaign, for the men of his party.</summary>
    public static float WoundShareOf(Agent agent) => agent.Mission is { } mission ? mission.GetDamageMultiplierOfCombatDifficulty(agent) : 1f;

    private static bool TakesDamage(Mission? mission) => mission is { DisableDying: false } && mission.Mode != MissionMode.Conversation && mission.Mode != MissionMode.CutScene;
}
