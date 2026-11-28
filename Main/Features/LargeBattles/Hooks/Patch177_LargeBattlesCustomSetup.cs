using System;
using HarmonyLib;
using TaleWorlds.MountAndBlade.CustomBattle;
using TaleWorlds.MountAndBlade.CustomBattle.CustomBattle;
using TAOM.Core.Logging;

namespace TAOM.Features.LargeBattles.Hooks;

/// <summary>
/// Patch177, Large Battles' Custom Battle setup. A postfix on the <c>ArmyCompositionGroupVM</c> constructor (one per
/// side, v1.5.7) that raises <c>MaxArmySize</c> from vanilla's 1000 to the setting's slot cap, never lowering it. Runs when
/// the setup screen opens, before any game exists, so the category applies at the first main menu. Client only: the view
/// model does not exist on a dedicated server. A fault leaves vanilla's limit.
/// </summary>
[HarmonyPatch(typeof(ArmyCompositionGroupVM), MethodType.Constructor, new[] { typeof(TroopTypeSelectionPopUpVM) })]
[HarmonyPatchCategory(Patch177_LargeBattles.Category)]
[ClientOnly]
public static class Patch177_LargeBattlesCustomSetup
{
    [HarmonyPostfix]
    public static void Postfix(ArmyCompositionGroupVM __instance)
    {
        try
        {
            int? limit = Patch177_LargeBattles.CustomBattleMaxArmySize();
            if (limit != null && limit.Value > __instance.MaxArmySize)
                __instance.MaxArmySize = limit.Value;
        }
        catch (Exception ex)
        {
            Patch177_LargeBattles.Log($"[LargeBattles] Custom Battle army limit not raised: {ex.Message}");
        }
    }
}
