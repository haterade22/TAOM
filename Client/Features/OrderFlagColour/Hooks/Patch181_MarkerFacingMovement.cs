using HarmonyLib;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.MissionViews.Order;
using TAOM.Client.Adapters;

namespace TAOM.Features.OrderFlagColour.Hooks;

/// <summary>
/// Patch181 (docs/features/order-flag-colour.md): the facing of a drawn line's markers. A prefix on the private
/// <c>OrderTroopPlacer.UpdateFormationDrawingForMovementOrder</c> (v1.5.7 OrderTroopPlacer.cs:403), which simulates the line from the start to
/// the end position and calls <c>AddOrderPositionEntity</c> for each soldier (:421). The simulation hands back positions only, so the prefix sets
/// the line's front as the facing (<see cref="OrderMarkerFacing.SetLine"/>) and the finalizer clears it. Its caller is
/// <c>UpdateFormationDrawing</c> (:397), in the mission screen tick on the main thread. <c>____orderController</c> is the placer's own controller,
/// null when it uses the player team's (the field at :76, set at :132; the getter at :105-114).
/// </summary>
[HarmonyPatch(typeof(OrderTroopPlacer), "UpdateFormationDrawingForMovementOrder")]
[HarmonyPatchCategory(OrderFlagColourModule.PatchCategory)]
public static class Patch181_MarkerFacingMovement
{
    [HarmonyPrefix]
    public static void Prefix(OrderController? ____orderController, WorldPosition formationRealStartingPosition, WorldPosition formationRealEndingPosition,
        bool isFormationLayoutVertical)
    {
        if (GameNetwork.IsMultiplayer)
            return;
        OrderMarkerFacing.SetLine(____orderController ?? Mission.Current?.PlayerTeam?.PlayerOrderController, formationRealStartingPosition.AsVec2,
            formationRealEndingPosition.AsVec2, isFormationLayoutVertical);
    }

    [HarmonyFinalizer]
    public static void Finalizer()
    {
        OrderMarkerFacing.Clear();
        Patch181_OrderFlagColour.ClearSizing();
    }
}
