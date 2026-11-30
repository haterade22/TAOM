using System.Reflection;
using HarmonyLib;
using TaleWorlds.MountAndBlade.GauntletUI;
using TaleWorlds.MountAndBlade.ViewModelCollection.Order;

namespace TAOM.Client.Adapters;

/// <summary>
/// The order panel's view model, read from the handler that owns it. <c>GauntletOrderUIHandler._dataSource</c> is protected (v1.5.6
/// GauntletOrderUIHandler.cs:41), so the field is found once and shared by the Seat's panel reads and the company cards.
/// </summary>
internal static class OrderPanelAccess
{
    private static readonly FieldInfo? DataSource = AccessTools.Field(typeof(GauntletOrderUIHandler), "_dataSource");

    /// <summary>The handler's panel view model; null when the field is missing or the handler is null.</summary>
    internal static MissionOrderVM? Of(GauntletOrderUIHandler? handler) =>
        handler == null || DataSource == null ? null : DataSource.GetValue(handler) as MissionOrderVM;

    /// <summary>True when the field was found.</summary>
    internal static bool Available => DataSource != null;
}
