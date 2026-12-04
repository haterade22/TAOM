using HarmonyLib;
using TaleWorlds.MountAndBlade.GauntletUI;
using TaleWorlds.TwoDimension;
using TAOM.Features.FactionUI;
using TAOM.Features.FactionUI.Hooks;
using TAOM.Features.FactionUI.Resources;

namespace TAOM.Client.Features.FactionUI.Hooks;

/// <summary>
/// The engine picks the next loading picture without loading a sheet (#1712): it loads the sheet with the picture's number, which is
/// not the sheet that holds it (TAOM has 9 pictures on 2 sheets), and a themed painting often replaces the picture.
/// <see cref="Patch189_LoadingPictureShown"/> loads the right sheet. Target: the private
/// <c>GauntletDefaultLoadingWindowManager.LoadImage</c> (v1.5.7), called by the loading window's view model only: once when it is
/// built and once for each loading screen.
/// </summary>
[HarmonyPatch(typeof(GauntletDefaultLoadingWindowManager), "LoadImage")]
[HarmonyPatchCategory(SpriteSheetsModule.LoadingPictures)]
public static class Patch189_LoadingPictureLoad
{
    [HarmonyPrefix]
    public static bool Prefix(SpriteCategory? ____sploadingCategory, int index, out string imageName)
    {
        imageName = string.Empty;
        if (SpriteSheetPatchContext.Holds == null
            || ____sploadingCategory?.Name != SpriteSheetHolds.LoadingPictures
            || index < 1 || index > ____sploadingCategory.SpriteParts.Count)
            return true;

        imageName = ____sploadingCategory.SpriteParts[index - 1].Name;
        return false;
    }
}
