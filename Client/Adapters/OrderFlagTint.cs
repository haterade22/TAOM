using System.Collections.Generic;
using TaleWorlds.Engine;

namespace TAOM.Client.Adapters;

/// <summary>
/// The colour of the order flags, the markers on the ground that show where each soldier of a formation will stand. The base game's flag (the
/// <c>order_flag_small</c> metamesh, OrderTroopPlacer.cs:509) is a small dark peg that nearly vanishes on sand. It is tinted neon green through the
/// entity's factor colour, set here in one place. There is no contour: the base game fades and hides these flags with native calls (OrderTroopPlacer.cs:516-528),
/// and an always-visible contour could stay bright after a flag fades.
/// </summary>
internal static class OrderFlagTint
{
    /// <summary>Neon green, 0xAARRGGBB like every colour the engine takes.</summary>
    internal const uint Colour = 0xFF39FF14u;

    /// <summary>The factor colour multiplies the mesh colours. It is set once, when the flag is created, because the base game's alpha and fades (SetAlpha, FadeIn, FadeOut) act on the flag afterwards.</summary>
    internal static void Apply(GameEntity flag) => flag.SetFactorColor(Colour);

    /// <summary>The indexes of the flags a call added to the list: from the count before it, up to the count after it. Empty when the call added none.</summary>
    internal static IEnumerable<int> CreatedIndexes(int countBefore, int countAfter)
    {
        for (var i = System.Math.Max(0, countBefore); i < countAfter; i++)
            yield return i;
    }
}
