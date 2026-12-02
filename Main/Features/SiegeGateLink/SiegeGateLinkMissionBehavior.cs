using System;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.AdvancedCombat;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.SiegeGateLink;

public sealed class SiegeGateLinkMissionBehavior : MissionLogic
{
    private readonly SiegeGateLinkConfigProvider _config;
    private readonly IModLogger _logger;
    private readonly IOutcomeLog _outcome;
    private readonly Action<string> _reportOffThread;
    private SiegeGateLinkService? _service;

    public SiegeGateLinkMissionBehavior(SiegeGateLinkConfigProvider config, IModLogger logger, IOutcomeLog outcome)
    {
        _config = config;
        _logger = logger;
        _outcome = outcome;
        _reportOffThread = logger.LogWarning;
    }

    public override void AfterStart()
    {
        base.AfterStart();
        try
        {
            var config = _config.Config;
            var service = new SiegeGateLinkService(new SiegeGateLinkMissionAdapter(Mission), _logger, _outcome, config);
            if (service.TryActivate(config.Enabled && config.IsSceneListed(Mission.SceneName))) _service = service;
        }
        catch (Exception ex)
        {
            _service = null;
            _logger.LogError($"[SiegeGateLink] activation failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    public override void OnMissionTick(float dt)
    {
        if (_service != null && !MissionThreadGuard.NoteCall("SiegeGateLinkMissionBehavior.OnMissionTick", _reportOffThread))
            _service.Tick();
    }

    protected override void OnEndMission()
    {
        _service?.Stop("mission-end");
        _service = null;
        base.OnEndMission();
    }

    public override void OnRemoveBehavior()
    {
        _service?.Stop("behavior-removed");
        _service = null;
        base.OnRemoveBehavior();
    }
}
