using HarmonyLib;
using TaleWorlds.MountAndBlade.ViewModelCollection.HUD.FormationMarker;
using TAOM.Client.Features.SeatOfSeeing;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Features.SeatOfSeeing.Hooks;

/// <summary>
/// Patch140 (docs/features/seat-of-seeing.md, company standards): prefix on the <c>MissionFormationMarkerVM.IsEnabled</c> setter. While the view is in
/// the Seat and the Seat's company standards stand (<see cref="SeatBannerPresence"/>), the value turns false, so vanilla's round markers fade out and
/// the standards take their place. In the Seat with no standards (their prefab failed to load) it turns true, as before the standards: the vanilla
/// marker view writes <c>IsEnabled = Input.IsGameKeyDown(5) || Mission.IsOrderMenuOpen</c> every screen tick (<c>MissionGauntletFormationMarker.cs:104</c>)
/// and refreshes the markers only when the property reads true (<c>:110</c>). The decision is <see cref="SeatBannerRules.VanillaMarkersOn"/>. Off the
/// Seat the prefix returns at its first statement.
/// </summary>
[HarmonyPatch(typeof(MissionFormationMarkerVM), nameof(MissionFormationMarkerVM.IsEnabled), MethodType.Setter)]
[HarmonyPatchCategory(SeatOfSeeingModule.PatchCategory)]
public static class Patch140_FormationMarkersOn
{
    [HarmonyPrefix]
    public static void Prefix(ref bool value)
    {
        if (SeatPresence.IsSeated)
            value = SeatBannerRules.VanillaMarkersOn(value, seated: true, SeatBannerPresence.Stand);
    }
}
