using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.MeshProbe;

namespace TAOM.Tests.Features.MeshProbe;

/// <summary>The pass rule, the facts text and the name lists of the mesh_probe step (#1676): pure functions, no engine type.</summary>
[TestClass]
public class MeshProbeTrialRulesTests
{
    private static MeshProbeReading Found(string name, int meshes = 2, int faces = 40) => new(name, true, meshes, faces);

    private static MeshProbeReading Missing(string name) => new(name, false, 0, 0);

    private static readonly MeshProbeReading[] Two = { Found("a_mesh"), Found("b_mesh", 1, 12) };

    // ---- the name lists ----

    [TestMethod]
    public void TryNames_TwoLists_GivesTheTrimmedNamesInOrder()
    {
        var problem = MeshProbeTrialRules.TryNames(" a_mesh , b.mesh-2", "gone_one", out var names);

        Assert.IsNull(problem);
        CollectionAssert.AreEqual(new[] { "a_mesh", "b.mesh-2" }, names!.Present.ToArray());
        CollectionAssert.AreEqual(new[] { "gone_one" }, names.Absent.ToArray());
    }

    [TestMethod]
    public void TryNames_NoAbsentList_IsAnEmptyAbsentList()
    {
        foreach (var absent in new string?[] { null, "", "  " })
        {
            Assert.IsNull(MeshProbeTrialRules.TryNames("a_mesh", absent, out var names));
            Assert.AreEqual(0, names!.Absent.Count);
        }
    }

    [TestMethod]
    public void TryNames_NoNames_IsTheNoNamesProblem()
    {
        foreach (var present in new string?[] { null, "", "   " })
        {
            Assert.AreEqual(MeshProbeTrialRules.NoNames, MeshProbeTrialRules.TryNames(present, "x", out var names));
            Assert.IsNull(names);
        }
    }

    [TestMethod]
    public void TryNames_AnEmptyOrIllegalName_IsTheBadNameProblem_InEitherList()
    {
        foreach (var bad in new[] { "a,,b", "a,", ",a", "a b", "a=b", "café", "a;b" })
        {
            Assert.AreEqual(MeshProbeTrialRules.BadName, MeshProbeTrialRules.TryNames(bad, null, out _), "present: " + bad);
            Assert.AreEqual(MeshProbeTrialRules.BadName, MeshProbeTrialRules.TryNames("ok_name", bad, out _), "absent: " + bad);
        }
    }

    [TestMethod]
    public void TryNames_ANameInBothLists_IsTheNameInBothListsProblem_WhateverItsCase()
    {
        Assert.AreEqual(MeshProbeTrialRules.NameInBothLists, MeshProbeTrialRules.TryNames("a_mesh,b_mesh", "c_mesh,b_mesh", out var names));
        Assert.IsNull(names);
        Assert.AreEqual(MeshProbeTrialRules.NameInBothLists, MeshProbeTrialRules.TryNames("A_Mesh", "a_mesh", out _));
    }

    // ---- the pass rule ----

    [TestMethod]
    public void FirstFailure_EveryNameFoundWithMeshes_EntitiesMadeAndPictureTaken_IsNull()
    {
        Assert.IsNull(MeshProbeTrialRules.FirstFailure(Two, new MeshProbeReading[0], 2, true));
    }

    [TestMethod]
    public void FirstFailure_NoName_IsNoNames_ACheckThatCheckedNothingHasNotPassed()
    {
        Assert.AreEqual(MeshProbeTrialRules.NoNames, MeshProbeTrialRules.FirstFailure(new MeshProbeReading[0], new MeshProbeReading[0], 0, true));
    }

    [TestMethod]
    public void FirstFailure_AnEmptyName_IsBadName()
    {
        Assert.AreEqual(MeshProbeTrialRules.BadName, MeshProbeTrialRules.FirstFailure(new[] { Found("") }, new MeshProbeReading[0], 1, true));
        Assert.AreEqual(MeshProbeTrialRules.BadName, MeshProbeTrialRules.FirstFailure(Two, new[] { Missing("") }, 2, true));
    }

    [TestMethod]
    public void FirstFailure_AMissingName_IsMeshMissing()
    {
        var read = new[] { Found("a_mesh"), Missing("b_mesh") };

        Assert.AreEqual(MeshProbeTrialRules.MeshMissing, MeshProbeTrialRules.FirstFailure(read, new MeshProbeReading[0], 1, true));
    }

    [TestMethod]
    public void FirstFailure_AnAbsentNameThatWasFound_IsAbsentNameFound()
    {
        var absent = new[] { Missing("c_mesh"), Found("d_mesh") };

        Assert.AreEqual(MeshProbeTrialRules.AbsentNameFound, MeshProbeTrialRules.FirstFailure(Two, absent, 2, true));
    }

    [TestMethod]
    public void FirstFailure_AbsentNamesThatAreMissing_DoNotFail()
    {
        Assert.IsNull(MeshProbeTrialRules.FirstFailure(Two, new[] { Missing("c_mesh"), Missing("d_mesh") }, 2, true));
    }

    [TestMethod]
    public void FirstFailure_FewerEntitiesThanNames_IsEntities()
    {
        foreach (var placed in new[] { 0, 1, 3 })
            Assert.AreEqual(MeshProbeTrialRules.Entities, MeshProbeTrialRules.FirstFailure(Two, new MeshProbeReading[0], placed, true), "placed " + placed);
    }

    [TestMethod]
    public void FirstFailure_NoPicture_IsPicture()
    {
        Assert.AreEqual(MeshProbeTrialRules.Picture, MeshProbeTrialRules.FirstFailure(Two, new MeshProbeReading[0], 2, false));
    }

    [TestMethod]
    public void FirstFailure_SeveralFactsBroken_NamesTheFirstInTheRulesOrder()
    {
        var read = new[] { Missing("a_mesh"), Found("b_mesh") };

        Assert.AreEqual(MeshProbeTrialRules.MeshMissing, MeshProbeTrialRules.FirstFailure(read, new[] { Found("x_mesh") }, 0, false));
        Assert.AreEqual(MeshProbeTrialRules.AbsentNameFound, MeshProbeTrialRules.FirstFailure(Two, new[] { Found("x_mesh") }, 0, false));
        Assert.AreEqual(MeshProbeTrialRules.Entities, MeshProbeTrialRules.FirstFailure(Two, new MeshProbeReading[0], 0, false));
    }

    // ---- the facts ----

    [TestMethod]
    public void Facts_AWorkingProbe_ListsEveryKeyValueWord()
    {
        var facts = MeshProbeTrialRules.Facts(Two, new[] { Missing("c_mesh") }, 2, "hud_mesh_probe.bmp");

        Assert.AreEqual("asked=2 found=2 missing=none meshes=a_mesh:2,b_mesh:1 faces=a_mesh:40,b_mesh:12 placed=2 picture=hud_mesh_probe.bmp absent_asked=1 absent_found=none", facts);
    }

    [TestMethod]
    public void Facts_MissingAndFoundAbsentNames_AreListedWithCommas()
    {
        var read = new[] { Found("a_mesh"), Missing("b_mesh"), Missing("c_mesh") };
        var absent = new[] { Found("d_mesh"), Found("e_mesh"), Missing("f_mesh") };

        var facts = MeshProbeTrialRules.Facts(read, absent, 1, null);

        Assert.AreEqual("asked=3 found=1 missing=b_mesh,c_mesh meshes=a_mesh:2 faces=a_mesh:40 placed=1 picture=none absent_asked=3 absent_found=d_mesh,e_mesh", facts);
    }

    [TestMethod]
    public void Facts_NothingFound_SaysNoneForEachList()
    {
        var facts = MeshProbeTrialRules.Facts(new[] { Missing("a_mesh") }, new MeshProbeReading[0], 0, null);

        Assert.AreEqual("asked=1 found=0 missing=a_mesh meshes=none faces=none placed=0 picture=none absent_asked=0 absent_found=none", facts);
    }

    [TestMethod]
    public void Line_AFailure_StartsWithItsReason_AndAPassHasNone()
    {
        var read = new[] { Found("a_mesh") };

        var failure = MeshProbeTrialRules.Line(MeshProbeTrialRules.Picture, read, new MeshProbeReading[0], 1, null);
        var pass = MeshProbeTrialRules.Line(null, read, new MeshProbeReading[0], 1, "hud_mesh_probe.bmp");

        StringAssert.StartsWith(failure, "reason=picture asked=1 ");
        StringAssert.StartsWith(pass, "asked=1 ");
        Assert.IsFalse(pass.Contains("reason="));
    }

    // ---- the row of entities ----

    [TestMethod]
    public void KeptRowMetres_IsFive_OrHalfTheWayToANearCamera_SoTheRowIsNeverBehindIt()
    {
        Assert.AreEqual(5f, MeshProbeTrialRules.KeptRowMetres(16f), 1e-6f);
        Assert.AreEqual(5f, MeshProbeTrialRules.KeptRowMetres(10f), 1e-6f);
        Assert.AreEqual(2f, MeshProbeTrialRules.KeptRowMetres(4f), 1e-6f);
        Assert.AreEqual(0.95f, MeshProbeTrialRules.KeptRowMetres(1.9f), 1e-6f);
    }

    [TestMethod]
    public void KeptRowMetres_ADistanceThatIsNoPositiveNumber_IsZero()
    {
        foreach (var distance in new[] { 0f, -3f, float.NaN })
            Assert.AreEqual(0f, MeshProbeTrialRules.KeptRowMetres(distance), "distance " + distance);
    }

    [TestMethod]
    public void RowOffsets_AreTwoMetresApartAndCentredOnTheMiddle()
    {
        CollectionAssert.AreEqual(new[] { 0f }, MeshProbeTrialRules.RowOffsets(1).ToArray());
        CollectionAssert.AreEqual(new[] { -1f, 1f }, MeshProbeTrialRules.RowOffsets(2).ToArray());
        CollectionAssert.AreEqual(new[] { -4f, -2f, 0f, 2f, 4f }, MeshProbeTrialRules.RowOffsets(5).ToArray());
    }

    [TestMethod]
    public void RowOffsets_ACountThatIsNoPositiveNumber_IsNoOffsets()
    {
        foreach (var count in new[] { 0, -3 })
            Assert.AreEqual(0, MeshProbeTrialRules.RowOffsets(count).Count, "count " + count);
    }

    [TestMethod]
    public void TheDistanceFromTheCameraIsInsideTheFourToSixMetresTheTrialAsks()
    {
        Assert.IsTrue(MeshProbeTrialRules.DistanceMetres >= 4f && MeshProbeTrialRules.DistanceMetres <= 6f);
    }

    [TestMethod]
    public void ThePictureIsOneTheRunnerTurnsIntoAPng()
    {
        StringAssert.StartsWith(MeshProbeTrialRules.PictureFile, "hud_");
        StringAssert.EndsWith(MeshProbeTrialRules.PictureFile, ".bmp");
    }
}
