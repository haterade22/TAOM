using HarmonyLib;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.MissionViews.Order;
using TAOM.Client.Adapters;

namespace TAOM.Features.OrderFlagColour.Hooks;

/// <summary>
/// Patch181 (docs/features/order-flag-colour.md): the facing of the forming preview's markers. A prefix on the private
/// <c>OrderTroopPlacer.UpdateFormationDrawingForFormingOrder</c> (v1.5.7 OrderTroopPlacer.cs:321), which simulates a new width with each
/// formation keeping its own direction (OrderController.cs:1272-1294, <c>formation.Direction</c>) and calls <c>AddOrderPositionEntity</c> for each
/// soldier (:335) and each width mark (:348). Each marker takes the direction of the nearest selected formation
/// (<see cref="OrderMarkerFacing.SetOwnDirections"/>); the finalizer clears it. Callers: the mouse release (:487) and the preview in the
/// placer's tick (:632), on the main thread.
/// </summary>
[HarmonyPatch(typeof(OrderTroopPlacer), "UpdateFormationDrawingForFormingOrder")]
[HarmonyPatchCategory(OrderFlagColourModule.PatchCategory)]
public static class Patch181_MarkerFacingForming
{
    [HarmonyPrefix]
    public static void Prefix(OrderController? ____orderController)
    {
        if (GameNetwork.IsMultiplayer)
            return;
        OrderMarkerFacing.SetOwnDirections(____orderController ?? Mission.Current?.PlayerTeam?.PlayerOrderController);
    }

    [HarmonyFinalizer]
    public static void Finalizer()
    {
        OrderMarkerFacing.Clear();
        Patch181_OrderFlagColour.ClearSizing();
    }
}
