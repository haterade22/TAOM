using HarmonyLib;
using SandBox.ViewModelCollection;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// Patch178 (docs/reference/harmony-patch-registry.md, "Patch178_PlayerRoleFormations"): a prefix on the protected override
/// <c>SPOrderOfBattleVM.SaveConfiguration()</c> (v1.5.7 SPOrderOfBattleVM.cs:166-203), which <c>OrderOfBattleVM.OnDeploymentFinalized</c>
/// calls once when the player deploys (OrderOfBattleVM.cs:1403). Left to run, it would write the cards of a role battle into
/// <c>OrderOfBattleCampaignBehavior</c> and replace the player's own saved layout, which the next battle then applies to every
/// side. While the player's team forms by role in this mission the prefix skips it, so that layout stays as it was. It agrees
/// with its two siblings through <see cref="RoleScreenDecision"/>: a screen whose layout was loaded saves it, and one whose
/// layout was not loaded does not. In TAOM.Client because the target is client-only (ADR-013). Main thread, once per deployment.
/// </summary>
[HarmonyPatch(typeof(SPOrderOfBattleVM), "SaveConfiguration")]
[HarmonyPatchCategory(TroopRolesModule.PatchCategory)]
public static class Patch178_SaveLayout
{
    [HarmonyPrefix]
    public static bool Prefix(object __instance)
    {
        return !RoleScreenDecision.IsActive(__instance, SpawnAssignmentHooks.PlayerFormationsActive);
    }
}
