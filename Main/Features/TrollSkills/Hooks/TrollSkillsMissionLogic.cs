using System;
using TAOM.Core.Logging;
using TAOM.Features.SignatureStrikes.Hooks;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TrollSkills.Hooks;

/// <summary>
/// Entry point for the mission side of troll combat (docs/features/troll-skills.md): the block follow-through of Troll
/// Strikes, the Stomp on the kick, and the Roar and Ground Slam skills. It only gates, keeps the roster fed and delegates: the
/// two runners hold the engine work, the services every rule. Inherits <see cref="MissionLogic"/>, NOT
/// <see cref="MissionBehavior"/> (rca-looter-battle-nre-2026-05-24.md). No <c>OnBehaviorInitialize</c>: a module's behavior is
/// added after the engine dispatches it (#606), so the gate is read on the first tick, whose scan takes every agent already
/// on the field (an agent built before it is not kept twice). A throw stands the feature down for the mission; the mission
/// tick guards nothing itself.
/// </summary>
public sealed class TrollSkillsMissionLogic : MissionLogic
{
    private readonly TrollSkillRunner _skills;
    private readonly TrollFollowThroughRunner _followThrough;
    private readonly IModLogger _logger;
    private bool? _eligible;
    private bool _scanned;
    private bool _disabledForThisMission;

    internal TrollSkillsMissionLogic(TrollSkillRunner skills, TrollFollowThroughRunner followThrough, IModLogger logger)
    {
        _skills = skills;
        _followThrough = followThrough;
        _logger = logger;
    }

    public override void OnCreated() => Reset();

    public override void OnAgentBuild(Agent agent, Banner banner)
    {
        if (_scanned && !_disabledForThisMission)
            _skills.Note(agent);
    }

    /// <summary>
    /// A kick or bash that landed. Only the attacker is handed on: the runner says so on its next tick when he is a troll whose
    /// kick was replaced by the stomp, which the engine's kick should then never have struck.
    /// </summary>
    public override void OnMeleeHit(Agent attacker, Agent victim, bool isCanceled, AttackCollisionData collisionData)
    {
        if (_scanned && !_disabledForThisMission && collisionData.IsAlternativeAttack)
            _skills.NoteAlternativeAttackBy(attacker);
    }

    public override void OnMissionTick(float dt)
    {
        if (!Active())
            return;
        try
        {
            if (!_scanned)
            {
                _scanned = true;
                foreach (Agent agent in Mission.AllAgents)
                    _skills.Note(agent);
                _logger.LogInfo($"[TrollSkills] first-tick scan: {_skills.Count} troll(s) on the field");
            }

            float now = Mission.CurrentTime;
            _followThrough.Tick(Mission, now);
            _skills.Tick(Mission, now);
        }
        catch (Exception ex)
        {
            _disabledForThisMission = true;
            _skills.Clear();
            _followThrough.Reset();
            _logger.LogError($"[TrollSkills] disabled for this mission after {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
        }
    }

    protected override void OnEndMission() => Reset();

    /// <summary>Combat missions with no multiplayer session, the rule the signature strikes and race abilities follow: no arena, no tournament.</summary>
    private bool Active()
    {
        if (_disabledForThisMission)
            return false;
        _eligible ??= SignatureMissionGate.IsEligible(Mission);
        return _eligible.Value;
    }

    /// <summary>Agent handles must not outlive the mission: the strike service is a process singleton.</summary>
    private void Reset()
    {
        _skills.Clear();
        _followThrough.Reset();
        _eligible = null;
        _scanned = false;
        _disabledForThisMission = false;
    }
}
