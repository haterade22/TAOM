using HarmonyLib;
using SandBox.ViewModelCollection;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// Patch178 (docs/reference/harmony-patch-registry.md, "Patch178_PlayerRoleFormations"): a prefix on the protected override
/// <c>SPOrderOfBattleVM.LoadConfiguration()</c> (v1.5.7 SPOrderOfBattleVM.cs:42), which <c>OrderOfBattleVM.Initialize</c> calls
/// before it deals the troops out (:791). It restores last battle's saved layout: each card's class, weights and filters, and
/// its captain and hero troops. When the player's team forms by role in this mission
/// (<see cref="SpawnAssignmentHooks.PlayerFormationsActive"/>, asked once per screen through <see cref="RoleScreenDecision"/>)
/// the cards instead keep what <c>RefreshFormation</c> gave them from the formations as spawned
/// (OrderOfBattleFormationItemVM.cs:812-865), so a saved class cannot disagree with the troops in a role formation. The method
/// also fetches the campaign behavior into the private field <c>_orderOfBattleBehavior</c>; nothing else in the class reads it
/// except <c>SaveConfiguration</c>, which <see cref="Patch178_SaveLayout"/> skips in the same missions, so this prefix leaves
/// the field alone. What is not restored in a role mission: last battle's filters, captains and hero troops (the player assigns
/// them again on the screen). In TAOM.Client because the target is client-only (ADR-013). Main thread, once per deployment screen.
/// </summary>
[HarmonyPatch(typeof(SPOrderOfBattleVM), "LoadConfiguration")]
[HarmonyPatchCategory(TroopRolesModule.PatchCategory)]
public static class Patch178_LoadSavedLayout
{
    [HarmonyPrefix]
    public static bool Prefix(object __instance)
    {
        return !RoleScreenDecision.IsActive(__instance, SpawnAssignmentHooks.PlayerFormationsActive);
    }
}
