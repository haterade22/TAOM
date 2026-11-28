using System.Collections.Generic;
using HarmonyLib;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.MissionViews.Order;
using TAOM.Client.Adapters;

namespace TAOM.Features.OrderFlagColour.Hooks;

/// <summary>
/// Patch177 (docs/features/order-flag-colour.md): a postfix on the private <c>OrderTroopPlacer.AddOrderPositionEntity</c> (v1.5.7
/// OrderTroopPlacer.cs:503), which builds and places the base game's order flags for a move, a drag or a formation preview, in the normal camera as
/// in the Seat. It tints the flag it just placed, once, with <see cref="OrderFlagTint"/>. It stands down in a multiplayer session (the order
/// code there is the server's), and tints in every single-player battle. Its callers are the placer's own preview methods in the mission screen
/// tick, on the main thread. <c>____orderPositionEntities</c> injects the private field <c>_orderPositionEntities</c>: three underscores, and the field's own leading underscore stays.
/// </summary>
[HarmonyPatch(typeof(OrderTroopPlacer), "AddOrderPositionEntity")]
[HarmonyPatchCategory(OrderFlagColourModule.PatchCategory)]
public static class Patch177_OrderFlagColour
{
    [HarmonyPostfix]
    public static void Postfix(int entityIndex, List<GameEntity> ____orderPositionEntities)
    {
        if (GameNetwork.IsMultiplayer || entityIndex < 0 || entityIndex >= ____orderPositionEntities.Count)
            return;
        var flag = ____orderPositionEntities[entityIndex];
        if (OrderFlagTint.NeedsTint(flag))
            OrderFlagTint.Apply(flag);
    }
}
