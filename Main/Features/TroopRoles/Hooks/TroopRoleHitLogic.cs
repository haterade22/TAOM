using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// The engine's hit callback for the troop roles (#1652 slice 9, docs/features/troop-roles.md "Bane weapons and poisoned missiles"). A second behavior beside
/// <see cref="TroopRolesMissionLogic"/>, which sits at the entry point gate: <c>OnScoreHit</c> hands the hit to <see cref="TroopRoleHooks.NoteScoreHit"/>, which
/// posts a poisoning missile hit into the runtime's poison inbox. The engine raises it from the thread the blow was registered on, which native chooses, so
/// nothing here writes an agent. MUST be <c>: MissionLogic</c> like its sibling. Boundary code, game-tested (ADR-008).
/// </summary>
public sealed class TroopRoleHitLogic : MissionLogic
{
    public override void OnScoreHit(Agent affectedAgent, Agent affectorAgent, WeaponComponentData attackerWeapon, bool isBlocked, bool isSiegeEngineHit, in Blow blow,
        in AttackCollisionData collisionData, float damagedHp, float hitDistance, float shotDifficulty) =>
        TroopRoleHooks.NoteScoreHit(affectedAgent, affectorAgent, isBlocked, isSiegeEngineHit, in collisionData, damagedHp, blow.DamageType);
}
