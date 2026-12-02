using System;
using TAOM.Core.Validation;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.CreatureSiegeRole.Domain;
using TAOM.Features.SiegeGateLink.Domain;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace TAOM.Adapters;

public sealed class SiegeGateLinkAgentAdapter : ISiegeGateLinkAgentAdapter
{
    private const float AtSlotDistance = 1.2f;
    private readonly Agent _agent;
    private readonly Mission _mission;
    private readonly CastleGate _outer;
    private readonly CastleGate _inner;
    private GateSquadSlot? _ordered;
    private Vec2 _slotPosition;

    public SiegeGateLinkAgentAdapter(Agent agent, Mission mission, CastleGate outer, CastleGate inner)
    {
        _agent = agent;
        _mission = mission;
        _outer = outer;
        _inner = inner;
    }

    public object Identity => _agent;

    public bool IsAtSlot => _ordered.HasValue && AgentSlotIdentity.IsCurrentOccupant(_agent) && _agent.IsActive() &&
                            _agent.Position.AsVec2.DistanceSquared(_slotPosition) <= AtSlotDistance * AtSlotDistance;

    public GateSquadAgentState ReadState()
    {
        if (!AgentSlotIdentity.IsCurrentOccupant(_agent) || !_agent.IsActive() || !_outer.GameEntity.IsValid) return default;

        var team = _agent.Team;
        var character = _agent.Character;
        var troopClass = character == null || team == null
            ? FormationClass.Unset
            : _mission.GetAgentTroopClass(team.Side, character);
        var snapshot = CreatureSiegeSnapshot.Current;
        var ownedCreature = character != null && snapshot != null &&
                            ReferenceEquals(snapshot.MissionToken, _mission) && snapshot.IsCreatureRace(character.Race);
        var position = _agent.Position;
        var gatePosition = _outer.GameEntity.GlobalPosition;
        var distance = position - gatePosition;
        return new GateSquadAgentState(
            IsActive: true,
            IsAttacker: team?.Side == BattleSideEnum.Attacker,
            IsAIControlled: _agent.IsAIControlled,
            IsFormationAIControlled: _agent.Formation?.IsAIControlled == true,
            IsInfantry: character != null && troopClass.IsMeleeInfantry(),
            IsRanged: troopClass.IsRanged() || _agent.IsRangedCached,
            IsMounted: _agent.MountAgent != null,
            IsDetached: _agent.IsDetachedFromFormation || _agent.IsInLadderQueue,
            IsFleeing: _agent.IsRunningAway || _agent.IsRetreating(),
            IsOwnedCreature: ownedCreature,
            CanTakeOrders: _agent.CanBeAssignedForScriptedMovement() &&
                           SiegeGateLinkRules.IsOnApproach(_agent.GetCurrentNavigationFaceId(), _outer.NavigationMeshId),
            DistanceSquared: distance.LengthSquared);
    }

    public bool TryAssignSlot(GateSquadSlot slot)
    {
        if (!AgentSlotIdentity.IsCurrentOccupant(_agent) || !_agent.IsActive() ||
            !_outer.GameEntity.IsValid || !_inner.GameEntity.IsValid) return false;
        if (_ordered == slot && HasPosition())
        {
            AimAt(slot);
            return true;
        }

        var frame = (slot.IsFront ? _inner : _outer).GameEntity.GetGlobalFrame();
        var forward = frame.rotation.f.AsVec2;
        var length = forward.Normalize();
        if (!FiniteFloatValidator.IsFinite(length) || !(length > 0f)) return false;

        var target = new Vec3(frame.origin.x + forward.x * slot.Forward + forward.y * slot.Lateral,
            frame.origin.y + forward.y * slot.Forward - forward.x * slot.Lateral, frame.origin.z);
        if (!FiniteFloatValidator.IsFinite(target.x) || !FiniteFloatValidator.IsFinite(target.y) ||
            !FiniteFloatValidator.IsFinite(target.z)) return false;

        var worldPosition = new WorldPosition(_mission.Scene, UIntPtr.Zero, target, false);
        if (worldPosition.GetNavMesh() == UIntPtr.Zero ||
            !_mission.Scene.DoesPathExistBetweenPositions(_agent.GetWorldPosition(), worldPosition)) return false;

        var facing = -_inner.GameEntity.GetGlobalFrame().rotation.f.AsVec2;
        var facingLength = facing.Normalize();
        if (!FiniteFloatValidator.IsFinite(facingLength) || !(facingLength > 0f)) return false;

        _agent.SetScriptedPositionAndDirection(ref worldPosition, facing.RotationInRadians, false,
            Agent.AIScriptedFrameFlags.ConsiderRotation);
        _ordered = slot;
        _slotPosition = target.AsVec2;
        AimAt(slot);
        return true;
    }

    public void Release()
    {
        if (!AgentSlotIdentity.IsCurrentOccupant(_agent)) return;

        _ordered = null;
        _agent.DisableScriptedCombatMovement();
        if (_agent.IsDetachedFromFormation || _agent.IsInLadderQueue || _agent.InteractingWithAnyGameObject()) return;
        _agent.DisableScriptedMovement();
    }

    private bool HasPosition() => (_agent.GetScriptedFlags() & Agent.AIScriptedFrameFlags.GoToPosition) != 0;

    private void AimAt(GateSquadSlot slot)
    {
        if (slot.IsFront)
            _agent.SetScriptedTargetEntity(_inner.GameEntity, Agent.AISpecialCombatModeFlags.None,
                ignoreIfAlreadyAttacking: true);
        else if ((_agent.GetScriptedCombatFlags() & Agent.AISpecialCombatModeFlags.AttackEntity) != 0)
            _agent.DisableScriptedCombatMovement();
    }
}
