using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.SaveLoadDiagnostics;
using TAOM.Features.SaveLoadDiagnostics.Domain;
using TAOM.Features.SaveSlimming;

namespace TAOM.Tests.Features.SaveSlimming;

[TestClass]
public class SaveProbeTests
{
    private ISaveProbeAdapter _saves = null!;
    private IStanceStoreAdapter _stances = null!;
    private ISaveLoadDiagnosticsService _diagnostics = null!;
    private ICoopPresenceProvider _coop = null!;
    private IOutcomeLog _outcomes = null!;
    private IModLogger _logger = null!;
    private SaveSlimmingService _slimming = null!;
    private SaveProbeService _probe = null!;
    private List<string> _files = null!;
    private Dictionary<string, Dictionary<string, string>> _meta = null!;
    private List<string> _queued = null!;
    private double _clock;

    [TestInitialize]
    public void Setup()
    {
        _files = new List<string> { "save001", "taom_probe_old" };
        _meta = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        MarkFile("taom_probe_old");
        _queued = new List<string>();
        _clock = 0;
        _saves = Substitute.For<ISaveProbeAdapter>();
        _saves.IsMapStateActive.Returns(true);
        _saves.SaveNames().Returns(_ => _files.ToList());
        _saves.SaveEntry(Arg.Any<string>(), Arg.Any<string>()).Returns(c =>
            _meta.TryGetValue(c.ArgAt<string>(0), out var entries) && entries.TryGetValue(c.ArgAt<string>(1), out var value) ? value : null);
        _saves.LatestSave = "save001";
        _saves.ActiveSaveSlot = "save001";
        _saves.Delete(Arg.Any<string>()).Returns(c => RemoveFile(c.Arg<string>()));
        _saves.When(s => s.SaveAs(Arg.Any<string>())).Do(c => _queued.Add(c.Arg<string>()));
        _stances = Substitute.For<IStanceStoreAdapter>();
        _stances.Problem.Returns((string?)null);
        _stances.Filter(Arg.Any<Func<IStanceView, bool>>()).Returns(new FilteredStances(this, "original", "copy", 25, 44000));
        _stances.ReadWarState().Returns(new WarStateSum());
        _diagnostics = Substitute.For<ISaveLoadDiagnosticsService>();
        _coop = Substitute.For<ICoopPresenceProvider>();
        _outcomes = Substitute.For<IOutcomeLog>();
        _logger = Substitute.For<IModLogger>();
        _slimming = new SaveSlimmingService(_stances, _coop, _outcomes, Substitute.For<IModLogger>(), () => _clock);
        _probe = new SaveProbeService(_saves, _slimming, _diagnostics, _outcomes, _logger);
    }

    private static SaveProbePlan Plan(string arguments)
    {
        var plan = SaveProbePlan.Parse(arguments.Split(' '), out var error);
        Assert.IsNotNull(plan, error);
        return plan!;
    }

    private void MarkFile(string name) =>
        _meta[name] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [SaveSlimmingService.ProbeKey] = "yes" };

    private bool RemoveFile(string name)
    {
        var index = _files.FindIndex(f => string.Equals(f, name, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
            return false;
        _meta.Remove(_files[index]);
        _files.RemoveAt(index);
        return true;
    }

    /// <summary>The engine writes the next queued save: serialize (with the filter around it), then the end of the save.</summary>
    private void WriteNext(double ms, int objects, bool succeeded = true, string? eventName = null, bool writePartialOnFail = false)
    {
        var name = _queued[0];
        _queued.RemoveAt(0);
        var isProbe = _slimming.IsProbeSave(name);
        _slimming.WarStateForSave(name);
        var slimmed = _slimming.Begin(name);
        _diagnostics.LastSerialized.Returns((name, new SaveSerializedFacts(succeeded, ms, 1, objects, 1, 1, objects, 1, "", "")));
        _slimming.End(slimmed, succeeded);
        if (succeeded || writePartialOnFail)
        {
            if (!_files.Any(f => string.Equals(f, name, StringComparison.OrdinalIgnoreCase)))
                _files.Add(name);
            if (isProbe)
                MarkFile(name);
            else
                _meta.Remove(name);
        }

        if (succeeded)
        {
            _saves.LatestSave = name;
            _saves.ActiveSaveSlot = name;
        }

        _probe.OnSaveOver(succeeded, eventName ?? name);
    }

    [DataTestMethod]
    [DataRow("3", "taom_probe:")]
    [DataRow("3 night", "taom_probe_night:")]
    [DataRow("3 full", "taom_probe:False")]
    [DataRow("3 night SLIM", "taom_probe_night:True")]
    [DataRow("3 compare night", "taom_probe_night_full:False,taom_probe_night_slim:True")]
    public void Parse_GoodArguments_GiveTheFilesAndTheirFilter(string arguments, string expected)
    {
        var plan = Plan(arguments);

        Assert.AreEqual(expected, string.Join(",", plan.Saves.Select(s => s.Name + ":" + s.Filter)));
        Assert.AreEqual(3, plan.Day);
        Assert.IsFalse(plan.Keep);
        Assert.AreEqual(arguments.Contains("compare"), plan.Compare);
    }

    [TestMethod]
    public void Parse_Keep_IsReadInAnyPlace() => Assert.IsTrue(Plan("0 keep compare").Keep);

    [DataTestMethod]
    [DataRow("")]
    [DataRow("x")]
    [DataRow("-1")]
    [DataRow("2.5")]
    [DataRow("100001")]
    [DataRow("3 full slim")]
    [DataRow("3 one two")]
    [DataRow("3 ..\\save001")]
    [DataRow("3 a-b")]
    public void Parse_BadArguments_SayWhyAndGiveNoPlan(string arguments)
    {
        Assert.IsNull(SaveProbePlan.Parse(arguments.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries), out var error));
        Assert.AreNotEqual(string.Empty, error);
    }

    [TestMethod]
    public void OnDay_BeforeTheDay_Waits_ThenSavesOnce()
    {
        _saves.CampaignDay.Returns(2.9);
        _probe.Arm(Plan("3"));
        _probe.OnDay();
        Assert.AreEqual(0, _queued.Count);

        _saves.CampaignDay.Returns(3.2);
        _probe.OnDay();
        _probe.OnDay();

        CollectionAssert.AreEqual(new[] { "taom_probe" }, _queued);
    }

    [TestMethod]
    public void OnDay_TheClockIsNotANumber_DoesNotSave()
    {
        _saves.CampaignDay.Returns(double.NaN);

        _probe.Arm(Plan("0"));

        Assert.AreEqual(0, _queued.Count);
    }

    [TestMethod]
    public void Compare_WritesFullThenSlim_PassesOnTheGainAndDeletesOnlyItsOwnFiles()
    {
        _probe.Arm(Plan("0 compare"));
        CollectionAssert.AreEqual(new[] { "taom_probe_full" }, _queued);

        WriteNext(ms: 2000, objects: 176795);
        _stances.DidNotReceiveWithAnyArgs().Install(default!);
        CollectionAssert.AreEqual(new[] { "taom_probe_slim" }, _queued);
        WriteNext(ms: 1500, objects: 132795);

        _stances.ReceivedWithAnyArgs(1).Install(default!);
        _outcomes.Received(1).Pass("taom.save-slimming.compare", "taom_probe_full:d0:1",
            Arg.Is<string>(d => d.Contains("objects_fewer=44000") && d.Contains("left_out=44000") && d.Contains("full_ms=2000")));
        CollectionAssert.AreEqual(new[] { "save001", "taom_probe_old" }, _files);
        Assert.IsNull(_slimming.Begin("taom_probe_slim"), "the request ends with the probe");
        Assert.AreEqual("save001", _saves.LatestSave, "the Continue button opens the player's save again");
        Assert.AreEqual("save001", _saves.ActiveSaveSlot, "the active save slot returns to what it was before");
    }

    [DataTestMethod]
    [DataRow(1750, 132795, "less than 15 percent shorter")]
    [DataRow(1500, 132796, "one object more than the links left out")]
    public void Compare_OneLimitIsMissed_Fails(double slimMs, int slimObjects, string reason)
    {
        _probe.Arm(Plan("0 compare"));
        WriteNext(2000, 176795);
        WriteNext(slimMs, slimObjects);

        _outcomes.Received(1).Fail("taom.save-slimming.compare", "taom_probe_full:d0:1", Arg.Any<string>());
        _outcomes.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
    }

    [TestMethod]
    public void Compare_TheFilterDidNotRun_Fails()
    {
        _stances.Problem.Returns("gone");
        _probe.Arm(Plan("0 compare"));
        WriteNext(2000, 176795);
        WriteNext(1000, 100);

        _outcomes.Received(1).Fail("taom.save-slimming.compare", Arg.Any<string>(), Arg.Is<string>(d => d.Contains("filter_ran=False")));
    }

    [TestMethod]
    public void Keep_LeavesTheFiles_AndDeleteRemovesEveryProbeFile()
    {
        _probe.Arm(Plan("0 compare keep"));
        WriteNext(2000, 176795);
        WriteNext(1500, 132795);
        Assert.AreEqual(4, _files.Count);

        Assert.AreEqual("taom_probe_slim", _saves.LatestSave, "a kept file is the one to load next");
        Assert.AreEqual("save001", _saves.ActiveSaveSlot, "the active save slot returns even when keeping files");
        Assert.AreEqual("Deleted 3 of 3 probe file(s).", _probe.DeleteFiles());
        CollectionAssert.AreEqual(new[] { "save001" }, _files);
        Assert.AreEqual("save001", _saves.LatestSave);
    }

    [TestMethod]
    public void DeleteFiles_InAnotherSession_PointsContinueAtTheNewestSaveOfThePlayer()
    {
        _files = new List<string> { "taom_probe_slim", "save009", "save001" };
        MarkFile("taom_probe_slim");
        _saves.LatestSave = "taom_probe_slim";

        _probe.DeleteFiles();

        Assert.AreEqual("save009", _saves.LatestSave);
    }

    [TestMethod]
    public void OnSaveOver_AnotherSave_DoesNotEndTheProbe()
    {
        _probe.Arm(Plan("0"));

        _probe.OnSaveOver(true, "saveauto1");
        WriteNext(10, 1);

        Assert.IsFalse(_files.Contains("taom_probe"));
    }

    [TestMethod]
    public void OnSaveOver_ASaveFailed_EndsTheProbeAndDeletesWhatWasWritten()
    {
        _probe.Arm(Plan("0 compare"));
        WriteNext(2000, 176795);
        WriteNext(10, 1, succeeded: false);

        CollectionAssert.AreEqual(new[] { "save001", "taom_probe_old" }, _files);
        _outcomes.Received(1).Fail("taom.save-slimming.compare", Arg.Any<string>(), Arg.Any<string>());
        _probe.Arm(Plan("0 full"));
        Assert.AreEqual(1, _queued.Count, "the name is free again");
    }

    [TestMethod]
    public void OnSaveOver_ASaveFailedBeforeTheDay_KeepsTheProbe()
    {
        _saves.CampaignDay.Returns(1.0);
        _probe.Arm(Plan("3"));

        _probe.OnSaveOver(false, "");
        _saves.CampaignDay.Returns(3.0);
        _probe.OnDay();

        Assert.AreEqual(1, _queued.Count);
    }

    [TestMethod]
    public void Arm_CoopIronmanOrTheSameName_IsRefused()
    {
        _saves.CampaignDay.Returns(1.0);
        _probe.Arm(Plan("3"));
        StringAssert.StartsWith(_probe.Arm(Plan("4")), "Refused");

        _saves.IsIronman.Returns(true);
        StringAssert.StartsWith(_probe.Arm(Plan("0 a")), "Refused");

        _saves.IsIronman.Returns(false);
        _coop.IsCoopActive.Returns(true);
        StringAssert.StartsWith(_probe.Arm(Plan("0 a")), "Refused");
        Assert.AreEqual(0, _queued.Count);
    }

    [TestMethod]
    public void TwoProbes_RunOnTheirOwnDays()
    {
        _saves.CampaignDay.Returns(0.0);
        _probe.Arm(Plan("1 warm"));
        _probe.Arm(Plan("2 late compare"));

        _saves.CampaignDay.Returns(1.0);
        _probe.OnDay();
        CollectionAssert.AreEqual(new[] { "taom_probe_warm" }, _queued);
        WriteNext(3000, 1);

        _saves.CampaignDay.Returns(2.0);
        _probe.OnDay();
        CollectionAssert.AreEqual(new[] { "taom_probe_late_full" }, _queued);
        WriteNext(2000, 176795);
        CollectionAssert.AreEqual(new[] { "taom_probe_late_slim" }, _queued);
    }

    [TestMethod]
    public void ResetForNewSession_DropsWaitingProbesAndTheirRequests()
    {
        _probe.Arm(Plan("0 slim"));

        _probe.ResetForNewSession();

        Assert.IsNull(_slimming.Begin("taom_probe"));
        Assert.IsFalse(_slimming.IsProbeSave("taom_probe"));
        _saves.CampaignDay.Returns(9.0);
        _queued.Clear();
        _probe.OnDay();
        Assert.AreEqual(0, _queued.Count);
    }

    [TestMethod]
    public void Compare_FirstSaveFailsWithRealName_LeavesNothingQueuedRequestedOrUndeleted()
    {
        _probe.Arm(Plan("0 compare"));
        CollectionAssert.AreEqual(new[] { "taom_probe_full" }, _queued);

        WriteNext(10, 1, succeeded: false, writePartialOnFail: true);

        Assert.AreEqual(0, _queued.Count);
        Assert.IsNull(_slimming.Begin("taom_probe_full"));
        Assert.IsNull(_slimming.Begin("taom_probe_slim"));
        Assert.IsFalse(_slimming.IsProbeSave("taom_probe_full"));
        Assert.IsFalse(_slimming.IsProbeSave("taom_probe_slim"));
        CollectionAssert.AreEqual(new[] { "save001", "taom_probe_old" }, _files);
        Assert.AreEqual("save001", _saves.ActiveSaveSlot);
        _outcomes.Received(1).Fail("taom.save-slimming.compare", "taom_probe_full:d0:1", Arg.Any<string>());
    }

    [TestMethod]
    public void UnmarkedProbePrefixedFile_IsRefusedOnArm_NotOverwrittenOnDay_AndSkippedByDelete()
    {
        _files.Add("taom_probe_mine");
        StringAssert.StartsWith(_probe.Arm(Plan("0 mine")), "Refused");
        Assert.AreEqual(0, _queued.Count);

        _saves.CampaignDay.Returns(1.0);
        _probe.Arm(Plan("3 later"));
        _files.Add("taom_probe_later");
        _saves.CampaignDay.Returns(3.0);
        _probe.OnDay();
        Assert.AreEqual(0, _queued.Count);

        _saves.LatestSave = "taom_probe_mine";
        var reply = _probe.DeleteFiles();

        Assert.AreEqual("Deleted 1 of 1 probe file(s). Skipped 2 unmarked file(s): taom_probe_mine, taom_probe_later.", reply);
        CollectionAssert.AreEqual(new[] { "save001", "taom_probe_mine", "taom_probe_later" }, _files);
        Assert.AreEqual("taom_probe_mine", _saves.LatestSave, "an unmarked player save stays the Continue target");
    }

    [TestMethod]
    public void DeleteFiles_LockedFileRemainsWithDifferentCase_WarnsAndCountsOnlyDeleted()
    {
        _files = new List<string> { "save001", "TAOM_PROBE_LOCKED", "taom_probe_gone" };
        MarkFile("TAOM_PROBE_LOCKED");
        MarkFile("taom_probe_gone");
        _saves.Delete(Arg.Any<string>()).Returns(c =>
        {
            var name = c.Arg<string>();
            if (!string.Equals(name, "taom_probe_locked", StringComparison.OrdinalIgnoreCase))
                RemoveFile(name);
            return true;
        });

        var reply = _probe.DeleteFiles();

        Assert.AreEqual("Deleted 1 of 2 probe file(s).", reply);
        CollectionAssert.AreEqual(new[] { "save001", "TAOM_PROBE_LOCKED" }, _files);
        _logger.Received(1).LogWarning(Arg.Is<string>(m => m.Contains("TAOM_PROBE_LOCKED") && m.Contains("not deleted")));
    }

    [TestMethod]
    public void Compare_IncludesWarStateForSaveTimeInSlimMs()
    {
        _stances.ReadWarState().Returns(_ =>
        {
            _clock += 300;
            return new WarStateSum();
        });
        _probe.Arm(Plan("0 compare"));
        WriteNext(ms: 2000, objects: 176795);
        WriteNext(ms: 1500, objects: 132795);

        _outcomes.Received(1).Fail("taom.save-slimming.compare", "taom_probe_full:d0:1",
            Arg.Is<string>(d => d.Contains("slim_ms=1800")));
        _outcomes.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
    }

    [TestMethod]
    public void OnSaveOver_PlayerSaveEndsWhileProbeWaits_IsRememberedForContinue()
    {
        _saves.CampaignDay.Returns(1.0);
        _probe.Arm(Plan("3"));
        _files.Add("save002");
        _probe.OnSaveOver(true, "save002");

        _saves.CampaignDay.Returns(3.0);
        _probe.OnDay();
        WriteNext(10, 1);

        Assert.AreEqual("save002", _saves.LatestSave);
    }

    [TestMethod]
    public void ArmAndOnDay_RefuseWhenMapStateIsNotActiveOrMapConversationRuns()
    {
        _saves.IsMapStateActive.Returns(false);
        StringAssert.StartsWith(_probe.Arm(Plan("0")), "Refused");

        _saves.IsMapStateActive.Returns(true);
        _saves.IsMapConversationActive.Returns(true);
        StringAssert.StartsWith(_probe.Arm(Plan("0")), "Refused");
        Assert.AreEqual(0, _queued.Count);

        _saves.IsMapConversationActive.Returns(false);
        _saves.CampaignDay.Returns(1.0);
        _probe.Arm(Plan("3"));
        _saves.CampaignDay.Returns(3.0);
        _saves.IsMapConversationActive.Returns(true);
        _probe.OnDay();
        Assert.AreEqual(0, _queued.Count);

        _saves.IsMapConversationActive.Returns(false);
        _probe.OnDay();
        CollectionAssert.AreEqual(new[] { "taom_probe" }, _queued);
    }

    [TestMethod]
    public void Compare_SecondComparisonInOneProcess_WritesItsCheckLine()
    {
        var outcomeLogger = Substitute.For<IModLogger>();
        var realOutcomes = new OutcomeLog(outcomeLogger);
        _probe = new SaveProbeService(_saves, _slimming, _diagnostics, realOutcomes, _logger);

        _saves.CampaignDay.Returns(3.0);
        _probe.Arm(Plan("0 compare"));
        WriteNext(2000, 176795);
        WriteNext(1500, 132795);

        _saves.CampaignDay.Returns(5.0);
        _probe.Arm(Plan("0 compare"));
        WriteNext(2000, 176795);
        WriteNext(1500, 132795);

        outcomeLogger.Received(2).LogInfo(Arg.Is<string>(m => m.StartsWith("[Check] id=taom.save-slimming.compare result=pass")));
    }

    [TestMethod]
    public void SaveAs_ThrowsOnFirstSave_LeavesNoArmedProbeNoRequestAndRestoresActiveSlot()
    {
        var failName = "taom_probe";
        _saves.When(s => s.SaveAs(Arg.Is<string>(n => n == failName))).Do(_ => throw new InvalidOperationException("save queue failed"));

        Assert.ThrowsException<InvalidOperationException>(() => _probe.Arm(Plan("0 slim")));

        Assert.IsNull(_slimming.Begin("taom_probe"), "no filter request left behind");
        Assert.IsFalse(_slimming.IsProbeSave("taom_probe"), "no probe mark left behind");
        Assert.AreEqual("save001", _saves.ActiveSaveSlot);

        failName = string.Empty;
        _queued.Clear();
        StringAssert.StartsWith(_probe.Arm(Plan("0 slim")), "Saves on campaign day 0");
        CollectionAssert.AreEqual(new[] { "taom_probe" }, _queued);
    }

    [TestMethod]
    public void SaveAs_ThrowsOnSecondCompareSave_CleansUpProbeRequestsAndFirstFile()
    {
        _saves.When(s => s.SaveAs("taom_probe_slim")).Do(_ => throw new InvalidOperationException("save queue failed"));

        _probe.Arm(Plan("0 compare"));
        Assert.ThrowsException<InvalidOperationException>(() => WriteNext(2000, 176795));

        Assert.IsNull(_slimming.Begin("taom_probe_full"));
        Assert.IsNull(_slimming.Begin("taom_probe_slim"));
        Assert.IsFalse(_slimming.IsProbeSave("taom_probe_full"));
        Assert.IsFalse(_slimming.IsProbeSave("taom_probe_slim"));
        CollectionAssert.AreEqual(new[] { "save001", "taom_probe_old" }, _files);
        Assert.AreEqual("save001", _saves.LatestSave);
        Assert.AreEqual("save001", _saves.ActiveSaveSlot);
        _outcomes.Received(1).Fail("taom.save-slimming.compare", "taom_probe_full:d0:1", Arg.Any<string>());
    }
}
