using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using TaleWorlds.Engine;
using TaleWorlds.Engine.Options;
using TaleWorlds.MountAndBlade;
using TAOM.Adapters;
using TAOM.Features.LightenTheHost;
using TAOM.Features.MissionPerf;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>
/// The far_cost step's window onto the engine: pauses every live agent's AI, reads and applies the six graphics
/// options (NativeOptions.Apply writes engine_config.txt with the live values; the runner puts the pre-run file
/// back after the game ends), toggles human agent and live mount visibility and render checks, and reads distance
/// bands, busy times, process CPU time and screenshots.
/// </summary>
internal sealed partial class CommandTrialHost
{
    private readonly FarCostHiddenBook<Agent> _farCostHidden = new();
    private FarCostOptions? _farCostBaseline;
    private bool _farCostOptionsChanged;
    private volatile bool _farCostRestoreRequested;

    public int FarCostPauseAi()
    {
        NoteWrite("CommandTrialHost.FarCostPauseAi");
        var paused = 0;
        foreach (var agent in _mission.AllAgents)
        {
            if (!IsLive(agent))
                continue;
            agent.SetIsAIPaused(true);
            paused++;
        }

        return paused;
    }

    public FarCostOptions FarCostReadOptions()
    {
        var shadow = GraphicsOptionsAdapter.ToOptionIndex(
            NativeOptions.GetConfig(NativeOptions.NativeOptionsType.ShadowmapType),
            FarCostTrialRules.MaxShadowmapType);
        var anim = GraphicsOptionsAdapter.ToOptionIndex(
            NativeOptions.GetConfig(HostGraphicsOptionsAdapter.NativeType(HostGraphicsOption.AnimationSampling)),
            LightenTheHostRules.MaxLevel(HostGraphicsOption.AnimationSampling));
        var character = GraphicsOptionsAdapter.ToOptionIndex(
            NativeOptions.GetConfig(HostGraphicsOptionsAdapter.NativeType(HostGraphicsOption.CharacterDetail)),
            LightenTheHostRules.MaxLevel(HostGraphicsOption.CharacterDetail));
        var cloth = GraphicsOptionsAdapter.ToOptionIndex(
            NativeOptions.GetConfig(HostGraphicsOptionsAdapter.NativeType(HostGraphicsOption.ClothSimulation)),
            LightenTheHostRules.MaxLevel(HostGraphicsOption.ClothSimulation));
        var ragdolls = GraphicsOptionsAdapter.ToOptionIndex(
            NativeOptions.GetConfig(HostGraphicsOptionsAdapter.NativeType(HostGraphicsOption.Ragdolls)),
            LightenTheHostRules.MaxLevel(HostGraphicsOption.Ragdolls));
        var particles = GraphicsOptionsAdapter.ToOptionIndex(
            NativeOptions.GetConfig(HostGraphicsOptionsAdapter.NativeType(HostGraphicsOption.ParticleDetail)),
            LightenTheHostRules.MaxLevel(HostGraphicsOption.ParticleDetail));
        return new FarCostOptions(shadow, anim, character, cloth, ragdolls, particles);
    }

    /// <summary>Sets and applies the six options without calling SaveConfig (NativeOptions.Apply still writes engine_config.txt; the runner puts the pre-run file back after the game ends).</summary>
    public void FarCostWriteOptions(FarCostOptions options)
    {
        NoteWrite("CommandTrialHost.FarCostWriteOptions");
        _farCostBaseline ??= FarCostReadOptions();
        _farCostOptionsChanged = true;
        NativeOptions.SetConfig(NativeOptions.NativeOptionsType.ShadowmapType, options.ShadowmapType);
        NativeOptions.SetConfig(HostGraphicsOptionsAdapter.NativeType(HostGraphicsOption.AnimationSampling), options.AnimationSampling);
        NativeOptions.SetConfig(HostGraphicsOptionsAdapter.NativeType(HostGraphicsOption.CharacterDetail), options.CharacterDetail);
        NativeOptions.SetConfig(HostGraphicsOptionsAdapter.NativeType(HostGraphicsOption.ClothSimulation), options.ClothSimulation);
        NativeOptions.SetConfig(HostGraphicsOptionsAdapter.NativeType(HostGraphicsOption.Ragdolls), options.Ragdolls);
        NativeOptions.SetConfig(HostGraphicsOptionsAdapter.NativeType(HostGraphicsOption.ParticleDetail), options.ParticleDetail);
        NativeOptions.Apply(0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }

    public int FarCostSetHidden(float minDistanceMetres)
    {
        NoteWrite("CommandTrialHost.FarCostSetHidden");
        FarCostRestoreAgents();
        var camera = _screen.CombatCamera;
        if (camera == null)
            return 0;

        var origin = camera.Position;
        var soldiers = new List<Agent>();
        foreach (var agent in _mission.AllAgents)
        {
            if (IsLive(agent) && agent.IsHuman && !agent.IsMount)
                soldiers.Add(agent);
        }

        return _farCostHidden.HideWhere(
            soldiers,
            minDistanceMetres,
            agent => agent.Position.Distance(origin),
            LiveMountOf,
            a =>
            {
                a.SetRenderCheckEnabled(false);
                a.AgentVisuals?.SetVisible(false);
            });
    }

    public void FarCostRestoreAgents()
    {
        if (_farCostHidden.Count == 0)
            return;
        NoteWrite("CommandTrialHost.FarCostRestoreAgents");
        _farCostHidden.RestoreAll(
            IsLive,
            agent =>
            {
                agent.SetRenderCheckEnabled(true);
                agent.AgentVisuals?.SetVisible(true);
            },
            (_, ex) => _logger.LogWarning("[SeatTrial] far_cost: could not restore agent visibility: " + ex.Message));
    }

    /// <summary>Idempotent restore for mission-tick cleanup and mission teardown: guards agents and options separately and rethrows the first error.</summary>
    public void FarCostRestore()
    {
        _farCostRestoreRequested = false;
        Exception? first = null;
        try
        {
            FarCostRestoreAgents();
        }
        catch (Exception ex)
        {
            first = ex;
        }

        if (_farCostOptionsChanged && _farCostBaseline is { } baseline && baseline.IsValid)
        {
            try
            {
                FarCostWriteOptions(baseline);
                _farCostOptionsChanged = false;
            }
            catch (Exception ex)
            {
                first ??= ex;
            }
        }

        if (first != null)
            throw first;
    }

    public void FarCostRestoreLater() => _farCostRestoreRequested = true;

    public void FarCostRunPendingRestore()
    {
        if (!_farCostRestoreRequested)
            return;
        _farCostRestoreRequested = false;
        FarCostRestore();
    }

    public FarCostBands FarCostReadBands()
    {
        var camera = _screen.CombatCamera;
        if (camera == null)
            return default;

        var origin = camera.Position;
        var distances = new List<float>();
        foreach (var agent in _mission.AllAgents)
        {
            if (!IsLive(agent) || !agent.IsHuman || agent.IsMount)
                continue;
            distances.Add(agent.Position.Distance(origin));
        }

        return FarCostBands.Count(distances);
    }

    public int FarCostHiddenCount => _farCostHidden.Count;

    public double FarCostMainBusyMs() => FarCostBusyMs(() => Utilities.GetMainFps());

    public double FarCostRendererBusyMs() => FarCostBusyMs(() => Utilities.GetRendererFps());

    /// <summary>Converts a native fps rate into busy milliseconds, returning NaN when the optional native busy-time probe throws.</summary>
    private static double FarCostBusyMs(Func<double> readFps)
    {
        try { return 1000.0 / readFps(); }
        catch { return double.NaN; }
    }

    public double FarCostProcessorSeconds
    {
        get
        {
            using var process = Process.GetCurrentProcess();
            return process.TotalProcessorTime.TotalSeconds;
        }
    }

    public bool FarCostPicture(string fileName)
    {
        try
        {
            Screenshot(fileName);
            return true;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            _logger.LogWarning("[SeatTrial] far_cost: the picture " + fileName + " was refused: " + ex.Message);
            return false;
        }
    }

    public bool FarCostPictureExists(string fileName) => File.Exists(System.IO.Path.Combine(_outFolder, fileName));
}
