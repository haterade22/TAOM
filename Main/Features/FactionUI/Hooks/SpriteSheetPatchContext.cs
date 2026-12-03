using TAOM.Features.FactionUI.Resources;

namespace TAOM.Features.FactionUI.Hooks;

/// <summary>What the Patch189 entry points delegate to (#1712). Null leaves the engine's own loading as it is.</summary>
internal static class SpriteSheetPatchContext
{
    internal static SpriteSheetHolds? Holds { get; private set; }

    internal static void Initialize(SpriteSheetHolds? holds) => Holds = holds;
}
