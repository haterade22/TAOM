using HarmonyLib;
using TaleWorlds.MountAndBlade.ViewModelCollection.OrderOfBattle;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// Patch178 (docs/reference/harmony-patch-registry.md, "Patch178_PlayerRoleFormations"): a prefix on the private
/// <c>OrderOfBattleVM.DistributeAllTroops()</c> (v1.5.7 OrderOfBattleVM.cs:1532), which <c>Initialize</c> calls once, after
/// <c>LoadConfiguration</c> (:791, :794). It pools the troops of every class and deals them out again by each card's class and
/// weight, which would undo the split by role the spawn models made. When the player's own team forms by role in this mission
/// (<see cref="SpawnAssignmentHooks.PlayerFormationsActive"/>, asked once per screen through <see cref="RoleScreenDecision"/>) the prefix skips it. Nothing else in it is needed: its last step
/// calls <c>OnSizeChanged</c> on every card, and <c>Initialize</c> has just done that (:762-765) with the troops where they
/// stand. In TAOM.Client because the target is client-only (ADR-013). Main thread, once per deployment screen.
/// </summary>
[HarmonyPatch(typeof(OrderOfBattleVM), "DistributeAllTroops")]
[HarmonyPatchCategory(TroopRolesModule.PatchCategory)]
public static class Patch178_DistributeAllTroops
{
    [HarmonyPrefix]
    public static bool Prefix(object __instance)
    {
        return !RoleScreenDecision.IsActive(__instance, SpawnAssignmentHooks.PlayerFormationsActive);
    }
}
