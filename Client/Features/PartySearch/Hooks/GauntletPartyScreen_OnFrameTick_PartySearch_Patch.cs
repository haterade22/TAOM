using System;
using HarmonyLib;
using SandBox.GauntletUI;
using TaleWorlds.Engine.GauntletUI;
using TAOM.Core.Logging;

namespace TAOM.Features.PartySearch.Hooks;

/// <summary>
/// Patch192 (#1731): while a search box of the party screen has the focus, the screen's hotkeys do not fire. Vanilla
/// <c>GauntletPartyScreen.OnFrameTick</c> (v1.5.7 :103-258) reads every key through <c>_gauntletLayer.Input</c> with
/// no focus test, so the letters typed in a box also fired Q, E, A, D, P, Escape and Enter. The prefix turns the
/// layer's keys off for this frame; <c>ScreenLayer.ProcessEvents</c> turns them on again before the next one
/// (PartySearchKeysBindingTests). The original always runs, and its close path reads no key.
/// </summary>
[HarmonyPatch(typeof(GauntletPartyScreen), "OnFrameTick")]
[HarmonyPatchCategory(PartySearchModule.PatchCategory)]
public static class GauntletPartyScreen_OnFrameTick_PartySearch_Patch
{
    /// <summary>Four underscores inject the private field <c>_gauntletLayer</c> (HarmonyFieldInjectionNamingTests).</summary>
    [HarmonyPrefix]
    public static void Prefix(GauntletLayer ____gauntletLayer)
    {
        try
        {
            if (____gauntletLayer != null && ____gauntletLayer.IsFocusedOnInput())
                ____gauntletLayer.Input.IsKeysAllowed = false;
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("PartySearch", "GauntletPartyScreen.OnFrameTick", ex);
        }
    }
}
