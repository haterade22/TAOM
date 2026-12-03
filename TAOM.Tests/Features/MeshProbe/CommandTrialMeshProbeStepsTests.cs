using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.SeatOfSeeing.Trial;
using TAOM.Features.MeshProbe;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Tests.Features.SeatOfSeeing;

namespace TAOM.Tests.Features.MeshProbe;

/// <summary>
/// The mesh_probe step of the command trial (#1676) against the stand-in: it passes when every named metamesh exists with a mesh, each stands on an entity, the picture was taken, and
/// every absent name is absent; it fails with its own reason when one of those is broken alone. The game is the only proof of the facts themselves.
/// </summary>
[TestClass]
public class CommandTrialMeshProbeStepsTests
{
    private const float Frame = 1f / 30f;

    private CommandTrialWorld _world = null!;
    private ListLogger _log = null!;
    private List<string> _finished = null!;

    [TestInitialize]
    public void Setup()
    {
        _world = new CommandTrialWorld();
        _log = new ListLogger();
        _finished = new List<string>();
    }

    private void Run()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose("enter,mesh_probe", out var chosen, out var error), error);
        var script = new CommandTrialScript(_world, chosen, _log, _finished.Add);
        _world.Run(script, 600f, Frame);
        Assert.IsTrue(script.IsDone, "the run ended");
    }

    private string Line() => _log.Lines.Single(l => l.StartsWith("[SeatTrial] step=mesh_probe ", StringComparison.Ordinal));

    private static string Fact(string line, string key)
    {
        var match = Regex.Match(line, @"\b" + key + @"=(\S+)");
        Assert.IsTrue(match.Success, key + " is not in: " + line);
        return match.Groups[1].Value;
    }

    private void AssertFails(string reason)
    {
        var line = Line();
        StringAssert.Contains(line, "result=FAIL", line);
        Assert.AreEqual(reason, Fact(line, "reason"), line);
    }

    // ---- a probe that works ----

    [TestMethod]
    public void TheStep_OnNamesTheGameHasAndAnAbsentNameItLacks_Passes_WithEveryFact()
    {
        Run();

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        Assert.AreEqual("2", Fact(line, "asked"));
        Assert.AreEqual("2", Fact(line, "found"));
        Assert.AreEqual("none", Fact(line, "missing"));
        Assert.AreEqual("a_mesh:2,b_mesh:1", Fact(line, "meshes"));
        Assert.AreEqual("a_mesh:40,b_mesh:12", Fact(line, "faces"));
        Assert.AreEqual("2", Fact(line, "placed"));
        Assert.AreEqual("hud_mesh_probe.bmp", Fact(line, "picture"));
        Assert.AreEqual("1", Fact(line, "absent_asked"));
        Assert.AreEqual("none", Fact(line, "absent_found"));
        Assert.IsFalse(line.Contains("reason="), line);
        CollectionAssert.AreEqual(new[] { "final" }, _finished);
    }

    [TestMethod]
    public void TheStep_WithNoAbsentList_StillPasses()
    {
        _world.MeshProbeAbsentText = null;

        Run();

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        Assert.AreEqual("0", Fact(line, "absent_asked"));
    }

    [TestMethod]
    public void TheStep_WithSeveralAbsentNamesThatAreAllAbsent_Passes()
    {
        _world.MeshProbeAbsentText = "gone_one,gone_two,gone_three";

        Run();

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        Assert.AreEqual("3", Fact(line, "absent_asked"));
        Assert.AreEqual("none", Fact(line, "absent_found"));
    }

    [TestMethod]
    public void TheStep_AsksTheEngineForEveryNameOfBothLists_InTheMissionTickOnly()
    {
        Run();

        CollectionAssert.AreEqual(new[] { "a_mesh", "b_mesh", "gone_mesh" }, _world.MeshProbeLooked);
        Assert.AreEqual(0, _world.MeshProbeLookOutsideTheMissionTick);
        Assert.AreEqual(0, _world.WritesOutsideTheMissionTick.Count, string.Join(", ", _world.WritesOutsideTheMissionTick));
    }

    [TestMethod]
    public void TheStep_PlacesOnlyTheFoundNamesOfTheFirstList_NeverAnAbsentName()
    {
        _world.MeshProbeCatalogue["gone_mesh"] = (3, 9);
        _world.MeshProbePresentText = "a_mesh,lost_mesh,b_mesh";

        Run();

        CollectionAssert.AreEqual(new[] { "a_mesh", "b_mesh" }, _world.MeshProbePlacedNames);
    }

    [TestMethod]
    public void ThePicture_IsOneFileNamedForTheRunner_TakenFromTheScreenTickWhileTheEntitiesStand()
    {
        Run();

        CollectionAssert.AreEqual(new[] { "hud_mesh_probe.bmp" }, _world.Screenshots.Where(name => name.Contains("mesh_probe")).ToArray());
        Assert.AreEqual(2, _world.MeshProbeLiveAtPicture, "the entities stood when the picture was taken");
        Assert.IsFalse(_world.MeshProbePictureInMissionTick, "the picture is taken from the screen tick");
    }

    [TestMethod]
    public void TheStep_WaitsForStreamingBeforeThePicture_AndForTheSaveBeforeItRemovesTheEntities()
    {
        Run();

        Assert.IsTrue(_world.MeshProbePictureAt - _world.MeshProbePlacedAt >= MeshProbeTrialRules.StreamSeconds - Frame, "stream wait: " + (_world.MeshProbePictureAt - _world.MeshProbePlacedAt));
        Assert.IsTrue(_world.MeshProbeRemovedAt - _world.MeshProbePictureAt >= MeshProbeTrialRules.SettleSeconds - Frame, "settle wait: " + (_world.MeshProbeRemovedAt - _world.MeshProbePictureAt));
    }

    [TestMethod]
    public void TheStep_RemovesEveryEntityItMade_AndLeavesNoInput()
    {
        Run();

        Assert.AreEqual(0, _world.MeshProbeLive);
        Assert.AreEqual(2, _world.MeshProbeRemovedCount);
        Assert.IsNull(_world.Input);
    }

    // ---- the facts, each broken alone ----

    [TestMethod]
    public void ANameTheGameLacks_Fails_AsMeshMissing_AndTheOthersAreStillShown()
    {
        _world.MeshProbePresentText = "a_mesh,lost_mesh,b_mesh";

        Run();

        AssertFails(MeshProbeTrialRules.MeshMissing);
        var line = Line();
        Assert.AreEqual("lost_mesh", Fact(line, "missing"));
        Assert.AreEqual("2", Fact(line, "found"));
        Assert.AreEqual("3", Fact(line, "asked"));
        Assert.AreEqual("2", Fact(line, "placed"));
        Assert.AreEqual(MeshProbeTrialRules.PictureFile, Fact(line, "picture"));
        CollectionAssert.AreEqual(new[] { "a_mesh", "b_mesh" }, _world.MeshProbePlacedNames);
        Assert.AreEqual(2, _world.MeshProbeLiveAtPicture, "the others stood when the picture was taken");
        Assert.AreEqual(0, _world.MeshProbeLive, "the entities are removed after a failure too");
    }

    [TestMethod]
    public void EntityCreationRefused_Fails_AsEntities_WithNoPicture()
    {
        _world.MeshProbeEntityLimit = 0;

        Run();

        AssertFails(MeshProbeTrialRules.Entities);
        var line = Line();
        Assert.AreEqual("0", Fact(line, "placed"));
        Assert.AreEqual("none", Fact(line, "picture"));
        Assert.AreEqual(0, _world.Screenshots.Count(name => name.Contains("mesh_probe")), "nothing stands, so nothing is pictured");
    }

    [TestMethod]
    public void OneEntityRefusedOfTwo_Fails_AsEntities_ButThePictureShowsTheOneThatStands()
    {
        _world.MeshProbeEntityLimit = 1;

        Run();

        AssertFails(MeshProbeTrialRules.Entities);
        var line = Line();
        Assert.AreEqual("1", Fact(line, "placed"));
        Assert.AreEqual("hud_mesh_probe.bmp", Fact(line, "picture"));
    }

    [TestMethod]
    public void ThePictureRefused_Fails_AsPicture()
    {
        _world.MeshProbeRefusesPicture = true;

        Run();

        AssertFails(MeshProbeTrialRules.Picture);
        var line = Line();
        Assert.AreEqual("2", Fact(line, "placed"));
        Assert.AreEqual("none", Fact(line, "picture"));
        Assert.AreEqual(0, _world.MeshProbeLive, "the entities are removed after a failure too");
    }

    [TestMethod]
    public void AnAbsentNameTheGameHas_Fails_AsAbsentNameFound_AndNamesIt()
    {
        _world.MeshProbeCatalogue["gone_mesh"] = (1, 4);

        Run();

        AssertFails(MeshProbeTrialRules.AbsentNameFound);
        var line = Line();
        Assert.AreEqual("gone_mesh", Fact(line, "absent_found"));
        Assert.AreEqual("2", Fact(line, "found"), "the names of the first list are still read as they are");
        CollectionAssert.AreEqual(new[] { "a_mesh", "b_mesh" }, _world.MeshProbePlacedNames, "an absent name is never placed");
    }

    [TestMethod]
    public void OneAbsentNameFoundOfSeveral_Fails_AndListsOnlyTheFoundOne()
    {
        _world.MeshProbeAbsentText = "gone_one,here_one,gone_two";
        _world.MeshProbeCatalogue["here_one"] = (1, 4);

        Run();

        AssertFails(MeshProbeTrialRules.AbsentNameFound);
        Assert.AreEqual("here_one", Fact(Line(), "absent_found"));
        Assert.AreEqual("3", Fact(Line(), "absent_asked"));
    }

    // ---- the levels (the arm keys mesh_probe_levels, mesh_probe_min_levels and mesh_probe_allow_default) ----

    [TestMethod]
    public void TheStep_WithNoLevelsAsked_AddsNoWord_ReadsNoLevel_AndPlacesTheOldWay()
    {
        Run();

        var line = Line();
        StringAssert.EndsWith(line, "absent_asked=1 absent_found=none");
        Assert.IsFalse(line.Contains("levels=") || line.Contains("scale=") || line.Contains("default_materials=") || line.Contains("not_shown="), line);
        Assert.IsTrue(_world.MeshProbeLooksWithLevels.All(with => !with), "no look reads the lod masks");
        Assert.AreEqual(0, _world.MeshProbePlacedCopies.Count);
        CollectionAssert.AreEqual(new[] { "a_mesh", "b_mesh" }, _world.MeshProbePlacedNames);
    }

    [TestMethod]
    public void TheStep_WithEightLevelsAsked_PutsACopyForEachAuthoredLevelOfEachName_AndSaysTheFactsOfEachLevel()
    {
        _world.MeshProbeLevelsText = "8";

        Run();

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        Assert.AreEqual("5", Fact(line, "placed"));
        Assert.AreEqual("a_mesh:0/1/2,b_mesh:0/1", Fact(line, "levels"));
        Assert.AreEqual("a_mesh:2/2/1,b_mesh:1/1", Fact(line, "level_meshes"));
        Assert.AreEqual("a_mesh:40/20/8,b_mesh:12/6", Fact(line, "level_faces"));
        Assert.AreEqual("a_mesh:0/0/0,b_mesh:0/0", Fact(line, "default_materials"));
        Assert.AreEqual("a_mesh:1,b_mesh:1", Fact(line, "scale"));
        Assert.AreEqual("none", Fact(line, "not_shown"));
        Assert.IsFalse(line.Contains("distance_level"), "the enforced maximum level makes the distance rule moot, so the line has no word for it");
        CollectionAssert.AreEqual(new[] { ("a_mesh", 0, 1f), ("a_mesh", 1, 1f), ("a_mesh", 2, 1f), ("b_mesh", 0, 1f), ("b_mesh", 1, 1f) }, _world.MeshProbePlacedCopies);
        Assert.AreEqual(0, _world.MeshProbePlacedNames.Count, "the copies go through their own call");
        Assert.AreEqual(5, _world.MeshProbeLiveAtPicture, "every copy stood when the picture was taken");
        Assert.AreEqual(0, _world.MeshProbeLive);
        Assert.IsTrue(_world.MeshProbeLooksWithLevels.Take(2).All(with => with) && !_world.MeshProbeLooksWithLevels[2], "the names are read with their levels, the control is not");
    }

    [TestMethod]
    public void TheStep_ACopyIsMadeForTheAuthoredLevelNumber_NotForItsPlaceInTheRow()
    {
        _world.MeshProbeLevelsText = "8";
        _world.MeshProbeLevelCatalogue["a_mesh"] = new[] { new MeshProbeLevel(0, 2, 40, 0), new MeshProbeLevel(1, 2, 20, 0), new MeshProbeLevel(2, 1, 8, 0), new MeshProbeLevel(5, 1, 2, 0) };

        Run();

        CollectionAssert.AreEqual(new[] { 0, 1, 2, 5, 0, 1 }, _world.MeshProbePlacedCopies.Select(copy => copy.Level).ToArray());
        StringAssert.Contains(Line(), "levels=a_mesh:0/1/2/5,b_mesh:0/1 ", Line());
    }

    [TestMethod]
    public void TheStep_WithFewerLevelsAskedThanAName_ShowsTheLowestOnes_AndNamesTheOnesLeftOut_AndStillPasses()
    {
        _world.MeshProbeLevelsText = "2";
        _world.MeshProbeLevelCatalogue["a_mesh"] = new[] { new MeshProbeLevel(0, 2, 40, 0), new MeshProbeLevel(1, 2, 20, 0), new MeshProbeLevel(2, 1, 8, 0), new MeshProbeLevel(5, 1, 2, 0) };

        Run();

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        Assert.AreEqual("4", Fact(line, "placed"));
        CollectionAssert.AreEqual(new[] { 0, 1, 0, 1 }, _world.MeshProbePlacedCopies.Select(copy => copy.Level).ToArray());
        Assert.AreEqual("a_mesh:2/5", Fact(line, "not_shown"));
    }

    [TestMethod]
    public void TheStep_ScalesABigModelDown_PassesAndSaysTheScale()
    {
        _world.MeshProbeLevelsText = "2";
        _world.MeshProbeBox = new MeshProbeBox(-30f, -10f, 0f, 30f, 10f, 12f);

        Run();

        var line = Line();
        StringAssert.Contains(line, "result=PASS", line);
        Assert.AreEqual("a_mesh:0.0333,b_mesh:0.0333", Fact(line, "scale"));
        Assert.IsTrue(int.Parse(Fact(line, "placed")) > 0);
        Assert.IsTrue(_world.MeshProbePlacedCopies.Count > 0, "the copies were placed");
        Assert.IsTrue(_world.MeshProbePlacedCopies.All(copy => System.Math.Abs(copy.Scale - 1f / 30f) < 1e-5f));
    }

    [TestMethod]
    public void TheStep_ASceneThatRefusesACopy_Fails_AsEntities()
    {
        _world.MeshProbeLevelsText = "8";
        _world.MeshProbeEntityLimit = 3;

        Run();

        AssertFails(MeshProbeTrialRules.Entities);
        Assert.AreEqual("3", Fact(Line(), "placed"));
    }

    [TestMethod]
    public void TheStep_WithAMinimumOfLevels_ReadsTheLevelsWithoutCopies_AndFailsAsLevelsWhenAModelHasFewer()
    {
        _world.MeshProbeMinLevelsText = "3";

        Run();

        AssertFails(MeshProbeTrialRules.Levels);
        var line = Line();
        Assert.AreEqual("a_mesh:0/1/2,b_mesh:0/1", Fact(line, "levels"));
        Assert.IsFalse(line.Contains("scale=") || line.Contains("not_shown="), line);
        CollectionAssert.AreEqual(new[] { "a_mesh", "b_mesh" }, _world.MeshProbePlacedNames, "no copies were asked, so each name stands once");
        Assert.AreEqual("2", Fact(line, "placed"));
        Assert.AreEqual(0, _world.MeshProbeLive, "the entities are removed after a failure too");
    }

    [TestMethod]
    public void TheStep_WithAMinimumThatEveryModelMeets_Passes()
    {
        _world.MeshProbeMinLevelsText = "2";
        _world.MeshProbeLevelsText = "8";

        Run();

        StringAssert.Contains(Line(), "result=PASS", Line());
    }

    [TestMethod]
    public void TheStep_ANameWithNoMeshAtLevel0_Fails_AsLevels_ThoughTheCopiesStandSoThePictureShowsIt()
    {
        _world.MeshProbeLevelsText = "8";
        _world.MeshProbeLevelCatalogue["b_mesh"] = new[] { new MeshProbeLevel(1, 1, 12, 0), new MeshProbeLevel(2, 1, 6, 0) };

        Run();

        AssertFails(MeshProbeTrialRules.Levels);
        Assert.AreEqual("5", Fact(Line(), "placed"));
    }

    [TestMethod]
    public void TheStep_AnAuthoredLevelWithNoFace_Fails_AsLevels()
    {
        _world.MeshProbeLevelsText = "8";
        _world.MeshProbeLevelCatalogue["a_mesh"] = new[] { new MeshProbeLevel(0, 2, 40, 0), new MeshProbeLevel(1, 2, 0, 0) };

        Run();

        AssertFails(MeshProbeTrialRules.Levels);
    }

    [TestMethod]
    public void TheStep_AMeshWithTheDefaultMaterial_AtAnyLevel_Fails_AsMaterial_AndNamesTheCounts()
    {
        _world.MeshProbeLevelsText = "8";
        _world.MeshProbeLevelCatalogue["a_mesh"] = new[] { new MeshProbeLevel(0, 2, 40, 1), new MeshProbeLevel(1, 2, 20, 1), new MeshProbeLevel(2, 1, 8, 1) };

        Run();

        AssertFails(MeshProbeTrialRules.Material);
        Assert.AreEqual("a_mesh:1/1/1,b_mesh:0/0", Fact(Line(), "default_materials"));
        Assert.AreEqual("5", Fact(Line(), "placed"), "the copies still stand, so the picture shows the level");
    }

    [TestMethod]
    public void TheStep_ANameAllowedTheDefaultMaterial_PassesWithIt_AndAnotherNameStillFails()
    {
        _world.MeshProbeLevelsText = "8";
        _world.MeshProbeLevelCatalogue["a_mesh"] = new[] { new MeshProbeLevel(0, 2, 40, 1), new MeshProbeLevel(1, 2, 20, 1) };
        _world.MeshProbeAllowDefaultText = "a_mesh";

        Run();

        StringAssert.Contains(Line(), "result=PASS", Line());

        Setup();
        _world.MeshProbeLevelsText = "8";
        _world.MeshProbeLevelCatalogue["a_mesh"] = new[] { new MeshProbeLevel(0, 2, 40, 1), new MeshProbeLevel(1, 2, 20, 1) };
        _world.MeshProbeAllowDefaultText = "b_mesh";

        Run();

        AssertFails(MeshProbeTrialRules.Material);
    }

    [TestMethod]
    public void ALevelCountOutOfRange_Fails_AsBadLevels_AndTouchesNothing()
    {
        foreach (var (levels, minimum) in new (string?, string?)[] { ("9", null), ("x", null), (null, "9"), ("-1", "2") })
        {
            Setup();
            _world.MeshProbeLevelsText = levels;
            _world.MeshProbeMinLevelsText = minimum;

            Run();

            AssertFails(MeshProbeTrialRules.BadLevels);
            Assert.AreEqual(0, _world.MeshProbeLooked.Count);
            Assert.AreEqual(0, _world.MeshProbeRemovals);
            Assert.AreEqual(0, _world.Screenshots.Count(name => name.Contains("mesh_probe")));
        }
    }

    [TestMethod]
    public void AnIllegalNameInTheAllowList_Fails_AsBadName_AndTouchesNothing()
    {
        _world.MeshProbeAllowDefaultText = "a b";

        Run();

        AssertFails(MeshProbeTrialRules.BadName);
        Assert.AreEqual(0, _world.MeshProbeLooked.Count);
    }

    // ---- the lists ----

    [TestMethod]
    public void NoNames_Fails_AsNoNames_AndTouchesNothing()
    {
        foreach (var text in new string?[] { null, "", "  " })
        {
            Setup();
            _world.MeshProbePresentText = text;

            Run();

            AssertFails(MeshProbeTrialRules.NoNames);
            Assert.AreEqual(0, _world.MeshProbeLooked.Count);
            Assert.AreEqual(0, _world.MeshProbeRemovals);
            Assert.AreEqual(0, _world.Screenshots.Count(name => name.Contains("mesh_probe")));
        }
    }

    [TestMethod]
    public void ANameInBothLists_Fails_AsNameInBothLists_AndTouchesNothing()
    {
        _world.MeshProbePresentText = "a_mesh,b_mesh";
        _world.MeshProbeAbsentText = "c_mesh,b_mesh";

        Run();

        AssertFails(MeshProbeTrialRules.NameInBothLists);
        Assert.AreEqual(0, _world.MeshProbeLooked.Count);
        Assert.AreEqual(0, _world.Screenshots.Count(name => name.Contains("mesh_probe")));
    }

    [TestMethod]
    public void AnEmptyNameInEitherList_Fails_AsBadName_AndTouchesNothing()
    {
        foreach (var (present, absent) in new[] { ("a_mesh,,b_mesh", "gone_mesh"), ("a_mesh", "gone_mesh,") })
        {
            Setup();
            _world.MeshProbePresentText = present;
            _world.MeshProbeAbsentText = absent;

            Run();

            AssertFails(MeshProbeTrialRules.BadName);
            Assert.AreEqual(0, _world.MeshProbeLooked.Count);
        }
    }

    [TestMethod]
    public void WhenTheSeatWasNotEntered_TheStepFailsAtOnce_AndTouchesNothing()
    {
        _world.FaultOnEntry = true;

        Run();

        StringAssert.Contains(Line(), "reason=not-seated");
        Assert.AreEqual(0, _world.MeshProbeLooked.Count);
    }

    // ---- the row in the table ----

    [TestMethod]
    public void TheStep_IsKnownByName_NotInTheListARunWithNoStepsArms_AndNeedsEnter()
    {
        Assert.IsTrue(SeatTrialSteps.Known.Any(s => s.Name == MeshProbeTrialRows.Probe));
        Assert.IsFalse(SeatTrialSteps.All.Any(s => s.Name == MeshProbeTrialRows.Probe));
        CollectionAssert.AreEqual(new[] { "enter" }, MeshProbeTrialRows.Rows.Single().Requires.ToArray());
        Assert.IsFalse(SeatTrialSteps.TryChoose("mesh_probe", out _, out var error));
        StringAssert.Contains(error, "needs step 'enter'");
        Assert.IsTrue(SeatTrialSteps.TryChoose(" Enter , MESH_PROBE ", out var chosen, out _));
        CollectionAssert.AreEqual(new[] { "enter", "mesh_probe" }, chosen.Select(s => s.Name).ToArray());
    }

    [TestMethod]
    public void EveryRowOfTheFeature_HasAHandlerInTheScript()
    {
        foreach (var row in MeshProbeTrialRows.Rows)
            CollectionAssert.Contains(CommandTrialScript.HandlerNames.ToList(), row.Name);
    }
}
