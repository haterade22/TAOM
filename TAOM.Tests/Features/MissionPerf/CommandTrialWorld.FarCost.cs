using System;
using System.Collections.Generic;
using TAOM.Features.MissionPerf;

namespace TAOM.Tests.Features.SeatOfSeeing;

internal sealed partial class CommandTrialWorld
{
    internal FarCostOptions FarCostBaseline = new(ShadowmapType: 2, AnimationSampling: 1, CharacterDetail: 4, ClothSimulation: 1, Ragdolls: 5, ParticleDetail: 2);
    internal FarCostOptions? FarCostCurrentOverride;
    internal FarCostBands FarCostBandsValue = new(10, 40, 200, 600, 1000);
    internal int FarCostAgentsTotal = 1850;
    internal int FarCostAgentsFar = 1800;
    internal double FarCostMainMs = 10.5;
    internal double FarCostRendererMs = 8.2;
    internal double FarCostCpuRate = 2.0;
    internal bool FarCostIgnoreShadowWrite;
    internal bool FarCostRefusesPicture;
    internal string? FarCostMissingPicture;
    internal bool FarCostRestoreFails;
    internal bool FarCostRestoreThrows;
    internal float[]? FarCostAgentDistances;

    internal int FarCostPauseCalls;
    internal int FarCostOptionWrites;
    internal int FarCostRestoreCalls;
    internal int FarCostRestoreLaterCalls;
    internal readonly HashSet<string> FarCostPicturesOnDisk = new();

    private FarCostOptions? _farCostCurrent;
    private bool _farCostOptionsDirty;
    private int _farCostHidden;
    private bool _farCostRestoreRequested;

    internal FarCostOptions FarCostCurrentOptions => _farCostCurrent ?? FarCostBaseline;

    public int FarCostPauseAi()
    {
        Note("far-cost-pause");
        FarCostPauseCalls++;
        return FarCostAgentsTotal;
    }

    public FarCostOptions FarCostReadOptions() => FarCostCurrentOverride ?? (_farCostCurrent ?? FarCostBaseline);

    public void FarCostWriteOptions(FarCostOptions options)
    {
        Note("far-cost-write-options");
        FarCostOptionWrites++;
        _farCostOptionsDirty = true;
        _farCostCurrent = FarCostIgnoreShadowWrite && options.ShadowmapType != FarCostBaseline.ShadowmapType
            ? options with { ShadowmapType = FarCostBaseline.ShadowmapType }
            : options;
    }

    public int FarCostSetHidden(float minDistanceMetres)
    {
        Note("far-cost-set-hidden");
        if (NoCamera)
            return 0;

        if (FarCostAgentDistances != null)
        {
            var count = 0;
            for (var i = 0; i < FarCostAgentDistances.Length; i++)
                if (FarCostTrialRules.ShouldHide(FarCostAgentDistances[i], minDistanceMetres))
                    count++;
            _farCostHidden = count;
            return count;
        }

        var hidden = minDistanceMetres < 0f ? FarCostAgentsTotal : FarCostAgentsFar;
        if (!FarCostRestoreFails || hidden > _farCostHidden)
            _farCostHidden = hidden;
        return _farCostHidden;
    }

    public void FarCostRestoreAgents()
    {
        if (_farCostHidden == 0)
            return;
        Note("far-cost-restore-agents");
        if (!FarCostRestoreFails)
            _farCostHidden = 0;
    }

    public void FarCostRestore()
    {
        _farCostRestoreRequested = false;
        Note("far-cost-restore");
        FarCostRestoreCalls++;
        if (FarCostRestoreThrows)
            throw new InvalidOperationException("far-cost restore failed");
        if (!FarCostRestoreFails)
            _farCostHidden = 0;
        if (_farCostOptionsDirty)
        {
            if (!FarCostRestoreFails)
            {
                FarCostOptionWrites++;
                _farCostCurrent = FarCostBaseline;
                _farCostOptionsDirty = false;
            }
        }
    }

    public void FarCostRestoreLater()
    {
        FarCostRestoreLaterCalls++;
        _farCostRestoreRequested = true;
    }

    public void FarCostRunPendingRestore()
    {
        if (!_farCostRestoreRequested)
            return;
        _farCostRestoreRequested = false;
        FarCostRestore();
    }

    public FarCostBands FarCostReadBands() => NoCamera ? default : FarCostAgentDistances != null ? FarCostBands.Count(FarCostAgentDistances) : FarCostBandsValue;

    public int FarCostHiddenCount => _farCostHidden;

    public double FarCostMainBusyMs() => FarCostMainMs;

    public double FarCostRendererBusyMs() => FarCostRendererMs;

    public double FarCostProcessorSeconds => Time * FarCostCpuRate;

    public bool FarCostPicture(string fileName)
    {
        if (FarCostRefusesPicture)
            return false;
        Screenshot(fileName);
        if (fileName != FarCostMissingPicture)
            FarCostPicturesOnDisk.Add(fileName);
        return true;
    }

    public bool FarCostPictureExists(string fileName) => FarCostPicturesOnDisk.Contains(fileName);
}
