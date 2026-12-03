using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using SandBox.GauntletUI.BannerEditor;
using TaleWorlds.MountAndBlade.GauntletUI;
using TAOM.Features.FactionUI;
using TAOM.Features.FactionUI.Hooks;
using TAOM.Features.FactionUI.Resources;

namespace TAOM.Client.Features.FactionUI.Hooks;

/// <summary>The other half of <see cref="Patch189_BannerIconScreenOpened"/>: the sheets go with the last screen that holds them.</summary>
[HarmonyPatch]
[HarmonyPatchCategory(SpriteSheetsModule.BannerIcons)]
public static class Patch189_BannerIconScreenClosed
{
    [HarmonyTargetMethods]
    public static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.DeclaredMethod(typeof(BannerEditorView), nameof(BannerEditorView.OnFinalize));
        yield return AccessTools.DeclaredMethod(typeof(GauntletBannerBuilderScreen), "OnFinalize");
    }

    [HarmonyPostfix]
    public static void Postfix(object __instance) =>
        SpriteSheetPatchContext.Holds?.Release(__instance, SpriteSheetHolds.BannerIcons);
}
