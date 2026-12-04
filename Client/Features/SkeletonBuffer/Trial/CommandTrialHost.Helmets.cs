using System;
using System.Collections.Generic;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TAOM.Features.BattleLoadDiagnostics;
using TAOM.Features.FordsOfWar.Domain;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.SkeletonBuffer;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>Host half of the <c>helmets_full_off</c> and <c>helmets_full</c> steps (#1728): pure soldier geometry read, Seat camera placement, stall sampler state, and the Escape-menu-equivalent battle pause.</summary>
internal sealed partial class CommandTrialHost
{
    private object? _helmetsPauseToken;
    private bool _helmetsEnginePaused;

    public HelmetsField ReadHelmetsField()
    {
        var team = _mission.PlayerTeam;
        if (team == null)
            return HelmetsTrialRules.Summarize(new List<Vec3f>(), new List<Vec3f>(), 0, 0);

        var main = _mission.MainAgent;
        var allies = new List<Vec3f>();
        var allAllies = new List<Vec3f>();
        var enemies = new List<Vec3f>();
        foreach (var agent in _mission.AllAgents)
        {
            if (!IsLive(agent) || !agent.IsHuman || agent.IsMount || agent.Team == null)
                continue;
            var p = agent.Position;
            var pos = new Vec3f(p.x, p.y, p.z);
            if (agent.Team.IsEnemyOf(team))
            {
                enemies.Add(pos);
            }
            else
            {
                allAllies.Add(pos);
                if (agent != main)
                    allies.Add(pos);
            }
        }

        return HelmetsTrialRules.Summarize(allies.Count > 0 ? allies : allAllies, enemies, allAllies.Count, enemies.Count);
    }

    public bool HelmetFitBudgetEnabled => SkeletonBufferPatchContext.Budget?.Enabled ?? false;

    public bool StallSamplerEnabled => IoC.Resolve<IBattleLoadDiagnosticsSettingsProvider>().MissionTickStallSamplerEnabled;

    public bool PlaceCamera(SeatPose pose) => _session.PlaceCamera(pose);

    public void HelmetsPauseBattle()
    {
        if (_helmetsEnginePaused || _helmetsPauseToken != null)
            return;

        MBCommon.PauseGameEngine();
        _helmetsEnginePaused = true;
        var token = new object();
        _helmetsPauseToken = token;
        var manager = Game.Current?.GameStateManager ?? GameStateManager.Current;
        manager?.RegisterActiveStateDisableRequest(token);
    }

    public void HelmetsUnpauseBattle()
    {
        var token = _helmetsPauseToken;
        var enginePaused = _helmetsEnginePaused;
        if (token == null && !enginePaused)
            return;

        _helmetsPauseToken = null;
        _helmetsEnginePaused = false;
        Exception? first = null;
        if (enginePaused)
        {
            try { MBCommon.UnPauseGameEngine(); }
            catch (Exception ex) { first = ex; }
        }

        if (token != null)
        {
            try
            {
                var manager = Game.Current?.GameStateManager ?? GameStateManager.Current;
                manager?.UnregisterActiveStateDisableRequest(token);
            }
            catch (Exception ex) { first ??= ex; }
        }

        if (first != null)
            throw first;
    }
}
