using TaleWorlds.Engine;

namespace TAOM.Client.Adapters;

/// <summary>
/// The colour of the order flags, the markers on the ground that show where each soldier of a formation will stand. The base game's flag (the
/// <c>order_flag_small</c> metamesh, OrderTroopPlacer.cs:509) is a small dark peg that nearly vanishes on sand. It is tinted and outlined in one neon
/// green, set here in one place. The outline is drawn through terrain and props, so a flag behind a rise still shows.
/// </summary>
internal static class OrderFlagTint
{
    /// <summary>Neon green, 0xAARRGGBB like every colour the engine takes.</summary>
    internal const uint Colour = 0xFF39FF14u;

    /// <summary>The factor colour multiplies the mesh colours; the contour is drawn whatever the mesh's material does with it.</summary>
    internal static void Apply(GameEntity flag)
    {
        flag.SetFactorColor(Colour);
        flag.SetContourColor(Colour, alwaysVisible: true);
    }

    /// <summary>True when the flag has not been tinted yet, so a caller that sees the same flag every frame calls <see cref="Apply"/> once.</summary>
    internal static bool NeedsTint(GameEntity flag) => flag.GetFactorColor() != Colour;
}
