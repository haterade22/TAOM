using HarmonyLib;
using TaleWorlds.MountAndBlade.ViewModelCollection.HUD.FormationMarker;

namespace TAOM.Features.SeatOfSeeing.Hooks;

/// <summary>
/// Patch140 (docs/features/seat-of-seeing.md, formation markers): prefix on the <c>MissionFormationMarkerVM.IsEnabled</c> setter that turns the
/// value to true while the player's view is in the Seat. The vanilla marker view writes <c>IsEnabled = Input.IsGameKeyDown(5) || Mission.IsOrderMenuOpen</c>
/// every screen tick (<c>MissionGauntletFormationMarker.cs:104</c>) and refreshes the markers only when the property reads true (<c>:110</c>), so
/// forcing the written value keeps vanilla's own refresh, positions and fade running with no key held. A write of true while seated, or of any value
/// off the Seat, is left as it is. Off the Seat the prefix returns at its first statement.
/// </summary>
[HarmonyPatch(typeof(MissionFormationMarkerVM), nameof(MissionFormationMarkerVM.IsEnabled), MethodType.Setter)]
[HarmonyPatchCategory(SeatOfSeeingModule.PatchCategory)]
public static class Patch140_FormationMarkersOn
{
    [HarmonyPrefix]
    public static void Prefix(ref bool value)
    {
        if (SeatPresence.IsSeated)
            value = true;
    }
}
