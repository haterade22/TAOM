using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Adapters;

internal sealed class SaveProbeAdapter : ISaveProbeAdapter
{
    private static readonly MethodInfo? ActiveSaveSlotSetter =
        AccessTools.PropertySetter(typeof(MBSaveLoad), nameof(MBSaveLoad.ActiveSaveSlotName));

    public double CampaignDay =>
        Campaign.Current?.Models?.CampaignTimeModel is { } time ? time.CampaignStartTime.ElapsedDaysUntilNow : double.NaN;

    public bool IsIronman => CampaignOptions.IsIronmanMode;

    public bool IsMapStateActive => GameStateManager.Current?.ActiveState is MapState;

    public bool IsMapConversationActive => GameStateManager.Current?.ActiveState is MapState { MapConversationActive: true };

    public void SaveAs(string name) => Campaign.Current.SaveHandler.SaveAs(name);

    public string LatestSave
    {
        get => BannerlordConfig.LatestSaveGameName ?? string.Empty;
        set
        {
            BannerlordConfig.LatestSaveGameName = value;
            BannerlordConfig.Save();
        }
    }

    public string? ActiveSaveSlot
    {
        get => MBSaveLoad.ActiveSaveSlotName;
        set => ActiveSaveSlotSetter?.Invoke(null, new object?[] { value });
    }

    public IReadOnlyList<string> SaveNames() => MBSaveLoad.GetSaveFiles().Select(file => file.Name).ToList();

    public string? SaveEntry(string name, string key) =>
        string.IsNullOrEmpty(name) ? null : MBSaveLoad.GetSaveFileWithName(name)?.MetaData?[key];

    public string? LoadedSaveEntry(string key) => SaveEntry(MBSaveLoad.ActiveSaveSlotName, key);

    public bool Delete(string name) => MBSaveLoad.DeleteSaveGame(name);
}
