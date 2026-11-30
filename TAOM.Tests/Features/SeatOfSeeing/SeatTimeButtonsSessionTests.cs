using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Client.Features.SeatOfSeeing.TimeButtons;
using TAOM.Core.Logging;
using TAOM.Features.SeatOfSeeing;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>The time buttons session: when the buttons show and hide, what greys, what a click puts in the mailbox, and that a fault only takes them down.</summary>
[TestClass]
public class SeatTimeButtonsSessionTests
{
    private FakeSeatTimeButtonsAdapter _adapter = null!;
    private FakeSeatSettings _settings = null!;
    private IModLogger _logger = null!;
    private RecordingOutcomeLog _log = null!;
    private SeatTimeButtonsSession _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        SeatPresence.Set(true);
        _adapter = new FakeSeatTimeButtonsAdapter();
        _settings = new FakeSeatSettings { TimeButtons = true };
        _logger = Substitute.For<IModLogger>();
        _log = new RecordingOutcomeLog();
        _sut = new SeatTimeButtonsSession(_adapter, _settings, _logger, _log);
    }

    [TestCleanup]
    public void Cleanup() => SeatPresence.Set(false);

    [TestMethod]
    public void Tick_NotSeated_ShowsNothing()
    {
        _adapter.Facts = _adapter.Facts with { Seated = false };

        _sut.Tick();

        Assert.AreEqual(0, _adapter.Shows.Count);
        Assert.IsFalse(_sut.ViewModel.IsShown);
    }

    [TestMethod]
    public void Tick_Seated_ShowsClickableWithTheLevelAndTheHints()
    {
        _sut.Tick();

        CollectionAssert.AreEqual(new[] { (true, true) }, _adapter.Shows);
        Assert.IsTrue(_sut.ViewModel.IsShown);
        Assert.AreEqual("1x", _sut.ViewModel.LevelText);
        Assert.AreEqual(1, _adapter.HintReads);
    }

    [TestMethod]
    public void Tick_TheSettingOff_ShowsNothing()
    {
        _settings.TimeButtons = false;

        _sut.Tick();

        Assert.AreEqual(0, _adapter.Shows.Count);
    }

    [TestMethod]
    public void Tick_TheSettingTurnedOffWhileShown_HidesAtOnce()
    {
        _sut.Tick();

        _settings.TimeButtons = false;
        _sut.Tick();

        Assert.IsFalse(_sut.ViewModel.IsShown);
        Assert.AreEqual((false, false), _adapter.Shows.Last());
    }

    [TestMethod]
    public void Tick_CursorGoesAway_KeepsTheButtonsButTakesTheMouseMask()
    {
        _sut.Tick();

        _adapter.Facts = _adapter.Facts with { CursorShown = false };
        _sut.Tick();

        Assert.IsTrue(_sut.ViewModel.IsShown);
        Assert.AreEqual((true, false), _adapter.Shows.Last());
    }

    [TestMethod]
    public void Tick_TheInterfaceHidden_HidesTheButtons()
    {
        _sut.Tick();

        _adapter.Facts = _adapter.Facts with { UiHidden = true };
        _sut.Tick();

        Assert.IsFalse(_sut.ViewModel.IsShown);
    }

    [TestMethod]
    public void Tick_LevelChanges_UpdatesTheLabelAndTheGrey()
    {
        _sut.Tick();

        _adapter.Facts = _adapter.Facts with { Index = 0 };
        _sut.Tick();
        Assert.AreEqual("0.25x", _sut.ViewModel.LevelText);
        Assert.IsFalse(_sut.ViewModel.SlowerEnabled);
        Assert.IsTrue(_sut.ViewModel.FasterEnabled);

        _adapter.Facts = _adapter.Facts with { Index = SeatTimeLadder.Fastest };
        _sut.Tick();
        Assert.AreEqual("10x", _sut.ViewModel.LevelText);
        Assert.IsTrue(_sut.ViewModel.SlowerEnabled);
        Assert.IsFalse(_sut.ViewModel.FasterEnabled);
    }

    [TestMethod]
    public void Tick_ClockOwnedElsewhere_MovesTheStripBelowTheHud_AndHidesTheLabel()
    {
        _sut.Tick();
        Assert.AreEqual(SeatTimeButtonRules.StripTop(false), _sut.ViewModel.StripTop);
        Assert.IsTrue(_sut.ViewModel.LevelShown);

        _adapter.Facts = _adapter.Facts with { ClockOwned = true };
        _sut.Tick();

        Assert.AreEqual(SeatTimeButtonRules.StripTop(true), _sut.ViewModel.StripTop);
        Assert.IsFalse(_sut.ViewModel.LevelShown);
        Assert.IsTrue(_sut.ViewModel.IsShown);
    }

    [TestMethod]
    public void Tick_Paused_SaysPausedAndShowsTheResumeGlyph_AndKeepsTheStepsEnabled()
    {
        _sut.Tick();

        _adapter.Facts = _adapter.Facts with { Paused = true };
        _sut.Tick();

        Assert.AreEqual("Paused", _sut.ViewModel.LevelText);
        Assert.AreEqual(SeatTimeButtonsVM.PauseGlyphPaused, _sut.ViewModel.PauseGlyph);
        Assert.IsTrue(_sut.ViewModel.SlowerEnabled);
        Assert.IsTrue(_sut.ViewModel.FasterEnabled);
    }

    [TestMethod]
    public void Tick_NothingChanged_BuildsTheLabelOnce()
    {
        _sut.Tick();
        _sut.Tick();
        _sut.Tick();

        Assert.AreEqual(1, _adapter.Labels.Count);
    }

    [TestMethod]
    public void Click_Faster_PutsQuickenInTheMailbox()
    {
        _sut.Tick();

        _sut.ViewModel.ExecuteFaster();

        Assert.IsTrue(SeatPresence.TakeTime(out var key));
        Assert.AreEqual(SeatTimeKey.Quicken, key);
    }

    [TestMethod]
    public void Click_SlowerAndPause_PutTheirKeysInTheMailbox()
    {
        _sut.Tick();

        _sut.ViewModel.ExecuteSlower();
        Assert.IsTrue(SeatPresence.TakeTime(out var slow));
        _sut.ViewModel.ExecutePause();
        Assert.IsTrue(SeatPresence.TakeTime(out var stay));

        Assert.AreEqual(SeatTimeKey.Slow, slow);
        Assert.AreEqual(SeatTimeKey.Stay, stay);
    }

    [TestMethod]
    public void Click_FasterAtTheCeiling_PassesNothingOn()
    {
        _adapter.Facts = _adapter.Facts with { Index = SeatTimeLadder.Fastest };
        _sut.Tick();

        _sut.ViewModel.ExecuteFaster();

        Assert.IsFalse(SeatPresence.TakeTime(out _));
    }

    [TestMethod]
    public void Click_SlowerAtTheLowestLevel_PassesNothingOn()
    {
        _adapter.Facts = _adapter.Facts with { Index = 0 };
        _sut.Tick();

        _sut.ViewModel.ExecuteSlower();

        Assert.IsFalse(SeatPresence.TakeTime(out _));
    }

    [TestMethod]
    public void Click_WhileHidden_PassesNothingOn()
    {
        _adapter.Facts = _adapter.Facts with { UiHidden = true };
        _sut.Tick();

        _sut.ViewModel.ExecutePause();

        Assert.IsFalse(SeatPresence.TakeTime(out _));
    }

    [TestMethod]
    public void Tick_AReadThrows_TakesTheButtonsDown_AndLogsOnce()
    {
        _sut.Tick();
        _adapter.ReadThrows = new InvalidOperationException("boom");

        _sut.Tick();
        _sut.Tick();

        Assert.IsTrue(_sut.Faulted);
        Assert.IsFalse(_sut.ViewModel.IsShown);
        Assert.AreEqual((false, false), _adapter.Shows.Last());
        _logger.Received(1).LogError(Arg.Any<string>());
    }

    [TestMethod]
    public void Click_AfterAFault_PassesNothingOn()
    {
        _sut.Tick();
        _adapter.ReadThrows = new InvalidOperationException("boom");
        _sut.Tick();

        _sut.ViewModel.ExecutePause();

        Assert.IsFalse(SeatPresence.TakeTime(out _));
    }

    [TestMethod]
    public void Finish_Twice_IsSafe_AndDropsTheAdapterOnce()
    {
        _sut.Tick();

        _sut.Finish();
        _sut.Finish();

        Assert.AreEqual(1, _adapter.Drops);
        Assert.IsFalse(_sut.ViewModel.IsShown);
    }

    [TestMethod]
    public void Tick_AfterFinish_DoesNothing()
    {
        _sut.Finish();
        var shows = _adapter.Shows.Count;

        _sut.Tick();

        Assert.AreEqual(shows, _adapter.Shows.Count);
    }

    [TestMethod]
    public void Hide_ClearsThePointerHover()
    {
        _sut.Tick();
        SeatPresence.SetPointerOverTimeButtons(true);

        _adapter.Facts = _adapter.Facts with { Seated = false };
        _sut.Tick();

        Assert.IsFalse(SeatPresence.PointerOverTimeButtons);
    }

    [TestMethod]
    public void Tick_TheButtonsRise_WritesTheShownLineOnce()
    {
        _sut.Tick();
        _sut.Tick();

        var lines = _log.Lines.Where(l => l.Id == SeatChecks.TimeButtonsId).ToList();
        Assert.AreEqual(1, lines.Count);
        Assert.AreEqual("event=shown", lines[0].Detail);
    }

    [TestMethod]
    public void Click_AnAcceptedClick_WritesItsLine_AndAGreyedOneWritesNone()
    {
        _adapter.Facts = _adapter.Facts with { Index = 0 };
        _sut.Tick();

        _sut.ViewModel.ExecuteSlower();
        _sut.ViewModel.ExecuteFaster();

        var clicks = _log.Lines.Where(l => l.Id == SeatChecks.TimeButtonsId && l.Detail.StartsWith("event=click")).Select(l => l.Detail).ToList();
        CollectionAssert.AreEqual(new[] { "event=click key=Quicken" }, clicks);
    }

    [TestMethod]
    public void Tick_ShowThrowsOrFails_WritesNoShownLine()
    {
        _adapter.ShowThrows = new InvalidOperationException("show broke");
        _sut.Tick();
        Assert.AreEqual(0, _log.Lines.Count(l => l.Id == SeatChecks.TimeButtonsId));

        var failedAdapter = new FakeSeatTimeButtonsAdapter { ShowSucceeds = false };
        var failedLog = new RecordingOutcomeLog();
        var failedSession = new SeatTimeButtonsSession(failedAdapter, _settings, _logger, failedLog);
        failedSession.Tick();
        Assert.AreEqual(0, failedLog.Lines.Count(l => l.Id == SeatChecks.TimeButtonsId));
        Assert.IsFalse(failedSession.ViewModel.IsShown);
    }
}
