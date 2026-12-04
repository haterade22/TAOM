using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>The engine's hit callback: dispatches missiles, horse charges and melee hits to the role effect hooks in <c>TroopRoleHooks.Effects.cs</c>.</summary>
public static partial class TroopRoleHooks
{
    /// <summary>
    /// <c>MissionBehavior.OnScoreHit</c> (<see cref="TroopRoleHitLogic"/>): one hit that took health, with the engine's own figure of the health it removed
    /// (<c>Agent.HandleBlow</c> sets the victim's health and then calls <c>Mission.OnAgentHit(..., isBlocked: false, num)</c>, <c>Agent.cs:5527</c>; a blocked blow
    /// comes with <c>isBlocked: true</c> and no damage, <c>Mission.cs:5550</c>). The callback runs on a thread native chooses, so it posts into an inbox under a lock and
    /// never writes a health. Every hit (poison included) enters only while <see cref="TroopRoleRuntime.EffectsLive"/> is true (one flag test while they are off). <paramref name="dealt"/> is the blow's own damage type, which the engine
    /// turns to blunt for a thrust that lands with the arm behind the point (<c>Mission.CreateMeleeBlow</c>): the collision's type still says pierce there.
    /// </summary>
    public static void NoteScoreHit(Agent? victim, Agent? attacker, bool isBlocked, bool isSiegeEngineHit, in AttackCollisionData collision, float damagedHp, DamageTypes dealt)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live || !runtime.EffectsLive || victim == null || attacker == null)
            return;
        if (collision.IsMissile)
        {
            NoteMissileHit(runtime, victim, attacker, isBlocked, isSiegeEngineHit, in collision, damagedHp, dealt);
        }
        else if (collision.IsHorseCharge)
        {
            NoteChargeHit(runtime, victim, attacker);
            ShakeByCharge(runtime, victim, attacker, damagedHp);
        }
        else
            NoteMeleeHit(runtime, victim, attacker, isBlocked, isSiegeEngineHit, in collision, damagedHp, dealt);
    }
}
