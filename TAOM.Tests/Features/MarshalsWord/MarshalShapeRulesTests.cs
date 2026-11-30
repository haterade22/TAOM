using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Tests.Features.MarshalsWord;

[TestClass]
public class MarshalShapeRulesTests
{
    [TestMethod]
    [DataRow(ArrayShape.Line, true, false)]
    [DataRow(ArrayShape.Line, false, false)]
    [DataRow(ArrayShape.Column, true, true)]
    [DataRow(ArrayShape.Column, false, true)]
    [DataRow(ArrayShape.Circle, true, true)]
    [DataRow(ArrayShape.Circle, false, false)]
    [DataRow(ArrayShape.Square, true, true)]
    [DataRow(ArrayShape.Square, false, false)]
    [DataRow(ArrayShape.Skein, true, true)]
    [DataRow(ArrayShape.Skein, false, false)]
    public void KeepsWidth_EveryShapeAndSetting(ArrayShape shape, bool keepShape, bool expected)
    {
        Assert.AreEqual(expected, MarshalShapeRules.KeepsWidth(shape, keepShape));
    }

    [TestMethod]
    [DataRow(ArrayShape.Line, true, false)]
    [DataRow(ArrayShape.Column, false, false)]
    [DataRow(ArrayShape.Column, true, true)]
    [DataRow(ArrayShape.Skein, true, true)]
    public void MayTakeOne_IsTakesOne_WithoutTheLineLength(ArrayShape shape, bool keepShape, bool expected)
    {
        Assert.AreEqual(expected, MarshalShapeRules.MayTakeOne(shape, keepShape));
    }

    [TestMethod]
    public void WidthToSet_NudgesACircleOnly()
    {
        Assert.AreEqual(10f + MarshalShapeRules.CircleWidthNudge, MarshalShapeRules.WidthToSet(ArrayShape.Circle, 10f));
        Assert.AreEqual(10f, MarshalShapeRules.WidthToSet(ArrayShape.Square, 10f));
        Assert.AreEqual(10f, MarshalShapeRules.WidthToSet(ArrayShape.Column, 10f));
    }

    [TestMethod]
    public void WidthKept_AcceptsEqualOrNudgedWidths_AndRejectsResizedOrBadWidths()
    {
        Assert.IsTrue(MarshalShapeRules.WidthKept(12f, 12f));
        Assert.IsTrue(MarshalShapeRules.WidthKept(12f, 12f + MarshalShapeRules.CircleWidthNudge));
        Assert.IsFalse(MarshalShapeRules.WidthKept(12f, 20f));
        Assert.IsFalse(MarshalShapeRules.WidthKept(0f, 0f));
        Assert.IsFalse(MarshalShapeRules.WidthKept(float.NaN, 12f));
        Assert.IsFalse(MarshalShapeRules.WidthKept(12f, float.PositiveInfinity));
    }

    // The engine's round trip in float32 (CircularFormation.cs:15-25, 215-225; LineFormation.cs:198): width out of a file count, back into a file count.
    private const float Pi = (float)System.Math.PI;

    private static int FilesAfterRoundTrip(int files, float interval, float diameter, float nudge)
    {
        var spacing = interval + diameter;
        var flank = (files - 1) * spacing + diameter;
        var width = 2f * ((flank + interval) / (Pi * 2f)) + nudge;
        var circumference = Pi * width;
        var flankBack = System.Math.Max((float)(circumference - interval), diameter);
        return System.Math.Max(System.Math.Max(0, (int)((flankBack - diameter) / spacing + 1E-05f)) + 1, 1);
    }

    [TestMethod]
    public void CircleWidthNudge_KeepsEveryFile_AndAddsNone_OverFileCountsAndSpacings()
    {
        var lost = 0;
        for (var files = 2; files <= 600; files++)
        {
            foreach (var interval in new[] { 0.1f, 0.25f, 0.4f, 0.7f, 1f, 1.37f, 2f })
            {
                foreach (var diameter in new[] { 0.3f, 0.45f, 0.6f, 0.75f, 1f })
                {
                    Assert.AreEqual(files, FilesAfterRoundTrip(files, interval, diameter, MarshalShapeRules.CircleWidthNudge),
                        "files=" + files + " interval=" + interval + " diameter=" + diameter);
                    if (FilesAfterRoundTrip(files, interval, diameter, 0f) != files)
                        lost++;
                }
            }
        }
        System.Console.WriteLine("without the nudge the round trip changes the count in " + lost + " cases");
    }

    [TestMethod]
    [DataRow(ArrayShape.Line, true, false, false)]
    [DataRow(ArrayShape.Column, true, false, true)]
    [DataRow(ArrayShape.Circle, true, false, true)]
    [DataRow(ArrayShape.Square, true, false, true)]
    [DataRow(ArrayShape.Skein, true, false, true)]
    [DataRow(ArrayShape.Column, true, true, false)]
    [DataRow(ArrayShape.Circle, true, true, false)]
    [DataRow(ArrayShape.Column, false, false, false)]
    [DataRow(ArrayShape.Circle, false, false, false)]
    [DataRow(ArrayShape.Skein, false, false, false)]
    public void TakesOne_NeedsTheSetting_AShapedArrangement_AndALongLine(ArrayShape shape, bool keepShape, bool isLineShort, bool expected)
    {
        Assert.AreEqual(expected, MarshalShapeRules.TakesOne(shape, keepShape, isLineShort));
    }

    [TestMethod]
    public void LeavesDragToVanilla_OnlyForADragOfTwoOrMoreCompanies()
    {
        Assert.IsTrue(MarshalShapeRules.LeavesDragToVanilla(ArrayKind.Drag, 2));
        Assert.IsTrue(MarshalShapeRules.LeavesDragToVanilla(ArrayKind.Drag, 3));
        Assert.IsFalse(MarshalShapeRules.LeavesDragToVanilla(ArrayKind.Drag, 1));
        Assert.IsFalse(MarshalShapeRules.LeavesDragToVanilla(ArrayKind.Drag, 0));
        Assert.IsFalse(MarshalShapeRules.LeavesDragToVanilla(ArrayKind.Click, 2));
        Assert.IsFalse(MarshalShapeRules.LeavesDragToVanilla(ArrayKind.Click, 1));
        Assert.IsFalse(MarshalShapeRules.LeavesDragToVanilla(ArrayKind.Unusable, 2));
        Assert.IsFalse(MarshalShapeRules.LeavesDragToVanilla(ArrayKind.Unusable, 1));
    }

    [TestMethod]
    public void LoneShapedCompanyOnADrag_StaysWithTaom_WhileTwoCompaniesGoToVanilla()
    {
        var lone = new[] { new ArrayCompany(1, 0f, 0f, Width: 12f, MinWidth: 6f, MaxWidth: 30f, Depth: 6f, Units: 40, KeepsWidth: true, DirX: 0f, DirY: 1f) };
        var pair = new[] { lone[0], new ArrayCompany(2, 16f, 0f, Width: 10f, MinWidth: 4f, MaxWidth: 40f, Depth: 6f, Units: 40, KeepsWidth: false, DirX: 0f, DirY: 1f) };

        var loneKind = MarshalArraySolver.Classify(lone, -20f, 10f, 20f, 10f, 0.6f);
        var pairKind = MarshalArraySolver.Classify(pair, -20f, 10f, 20f, 10f, 0.6f);

        Assert.AreEqual(ArrayKind.Drag, loneKind);
        Assert.IsFalse(MarshalShapeRules.LeavesDragToVanilla(loneKind, lone.Length));
        var solved = MarshalArraySolver.Solve(lone, -20f, 10f, 20f, 10f, keepWidths: false, bipedalRadius: 0.6f);
        Assert.IsTrue(solved.Ok);
        Assert.IsTrue(MarshalShapeRules.TakesOne(ArrayShape.Square, keepShape: true, solved.IsLineShort));
        Assert.AreEqual(12f, solved.Placements[0].Width, 1e-5f);

        Assert.AreEqual(ArrayKind.Drag, pairKind);
        Assert.IsTrue(MarshalShapeRules.LeavesDragToVanilla(pairKind, pair.Length));
    }
}
