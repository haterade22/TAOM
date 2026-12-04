using TAOM.Features.MissionPerf;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

internal partial interface ICommandTrialHost
{
    /// <summary>Pauses every live agent's AI so the field stands still. Agent write: call after the in-mission-tick marker.</summary>
    int FarCostPauseAi();

    /// <summary>Reads the six graphics option indices (ShadowmapType plus the five Lighten the Host options).</summary>
    FarCostOptions FarCostReadOptions();

    /// <summary>Sets and applies the six graphics options without calling SaveConfig (NativeOptions.Apply still writes engine_config.txt; the runner puts the pre-run file back after the game ends). Call after the in-mission-tick marker.</summary>
    void FarCostWriteOptions(FarCostOptions options);

    /// <summary>Disables render check and visuals on live human agents farther than <paramref name="minDistanceMetres"/> (or all when negative) and on their live mounts, returning the hidden rider count. Call after the in-mission-tick marker.</summary>
    int FarCostSetHidden(float minDistanceMetres);

    /// <summary>Re-enables render check and visuals on every hidden rider and mount. Call after the in-mission-tick marker.</summary>
    void FarCostRestoreAgents();

    /// <summary>Idempotently restores hidden agents and baseline graphics options. Call inside the mission tick or at mission teardown.</summary>
    void FarCostRestore();

    /// <summary>Requests <see cref="FarCostRestore"/> to run on the next mission tick from a screen-tick failure, timeout or abort path.</summary>
    void FarCostRestoreLater();

    /// <summary>Runs any restore requested by <see cref="FarCostRestoreLater"/> inside the mission tick.</summary>
    void FarCostRunPendingRestore();

    /// <summary>Counts live human soldiers in the five camera-distance bands.</summary>
    FarCostBands FarCostReadBands();

    /// <summary>How many agents (riders and mounts) remain hidden by the step.</summary>
    int FarCostHiddenCount { get; }

    /// <summary>1000 / Utilities.GetMainFps(), or NaN when unreadable.</summary>
    double FarCostMainBusyMs();

    /// <summary>1000 / Utilities.GetRendererFps(), or NaN when unreadable.</summary>
    double FarCostRendererBusyMs();

    /// <summary>Total processor seconds of the current process across all cores.</summary>
    double FarCostProcessorSeconds { get; }

    /// <summary>Saves a screenshot into the run folder; false when refused.</summary>
    bool FarCostPicture(string fileName);

    /// <summary>True when the screenshot file exists in the run folder.</summary>
    bool FarCostPictureExists(string fileName);
}
