using System;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.Library;
using TAOM.Client.Adapters;
using TAOM.Features.OrderFlagColour.Hooks;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.OrderFlagColour;

/// <summary>
/// The order position markers are neon green arrowheads: the colour, the arrowhead mesh that replaces the flag mesh, the places that apply it
/// (the pool's own markers and the base game's), and the wiring that turns each marker to its facing. The look is an in-game row. The shape
/// and the facing arithmetic are in <see cref="OrderArrowheadTests"/>.
/// </summary>
[TestClass]
public class OrderFlagColourTests
{
    private const string Hooks = "Client/Features/OrderFlagColour/Hooks/";

    private static string Code(string path) => Regex.Replace(RepoPaths.ReadSource(path, stripComments: true), @"\s+", " ");

    [TestMethod]
    public void TheColour_IsOpaqueNeonGreen_InTheEnginesAlphaRedGreenBlueOrder()
    {
        Assert.AreEqual(0xFF39FF14u, OrderFlagTint.Colour);
        Assert.AreEqual(0xFFu, OrderFlagTint.Colour >> 24, "opaque");
        Assert.IsTrue(((OrderFlagTint.Colour >> 8) & 0xFF) > 0xF0 && ((OrderFlagTint.Colour >> 16) & 0xFF) < 0x60 && (OrderFlagTint.Colour & 0xFF) < 0x30, "green dominates");
    }

    [TestMethod]
    public void Apply_SwapsTheFlagMeshForACopyOfTheCachedArrowhead_AndLeavesFadesToTheBaseGame()
    {
        var code = Code("Client/Adapters/OrderFlagTint.cs");

        StringAssert.Contains(code, "var arrowhead = Arrowhead(); if (arrowhead == null) return; for (var i = flag.MultiMeshComponentCount - 1; i >= 0; i--) flag.RemoveMultiMesh(flag.GetMetaMesh(i)); flag.AddMesh(arrowhead.CreateCopy());");
        StringAssert.Contains(code, "if (_tried) return _arrowhead; _tried = true;", "the mesh is built once, never per marker or per frame");
        foreach (var call in new[] { "SetAlpha(", "FadeIn(", "FadeOut(", "SetVisibility", "SetContourColor(", "SetIsVisible(", "SetFrame(" })
            Assert.IsFalse(code.Contains(call), $"{call} belongs to the base game's own fade and hide calls on the entity, or to the facing");
    }

    [TestMethod]
    public void TheArrowheadMesh_IsTheOrderArrowsVertexColourBuild_InNeonGreen()
    {
        var code = Code("Client/Adapters/OrderFlagTint.cs");

        StringAssert.Contains(code, "foreach (var name in BorderRenderAdapter.AutomaticMaterials) { var source = Material.GetFromResource(name); if (source == null) continue; var material = source.CreateCopy(); material.Flags |= BorderRenderAdapter.BorderFlags(drawThroughTerrain: false);");
        StringAssert.Contains(code, "var corners = OrderArrowhead.Triangles;");
        StringAssert.Contains(code, "mesh.AddTriangleWithVertexColors(a, b, c, uv, uv, uv, Colour, Colour, Colour, handle); if (both) mesh.AddTriangleWithVertexColors(c, b, a, uv, uv, uv, Colour, Colour, Colour, handle);");
        StringAssert.Contains(code, "finally { mesh.UnlockEditDataWrite(handle); } mesh.ComputeNormals(); mesh.RecomputeBoundingBox();");
        StringAssert.Contains(code, "new(corner.X, corner.Y, OrderArrowhead.Lift)");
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
    public void ThePool_MakesEachMarkerItBuildsAnArrowhead_AfterTheVanillaConstruction_AndTurnsItToItsFacing()
    {
        var code = Code("Client/Adapters/OrderFlagPool.cs");

        StringAssert.Contains(code, "entity.SetVisibilityExcludeParents(visible: false); OrderFlagTint.Apply(entity); _pool.Add(entity);");
        StringAssert.Contains(code, "var facing = i < facings.Count ? facings[i] : Vec2.Zero; if (!OrderArrowhead.TryUnit(facing.x, facing.y, out var x, out var y)) { x = 0f; y = 1f; } var frame = OrderMarkerFacing.Frame(points[i], x, y, sizing.At(points[i])); entity.SetFrame(ref frame);");
    }

    [TestMethod]
    public void TheSeatLinePreview_GivesThePoolTheLinesFacing_AndMarshalGivesEachPointItsOwn()
    {
        var seat = Code("Client/Adapters/SeatCommandAdapter.cs");
        StringAssert.Contains(seat, "controller.SimulateNewOrderWithPositionAndDirection(_lineBegin, end, out var frames, !horizontal); OrderMarkerFacing.TryLine(controller, _lineBegin.AsVec2, end.AsVec2, !horizontal, out var facing);");
        StringAssert.Contains(seat, "_flagPoints.Add(frame.GetGroundVec3()); _flagFacings.Add(facing);");
        StringAssert.Contains(seat, "_flags.Show(_flagPoints, _flagFacings, OrderMarkerSizing.Read(_screen.CombatCamera, controller.SelectedFormations));");

        var marshal = Code("Client/Adapters/MarshalScreenAdapter.cs");
        StringAssert.Contains(marshal, "at.Add(new Vec3(point.X, point.Y, point.Z)); facings.Add(new Vec2(point.DirX, point.DirY));");
        StringAssert.Contains(marshal, "_flags.Show(at, facings, OrderMarkerSizing.FromTopScreen(formations: null));");
    }

    [TestMethod]
    public void TheVanillaPatch_RemembersTheCountInThePrefix_AndMakesArrowheadsOfOnlyTheFlagsTheLoopCreated_InSinglePlayer()
    {
        var code = Code(Hooks + "Patch181_OrderFlagColour.cs");

        StringAssert.Contains(code, "[HarmonyPatch(typeof(OrderTroopPlacer), \"AddOrderPositionEntity\")]");
        StringAssert.Contains(code, "[HarmonyPatchCategory(OrderFlagColourModule.PatchCategory)]");
        StringAssert.Contains(code, "public static void Prefix(List<GameEntity> ____orderPositionEntities, out int __state) => __state = GameNetwork.IsMultiplayer ? -1 : ____orderPositionEntities.Count;");
        StringAssert.Contains(code, "if (__state < 0) return;");
        StringAssert.Contains(code, "foreach (var index in OrderFlagTint.CreatedIndexes(__state, ____orderPositionEntities.Count)) OrderFlagTint.Apply(____orderPositionEntities[index]);");
    }

    [TestMethod]
    public void TheVanillaPatch_TurnsTheMarkerAtTheIndexOnEveryCall_AfterTheCreatedOnesAreArrowheads()
    {
        var code = Code(Hooks + "Patch181_OrderFlagColour.cs");

        StringAssert.Contains(code, "public static void Postfix(OrderTroopPlacer __instance, List<GameEntity> ____orderPositionEntities, OrderController? ____orderController, int entityIndex, in Vec3 groundPosition, int __state)");
        StringAssert.Contains(code, "if (entityIndex < 0 || entityIndex >= ____orderPositionEntities.Count) return;");
        StringAssert.Contains(code, "var scale = _sizing.At(in groundPosition); var faced = OrderMarkerFacing.TryAt(groundPosition.AsVec2, out var x, out var y); if (!faced && !(scale > 1f)) return; if (!faced) { x = 0f; y = 1f; } var frame = OrderMarkerFacing.Frame(in groundPosition, x, y, scale); ____orderPositionEntities[entityIndex].SetFrame(ref frame);");
        Assert.IsTrue(code.IndexOf("OrderFlagTint.Apply(", System.StringComparison.Ordinal) < code.IndexOf("OrderMarkerFacing.TryAt(", System.StringComparison.Ordinal),
            "a new marker becomes an arrowhead before it is turned");
    }

    [TestMethod]
    public void TheVanillaPatch_ReadsTheCameraAndSpacingOncePerDrawing_AtTheFirstMarker()
    {
        var code = Code(Hooks + "Patch181_OrderFlagColour.cs");

        StringAssert.Contains(code, "[ThreadStatic] private static OrderMarkerSizing _sizing;");
        StringAssert.Contains(code, "if (entityIndex == 0) _sizing = OrderMarkerSizing.Read(__instance.MissionScreen?.CombatCamera, (____orderController ?? Mission.Current?.PlayerTeam?.PlayerOrderController)?.SelectedFormations); var scale = _sizing.At(in groundPosition);");
        Assert.AreEqual(1, Regex.Matches(code, @"OrderMarkerSizing\.Read\(").Count, "one read per drawing, never one per marker");
    }

    [TestMethod]
    public void TheSizing_TakesTheTightestSpacingOfTheFormationsWithSoldiers_AndOneCameraRead()
    {
        var code = Code("Client/Adapters/OrderMarkerSizing.cs");

        StringAssert.Contains(code, "if (camera == null) return default;");
        StringAssert.Contains(code, "if (formation.CountOfUnitsWithoutDetachedOnes <= 0) continue; var diameter = formation.UnitDiameter; file = Smaller(file, diameter + formation.Interval); rank = Smaller(rank, diameter + formation.Distance);");
        StringAssert.Contains(code, "return new OrderMarkerSizing(camera.Position, OrderMarkerSize.Cap(file, rank));");
        StringAssert.Contains(code, "internal float At(in Vec3 point) => _known ? OrderMarkerSize.Scale((point - _camera).Length, _cap) : 1f;");
    }

    [DataTestMethod]
    [DataRow("Patch181_MarkerFacingMovement", "UpdateFormationDrawingForMovementOrder", "OrderMarkerFacing.SetLine(____orderController ?? Mission.Current?.PlayerTeam?.PlayerOrderController, formationRealStartingPosition.AsVec2, formationRealEndingPosition.AsVec2, isFormationLayoutVertical);")]
    [DataRow("Patch181_MarkerFacingFacing", "UpdateFormationDrawingForFacingOrder", "OrderMarkerFacing.SetLookAt(____orderController ?? Mission.Current?.PlayerTeam?.PlayerOrderController, screen.GetOrderFlagPosition().AsVec2);")]
    [DataRow("Patch181_MarkerFacingDestination", "UpdateFormationDrawingForDestination", "OrderMarkerFacing.SetOwnDirections(____orderController ?? Mission.Current?.PlayerTeam?.PlayerOrderController);")]
    [DataRow("Patch181_MarkerFacingForming", "UpdateFormationDrawingForFormingOrder", "OrderMarkerFacing.SetOwnDirections(____orderController ?? Mission.Current?.PlayerTeam?.PlayerOrderController);")]
    public void EachDrawingMethod_SetsTheFacingInAPrefix_AndClearsItInAFinalizer_InSinglePlayer(string patch, string method, string set)
    {
        var code = Code(Hooks + patch + ".cs");

        StringAssert.Contains(code, $"[HarmonyPatch(typeof(OrderTroopPlacer), \"{method}\")] [HarmonyPatchCategory(OrderFlagColourModule.PatchCategory)] public static class {patch}");
        StringAssert.Contains(code, set);
        StringAssert.Contains(code, "GameNetwork.IsMultiplayer");
        StringAssert.Contains(code, "[HarmonyFinalizer] public static void Finalizer() { OrderMarkerFacing.Clear(); Patch181_OrderFlagColour.ClearSizing(); }");
    }

    [TestMethod]
    public void TheFacingState_IsThreadStatic_AsTwoPatchesOnOneCallChainShareIt()
    {
        var code = Code("Client/Adapters/OrderMarkerFacing.cs");

        foreach (var field in new[] { "private static List<FacingSource>? _sources;", "private static bool _hasOne;", "private static float _x;", "private static float _y;" })
            StringAssert.Contains(code, "[ThreadStatic] " + field);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Finalizer_ClearsSizing_SoAStaleCameraDoesNotOutliveTheDrawing()
    {
        var field = typeof(Patch181_OrderFlagColour).GetField("_sizing", BindingFlags.Static | BindingFlags.NonPublic)!;
        var populated = (OrderMarkerSizing)Activator.CreateInstance(typeof(OrderMarkerSizing), BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { Vec3.Zero, 6f }, null)!;
        field.SetValue(null, populated);
        Assert.AreEqual(4f, ((OrderMarkerSizing)field.GetValue(null)!).At(new Vec3(100f, 0f, 0f)), 1e-4f);

        Patch181_MarkerFacingMovement.Finalizer();

        Assert.AreEqual(1f, ((OrderMarkerSizing)field.GetValue(null)!).At(new Vec3(100f, 0f, 0f)), 1e-4f);
    }
}
