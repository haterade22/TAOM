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
    public void TheTint_SetsTheFactorColourAndAnAlwaysVisibleContour_FromOneConstant()
    {
        var code = Code("Client/Adapters/OrderFlagTint.cs");

        StringAssert.Contains(code, "flag.SetFactorColor(Colour);");
        StringAssert.Contains(code, "flag.SetContourColor(Colour, alwaysVisible: true);");
        StringAssert.Contains(code, "flag.GetFactorColor() != Colour");
    }

    [TestMethod]
    public void ThePool_TintsEachFlagItBuilds_AfterTheVanillaConstruction()
    {
        var code = Code("Client/Adapters/OrderFlagPool.cs");

        StringAssert.Contains(code, "entity.SetVisibilityExcludeParents(visible: false); OrderFlagTint.Apply(entity); _pool.Add(entity);");
    }

    [TestMethod]
    public void TheVanillaPatch_TintsTheFlagAtTheIndexItWasGiven_InEverySinglePlayerBattle_AndOnlyOnce()
    {
        var code = Code("Client/Features/OrderFlagColour/Hooks/Patch179_OrderFlagColour.cs");

        StringAssert.Contains(code, "[HarmonyPatch(typeof(OrderTroopPlacer), \"AddOrderPositionEntity\")]");
        StringAssert.Contains(code, "[HarmonyPatchCategory(OrderFlagColourModule.PatchCategory)]");
        StringAssert.Contains(code, "public static void Postfix(int entityIndex, List<GameEntity> ____orderPositionEntities)");
        StringAssert.Contains(code, "if (GameNetwork.IsMultiplayer || entityIndex < 0 || entityIndex >= ____orderPositionEntities.Count) return;");
        StringAssert.Contains(code, "if (OrderFlagTint.NeedsTint(flag)) OrderFlagTint.Apply(flag);");
    }
}
