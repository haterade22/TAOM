using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>
/// The mission behavior of the command trial's duel step (#1670). The trial's host adds it only to the duel's mission, so no other battle pays for it. It gives the engine's score callback (which carries
/// the blocked flag and the health a blow took, and may run off the main thread), the removals and the shots to <see cref="DuelTally"/>. A mount's blow is its rider's, and a blow on a mount counts against the mount's rider's side.
/// A mount has no team of its own (only <c>Agent.SetTeam</c> sets one, and the mission calls it for the rider, not the horse), so a blow by or on a riderless mount counts for no side. A throw in the
/// hit or the removal callback is counted as a swallowed outcome, not passed to the engine.
/// </summary>
internal sealed class DuelTallyLogic : MissionLogic
{
    private readonly bool _aOnPlayerSide;

    internal DuelTallyLogic(bool aOnPlayerSide) => _aOnPlayerSide = aOnPlayerSide;

    internal DuelTally Tally { get; } = new();

    public override void OnScoreHit(Agent affectedAgent, Agent affectorAgent, WeaponComponentData attackerWeapon, bool isBlocked, bool isSiegeEngineHit, in Blow blow,
        in AttackCollisionData collisionData, float damagedHp, float hitDistance, float shotDifficulty)
    {
        base.OnScoreHit(affectedAgent, affectorAgent, attackerWeapon, isBlocked, isSiegeEngineHit, in blow, in collisionData, damagedHp, hitDistance, shotDifficulty);
        var missile = collisionData.IsMissile;
        GuardedRemoval.Run("TroopRoles", "DuelTallyLogic.OnScoreHit", () =>
            Tally.NoteHit(PartyOf(RiderOf(affectorAgent)), PartyOf(RiderOf(affectedAgent)), affectedAgent?.IsMount == true, isBlocked, missile, damagedHp));
    }

    public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow) => GuardedRemoval.Run("TroopRoles", "DuelTallyLogic.OnAgentRemoved", () =>
    {
        base.OnAgentRemoved(affectedAgent, affectorAgent, agentState, blow);
        if (affectedAgent != null && affectedAgent.IsHuman)
            Tally.NoteRemoved(PartyOf(affectedAgent), PartyOf(RiderOf(affectorAgent)), DuelTally.LossOf(agentState));
    });

    public override void OnAgentShootMissile(Agent shooterAgent, EquipmentIndex weaponIndex, Vec3 position, Vec3 velocity, Mat3 orientation, bool hasRigidBody, int forcedMissileIndex)
    {
        base.OnAgentShootMissile(shooterAgent, weaponIndex, position, velocity, orientation, hasRigidBody, forcedMissileIndex);
        Tally.NoteShot(PartyOf(shooterAgent), shooterAgent.HasMount ? 0f : shooterAgent.MovementVelocity.Length);
    }

    private static Agent? RiderOf(Agent? agent) => agent != null && agent.IsMount ? agent.RiderAgent : agent;

    private DuelParty PartyOf(Agent? agent)
    {
        var player = Mission.PlayerTeam;
        if (agent == null || agent.Team == null || player == null)
            return agent != null && agent.IsMainAgent ? DuelParty.Hero : DuelParty.None;
        return DuelTally.PartyOf(agent.IsMainAgent, agent.Team == player, agent.Team.IsEnemyOf(player), _aOnPlayerSide);
    }
}
