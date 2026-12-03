using System;
using TaleWorlds.CampaignSystem;
using TAOM.Adapters;
using TAOM.Core.Logging;

namespace TAOM.Features.SaveSlimming;

/// <summary>
/// The campaign events of #1713: the war state is compared after the load of a save that holds one, and the save probe gets its day and the
/// end of each save.
/// </summary>
public sealed class SaveSlimmingBehavior : CampaignBehaviorBase
{
    private readonly SaveSlimmingService _slimming;
    private readonly SaveProbeService _probe;
    private readonly ISaveProbeAdapter _saves;
    private readonly IModLogger _logger;

    public SaveSlimmingBehavior(SaveSlimmingService slimming, SaveProbeService probe, ISaveProbeAdapter saves, IModLogger logger)
    {
        _slimming = slimming;
        _probe = probe;
        _saves = saves;
        _logger = logger;
        _probe.ResetForNewSession();
    }

    public override void RegisterEvents()
    {
        CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, _ => OnSessionLaunched());
        CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDay);
        CampaignEvents.OnSaveOverEvent.AddNonSerializedListener(this, OnSaveOver);
    }

    public override void SyncData(IDataStore dataStore)
    {
    }

    internal void OnSessionLaunched()
    {
        try
        {
            _slimming.CheckLoaded(
                _saves.LoadedSaveEntry(SaveSlimmingService.WarStateKey),
                _saves.LoadedSaveEntry(SaveSlimmingService.FilteredKey),
                _saves.ActiveSaveSlot);
        }
        catch (Exception ex)
        {
            _logger.LogWarning($"[SaveSlimming] the metadata of the loaded save could not be read: {ex.Message}");
        }
    }

    internal void OnDay()
    {
        try
        {
            _probe.OnDay();
        }
        catch (Exception ex)
        {
            _logger.LogWarning($"[SaveProbe] daily tick failed: {ex.Message}");
        }
    }

    internal void OnSaveOver(bool succeeded, string? name)
    {
        try
        {
            _probe.OnSaveOver(succeeded, name);
        }
        catch (Exception ex)
        {
            _logger.LogWarning($"[SaveProbe] save-over handling failed: {ex.Message}");
        }
    }
}
