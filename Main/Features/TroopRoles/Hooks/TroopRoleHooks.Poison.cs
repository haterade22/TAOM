using TAOM.Features.AdvancedCombat;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>The poisoned missiles of #1652 slice 9, as the engine's hit callback reaches them.</summary>
public static partial class TroopRoleHooks
{
    /// <summary>
    /// <c>MissionBehavior.OnScoreHit</c> (<see cref="TroopRoleHitLogic"/>): one hit that took health, with the engine's own figure of the health it removed
    /// (<c>Agent.HandleBlow</c> sets the victim's health and then calls <c>Mission.OnAgentHit(..., isBlocked: false, num)</c>, <c>Agent.cs:5527</c>; a blocked blow
    /// comes with <c>isBlocked: true</c> and no damage, <c>Mission.cs:5550</c>). The callback runs on a thread native chooses, so this only reads managed fields
    /// and posts into the poison store's inbox under a lock; it never writes a health. The cheap tests come first and a melee hit leaves at the second. A hit
    /// poisons when <see cref="PoisonRules.Applies"/> says so and the victim is a live man (a mount is not poisoned), at least one health is left in him (a fatal
    /// hit is not), he is an enemy of the shooter, and the blow is not one TAOM wrote itself.
    /// </summary>
    public static void NoteScoreHit(Agent? victim, Agent? attacker, bool isBlocked, bool isSiegeEngineHit, in AttackCollisionData collision, float damagedHp)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live || !collision.IsMissile || victim == null || attacker == null)
            return;
        var poison = runtime.ProfileOf(attacker.Character).Traits.Poison;
        if (!PoisonRules.Applies(poison, true, isBlocked || collision.AttackBlockedWithShield, damagedHp, victim.IsMount, isSiegeEngineHit))
            return;
        if (!victim.IsHuman || !(victim.Health >= 1f) || CustomAttacksUtils.IsRegisteringSyntheticBlow || !attacker.IsEnemyOf(victim))
            return;
        runtime.Poison.Post(victim, victim.Index, poison!.DamagePerSecond, poison.Seconds);
    }
}
