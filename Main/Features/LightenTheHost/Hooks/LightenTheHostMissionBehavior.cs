using System;
using TaleWorlds.MountAndBlade;
using TAOM.Core.Logging;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.CoopInterop;

namespace TAOM.Features.LightenTheHost.Hooks;

/// <summary>
/// Lighten the Host's entry point (ADR-002), one per mission. Once a second it hands the mission's
/// live agent count (<c>Mission.Agents</c>, mounts included: each has its own skeleton) to the
/// session while the gate admits the mission. Restores on both ways a mission ends: <c>OnEndMission</c>
/// (Mission.EndMissionInternal, Mission.cs:4653-4658) and <c>OnRemoveBehavior</c>, which
/// <c>OnMissionStateFinalize</c> calls for every behavior (Mission.cs:2217-2219, :4718) even when the
/// mission never ended, as when a save is loaded mid-battle. The session restores once. A restore that
/// throws leaves the crash file on disk, so the next main menu restores what it could not.
/// </summary>
public sealed class LightenTheHostMissionBehavior : MissionBehavior
{
    private const float CheckIntervalSeconds = 1f;

    private readonly LightenTheHostSession _session;
    private readonly ICoopSessionProvider _coop;
    private readonly IDedicatedServerProvider _dedicated;
    private readonly IModLogger _logger;

    private float _accumulator = CheckIntervalSeconds;
    private bool _disabled;

    /// <summary>Other, not Logic: this class derives from MissionBehavior, and Logic makes vanilla add a null to MissionLogics.</summary>
    public override MissionBehaviorType BehaviorType => MissionBehaviorType.Other;

    public LightenTheHostMissionBehavior(LightenTheHostSession session, ICoopSessionProvider coop,
        IDedicatedServerProvider dedicated, IModLogger logger)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _coop = coop ?? throw new ArgumentNullException(nameof(coop));
        _dedicated = dedicated ?? throw new ArgumentNullException(nameof(dedicated));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public override void OnMissionTick(float dt)
    {
        base.OnMissionTick(dt);
        if (_disabled || _session.IsFinished) return;

        if (!LightenTheHostRules.AdvanceCheckClock(ref _accumulator, dt, CheckIntervalSeconds)) return;

        try
        {
            var mission = Mission;
            if (!_session.IsLightened && !LightenTheHostMissionGate.IsEligible(mission, _coop, _dedicated)) return;

            MissionThreadGuard.NoteCall("LightenTheHostMissionBehavior.Evaluate", _logger.LogWarning);
            _session.Evaluate(mission.Agents.Count);
        }
        catch (Exception ex)
        {
            _disabled = true;
            _logger.LogError($"{LightenTheHostRules.Tag} disabled for this mission after {ex.GetType().Name}: {ex.Message}");
            Restore("after an error");
        }
    }

    protected override void OnEndMission()
    {
        base.OnEndMission();
        Restore("battle ended");
    }

    public override void OnRemoveBehavior()
    {
        Restore("mission closed");
        base.OnRemoveBehavior();
    }

    private void Restore(string reason)
    {
        try
        {
            _session.Restore(reason);
        }
        catch (Exception ex)
        {
            _logger.LogError($"{LightenTheHostRules.Tag} restore failed ({reason}) after {ex.GetType().Name}: {ex.Message}");
        }
    }
}
