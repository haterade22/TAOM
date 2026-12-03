using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using SandBox.View.Map.Visuals;
using TaleWorlds.Library;
using TAOM.Core.Logging;

namespace TAOM.Features.PartyIconScale.Hooks;

/// <summary>
/// Patch53, the pack animal. Caravans, quest caravans and smugglers show an animal beside their leader, built by private
/// <c>MobilePartyVisual.AddMountToPartyIcon</c> with its own <c>0.3f</c>, so it stood at full size beside a leader of half size.
/// The transpiler gives it the MCM "Map Figure Scale", and the prefix keeps its place in proportion.
/// </summary>
[HarmonyPatchCategory("Patch53_PartyIconScale")]
[ClientOnly]
public static class Patch53_PartyIconScalePackAnimal
{
    private static IModLogger? _logger;
    private static MethodInfo? _getScale;

    public static void Initialize(IModLogger logger)
    {
        _logger = logger;
        _getScale = AccessTools.Method(typeof(PartyIconScaleConfig), nameof(PartyIconScaleConfig.GetScale));
    }

    public static MethodBase? TargetMethod() =>
        AccessTools.Method(typeof(MobilePartyVisual), "AddMountToPartyIcon");

    [HarmonyPrefix]
    public static void Prefix(ref Vec3 positionOffset) =>
        positionOffset = PartyIconScaleConfig.BesideLeader(positionOffset, PartyIconScaleConfig.GetScale());

    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
        PartyIconScaleTranspiler.RewritePackAnimalSite(instructions, _getScale, _logger);
}
