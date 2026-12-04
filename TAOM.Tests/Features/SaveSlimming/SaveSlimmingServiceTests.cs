using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.SaveSlimming;

namespace TAOM.Tests.Features.SaveSlimming;

[TestClass]
public class SaveSlimmingServiceTests
{
    private IStanceStoreAdapter _stances = null!;
    private ICoopPresenceProvider _coop = null!;
    private IOutcomeLog _outcomes = null!;
    private IModLogger _logger = null!;
    private SaveSlimmingService _service = null!;
    private FilteredStances _filtered = null!;
    private double _clock;

    [TestInitialize]
    public void Setup()
    {
        _clock = 0;
        _stances = Substitute.For<IStanceStoreAdapter>();
        _stances.Problem.Returns((string?)null);
        _filtered = new FilteredStances(new object(), "original", "copy", kept: 7, leftOut: 44000);
        _stances.Filter(Arg.Any<Func<IStanceView, bool>>()).Returns(_filtered);
        _coop = Substitute.For<ICoopPresenceProvider>();
        _outcomes = Substitute.For<IOutcomeLog>();
        _logger = Substitute.For<IModLogger>();
        _service = new SaveSlimmingService(_stances, _coop, _outcomes, _logger, () => _clock) { FilterEverySave = true };
    }

    private void AssertOrdinarySave(SlimmedSave? save)
    {
        Assert.IsNull(save);
        _stances.DidNotReceiveWithAnyArgs().Install(default!);
    }

    [TestMethod]
    public void TheBuildsSwitch_IsOffUntilTheGameRunOf1713() =>
        Assert.IsFalse(SaveSlimmingService.FilterEverySaveInThisBuild, "turn it on only with the numbers of the run in docs/features/save-slimming.md");

    [TestMethod]
    public void Begin_SwitchOff_ChangesNothingAndLogsNothing()
    {
        _service.FilterEverySave = false;

        AssertOrdinarySave(_service.Begin("save1"));
        _stances.DidNotReceiveWithAnyArgs().Filter(default!);
        Assert.AreEqual(0, System.Linq.Enumerable.Count(_logger.ReceivedCalls()));
    }

    [TestMethod]
    public void BeginAndEnd_SwitchOn_InstallThenRestoreTheSameLinksAndLogOneLine()
    {
        var save = _service.Begin("save1");
        _service.End(save, succeeded: true);

        Received.InOrder(() =>
        {
            _stances.Filter(Arg.Any<Func<IStanceView, bool>>());
            _stances.Install(_filtered);
            _stances.Restore(_filtered);
        });
        _logger.Received(1).LogInfo(Arg.Is<string>(m => m.Contains("name='save1'") && m.Contains("left_out=44000") && m.Contains("kept=7") && m.Contains("ok=true")));
        Assert.AreEqual(("save1", 44000, 7), (_service.LastFiltered!.Name, _service.LastFiltered.LeftOut, _service.LastFiltered.Kept));
    }

    [TestMethod]
    public void Begin_PassesTheRuleToTheAdapter()
    {
        Func<IStanceView, bool>? rule = null;
        _stances.Filter(Arg.Do<Func<IStanceView, bool>>(r => rule = r)).Returns(_filtered);
        _service.Begin("save1");
        var empty = Substitute.For<IStanceView>();
        empty.IsPair.Returns(true);
        empty.IsNeutral.Returns(true);

        Assert.IsTrue(rule!(empty));
        empty.IsNeutral.Returns(false);
        Assert.IsFalse(rule(empty));
    }

    [TestMethod]
    public void Begin_ARequestWinsOverTheSwitchInBothDirections()
    {
        _service.Request("full", false);
        AssertOrdinarySave(_service.Begin("full"));

        _service.FilterEverySave = false;
        _service.Request("slim", true);
        Assert.IsNotNull(_service.Begin("slim"));
        Assert.IsNull(_service.Begin("another save"));

        _service.Withdraw("slim");
        Assert.IsNull(_service.Begin("slim"));
    }

    [TestMethod]
    public void Begin_CoopModuleLoaded_IsOffWithOneLineForAllSaves()
    {
        _coop.IsCoopActive.Returns(true);

        AssertOrdinarySave(_service.Begin("save1"));
        AssertOrdinarySave(_service.Begin("save2"));
        Assert.IsNull(_service.WarStateForSave("save1"));
        _logger.Received(1).LogWarning(Arg.Is<string>(m => m.Contains("a co-op module is loaded")));
    }

    [TestMethod]
    public void Begin_BindingIsMissing_IsOffWithOneLineThatNamesIt()
    {
        _stances.Problem.Returns("FactionManager._stances is gone");

        AssertOrdinarySave(_service.Begin("save1"));
        AssertOrdinarySave(_service.Begin("save2"));
        _stances.DidNotReceiveWithAnyArgs().Filter(default!);
        _logger.Received(1).LogWarning(Arg.Is<string>(m => m.Contains("FactionManager._stances is gone")));
    }

    [TestMethod]
    public void Begin_NoCampaign_IsAnOrdinarySaveAndStaysOn()
    {
        _stances.Filter(Arg.Any<Func<IStanceView, bool>>()).Returns((FilteredStances?)null, _filtered);

        AssertOrdinarySave(_service.Begin("save1"));
        Assert.IsNotNull(_service.Begin("save2"));
    }

    [TestMethod]
    public void Begin_TheCopyThrows_IsAnOrdinarySaveAndTurnsOff()
    {
        _stances.Filter(Arg.Any<Func<IStanceView, bool>>()).Throws(new InvalidOperationException("boom"));

        AssertOrdinarySave(_service.Begin("save1"));
        AssertOrdinarySave(_service.Begin("save2"));
        _stances.ReceivedWithAnyArgs(1).Filter(default!);
        _logger.Received(1).LogWarning(Arg.Is<string>(m => m.Contains("boom")));
    }

    [TestMethod]
    public void Begin_TheSwapThrows_IsAnOrdinarySave()
    {
        _stances.When(s => s.Install(_filtered)).Throw(new FieldAccessException("no"));

        Assert.IsNull(_service.Begin("save1"));
        Assert.IsNull(_service.Begin("save2"), "the filter is off after a failure");
    }

    [TestMethod]
    public void Begin_TheCoopQuestionThrows_IsAnOrdinarySave()
    {
        _coop.IsCoopActive.Throws(new TypeLoadException("no"));

        AssertOrdinarySave(_service.Begin("save1"));
    }

    [TestMethod]
    public void End_TwiceForOneSave_RestoresOnce()
    {
        var save = _service.Begin("save1");

        _service.End(save, succeeded: true);
        _service.End(save, succeeded: true);

        _stances.Received(1).Restore(_filtered);
    }

    [TestMethod]
    public void End_WithoutABegin_DoesNothing()
    {
        _service.End(null, succeeded: false);

        _stances.DidNotReceiveWithAnyArgs().Restore(default!);
    }

    [TestMethod]
    public void End_RestoreThrowsOnce_TheNextEndTriesAgain()
    {
        var save = _service.Begin("save1");
        var throws = true;
        _stances.When(s => s.Restore(_filtered)).Do(_ =>
        {
            if (throws)
                throw new FieldAccessException("no");
        });
        Assert.ThrowsException<FieldAccessException>(() => _service.End(save, succeeded: true));

        throws = false;
        _service.End(save, succeeded: true);

        _stances.Received(2).Restore(_filtered);
    }

    [TestMethod]
    public void End_TheSaveFailed_RestoresAndTheNextSaveIsOrdinary()
    {
        _service.End(_service.Begin("save1"), succeeded: false);

        _stances.Received(1).Restore(_filtered);
        Assert.IsNull(_service.Begin("save2"));
        Assert.IsNull(_service.LastFiltered, "the last save was an ordinary one");
    }

    [TestMethod]
    public void WarStateForSave_SwitchOffAndNoRequest_AsksNothing()
    {
        _service.FilterEverySave = false;

        _service.Request("another save", true);

        Assert.IsNull(_service.WarStateForSave("save1"));
        _stances.DidNotReceive().ReadWarState();
    }

    [TestMethod]
    public void WarStateForSave_AProbeWaits_IsReadForTheFullSaveToo()
    {
        _service.FilterEverySave = false;
        _service.Request("full", false);
        var state = State(wars: 1).ToString();
        _stances.ReadWarState().Returns(_ =>
        {
            _clock += 42;
            return State(wars: 1);
        });

        Assert.AreEqual(state, _service.WarStateForSave("full"));
        _logger.Received(1).LogInfo(Arg.Is<string>(m => m.Contains("ms=42") && m.Contains(state)));
    }

    [TestMethod]
    public void WarStateForSave_ElapsedTimeFlowsIntoLastFiltered()
    {
        _stances.ReadWarState().Returns(_ =>
        {
            _clock += 75;
            return State(wars: 1);
        });

        _service.WarStateForSave("save1");
        _service.End(_service.Begin("save1"), succeeded: true);

        Assert.AreEqual(75, _service.LastFiltered!.WarStateMs, 0.001);
    }

    [TestMethod]
    public void WarStateForSave_TheEngineThrows_IsNull()
    {
        _stances.ReadWarState().Throws(new InvalidOperationException("boom"));

        Assert.IsNull(_service.WarStateForSave("save1"));
        Assert.IsNotNull(_service.Begin("save1"), "the check is not the filter");
    }

    [DataTestMethod]
    [DataRow(null)]
    [DataRow("")]
    public void CheckLoaded_TheSaveHasNoRecord_AsksNothing(string? saved)
    {
        _service.CheckLoaded(saved);

        _stances.DidNotReceive().ReadWarState();
    }

    [TestMethod]
    public void CheckLoaded_InCoop_AsksNothing()
    {
        _coop.IsCoopActive.Returns(true);

        _service.CheckLoaded("pairs=1 wars=0 sum=0");

        _stances.DidNotReceive().ReadWarState();
    }

    [TestMethod]
    public void CheckLoaded_SameWars_PassesAndCountsTheLinksMadeNow()
    {
        var links = new Queue<int>(new[] { 25, 44025 });
        _stances.LinkCount.Returns(_ => links.Dequeue());
        _stances.ReadWarState().Returns(State(wars: 2));

        _service.CheckLoaded(State(wars: 2).ToString(), "yes", "taom_probe_slim");

        _logger.Received(1).LogInfo(Arg.Is<string>(m =>
            m.Contains("links=44025") && m.Contains("made_now=44000") && m.Contains("filtered=yes")
            && m.Contains("name='taom_probe_slim'") && m.Contains("same_as_save=yes")));
        _outcomes.Received(1).Pass("taom.save-slimming.load", "1",
            Arg.Is<string>(d => d.Contains("filtered=yes") && d.Contains("file=taom_probe_slim")));
        _outcomes.DidNotReceiveWithAnyArgs().Fail(default!, default!, default!);
    }

    [TestMethod]
    public void CheckLoaded_UnfilteredOrLegacySave_ReportsFilteredNo()
    {
        _stances.ReadWarState().Returns(State(wars: 2));

        _service.CheckLoaded(State(wars: 2).ToString(), "no", "taom_probe_full");
        _service.CheckLoaded(State(wars: 2).ToString(), null, "legacy_save");

        _outcomes.Received(1).Pass("taom.save-slimming.load", "1", Arg.Is<string>(d => d.Contains("filtered=no") && d.Contains("file=taom_probe_full")));
        _outcomes.Received(1).Pass("taom.save-slimming.load", "2", Arg.Is<string>(d => d.Contains("filtered=no") && d.Contains("file=legacy_save")));
    }

    [TestMethod]
    public void CheckLoaded_AnotherWarState_FailsWithBoth()
    {
        _stances.ReadWarState().Returns(State(wars: 1));

        _service.CheckLoaded(State(wars: 2).ToString());

        _outcomes.Received(1).Fail("taom.save-slimming.load", "1", Arg.Is<string>(d => d.Contains("wars=1") && d.Contains("wars=2")));
        _outcomes.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
    }

    [TestMethod]
    public void CheckLoaded_TheEngineThrows_DoesNotStopTheLoad()
    {
        _stances.ReadWarState().Throws(new InvalidOperationException("boom"));

        _service.CheckLoaded("pairs=1 wars=0 sum=0");

        _logger.Received(1).LogWarning(Arg.Is<string>(m => m.Contains("boom")));
    }

    [TestMethod]
    public void MarkProbe_AndWithdraw_TrackInFlightProbeSavesCaseInsensitively()
    {
        Assert.IsFalse(_service.IsProbeSave("taom_probe"));
        _service.MarkProbe("taom_probe");
        Assert.IsTrue(_service.IsProbeSave("TAOM_PROBE"));
        _service.Withdraw("taom_probe");
        Assert.IsFalse(_service.IsProbeSave("taom_probe"));
    }

    private static WarStateSum State(int wars)
    {
        var sum = new WarStateSum();
        for (int i = 0; i < 3; i++)
            sum.Add("k:a" + i, "k:b", atWar: i < wars);
        return sum;
    }
}
