using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// Hooks for fearless and reckless beasts: one gate (<see cref="IsFearless"/>) shared by both morale models, <see cref="HoldsNerve"/>, <see cref="SwayRunner"/> and <see cref="RoleEffectRunner"/>;
/// <see cref="RecklessDamage"/> called outermost in both damage models' <c>ApplyDamageScaling</c> around <c>TrollStrikeDamage</c>; and <see cref="ApplyRecklessSwing"/> called from <see cref="ApplyStats"/>.
/// Safe off the main thread: reads one volatile gate, the concurrent profile cache, and the store's volatile immutable active array.
/// </summary>
public static partial class TroopRoleHooks
{
    /// <summary>True when role effects are live and the agent's profile carries <c>fearless</c>. One flag test while the gate is shut.</summary>
    public static bool IsFearless(Agent? agent)
    {
        var runtime = Runtime;
        return runtime != null && runtime.EffectsLive && agent != null && runtime.ProfileOf(agent.Character).Traits.Fearless;
    }

    /// <summary>Character-only form of <see cref="IsFearless"/> for tests that build no live agent.</summary>
    internal static bool IsFearlessOf(BasicCharacterObject? character)
    {
        var runtime = Runtime;
        return runtime != null && runtime.EffectsLive && runtime.ProfileOf(character).Traits.Fearless;
    }

    /// <summary>Outermost <c>ApplyDamageScaling</c> hook around <c>TrollStrikeDamage</c>: raises melee strikes on a body for a currently reckless beast.</summary>
    public static float RecklessDamage(in AttackInformation attackInformation, in AttackCollisionData collisionData, float damage)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.EffectsLive || !(damage > 0f))
            return damage;
        if (!IsMeleeBodyStrike(in attackInformation, in collisionData))
        {
            NoteRageMiss(runtime, in attackInformation, in collisionData);
            return damage;
        }
        var attacker = attackInformation.AttackerAgent;
        if (attacker == null || runtime.ProfileOf(attackInformation.AttackerAgentCharacter).Traits.Reckless == null)
            return damage;
        var percent = runtime.Reckless.DamagePercentOf(attacker.Index, attacker);
        if (!(percent > 0f))
            return damage;
        runtime.Telemetry.CountRecklessBlow();
        return damage * (1f + percent / 100f);
    }

    /// <summary>
    /// Counts a melee call of a raging beast that is no landed strike, by why, for the rage line (#1719). A missile or a fall is not asked; any other call reads
    /// the rage list, which is empty while no beast rages. Only a kill by a beast with the reckless trait puts him on it (<c>RecklessStore.PostKill</c>), so the
    /// profile is not read again here.
    /// </summary>
    private static void NoteRageMiss(TroopRoleRuntime runtime, in AttackInformation attackInformation, in AttackCollisionData collisionData)
    {
        if (collisionData.IsMissile || collisionData.IsFallDamage || !(attackInformation.AttackerAgent is { } attacker)
            || !(runtime.Reckless.DamagePercentOf(attacker.Index, attacker) > 0f))
            return;
        runtime.Telemetry.CountRageMiss(RageMissOf(collisionData.CollisionResult, collisionData.AttackBlockedWithShield));
    }

    /// <summary>
    /// Why a raging beast's melee call landed no strike: no agent collision (a crush-through call), a shield, or any other. A weapon block, a parry and a chamber
    /// block never reach the damage model (v1.5.7 Mission.cs:5372), so a shield is the only block it sees.
    /// </summary>
    internal static RageMiss RageMissOf(CombatCollisionResult result, bool blockedWithShield) =>
        result == CombatCollisionResult.None ? RageMiss.Unlanded : blockedWithShield ? RageMiss.Blocked : RageMiss.Other;

    /// <summary>
    /// A melee strike that lands on a body. <c>StrikeAgent</c> is required: <c>Mission.MeleeHitCallback</c> asks the damage model (v1.5.7 Mission.cs:5387) before
    /// it decides whether a blow follows, and makes none for a crush-through without an agent collision (5422). In the logs every call with
    /// <c>CombatCollisionResult.None</c> came in a troll's crush-through, and no blow followed one (#1719).
    /// </summary>
    internal static bool IsMeleeBodyStrike(in AttackInformation attackInformation, in AttackCollisionData collisionData) =>
        collisionData.CollisionResult == CombatCollisionResult.StrikeAgent
        && collisionData.IsColliderAgent
        && !collisionData.AttackBlockedWithShield
        && !collisionData.IsMissile
        && !collisionData.IsHorseCharge
        && !collisionData.IsFallDamage
        && !collisionData.IsAlternativeAttack
        && !attackInformation.IsVictimAgentNull;

    internal static void ApplyRecklessSwing(TroopRoleRuntime runtime, Agent agent, AgentDrivenProperties properties)
    {
        if (runtime.ProfileOf(agent.Character).Traits.Reckless == null)
            return;
        ScaleRecklessSwing(properties, runtime.Reckless.SwingPercentOf(agent.Index, agent));
    }

    internal static void ScaleRecklessSwing(AgentDrivenProperties properties, float percent)
    {
        if (percent > 0f)
            properties.SwingSpeedMultiplier *= 1f + percent / 100f;
    }
}
