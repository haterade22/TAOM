using TAOM.Features.AdvancedCombat;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>The engine's hit callback: the poisoned missiles of #1652 slice 9 here, the role effects of #1690 in <c>TroopRoleHooks.Effects.cs</c>.</summary>
public static partial class TroopRoleHooks
{
    /// <summary>
    /// <c>MissionBehavior.OnScoreHit</c> (<see cref="TroopRoleHitLogic"/>): one hit that took health, with the engine's own figure of the health it removed
    /// (<c>Agent.HandleBlow</c> sets the victim's health and then calls <c>Mission.OnAgentHit(..., isBlocked: false, num)</c>, <c>Agent.cs:5527</c>; a blocked blow
    /// comes with <c>isBlocked: true</c> and no damage, <c>Mission.cs:5550</c>). The callback runs on a thread native chooses, so it posts into an inbox under a lock and
    /// never writes a health. A missile asks for the poison, and every hit for the role effects (one flag test while they are off). <paramref name="dealt"/> is the blow's own damage type, which the engine
    /// turns to blunt for a thrust that lands with the arm behind the point (<c>Mission.CreateMeleeBlow</c>): the collision's type still says pierce there.
    /// </summary>
    public static void NoteScoreHit(Agent? victim, Agent? attacker, bool isBlocked, bool isSiegeEngineHit, in AttackCollisionData collision, float damagedHp, DamageTypes dealt)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live || victim == null || attacker == null)
            return;
        if (collision.IsMissile)
        {
            NotePoison(runtime, victim, attacker, isBlocked, isSiegeEngineHit, in collision, damagedHp);
            if (runtime.EffectsLive)
                NoteMissileHit(runtime, victim, attacker, isSiegeEngineHit, in collision, damagedHp, dealt);
        }
        else if (runtime.EffectsLive)
        {
            if (collision.IsHorseCharge)
            {
                NoteChargeHit(runtime, victim, attacker);
                ShakeByCharge(runtime, victim, attacker, damagedHp);
            }
            else
                NoteMeleeHit(runtime, victim, attacker, isBlocked, isSiegeEngineHit, in collision, damagedHp, dealt);
        }
    }

    /// <summary>
    /// A missile hit poisons when <see cref="PoisonRules.Applies"/> says so and the victim is a live man (a mount is not poisoned), at least one health is left in him (a fatal
    /// hit is not), he is an enemy of the shooter, and the blow is not one TAOM wrote itself.
    /// </summary>
    private static void NotePoison(TroopRoleRuntime runtime, Agent victim, Agent attacker, bool isBlocked, bool isSiegeEngineHit, in AttackCollisionData collision, float damagedHp)
    {
        var poison = runtime.ProfileOf(attacker.Character).Traits.Poison;
        if (poison == null || !PoisonRules.Applies(poison, true, isBlocked || collision.AttackBlockedWithShield, damagedHp, victim.IsMount, isSiegeEngineHit))
            return;
        if (!victim.IsHuman || !(victim.Health >= 1f) || CustomAttacksUtils.IsRegisteringSyntheticBlow || !attacker.IsEnemyOf(victim))
            return;
        runtime.Poison.Post(victim, victim.Index, poison.DamagePerSecond, poison.Seconds);
    }
}
