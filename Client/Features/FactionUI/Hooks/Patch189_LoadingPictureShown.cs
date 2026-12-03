using HarmonyLib;
using TaleWorlds.MountAndBlade.GauntletUI;
using TAOM.Features.FactionUI;
using TAOM.Features.FactionUI.Hooks;
using TAOM.Features.FactionUI.Resources;

namespace TAOM.Client.Features.FactionUI.Hooks;

/// <summary>
/// Loads the sheet of the loading picture that the player will see, and frees the other ones (#1712). A postfix on the
/// <c>LoadingWindowViewModel.LoadingImageName</c> setter, so it reads the name that Patch95's prefix left: a themed painting is not on
/// a sheet and loads none, and vanilla's picture gets its sheet when the option is off, no painting is installed or a painting does
/// not load. A hidden window loads nothing; enabling it sets the next picture before a frame is drawn (v1.5.7 <c>HandleEnable</c>).
/// </summary>
[HarmonyPatch(typeof(LoadingWindowViewModel), nameof(LoadingWindowViewModel.LoadingImageName), MethodType.Setter)]
[HarmonyPatchCategory(SpriteSheetsModule.LoadingPictures)]
public static class Patch189_LoadingPictureShown
{
    private const string Holder = "loading window";

    [HarmonyPostfix]
    public static void Postfix(LoadingWindowViewModel __instance)
    {
        if (__instance.Enabled)
            SpriteSheetPatchContext.Holds?.HoldSheetOf(Holder, SpriteSheetHolds.LoadingPictures, __instance.LoadingImageName);
    }
}
