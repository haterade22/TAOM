using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Adapters;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.OrderFlagColour;

/// <summary>
/// The order position markers are neon green dots: the colour and its linear form, the dot that replaces the flag mesh, and the two places that
/// apply it (the pool's own markers and the base game's). The look is an in-game row.
/// </summary>
[TestClass]
public class OrderFlagColourTests
{
    private static string Code(string path) => Regex.Replace(RepoPaths.ReadSource(path, stripComments: true), @"\s+", " ");

    [TestMethod]
    public void TheColour_IsOpaqueNeonGreen_InTheEnginesAlphaRedGreenBlueOrder()
    {
        Assert.AreEqual(0xFF39FF14u, OrderFlagTint.Colour);
        Assert.AreEqual(0xFFu, OrderFlagTint.Colour >> 24, "opaque");
        Assert.IsTrue(((OrderFlagTint.Colour >> 8) & 0xFF) > 0xF0 && ((OrderFlagTint.Colour >> 16) & 0xFF) < 0x60 && (OrderFlagTint.Colour & 0xFF) < 0x30, "green dominates");
    }

    [TestMethod]
    public void ToLinear_NeonGreen_GivesTheSrgbCurveValuePerChannel()
    {
        // R 0x39 = 0.2235 -> 0.0409 -> 10; G 0xFF stays; B 0x14 = 0.0784 -> 0.0062 -> 2.
        Assert.AreEqual(0xFF0AFF02u, OrderFlagTint.ToLinear(0xFF39FF14u));
        Assert.AreEqual(OrderFlagTint.ToLinear(OrderFlagTint.Colour), OrderFlagTint.LinearColour);
    }

    [TestMethod]
    public void ToLinear_BlackWhiteAndAlpha_EndsStayAndAlphaIsKept()
    {
        Assert.AreEqual(0xFFFFFFFFu, OrderFlagTint.ToLinear(0xFFFFFFFFu));
        Assert.AreEqual(0xFF000000u, OrderFlagTint.ToLinear(0xFF000000u));
        Assert.AreEqual(0x80FFFFFFu, OrderFlagTint.ToLinear(0x80FFFFFFu), "alpha is not a colour channel");
        Assert.AreEqual(0x00010101u, OrderFlagTint.ToLinear(0x000A0A0Au), "the straight segment: 10/255/12.92*255 rounds to 1");
    }

    [TestMethod]
    public void Apply_SwapsTheFlagMeshForAGreenDotDecal_InTheVanillaMapOrder_AndLeavesFadesToTheBaseGame()
    {
        var code = Code("Client/Adapters/OrderFlagTint.cs");

        StringAssert.Contains(code, "internal const string DotMaterial = \"map_circle_decal\";");
        StringAssert.Contains(code, "var material = Material.GetFromResource(DotMaterial); if (material == null) return;");
        StringAssert.Contains(code, "for (var i = flag.MultiMeshComponentCount - 1; i >= 0; i--) flag.RemoveMultiMesh(flag.GetMetaMesh(i));");
        StringAssert.Contains(code, "var decal = Decal.CreateDecal(); decal.SetMaterial(material); flag.Scene.AddDecalInstance(decal, \"editor_set\", deletable: false); flag.AddComponent(decal);");
        StringAssert.Contains(code, "decal.SetVectorArgument(TileWidth, 1f, TileWidth * DotTile, 0f); decal.SetFactor1Linear(LinearColour);");
        Assert.IsTrue(code.IndexOf("Material.GetFromResource(", System.StringComparison.Ordinal) < code.IndexOf("RemoveMultiMesh(", System.StringComparison.Ordinal),
            "a missing material keeps the flag: the mesh goes only once the dot can be built");
        foreach (var call in new[] { "SetAlpha(", "FadeIn(", "FadeOut(", "SetVisibility", "SetContourColor(", "SetIsVisible(" })
            Assert.IsFalse(code.Contains(call), $"{call} belongs to the base game's own fade and hide calls on the entity");
    }

    [TestMethod]
    public void TheDotTile_IsTheMapsMoveTargetTile()
    {
        // MapScreen draws the move target with tile num3 = 0 of map_circle_decal's six-tile strip when no party is under the cursor.
        Assert.AreEqual(0, OrderFlagTint.DotTile);
    }

    [TestMethod]
    public void CreatedIndexes_AreTheOnesTheCallAdded()
    {
        CollectionAssert.AreEqual(new[] { 3, 4 }, OrderFlagTint.CreatedIndexes(3, 5).ToArray());
        CollectionAssert.AreEqual(new int[0], OrderFlagTint.CreatedIndexes(5, 5).ToArray(), "a redraw of existing flags adds none");
        CollectionAssert.AreEqual(new[] { 0, 1 }, OrderFlagTint.CreatedIndexes(-1, 2).ToArray());
        CollectionAssert.AreEqual(new int[0], OrderFlagTint.CreatedIndexes(4, 2).ToArray());
    }

    [TestMethod]
    public void ThePool_MakesEachMarkerItBuildsADot_AfterTheVanillaConstruction()
    {
        var code = Code("Client/Adapters/OrderFlagPool.cs");

        StringAssert.Contains(code, "entity.SetVisibilityExcludeParents(visible: false); OrderFlagTint.Apply(entity); _pool.Add(entity);");
    }

    [TestMethod]
    public void TheVanillaPatch_RemembersTheCountInThePrefix_AndMakesDotsOfOnlyTheFlagsTheLoopCreated_InSinglePlayer()
    {
        var code = Code("Client/Features/OrderFlagColour/Hooks/Patch179_OrderFlagColour.cs");

        StringAssert.Contains(code, "[HarmonyPatch(typeof(OrderTroopPlacer), \"AddOrderPositionEntity\")]");
        StringAssert.Contains(code, "[HarmonyPatchCategory(OrderFlagColourModule.PatchCategory)]");
        StringAssert.Contains(code, "public static void Prefix(List<GameEntity> ____orderPositionEntities, out int __state) => __state = GameNetwork.IsMultiplayer ? -1 : ____orderPositionEntities.Count;");
        StringAssert.Contains(code, "public static void Postfix(List<GameEntity> ____orderPositionEntities, int __state)");
        StringAssert.Contains(code, "if (__state < 0) return;");
        StringAssert.Contains(code, "foreach (var index in OrderFlagTint.CreatedIndexes(__state, ____orderPositionEntities.Count)) OrderFlagTint.Apply(____orderPositionEntities[index]);");
    }
}
