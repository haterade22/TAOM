using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using SandBox.GauntletUI.BannerEditor;
using TaleWorlds.MountAndBlade.GauntletUI;
using TAOM.Features.FactionUI;
using TAOM.Features.FactionUI.Hooks;
using TAOM.Features.FactionUI.Resources;

namespace TAOM.Client.Features.FactionUI.Hooks;

/// <summary>
/// Loads TAOM's banner icons when a screen that shows them opens (#1712): <c>BannerEditorView</c> (the editor of character creation and
/// of a campaign, vanilla or themed; its movie loads later, in <c>OnTick</c>) and the engine's banner builder.
/// <see cref="Patch189_BannerIconScreenClosed"/> lets go of them. It does not follow the base game's <c>ui_bannericons</c>: the engine
/// never unloads that one after a campaign's editor or a left culture stage (v1.5.7 <c>BannerEditorView.OnFinalize</c>,
/// <c>CharacterCreationCultureStageView.OnFinalize</c>).
/// </summary>
[HarmonyPatch]
[HarmonyPatchCategory(SpriteSheetsModule.BannerIcons)]
public static class Patch189_BannerIconScreenOpened
{
    [HarmonyTargetMethods]
    public static IEnumerable<MethodBase> TargetMethods()
    {
        yield return typeof(BannerEditorView).GetConstructors().Single();
        yield return AccessTools.DeclaredMethod(typeof(GauntletBannerBuilderScreen), "OnInitialize");
    }

    [HarmonyPostfix]
    public static void Postfix(object __instance) =>
        SpriteSheetPatchContext.Holds?.HoldAll(__instance, SpriteSheetHolds.BannerIcons);
}
