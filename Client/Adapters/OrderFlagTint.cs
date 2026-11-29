using System.Collections.Generic;
using TaleWorlds.Engine;

namespace TAOM.Client.Adapters;

/// <summary>
/// Makes each order position marker, the mark on the ground that shows where one soldier of a formation will stand, a neon green dot. The base
/// game's marker is the <c>order_flag_small</c> metamesh (OrderTroopPlacer.cs:509), a small dark peg that nearly vanishes on sand; a factor colour
/// on it did not show in game (build 28, 29 Nov 2026), because the factor multiplies a dark texture. So the flag's metamesh is taken out of the
/// entity and a ground decal put in: the <c>map_circle_decal</c> material, tile 0 of its six-tile strip, which the campaign map draws as its move
/// target (SandBox.View MapScreen: <c>DecalEntity.Create</c> at :62-75, <c>SetVectorArgument(0.166f, 1f, 0.166f * num3, 0f)</c> and
/// <c>SetFactor1Linear</c> at :2536-2537, <c>num3 = 0</c> with no party under the cursor). The entity itself stays, so the base game's
/// <c>SetVisibilityExcludeParents</c>, <c>SetAlpha</c>, <c>FadeIn</c>, <c>FadeOut</c> and <c>HideIfNotFadingOut</c> (OrderTroopPlacer.cs:516-528,
/// 549) still act on it, and nothing here calls them. There is no contour: one could stay bright after a fade.
/// </summary>
internal static class OrderFlagTint
{
    /// <summary>Neon green, 0xAARRGGBB like every colour the engine takes. The one value to change.</summary>
    internal const uint Colour = 0xFF39FF14u;

    /// <summary>The decal material of the dot.</summary>
    internal const string DotMaterial = "map_circle_decal";

    /// <summary>The tile of the material's strip: 0, the campaign map's move target.</summary>
    internal const int DotTile = 0;

    /// <summary>One tile of the six-tile strip, the width vanilla passes.</summary>
    private const float TileWidth = 0.166f;

    /// <summary><see cref="Colour"/> in linear space, for <c>Decal.SetFactor1Linear</c>, the call vanilla colours this decal with.</summary>
    internal static readonly uint LinearColour = ToLinear(Colour);

    /// <summary>
    /// Replaces the flag's metamesh with the dot. Called once per marker, when it is created and still hidden, so the base game's alpha and fades
    /// act on the dot afterwards. A missing material leaves the flag as it was.
    /// </summary>
    internal static void Apply(GameEntity flag)
    {
        var material = Material.GetFromResource(DotMaterial);
        if (material == null)
            return;

        for (var i = flag.MultiMeshComponentCount - 1; i >= 0; i--)
            flag.RemoveMultiMesh(flag.GetMetaMesh(i));

        var decal = Decal.CreateDecal();
        decal.SetMaterial(material);
        flag.Scene.AddDecalInstance(decal, "editor_set", deletable: false);
        flag.AddComponent(decal);
        decal.SetVectorArgument(TileWidth, 1f, TileWidth * DotTile, 0f);
        decal.SetFactor1Linear(LinearColour);
    }

    /// <summary>An 0xAARRGGBB colour with each colour channel taken through the sRGB curve to linear; alpha unchanged.</summary>
    internal static uint ToLinear(uint srgb)
    {
        var result = srgb & 0xFF000000u;
        for (var shift = 0; shift <= 16; shift += 8)
        {
            var c = ((srgb >> shift) & 0xFF) / 255.0;
            var linear = c <= 0.04045 ? c / 12.92 : System.Math.Pow((c + 0.055) / 1.055, 2.4);
            result |= (uint)System.Math.Round(linear * 255.0) << shift;
        }

        return result;
    }

    /// <summary>The indexes of the flags a call added to the list: from the count before it, up to the count after it. Empty when the call added none.</summary>
    internal static IEnumerable<int> CreatedIndexes(int countBefore, int countAfter)
    {
        for (var i = System.Math.Max(0, countBefore); i < countAfter; i++)
            yield return i;
    }
}
