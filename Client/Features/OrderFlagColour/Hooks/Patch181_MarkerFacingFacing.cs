using HarmonyLib;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.MissionViews.Order;
using TAOM.Client.Adapters;

namespace TAOM.Features.OrderFlagColour.Hooks;

/// <summary>
/// Patch181 (docs/features/order-flag-colour.md): the facing of a facing order's markers. A prefix on the private
/// <c>OrderTroopPlacer.UpdateFormationDrawingForFacingOrder</c> (v1.5.7 OrderTroopPlacer.cs:293), which turns the selected formations toward the
/// order flag (<c>GetOrderLookAtDirection</c> at :297) and calls <c>AddOrderPositionEntity</c> for each soldier (:303). The prefix sets that same
/// direction as the facing (<see cref="OrderMarkerFacing.SetLookAt"/>) and the finalizer clears it. Callers: the mouse release (:483) and the
/// preview in the placer's tick (:624), on the main thread.
/// </summary>
[HarmonyPatch(typeof(OrderTroopPlacer), "UpdateFormationDrawingForFacingOrder")]
[HarmonyPatchCategory(OrderFlagColourModule.PatchCategory)]
public static class Patch181_MarkerFacingFacing
{
    [HarmonyPrefix]
    public static void Prefix(OrderTroopPlacer __instance, OrderController? ____orderController)
    {
        var screen = __instance.MissionScreen;
        if (GameNetwork.IsMultiplayer || screen == null)
            return;
        OrderMarkerFacing.SetLookAt(____orderController ?? Mission.Current?.PlayerTeam?.PlayerOrderController, screen.GetOrderFlagPosition().AsVec2);
    }

    [HarmonyFinalizer]
    public static void Finalizer()
    {
        OrderMarkerFacing.Clear();
        Patch181_OrderFlagColour.ClearSizing();
    }
}
