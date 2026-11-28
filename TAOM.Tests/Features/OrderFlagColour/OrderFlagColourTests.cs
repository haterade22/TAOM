using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Adapters;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.OrderFlagColour;

/// <summary>The order flags are one neon green: the colour, and the two places that apply it (the pool's own flags and the base game's). The look is an in-game row.</summary>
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
    public void TheTint_SetsOnlyTheFactorColour_FromOneConstant_WithNoContourToOutliveAFade()
    {
        var code = Code("Client/Adapters/OrderFlagTint.cs");

        StringAssert.Contains(code, "internal static void Apply(GameEntity flag) => flag.SetFactorColor(Colour);");
        Assert.IsFalse(code.Contains("SetContourColor("), "the base game fades and hides these flags; a contour could stay bright");
        Assert.IsFalse(code.Contains("GetFactorColor"), "no per-redraw read: the base game's alpha is not overwritten");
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
    public void ThePool_TintsEachFlagItBuilds_AfterTheVanillaConstruction()
    {
        var code = Code("Client/Adapters/OrderFlagPool.cs");

        StringAssert.Contains(code, "entity.SetVisibilityExcludeParents(visible: false); OrderFlagTint.Apply(entity); _pool.Add(entity);");
    }

    [TestMethod]
    public void TheVanillaPatch_RemembersTheCountInThePrefix_AndTintsOnlyTheFlagsTheLoopCreated_InSinglePlayer()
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
