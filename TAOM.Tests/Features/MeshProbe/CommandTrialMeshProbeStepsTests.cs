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
