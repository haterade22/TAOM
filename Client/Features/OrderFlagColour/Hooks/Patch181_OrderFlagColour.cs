using System;
using System.Collections.Generic;
using HarmonyLib;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.MissionViews.Order;
using TAOM.Client.Adapters;

namespace TAOM.Features.OrderFlagColour.Hooks;

/// <summary>
/// Patch181 (docs/features/order-flag-colour.md): a prefix and postfix on the private <c>OrderTroopPlacer.AddOrderPositionEntity</c> (v1.5.7
/// OrderTroopPlacer.cs:503), which builds and places the base game's order flags for a move, a drag or a formation preview, in the normal camera as
/// in the Seat. The loop at lines 505-512 creates the missing flags; the method then sets the flag's frame to an identity rotation at the ground
/// point (lines 515-516) and calls SetAlpha, FadeIn or FadeOut on it (lines 517-528). The prefix keeps the list's count in <c>__state</c> and the
/// postfix turns only the flags the loop just created into neon green arrowheads (<see cref="OrderFlagTint.Apply"/>), so each marker changes once,
/// at creation, and the base game's alpha and fades still act on it. On every call the postfix then turns the flag at the index to the facing
/// the drawing method's prefix set (<see cref="OrderMarkerFacing"/>), after vanilla's SetFrame, and sizes it by its distance from the combat
/// camera (<see cref="OrderMarkerSizing"/>, read once per drawing at index 0, where every drawing method starts). Every caller goes through this one list: the drag
/// preview (giveOrder false), the placed markers after release (giveOrder true, FadeOut), the destination preview (alpha 0.7) and the forming
/// and facing previews (lines 303, 316, 335, 348, 421). It stands down in a multiplayer session (the order code there is the server's), and acts
/// in every single-player battle. Its callers are the placer's own preview methods in the mission screen tick, on the main thread.
/// <c>____orderPositionEntities</c> injects the private field <c>_orderPositionEntities</c>: three underscores, and the field's own leading underscore stays.
/// </summary>
[HarmonyPatch(typeof(OrderTroopPlacer), "AddOrderPositionEntity")]
[HarmonyPatchCategory(OrderFlagColourModule.PatchCategory)]
public static class Patch181_OrderFlagColour
{
    [HarmonyPrefix]
    public static void Prefix(List<GameEntity> ____orderPositionEntities, out int __state) =>
        __state = GameNetwork.IsMultiplayer ? -1 : ____orderPositionEntities.Count;

    [ThreadStatic]
    private static OrderMarkerSizing _sizing;

    internal static void ClearSizing() => _sizing = default;

    [HarmonyPostfix]
    public static void Postfix(OrderTroopPlacer __instance, List<GameEntity> ____orderPositionEntities, OrderController? ____orderController, int entityIndex,
        in Vec3 groundPosition, int __state)
    {
        if (__state < 0)
            return;
        foreach (var index in OrderFlagTint.CreatedIndexes(__state, ____orderPositionEntities.Count))
            OrderFlagTint.Apply(____orderPositionEntities[index]);

        if (entityIndex < 0 || entityIndex >= ____orderPositionEntities.Count)
            return;
        if (entityIndex == 0)
            _sizing = OrderMarkerSizing.Read(__instance.MissionScreen?.CombatCamera, (____orderController ?? Mission.Current?.PlayerTeam?.PlayerOrderController)?.SelectedFormations);
        var scale = _sizing.At(in groundPosition);
        var faced = OrderMarkerFacing.TryAt(groundPosition.AsVec2, out var x, out var y);
        if (!faced && !(scale > 1f))
            return;
        if (!faced)
        {
            x = 0f;
            y = 1f;
        }

        var frame = OrderMarkerFacing.Frame(in groundPosition, x, y, scale);
        ____orderPositionEntities[entityIndex].SetFrame(ref frame);
    }
}
