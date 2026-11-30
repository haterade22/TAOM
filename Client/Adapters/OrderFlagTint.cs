using System;
using System.Collections.Generic;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TAOM.Adapters;
using TAOM.Features.OrderFlagColour;

namespace TAOM.Client.Adapters;

/// <summary>
/// Makes each order position marker, the mark on the ground that shows where one soldier of a formation will stand, a small filled neon green
/// arrowhead that points the way the soldier will face. The base game's marker is the <c>order_flag_small</c> metamesh (OrderTroopPlacer.cs:509),
/// a small dark peg that nearly vanishes on sand; a factor colour on it did not show in game (build 28, 29 Nov 2026), because the factor
/// multiplies a dark texture. So the flag's metamesh is taken out of the entity and a copy of one cached arrowhead mesh put in, built in code
/// with the colour in its vertices, on a copy of the vertex colour material Realm Borders draws with (<see cref="BorderRenderAdapter.AutomaticMaterials"/>),
/// as the Marshal's Word order arrows are. The entity itself stays, so the base game's <c>SetVisibilityExcludeParents</c>, <c>SetAlpha</c>,
/// <c>FadeIn</c>, <c>FadeOut</c> and <c>HideIfNotFadingOut</c> (OrderTroopPlacer.cs:516-528, 549) still act on it, and nothing here calls them.
/// The facing is the entity's frame, set by <see cref="OrderMarkerFacing.Frame"/>.
/// </summary>
internal static class OrderFlagTint
{
    /// <summary>Neon green, 0xAARRGGBB like every colour the engine takes. The one value to change.</summary>
    internal const uint Colour = 0xFF39FF14u;

    private static Mesh? _arrowhead;
    private static bool _tried;

    /// <summary>
    /// Replaces the flag's metamesh with a copy of the arrowhead. Called once per marker, when it is created and still hidden, so the base
    /// game's alpha and fades act on the arrowhead afterwards. With no vertex colour material the flag stays as it was.
    /// </summary>
    internal static void Apply(GameEntity flag)
    {
        var arrowhead = Arrowhead();
        if (arrowhead == null)
            return;

        for (var i = flag.MultiMeshComponentCount - 1; i >= 0; i--)
            flag.RemoveMultiMesh(flag.GetMetaMesh(i));

        flag.AddMesh(arrowhead.CreateCopy());
    }

    /// <summary>The indexes of the flags a call added to the list: from the count before it, up to the count after it. Empty when the call added none.</summary>
    internal static IEnumerable<int> CreatedIndexes(int countBefore, int countAfter)
    {
        for (var i = Math.Max(0, countBefore); i < countAfter; i++)
            yield return i;
    }

    /// <summary>The one arrowhead mesh, built the first time a marker needs it; null when no vertex colour material exists.</summary>
    private static Mesh? Arrowhead()
    {
        if (_tried)
            return _arrowhead;
        _tried = true;
        foreach (var name in BorderRenderAdapter.AutomaticMaterials)
        {
            var source = Material.GetFromResource(name);
            if (source == null)
                continue;
            var material = source.CreateCopy();
            material.Flags |= BorderRenderAdapter.BorderFlags(drawThroughTerrain: false);
            _arrowhead = Build(material);
            return _arrowhead;
        }

        return null;
    }

    private static Mesh Build(Material material)
    {
        var mesh = Mesh.CreateMesh(true);
        mesh.SetMaterial(material);
        var both = BorderRenderAdapter.NeedsSecondWinding(material.Flags);
        var corners = OrderArrowhead.Triangles;
        var uv = Vec2.Zero;
        var handle = mesh.LockEditDataWrite();
        try
        {
            for (var i = 0; i < corners.Count; i += 3)
            {
                var a = Corner(corners[i]);
                var b = Corner(corners[i + 1]);
                var c = Corner(corners[i + 2]);
                mesh.AddTriangleWithVertexColors(a, b, c, uv, uv, uv, Colour, Colour, Colour, handle);
                if (both)
                    mesh.AddTriangleWithVertexColors(c, b, a, uv, uv, uv, Colour, Colour, Colour, handle);
            }
        }
        finally
        {
            mesh.UnlockEditDataWrite(handle);
        }

        mesh.ComputeNormals();
        mesh.RecomputeBoundingBox();
        return mesh;
    }

    private static Vec3 Corner((float X, float Y) corner) => new(corner.X, corner.Y, OrderArrowhead.Lift);
}
