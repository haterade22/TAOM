using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.MeshProbe;

namespace TAOM.Tests.Features.MeshProbe;

/// <summary>
/// The level part of the mesh_probe step (#1676): the asked counts, the authored levels read from the lod masks, the scale and the layout of the copies, the two level reasons and the words of the line. Pure functions, no engine type.
/// The masks are those the package loader makes: one bit for each mesh, then the fill puts the bit of the level before into every level that has no mesh.
/// </summary>
[TestClass]
public class MeshProbeLevelRulesTests
{
    private static readonly MeshProbeFov Fov = new(1.2f, 0.7f);

    private static MeshProbeBox Box(float width, float depth, float height) => new(-width / 2f, -depth / 2f, 0f, width / 2f, depth / 2f, height);

    private static MeshProbeLevel Lv(int level, int meshes, long faces, int defaults = 0) => new(level, meshes, faces, defaults);

    private static MeshProbeReading Read(string name, MeshProbeBox box, params MeshProbeLevel[] levels) =>
        new(name, true, levels.Sum(l => l.Meshes), (int)Math.Min(levels.Sum(l => l.Faces), int.MaxValue), levels, box);

    /// <summary>A package with the authored levels 0, 1, 2 and 5, each with a mesh or two.</summary>
    private static MeshProbeReading Four(string name = "a_mesh") =>
        Read(name, Box(2f, 2f, 2f), Lv(0, 2, 40), Lv(1, 2, 20), Lv(2, 1, 8), Lv(5, 1, 2));

    private static MeshProbeReading Three(string name = "a_mesh") => Read(name, Box(2f, 2f, 2f), Lv(0, 2, 40), Lv(1, 2, 20), Lv(2, 1, 8));

    private static readonly MeshProbeLevelAsk Eight = new(8, 0);

    private static readonly IReadOnlyList<MeshProbeReading> NoAbsent = Array.Empty<MeshProbeReading>();

    // ---- the asked counts ----

    [TestMethod]
    public void TryLevels_NoValues_IsTheInactiveAsk()
    {
        foreach (var text in new string?[] { null, "", "  " })
        {
            Assert.IsNull(MeshProbeLevelRules.TryLevels(text, text, out var ask));
            Assert.AreEqual(new MeshProbeLevelAsk(0, 0), ask);
            Assert.IsFalse(ask.Active);
        }
    }

    [TestMethod]
    public void TryLevels_WholeNumbersInRange_AreTheAsk_UpToTheEnginesEightLevels()
    {
        Assert.IsNull(MeshProbeLevelRules.TryLevels(" 6 ", "3", out var ask));
        Assert.AreEqual(new MeshProbeLevelAsk(6, 3), ask);
        Assert.IsTrue(ask.Active);
        Assert.IsNull(MeshProbeLevelRules.TryLevels("8", "8", out ask));
        Assert.AreEqual(new MeshProbeLevelAsk(8, 8), ask);
        Assert.IsNull(MeshProbeLevelRules.TryLevels(null, "8", out ask));
        Assert.IsTrue(ask.Active, "a minimum alone still reads the levels");
        Assert.IsNull(MeshProbeLevelRules.TryLevels("0", "0", out ask));
        Assert.IsFalse(ask.Active);
    }

    [TestMethod]
    public void TryLevels_ANumberOutOfRangeOrNoWholeNumber_IsBadLevels()
    {
        foreach (var bad in new[] { "9", "-1", "x", "1.5", "2,3", "1e1", "99999999999" })
        {
            Assert.AreEqual(MeshProbeTrialRules.BadLevels, MeshProbeLevelRules.TryLevels(bad, null, out _), "levels " + bad);
            Assert.AreEqual(MeshProbeTrialRules.BadLevels, MeshProbeLevelRules.TryLevels(null, bad, out _), "minimum " + bad);
        }
    }

    // ---- the authored levels of a metamesh ----

    private static MeshProbeMeshFact Mesh(uint mask, long faces, bool defaultMaterial = false) => new(mask, faces, defaultMaterial);

    [TestMethod]
    public void LevelsOf_APackageOfLevels0125_AfterTheFill_GivesTheFourAuthoredLevels_NotTheFilledOnes()
    {
        var meshes = new[] { Mesh(0b000001u, 100), Mesh(0b000010u, 50), Mesh(0b011100u, 30), Mesh(0b100000u, 7) };

        var levels = MeshProbeLevelRules.LevelsOf(meshes);

        CollectionAssert.AreEqual(new[] { Lv(0, 1, 100), Lv(1, 1, 50), Lv(2, 1, 30), Lv(5, 1, 7) }, levels.ToArray());
    }

    [TestMethod]
    public void LevelsOf_APackageOfLevels05_HasTwoAuthoredLevels_ThoughTheFillGivesLevel0TheBitsUpToLevel4()
    {
        var levels = MeshProbeLevelRules.LevelsOf(new[] { Mesh(0b011111u, 100), Mesh(0b100000u, 7) });

        CollectionAssert.AreEqual(new[] { Lv(0, 1, 100), Lv(5, 1, 7) }, levels.ToArray());
    }

    [TestMethod]
    public void LevelsOf_APackageOfLevels123_HasNoLevel0()
    {
        var levels = MeshProbeLevelRules.LevelsOf(new[] { Mesh(0b0010u, 100), Mesh(0b0100u, 50), Mesh(0b1000u, 30) });

        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, levels.Select(level => level.Level).ToArray());
    }

    [TestMethod]
    public void LevelsOf_SeveralMeshesOfOneAuthoredLevel_AreCountedOnceEachAtThatLevel_AndTheirDefaultMaterialsToo()
    {
        var meshes = new[] { Mesh(0b0111u, 100, true), Mesh(0b0111u, 50), Mesh(0b1000u, 30, true) };

        var levels = MeshProbeLevelRules.LevelsOf(meshes);

        CollectionAssert.AreEqual(new[] { Lv(0, 2, 150, 1), Lv(3, 1, 30, 1) }, levels.ToArray());
    }

    [TestMethod]
    public void LevelsOf_NoMeshAMeshWithNoBitAndBitsBeyondTheEnginesEightLevels_AddNoLevel()
    {
        Assert.AreEqual(0, MeshProbeLevelRules.LevelsOf(Array.Empty<MeshProbeMeshFact>()).Count);
        Assert.AreEqual(0, MeshProbeLevelRules.LevelsOf(new[] { Mesh(0u, 10) }).Count);
        Assert.AreEqual(0, MeshProbeLevelRules.LevelsOf(new[] { Mesh(0x100u, 10) }).Count);
        CollectionAssert.AreEqual(new[] { 0 }, MeshProbeLevelRules.LevelsOf(new[] { Mesh(0x101u, 10) }).Select(level => level.Level).ToArray());
        CollectionAssert.AreEqual(new[] { 0 }, MeshProbeLevelRules.LevelsOf(new[] { Mesh(0xFFFFFFFFu, 10) }).Select(level => level.Level).ToArray());
        CollectionAssert.AreEqual(new[] { 7 }, MeshProbeLevelRules.LevelsOf(new[] { Mesh(0x80u, 10) }).Select(level => level.Level).ToArray());
    }

    [TestMethod]
    public void LevelsOf_FacesAreSummedAsLong_SoAMetameshOfAnySizeCannotOverflow()
    {
        var levels = MeshProbeLevelRules.LevelsOf(new[] { Mesh(1u, int.MaxValue), Mesh(1u, int.MaxValue), Mesh(1u, 5L) });

        Assert.AreEqual(2L * int.MaxValue + 5L, levels.Single().Faces);
    }

    // ---- the scale ----

    [TestMethod]
    public void TryScale_MakesTheLargestSideTwoMetres_WhateverTheModelsSize()
    {
        foreach (var (largest, expected) in new[] { (0.5f, 4f), (2f, 1f), (60f, 1f / 30f) })
        {
            Assert.IsTrue(MeshProbeLevelRules.TryScale(Box(largest, largest / 4f, largest / 2f), out var scale), "largest " + largest);
            Assert.AreEqual(expected, scale, 1e-5f);
        }

        Assert.IsTrue(MeshProbeLevelRules.TryScale(Box(0.1f, 0.2f, 8f), out var tall));
        Assert.AreEqual(0.25f, tall, 1e-6f, "the largest side counts on any axis");
    }

    [TestMethod]
    public void TryScale_ABoxTheEngineDidNotMeasure_IsNoScale_AnInfiniteOrNotANumberSideIncluded()
    {
        var boxes = new[]
        {
            default, new MeshProbeBox(float.NaN, 0, 0, 1, 1, 1), new MeshProbeBox(0, 0, 0, float.PositiveInfinity, 1, 1), new MeshProbeBox(1, 1, 1, -1, -1, -1),
            new MeshProbeBox(float.NegativeInfinity, 0, 0, 1, 1, 1), new MeshProbeBox(0, 0, 0, 1, float.NaN, 1), new MeshProbeBox(-3e38f, 0, 0, 3e38f, 1, 1),
        };
        foreach (var box in boxes)
            Assert.IsFalse(MeshProbeLevelRules.TryScale(box, out _), box.ToString());
    }

    // ---- the layout ----

    [TestMethod]
    public void Layout_OneNameOfFourAuthoredLevels_HasACopyForEachAtItsOwnLevelNumber_CentredAndAPitchApart()
    {
        var layout = MeshProbeLevelRules.Layout(new[] { Four() }, 8, Fov);

        CollectionAssert.AreEqual(new[] { 0, 1, 2, 5 }, layout.Copies.Select(c => c.Level).ToArray(), "the bias of a copy is its authored level number, not its place in the row");
        Assert.IsTrue(layout.Copies.All(c => c.NameIndex == 0 && c.Scale == 1f && c.Up == 0f));
        var pitch = 2f + MeshProbeLevelRules.GapMetres;
        CollectionAssert.AreEqual(new[] { -1.5f * pitch, -0.5f * pitch, 0.5f * pitch, 1.5f * pitch }, layout.Copies.Select(c => c.Right).ToArray());
    }

    [TestMethod]
    public void Layout_FewerLevelsAskedThanAuthored_ShowsTheLowestOnes()
    {
        var layout = MeshProbeLevelRules.Layout(new[] { Four() }, 2, Fov);

        CollectionAssert.AreEqual(new[] { 0, 1 }, layout.Copies.Select(c => c.Level).ToArray());
    }

    [TestMethod]
    public void Layout_TheCopyCountIsTheAskedCountOrTheAuthoredLevels_WhicheverIsFewer_AndAtLeastOne()
    {
        Assert.AreEqual(2, MeshProbeLevelRules.Layout(new[] { Three() }, 2, Fov).Copies.Count);
        Assert.AreEqual(3, MeshProbeLevelRules.Layout(new[] { Three() }, 8, Fov).Copies.Count);
        var none = MeshProbeLevelRules.Layout(new[] { Read("flat", Box(1f, 1f, 1f)) }, 8, Fov);
        CollectionAssert.AreEqual(new[] { 0 }, none.Copies.Select(c => c.Level).ToArray(), "a model with no authored level is shown once, at level 0");
    }

    [TestMethod]
    public void Layout_ASmallAndABigModel_AreScaledToTwoMetres_AndNeitherTheirCopiesNorTheirRowsOverlap()
    {
        var small = Read("small", Box(0.5f, 0.25f, 0.5f), Lv(0, 1, 10), Lv(1, 1, 5));
        var big = Read("big", Box(60f, 20f, 12f), Lv(0, 1, 10), Lv(1, 1, 5));

        var layout = MeshProbeLevelRules.Layout(new[] { small, big }, 2, Fov);

        Assert.AreEqual(4f, layout.Copies.First(c => c.NameIndex == 0).Scale, 1e-5f);
        Assert.AreEqual(1f / 30f, layout.Copies.First(c => c.NameIndex == 1).Scale, 1e-5f);
        foreach (var name in new[] { 0, 1 })
        {
            var row = layout.Copies.Where(c => c.NameIndex == name).OrderBy(c => c.Right).ToList();
            Assert.IsTrue(row[1].Right - row[0].Right >= 2f + MeshProbeLevelRules.GapMetres - 1e-4f, "name " + name + " copies stand a scaled width plus a gap apart");
        }

        var scaledHeights = new[] { 0.5f * 4f, 12f / 30f };
        var gap = Math.Abs(layout.Copies.First(c => c.NameIndex == 0).Up - layout.Copies.First(c => c.NameIndex == 1).Up);
        Assert.IsTrue(gap >= (scaledHeights[0] + scaledHeights[1]) / 2f + MeshProbeLevelRules.GapMetres - 1e-4f, "the rows stand a scaled height plus a gap apart: " + gap);
    }

    [TestMethod]
    public void Layout_SeveralRows_NeverOverlapWhateverTheirHeights()
    {
        var names = new[] { Read("a", Box(2f, 2f, 3f), Lv(0, 1, 1)), Read("b", Box(1f, 1f, 0.2f), Lv(0, 1, 1)), Read("c", Box(2f, 2f, 3f), Lv(0, 1, 1)) };
        var scaledHeights = new[] { 2f, 0.4f, 2f };

        var layout = MeshProbeLevelRules.Layout(names, 1, Fov);

        var ups = Enumerable.Range(0, 3).Select(n => layout.Copies.Single(c => c.NameIndex == n).Up).ToArray();
        for (var i = 1; i < 3; i++)
            Assert.IsTrue(ups[i - 1] - ups[i] >= (scaledHeights[i - 1] + scaledHeights[i]) / 2f + MeshProbeLevelRules.GapMetres - 1e-4f, "rows " + (i - 1) + " and " + i);
    }

    [TestMethod]
    public void Layout_ANarrowModelIsPitchedByItsOwnWidth_NotByItsLargestSide()
    {
        var banner = Read("banner", Box(0.1f, 0.1f, 4f), Lv(0, 1, 10), Lv(1, 1, 5));

        var layout = MeshProbeLevelRules.Layout(new[] { banner }, 2, Fov);

        Assert.AreEqual((0.05f + MeshProbeLevelRules.GapMetres) / 2f, layout.Copies[1].Right, 1e-5f);
        Assert.AreEqual(0.5f, layout.Copies[0].Scale, 1e-5f);
    }

    [TestMethod]
    public void Layout_TheBoxCentreIsCarriedSoTheHostCanPutItOnTheSlot()
    {
        var offCentre = Read("corner", new MeshProbeBox(0f, 0f, 0f, 4f, 2f, 2f), Lv(0, 1, 10));

        var copy = MeshProbeLevelRules.Layout(new[] { offCentre }, 1, Fov).Copies.Single();

        Assert.AreEqual(2f, copy.CentreX, 1e-6f);
        Assert.AreEqual(1f, copy.CentreY, 1e-6f);
        Assert.AreEqual(1f, copy.CentreZ, 1e-6f);
        Assert.AreEqual(0.5f, copy.Scale, 1e-6f);
    }

    [TestMethod]
    public void Layout_TheBoxCentre_IsMinPlusHalfTheSide_SoAHugeBoxDoesNotOverflowTheSum()
    {
        var huge = Read("huge", new MeshProbeBox(2e38f, 0f, 0f, 3e38f, 1f, 1f), Lv(0, 1, 10));

        var copy = MeshProbeLevelRules.Layout(new[] { huge }, 1, Fov).Copies.Single();

        Assert.AreEqual(2.5e38f, copy.CentreX, 1e32f);
        Assert.IsFalse(float.IsInfinity(copy.CentreX));
    }

    [TestMethod]
    public void Layout_SeveralNames_StandInRowsOneAboveTheOther_TheFirstOnTop_CentredOnTheMiddle()
    {
        var layout = MeshProbeLevelRules.Layout(new[] { Three("a"), Three("b"), Three("c") }, 3, Fov);

        var rowPitch = 2f + MeshProbeLevelRules.GapMetres;
        var ups = Enumerable.Range(0, 3).Select(n => layout.Copies.First(c => c.NameIndex == n).Up).ToArray();
        CollectionAssert.AreEqual(new[] { rowPitch, 0f, -rowPitch }, ups);
        Assert.AreEqual(9, layout.Copies.Count);
    }

    [TestMethod]
    public void Layout_TheCameraDistance_IsAtLeastTheDefaultPlusHalfTheDepth_AndGrowsWithTheRowSoItFitsTheView()
    {
        var one = MeshProbeLevelRules.Layout(new[] { Read("a", Box(2f, 2f, 2f), Lv(0, 1, 1)) }, 1, Fov);
        var six = MeshProbeLevelRules.Layout(new[] { Read("a", Box(2f, 2f, 2f), Enumerable.Range(0, 6).Select(i => Lv(i, 1, 1)).ToArray()) }, 8, Fov);

        Assert.AreEqual(MeshProbeTrialRules.DistanceMetres + 1f, one.DistanceMetres, 1e-5f, "the default distance, and half of the 2 m depth");
        var rowWidth = 5f * (2f + MeshProbeLevelRules.GapMetres) + 2f;
        var fit = 1.1f * rowWidth / 2f / (float)Math.Tan(Fov.Horizontal / 2f);
        Assert.AreEqual(Math.Max(MeshProbeTrialRules.DistanceMetres, fit) + 1f, six.DistanceMetres, 1e-4f, "a row " + rowWidth + " m wide in a " + Fov.Horizontal + " rad view, with a tenth to spare");
        Assert.IsTrue(six.DistanceMetres > one.DistanceMetres);
    }

    [TestMethod]
    public void Layout_TheCameraDistance_AlsoHoldsTheHeightOfTheRows_InTheVerticalView()
    {
        var names = Enumerable.Range(0, 6).Select(i => Read("n" + i, Box(2f, 2f, 2f), Lv(0, 1, 1))).ToList();
        var tall = new MeshProbeFov(2.5f, 0.3f);

        var layout = MeshProbeLevelRules.Layout(names, 1, tall);

        var height = 5f * (2f + MeshProbeLevelRules.GapMetres) + 2f;
        Assert.AreEqual(1.1f * height / 2f / (float)Math.Tan(0.15f) + 1f, layout.DistanceMetres, 1e-3f);
    }

    [TestMethod]
    public void Layout_ADeepModel_PutsTheCameraHalfItsScaledDepthFarther()
    {
        var shallow = MeshProbeLevelRules.Layout(new[] { Read("a", Box(2f, 0.2f, 1f), Lv(0, 1, 1)) }, 1, Fov);
        var deep = MeshProbeLevelRules.Layout(new[] { Read("a", Box(1f, 2f, 1f), Lv(0, 1, 1)) }, 1, Fov);

        Assert.AreEqual(MeshProbeTrialRules.DistanceMetres + 0.1f, shallow.DistanceMetres, 1e-5f);
        Assert.AreEqual(MeshProbeTrialRules.DistanceMetres + 1f, deep.DistanceMetres, 1e-5f);
    }

    [TestMethod]
    public void Layout_AViewThatIsNoPositiveAngle_FallsBackToTheDefaultView_AndNeverGivesNaN()
    {
        var expected = Math.Max(MeshProbeTrialRules.DistanceMetres, Math.Max(1.1f * 7f / 2f / (float)Math.Tan(1.13f / 2f), 1.1f * 2f / 2f / (float)Math.Tan(0.7f / 2f))) + 1f;
        foreach (var fov in new[] { new MeshProbeFov(0f, 0f), new MeshProbeFov(float.NaN, -1f), new MeshProbeFov(float.PositiveInfinity, 9f) })
        {
            var layout = MeshProbeLevelRules.Layout(new[] { Three() }, 8, fov);

            Assert.AreEqual(expected, layout.DistanceMetres, 1e-4f, fov.ToString());
        }
    }

    [TestMethod]
    public void Layout_NoFoundName_IsNoCopies()
    {
        var layout = MeshProbeLevelRules.Layout(Array.Empty<MeshProbeReading>(), 8, Fov);

        Assert.AreEqual(0, layout.Copies.Count);
        Assert.AreEqual(MeshProbeTrialRules.DistanceMetres, layout.DistanceMetres);
    }

    // ---- the pass rule ----

    [TestMethod]
    public void FirstFailure_AModelWithFewerAuthoredLevelsThanTheMinimum_IsLevels_AndTheNumberOfThemIsWhatCounts()
    {
        var read = new[] { Four("a_mesh"), Read("b_mesh", Box(2f, 2f, 2f), Lv(0, 1, 5), Lv(5, 1, 2)) };

        Assert.AreEqual(MeshProbeTrialRules.Levels, MeshProbeTrialRules.FirstFailure(read, NoAbsent, 6, true, new MeshProbeLevelAsk(8, 3)));
        Assert.IsNull(MeshProbeTrialRules.FirstFailure(read, NoAbsent, 6, true, new MeshProbeLevelAsk(8, 2)), "two authored levels, though level 5 stands far from level 0");
    }

    [TestMethod]
    public void FirstFailure_TheMinimumAlone_NeedsNoCopies_AndJudgesTheLevelsOfEachName()
    {
        var read = new[] { Three("a_mesh") };

        Assert.AreEqual(MeshProbeTrialRules.Levels, MeshProbeTrialRules.FirstFailure(read, NoAbsent, 1, true, new MeshProbeLevelAsk(0, 4)));
        Assert.IsNull(MeshProbeTrialRules.FirstFailure(read, NoAbsent, 1, true, new MeshProbeLevelAsk(0, 3)));
    }

    [TestMethod]
    public void FirstFailure_NoMeshAtLevel0_IsLevels_APackageOfLevels123_EvenWithNoMinimum()
    {
        var read = new[] { Read("a_mesh", Box(2f, 2f, 2f), Lv(1, 1, 5), Lv(2, 1, 5), Lv(3, 1, 5)) };

        Assert.AreEqual(MeshProbeTrialRules.Levels, MeshProbeTrialRules.FirstFailure(read, NoAbsent, 3, true, Eight));
    }

    [TestMethod]
    public void FirstFailure_AMetameshWithNoAuthoredLevelAtAll_IsLevels()
    {
        var read = new[] { Read("a_mesh", Box(2f, 2f, 2f)) };

        Assert.AreEqual(MeshProbeTrialRules.Levels, MeshProbeTrialRules.FirstFailure(read, NoAbsent, 1, true, Eight));
    }

    [TestMethod]
    public void FirstFailure_AnAuthoredLevelWithNoFace_IsLevels_AtLevel0AndAtAFarLevel()
    {
        foreach (var level in new[] { 0, 1, 5 })
        {
            var levels = new[] { Lv(0, 1, 10), Lv(1, 1, 10), Lv(5, 1, 10) }.Select(l => l.Level == level ? l with { Faces = 0 } : l).ToArray();

            Assert.AreEqual(MeshProbeTrialRules.Levels, MeshProbeTrialRules.FirstFailure(new[] { Read("a_mesh", Box(2f, 2f, 2f), levels) }, NoAbsent, 3, true, Eight), "level " + level);
        }
    }

    [TestMethod]
    public void FirstFailure_AuthoredLevels0125WithFaces_Pass()
    {
        Assert.IsNull(MeshProbeTrialRules.FirstFailure(new[] { Four() }, NoAbsent, 4, true, Eight));
    }

    [TestMethod]
    public void FirstFailure_AMeshWithTheDefaultMaterial_AtAnyLevel_IsMaterial()
    {
        foreach (var bad in new[] { 0, 1, 2, 5 })
        {
            var levels = new[] { Lv(0, 2, 40), Lv(1, 2, 20), Lv(2, 1, 8), Lv(5, 1, 2) }.Select(l => l.Level == bad ? l with { DefaultMaterials = 1 } : l).ToArray();

            Assert.AreEqual(MeshProbeTrialRules.Material, MeshProbeTrialRules.FirstFailure(new[] { Read("a_mesh", Box(2f, 2f, 2f), levels) }, NoAbsent, 4, true, Eight), "level " + bad);
        }
    }

    [TestMethod]
    public void FirstFailure_AllDefaultMaterialsAsManyAtEveryLevel_IsStillMaterial_NotOnlyAFarLevelWithMore()
    {
        var read = new[] { Read("a_mesh", Box(2f, 2f, 2f), Lv(0, 2, 40, 2), Lv(1, 2, 20, 2), Lv(2, 1, 8, 1)) };

        Assert.AreEqual(MeshProbeTrialRules.Material, MeshProbeTrialRules.FirstFailure(read, NoAbsent, 3, true, Eight));
    }

    [TestMethod]
    public void FirstFailure_ANameThatMayUseTheDefaultMaterial_PassesWhateverItsCase_AndAnotherNameDoesNotHelp()
    {
        var read = new[] { Read("A_Mesh", Box(2f, 2f, 2f), Lv(0, 2, 40, 2), Lv(1, 2, 20, 2)) };

        Assert.IsNull(MeshProbeTrialRules.FirstFailure(read, NoAbsent, 2, true, Eight, new[] { "a_mesh" }));
        Assert.AreEqual(MeshProbeTrialRules.Material, MeshProbeTrialRules.FirstFailure(read, NoAbsent, 2, true, Eight, new[] { "b_mesh" }));
        Assert.AreEqual(MeshProbeTrialRules.Material, MeshProbeTrialRules.FirstFailure(read, NoAbsent, 2, true, Eight, Array.Empty<string>()));
    }

    [TestMethod]
    public void FirstFailure_ReadingsWithNoLevels_NeverFailLevelsOrMaterial_SoTheDefaultRunIsAsItWas()
    {
        var plain = new[] { new MeshProbeReading("a_mesh", true, 2, 40) };

        Assert.IsNull(MeshProbeTrialRules.FirstFailure(plain, NoAbsent, 1, true));
        Assert.IsNull(MeshProbeTrialRules.FirstFailure(plain, NoAbsent, 1, true, default));
    }

    [TestMethod]
    public void FirstFailure_WithLevelsAsked_TheEntitiesMustBeOneForEachShownLevel()
    {
        var read = new[] { Four("a_mesh"), Read("b_mesh", Box(2f, 2f, 2f), Lv(0, 1, 5), Lv(5, 1, 2)) };

        Assert.IsNull(MeshProbeTrialRules.FirstFailure(read, NoAbsent, 6, true, Eight));
        foreach (var placed in new[] { 0, 2, 4, 5, 7 })
            Assert.AreEqual(MeshProbeTrialRules.Entities, MeshProbeTrialRules.FirstFailure(read, NoAbsent, placed, true, Eight), "placed " + placed);
        Assert.IsNull(MeshProbeTrialRules.FirstFailure(read, NoAbsent, 4, true, new MeshProbeLevelAsk(2, 0)), "two copies for each name when two levels are asked");
    }

    [TestMethod]
    public void FirstFailure_TheLevelReasonsStandAfterTheLookReasonsAndBeforeEntitiesAndPicture()
    {
        var bothBroken = new[] { Read("a_mesh", Box(2f, 2f, 2f), Lv(0, 1, 5, 0), Lv(1, 1, 5, 1)) };
        var ask = new MeshProbeLevelAsk(8, 3);

        Assert.AreEqual(MeshProbeTrialRules.Levels, MeshProbeTrialRules.FirstFailure(bothBroken, NoAbsent, 0, false, ask), "levels before material, entities and picture");
        Assert.AreEqual(MeshProbeTrialRules.Material, MeshProbeTrialRules.FirstFailure(bothBroken, NoAbsent, 0, false, Eight), "material before entities and picture");
        Assert.AreEqual(MeshProbeTrialRules.AbsentNameFound, MeshProbeTrialRules.FirstFailure(bothBroken, new[] { new MeshProbeReading("x", true, 1, 1) }, 0, false, ask));
        Assert.AreEqual(MeshProbeTrialRules.MeshMissing, MeshProbeTrialRules.FirstFailure(new[] { new MeshProbeReading("x", false, 0, 0) }, NoAbsent, 0, false, ask));
    }

    // ---- the words of the line ----

    [TestMethod]
    public void LevelWords_ListsTheAuthoredLevelsAndTheFactsOfEachOfThem_AfterASpace()
    {
        var read = new[] { Four("a_mesh"), Read("b_mesh", Box(0.5f, 0.5f, 0.5f), Lv(0, 1, 12), Lv(5, 1, 6, 1)) };

        var words = MeshProbeLevelRules.LevelWords(Eight, read);

        Assert.AreEqual(" levels=a_mesh:0/1/2/5,b_mesh:0/5 level_meshes=a_mesh:2/2/1/1,b_mesh:1/1 level_faces=a_mesh:40/20/8/2,b_mesh:12/6 default_materials=a_mesh:0/0/0/0,b_mesh:0/1 scale=a_mesh:1,b_mesh:4 not_shown=none", words);
    }

    [TestMethod]
    public void LevelWords_WhenFewerLevelsAreAskedThanAName_HasTheLevelsThatWereLeftOut()
    {
        var read = new[] { Four("a_mesh"), Read("b_mesh", Box(2f, 2f, 2f), Lv(0, 1, 12), Lv(1, 1, 6)), Read("c_mesh", Box(2f, 2f, 2f), Lv(0, 1, 12), Lv(3, 1, 6), Lv(5, 1, 6)) };

        var words = MeshProbeLevelRules.LevelWords(new MeshProbeLevelAsk(2, 0), read);

        StringAssert.EndsWith(words, " not_shown=a_mesh:2/5,c_mesh:5");
    }

    [TestMethod]
    public void LevelWords_TheMinimumAlone_HasNoScaleAndNoNotShown()
    {
        var words = MeshProbeLevelRules.LevelWords(new MeshProbeLevelAsk(0, 2), new[] { Three("a_mesh") });

        Assert.AreEqual(" levels=a_mesh:0/1/2 level_meshes=a_mesh:2/2/1 level_faces=a_mesh:40/20/8 default_materials=a_mesh:0/0/0", words);
    }

    [TestMethod]
    public void LevelWords_AModelWithNoLevelsOrNoBox_SaysNoneAndUnmeasured()
    {
        var read = new[] { new MeshProbeReading("a_mesh", true, 1, 10, Array.Empty<MeshProbeLevel>(), default) };

        var words = MeshProbeLevelRules.LevelWords(Eight, read);

        Assert.AreEqual(" levels=a_mesh:none level_meshes=a_mesh:none level_faces=a_mesh:none default_materials=a_mesh:none scale=a_mesh:unmeasured not_shown=none", words);
    }

    [TestMethod]
    public void LevelWords_NoFoundName_SaysNoneForEachWord()
    {
        var words = MeshProbeLevelRules.LevelWords(Eight, new[] { new MeshProbeReading("a_mesh", false, 0, 0) });

        Assert.AreEqual(" levels=none level_meshes=none level_faces=none default_materials=none scale=none not_shown=none", words);
    }

    [TestMethod]
    public void LevelWords_AScaleOfFourDecimals_UsesTheInvariantPoint_UnderACommaCulture()
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            Assert.AreEqual(",", CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator, "the test culture really has a comma");
            var read = new[] { Read("big", Box(60f, 1f, 1f), Lv(0, 1, 1)) };

            StringAssert.Contains(MeshProbeLevelRules.LevelWords(Eight, read), "scale=big:0.0333 ");
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [TestMethod]
    public void LevelWords_FacesAbovePlainIntRange_AreClampedForTheText_AndTheirSumDoesNotThrow()
    {
        var read = new[] { Read("big", Box(2f, 2f, 2f), Lv(0, 2, 3L * int.MaxValue)) };

        StringAssert.Contains(MeshProbeLevelRules.LevelWords(Eight, read), "level_faces=big:2147483647 ");
    }

    [TestMethod]
    public void LevelWords_AnInactiveAsk_IsNothing()
    {
        Assert.AreEqual("", MeshProbeLevelRules.LevelWords(default, new[] { Three() }));
    }

    [TestMethod]
    public void Line_WithAnInactiveAsk_IsTheLineOfBefore_AndWithAnActiveOneAddsTheWordsAtTheEnd()
    {
        var plain = new[] { new MeshProbeReading("a_mesh", true, 2, 40) };
        var before = MeshProbeTrialRules.Line(null, plain, NoAbsent, 1, "hud_mesh_probe.bmp");

        Assert.AreEqual(before, MeshProbeTrialRules.Line(null, plain, NoAbsent, 1, "hud_mesh_probe.bmp", default));
        var withLevels = MeshProbeTrialRules.Line(null, new[] { Three() }, NoAbsent, 3, "hud_mesh_probe.bmp", Eight);
        StringAssert.StartsWith(withLevels, "asked=1 found=1 missing=none meshes=a_mesh:5 faces=a_mesh:68 placed=3 picture=hud_mesh_probe.bmp absent_asked=0 absent_found=none levels=a_mesh:0/1/2 ");
    }
}
