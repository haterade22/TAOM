using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Adapters;
using TAOM.Core.Logging;

namespace TAOM.Features.LightenTheHost;

/// <summary>
/// One battle's Lighten the Host state: waiting, lightened, finished. Built fresh for every mission.
/// The first check that finds the switch on and the agent count at the threshold lowers the options
/// once; applying the lowered values writes them into engine_config.txt, so the crash file is written
/// first and read at the next main menu to protect the player if the game ends mid-battle. A restore
/// (battle end, mission removed, switch turned off) runs once, and the battle is never lightened again.
/// </summary>
public sealed class LightenTheHostSession
{
    private enum State { Waiting, Lightened, Finished }

    private readonly IHostGraphicsOptionsAdapter _options;
    private readonly ILightenTheHostStore _store;
    private readonly LightenTheHostRestorer _restorer;
    private readonly ILightenTheHostSettingsProvider _settings;
    private readonly IModLogger _logger;

    private State _state = State.Waiting;
    private bool _thresholdWarned;
    private IReadOnlyList<HostGraphicsChange> _changes = Array.Empty<HostGraphicsChange>();

    public LightenTheHostSession(IHostGraphicsOptionsAdapter options, ILightenTheHostStore store,
        LightenTheHostRestorer restorer, ILightenTheHostSettingsProvider settings, IModLogger logger)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _restorer = restorer ?? throw new ArgumentNullException(nameof(restorer));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public bool IsLightened => _state == State.Lightened;

    public bool IsFinished => _state == State.Finished;

    public void Evaluate(int agentCount)
    {
        switch (_state)
        {
            case State.Lightened:
                if (!_settings.IsEnabled) Restore("switched off");
                return;
            case State.Finished:
                return;
        }

        if (!_settings.IsEnabled) return;
        var threshold = _settings.AgentThreshold;
        if (!_thresholdWarned && LightenTheHostRules.ResolveThreshold(threshold) != threshold)
        {
            _thresholdWarned = true;
            _logger.LogWarning($"{LightenTheHostRules.Tag} Host Size {threshold} is outside {LightenTheHostRules.MinAgentThreshold}-{LightenTheHostRules.MaxAgentThreshold}; using {LightenTheHostRules.DefaultAgentThreshold}.");
        }

        if (!LightenTheHostRules.ReachesThreshold(agentCount, threshold)) return;

        var plan = LightenTheHostRules.Plan(_options.Read, _settings.TargetLevel);
        if (plan.Count == 0)
        {
            _state = State.Finished;
            _logger.LogInfo($"{LightenTheHostRules.Tag} a battle of {agentCount} agents: every option is already at or below its target, nothing lowered.");
            return;
        }

        if (!_store.Save(LightenTheHostRules.Serialize(plan)))
            _logger.LogWarning($"{LightenTheHostRules.Tag} the crash file could not be written; the options still restore when this battle ends.");

        _changes = plan;
        _state = State.Lightened;
        _options.Write(plan.Select(c => new HostGraphicsSetting(c.Option, c.After)).ToList(), persist: false);
        _logger.LogInfo(LightenTheHostRules.DescribeLowered(agentCount, threshold, plan));
    }

    public void Restore(string reason)
    {
        if (_state != State.Lightened)
        {
            _state = State.Finished;
            return;
        }

        _state = State.Finished;
        _restorer.Restore(_changes, reason);
    }
}
