using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.SeatOfSeeing.Trial;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.TroopRoles;
using TAOM.Tests.Features.SeatOfSeeing;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.Warg;

/// <summary>
/// The warg battle of the command trial (#1717) against the stand-in: the watch of the large battle with the wargs and their bites counted in every window. It passes when the watch had frames,
/// the field, the wargs and a contact. The game is the only proof of the numbers.
/// </summary>
[TestClass]
public class CommandTrialWargFullStepsTests
{
    private const string Step = "warg_full";

    private CommandTrialWorld _world = null!;
    private ListLogger _log = null!;
    private List<string> _finished = null!;

    [TestInitialize]
    public void Setup()
    {
        _world = new CommandTrialWorld { RolesArmy = 880, EnemyArmy = 880, AlliesLostPerSecond = 0.002f, EnemiesLostPerSecond = 0.003f };
        _log = new ListLogger();
        _finished = new List<string>();
    }

    private void Run()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose(Step, out var chosen, out var error), error);
        var script = new CommandTrialScript(_world, chosen, _log, _finished.Add);
        _world.Run(script, 900f, new[] { 1f / 40f });
        Assert.IsTrue(script.IsDone, "the run ended");
    }

    private string Line() => _log.Lines.Single(l => l.StartsWith("[SeatTrial] step=" + Step + " ", StringComparison.Ordinal));

    private List<string> Windows() => _log.Lines.Where(l => l.StartsWith("[SeatTrial] warg_window ", StringComparison.Ordinal)).ToList();

    private static float Number(string line, string key)
    {
        var match = Regex.Match(line, @"\b" + key + @"=(\S+)");
        Assert.IsTrue(match.Success, key + " is not in: " + line);
        return float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    [TestMethod]
    public void OnAWorkingBuild_TheStepPasses_AndHasAHandler()
    {
        Run();

        StringAssert.Contains(Line(), "result=PASS frames=", Line());
        CollectionAssert.AreEqual(new[] { "final" }, _finished);
        CollectionAssert.Contains(CommandTrialScript.HandlerNames.ToList(), RolesTrialRows.WargFull);
    }

    [TestMethod]
    public void TheLine_CountsTheWargsAndTakesTheBitesOfTheWatchAsDifferences()
    {
        _world.WargBitesBeforeTheCharge = 1_000_000;

        Run();

        var line = Line();
        var watched = Number(line, "watched");
        Assert.AreEqual(180f, Number(line, "wargs_start"), line);
        Assert.IsTrue(Number(line, "wargs_end") < 180f && Number(line, "wargs_peak") == 180f, line);
        Assert.AreEqual(watched * _world.WargBitesPerSecond, Number(line, "bites_started"), 4f * _world.WargBitesPerSecond, "the counts the process had before the charge are not the watch's: " + line);
        Assert.AreEqual(Number(line, "bites_started") * _world.WargBitesLandedShare, Number(line, "bites_landed"), 3f, line);
        Assert.AreEqual(1f, Number(line, "contact_at"), 1.5f, line);
    }

    [TestMethod]
    public void TheStep_WritesOneWindowLineEveryFiveSeconds_WithTheBitesOfThatWindow()
    {
        Run();

        var windows = Windows();
        var watched = Number(Line(), "watched");
        Assert.IsTrue(Math.Abs(windows.Count - (int)(watched / WargFullTrialRules.WindowSeconds)) <= 1, $"{windows.Count} windows in {watched} s");
        Assert.AreEqual(windows.Count, (int)Number(Line(), "windows"));
        for (var i = 0; i < windows.Count; i++)
        {
            Assert.AreEqual(i + 1, Number(windows[i], "n"), windows[i]);
            Assert.AreEqual(WargFullTrialRules.WindowSeconds * (i + 1), Number(windows[i], "at"), 1.1f, windows[i]);
            Assert.AreEqual(WargFullTrialRules.WindowSeconds * 40f, Number(windows[i], "frames"), 6f, "a window holds the frames of its own five seconds: " + windows[i]);
            Assert.AreEqual(25f, Number(windows[i], "frame_mean_ms"), 0.2f, windows[i]);
            Assert.AreEqual(WargFullTrialRules.WindowSeconds * _world.WargBitesPerSecond, Number(windows[i], "bites_started"), 4f * _world.WargBitesPerSecond, windows[i]);
        }

        var rest = Number(Line(), "bites_started") - windows.Sum(w => Number(w, "bites_started"));
        Assert.IsTrue(rest >= 0f && rest <= (WargFullTrialRules.WindowSeconds + 1f) * _world.WargBitesPerSecond, "the windows add up to the watch, less the seconds after the last window: " + rest);
    }

    [TestMethod]
    public void TheWindowLines_AreNoVerdicts_SoTheLogHoldsOneStepLine()
    {
        Run();

        Assert.AreEqual(1, _log.Lines.Count(l => Regex.IsMatch(l, @"\[SeatTrial\] step=(\w+) result=(PASS|FAIL)\b")));
        Assert.IsTrue(_log.Lines.All(l => !l.Contains("warg_window") || !l.Contains("result=")));
    }

    [TestMethod]
    public void WithNoWargsOnTheField_TheStepFailsWithTheReason()
    {
        _world.WargsOnField = 20;

        Run();

        StringAssert.Contains(Line(), "result=FAIL why=wargs ");
    }

    [TestMethod]
    public void WithNoBite_TheStepFailsWithTheReason_AndTheContactIsNotANumber()
    {
        _world.NoWargBites = true;

        Run();

        StringAssert.Contains(Line(), "result=FAIL why=contact ", Line());
        StringAssert.Contains(Line(), "contact_at=nan ");
    }

    [TestMethod]
    public void WithAFieldThatWasNeverFull_TheStepFailsWithTheReason()
    {
        _world.RolesArmy = 700;
        _world.EnemyArmy = 700;

        Run();

        StringAssert.Contains(Line(), "result=FAIL why=field ");
    }

    [TestMethod]
    public void WhenNoSideHasSoldiers_TheStepFailsWithTheReason_AndOrdersNoCharge()
    {
        _world.RolesArmy = 0;
        _world.EnemyArmy = 0;

        Run();

        StringAssert.Contains(Line(), "result=FAIL reason=no-armies");
        Assert.AreEqual(0, _world.ChargeOrders);
    }

    [TestMethod]
    public void TheStep_TakesItsOnePicture_AndReadsOnlyInTheMissionTick()
    {
        Run();

        CollectionAssert.AreEqual(new[] { WargFullTrialRules.Picture }, _world.Screenshots.ToArray());
        Assert.AreEqual(1, _world.ChargeOrders);
        Assert.AreEqual(0, _world.WargFullReadsOutsideTheMissionTick);
        Assert.AreEqual(0, _world.RolesReadsOutsideTheMissionTick);
        Assert.AreEqual(0, _world.WritesOutsideTheMissionTick.Count, string.Join(", ", _world.WritesOutsideTheMissionTick));
    }

    [TestMethod]
    public void TheWatch_EndsAtItsLimit_OrWhenASideHasLostItsShare()
    {
        _world.AlliesLostPerSecond = 0f;
        _world.EnemiesLostPerSecond = 0f;
        Run();
        StringAssert.Contains(Line(), "ended=budget");
        Assert.IsTrue(Number(Line(), "watched") >= ThousandTrialRules.WatchLimitSeconds, Line());

        Setup();
        _world.EnemiesLostPerSecond = 0.02f;
        Run();
        StringAssert.Contains(Line(), "ended=loss");
    }

    [TestMethod]
    public void Begin_AfterWargFullTimesOutMidWatch_ClearsWindowFramesBesideWatchFrames()
    {
        var watchField = typeof(CommandTrialScript).GetField("_watchFrames", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var windowField = typeof(CommandTrialScript).GetField("_windowFrames", BindingFlags.Instance | BindingFlags.NonPublic)!;
        bool sawSecondStep = false;
        object? watchAtSecondBegin = new object();
        object? windowAtSecondBegin = new object();
        var rows = new[]
        {
            new SeatTrialStep(RolesTrialRows.WargFull, Array.Empty<string>(), 16f),
            new SeatTrialStep("enter", Array.Empty<string>(), 5f),
        };
        CommandTrialScript? script = null;
        script = new CommandTrialScript(_world, rows, _log, _finished.Add, name =>
        {
            if (name != "enter")
                return;
            sawSecondStep = true;
            watchAtSecondBegin = watchField.GetValue(script);
            windowAtSecondBegin = windowField.GetValue(script);
        });

        _world.Run(script, 15f, new[] { 1f / 40f });
        Assert.IsNotNull(windowField.GetValue(script), "warg_full must be inside its watch with _windowFrames populated before timing out");

        _world.Run(script, 5f, new[] { 1f / 40f });
        Assert.IsTrue(sawSecondStep, "the next step began after warg_full timed out");
        Assert.IsNull(watchAtSecondBegin);
        Assert.IsNull(windowAtSecondBegin, "CommandTrialScript.Begin must clear _windowFrames beside _watchFrames");
    }
}
