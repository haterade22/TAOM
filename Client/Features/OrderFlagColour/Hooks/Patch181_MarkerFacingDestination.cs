using HarmonyLib;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.MissionViews.Order;
using TAOM.Client.Adapters;

namespace TAOM.Features.OrderFlagColour.Hooks;

/// <summary>
/// Patch181 (docs/features/order-flag-colour.md): the facing of the destination preview's markers. A prefix on the private
/// <c>OrderTroopPlacer.UpdateFormationDrawingForDestination</c> (v1.5.7 OrderTroopPlacer.cs:308), which draws each soldier's order position from
/// <c>SimulateDestinationFrames</c> (:311) and calls <c>AddOrderPositionEntity</c> for each (:316). The positions carry no facing, so each marker
/// takes the direction of the nearest selected formation (<see cref="OrderMarkerFacing.SetOwnDirections"/>); the finalizer clears it. Its
/// caller is the preview in the placer's tick (:641), on the main thread.
/// </summary>
[HarmonyPatch(typeof(OrderTroopPlacer), "UpdateFormationDrawingForDestination")]
[HarmonyPatchCategory(OrderFlagColourModule.PatchCategory)]
public static class Patch181_MarkerFacingDestination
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
