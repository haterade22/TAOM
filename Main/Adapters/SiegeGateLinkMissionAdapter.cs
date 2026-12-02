using System;
using System.Collections.Generic;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.SiegeGateLink.Domain;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Adapters;

public sealed class SiegeGateLinkMissionAdapter : ISiegeGateLinkMissionAdapter
{
    private readonly Mission _mission;
    private CastleGate? _outer;
    private CastleGate? _inner;

    public SiegeGateLinkMissionAdapter(Mission mission) => _mission = mission;

    public string SceneName => _mission.SceneName ?? string.Empty;
    public float Time => _mission.CurrentTime;
    public bool IsSiegeBattle => _mission.IsSiegeBattle;
    public bool IsClientOrReplay => GameNetwork.IsClientOrReplay;
    public bool IsDeploymentFinished => _mission.IsDeploymentFinished;

    public SiegeGateLinkState ReadGates()
    {
        var siege = _mission.AttackerTeam?.TeamAI as TeamAISiegeComponent ?? _mission.DefenderTeam?.TeamAI as TeamAISiegeComponent;
        if (_outer != null && !_outer.GameEntity.IsValid) _outer = null;
        if (_inner != null && !_inner.GameEntity.IsValid) _inner = null;
        _outer ??= FindGate(siege?.OuterGate, "outer_gate");
        _inner ??= FindGate(siege?.InnerGate, "inner_gate");
        return new(_outer != null, _inner != null, _outer?.IsDestroyed ?? false,
            _inner?.IsDestroyed ?? false, _inner?.State == CastleGate.GateState.Open,
            _inner?.DestructionComponent?.HitPoint ?? float.NaN);
    }

    public IReadOnlyList<ISiegeGateLinkAgentAdapter> ReadAttackers()
    {
        if (_outer == null || _inner == null) return Array.Empty<ISiegeGateLinkAgentAdapter>();

        var attackers = new List<ISiegeGateLinkAgentAdapter>();
        foreach (var agent in _mission.Agents)
        {
            if (agent == null || !AgentSlotIdentity.IsCurrentOccupant(agent) || !agent.IsActive() || !agent.IsHuman ||
                agent.Team?.Side != BattleSideEnum.Attacker) continue;

            attackers.Add(new SiegeGateLinkAgentAdapter(agent, _mission, _outer, _inner));
        }

        return attackers;
    }

    private CastleGate? FindGate(CastleGate? canonical, string tag)
    {
        if (IsVisible(canonical)) return canonical;
        foreach (var item in _mission.MissionObjects)
        {
            if (item is CastleGate gate && IsVisible(gate) && gate.GameEntity.HasTag(tag)) return gate;
        }

        return null;
    }

    private static bool IsVisible(CastleGate? gate) =>
        gate != null && gate.GameEntity.IsValid && gate.GameEntity.IsVisibleIncludeParents();
}
