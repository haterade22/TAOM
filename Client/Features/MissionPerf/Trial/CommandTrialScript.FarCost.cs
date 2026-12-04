using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Features.MissionPerf;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>The far_cost step of the command trial: seats the camera without enter's 30 fps floor, pauses AI, and times 41 windows (five rounds of A S A L A H30 A H0 plus a closing A).</summary>
internal sealed partial class CommandTrialScript
{
    private static void FarCostSteps(Dictionary<string, Func<CommandTrialScript, IEnumerable<Verdict>>> into)
    {
        into[FarCostTrialRows.FarCost] = s => s.FarCost();
    }

    private IEnumerable<Verdict> FarCost()
    {
        if (!Seated)
        {
            if (_host.Faulted)
                yield return NotSeated();

            var battleSince = float.NaN;
            while (true)
            {
                if (!_host.InBattle || !_host.HeroAlive)
                    battleSince = float.NaN;
                else if (float.IsNaN(battleSince))
                    battleSince = _now;

                if (!float.IsNaN(battleSince) && _now - battleSince >= BattleSettleSeconds)
                    break;
                yield return Verdict.Waiting("battle");
            }

            _host.SetInput(NoInput);
            foreach (var verdict in TakeTheSeatAgain("state=" + _host.State))
                yield return verdict;
            if (!Seated || _host.Faulted)
                yield return NotSeated();
        }

        _host.SetInput(NoInput);
        if (_host.ViewPosition() == null)
            yield return Verdict.Failed("reason=no-camera");
        yield return Verdict.InMissionTick;
        var baseline = _host.FarCostReadOptions();
        if (!baseline.IsValid)
            yield return Verdict.Failed("reason=unreadable-options");

        var paused = _host.FarCostPauseAi();
        var applied = baseline;
        var results = new List<FarCostWindowResult>(FarCostTrialRules.TotalWindows);
        var picturesRequested = new List<string>(FarCostTrialRules.PictureArmCount);
        var schedule = FarCostTrialRules.Schedule;

        for (var i = 0; i < schedule.Count; i++)
        {
            var arm = schedule[i];
            var target = FarCostTrialRules.TargetOptions(arm, baseline);
            var noChange = FarCostTrialRules.IsNoChangeOnThisPc(arm, baseline, target);
            if (_host.ViewPosition() == null)
                yield return Verdict.Failed("reason=no-camera");

            yield return Verdict.InMissionTick;
            if (target != applied)
            {
                _host.FarCostWriteOptions(target);
                applied = target;
            }

            var hidden = 0;
            if (arm == FarCostArm.H30)
                hidden = _host.FarCostSetHidden(FarCostTrialRules.HideDistanceMetres);
            else if (arm == FarCostArm.H0)
                hidden = _host.FarCostSetHidden(FarCostTrialRules.HideAllDistance);
            else
                _host.FarCostRestoreAgents();

            var bands = _host.FarCostReadBands();
            var window = new FarCostWindow(_host.RealSeconds);
            var cpuAtMeasureStart = double.NaN;
            while (true)
            {
                yield return Verdict.Waiting("window");
                var wasMeasuring = window.IsMeasuring;
                var done = window.Advance(_host.RealSeconds, _host.FarCostMainBusyMs(), _host.FarCostRendererBusyMs());
                if (!wasMeasuring && window.IsMeasuring)
                    cpuAtMeasureStart = _host.FarCostProcessorSeconds;
                if (done)
                    break;
            }

            var cpuEnd = _host.FarCostProcessorSeconds;
            var readBack = _host.FarCostReadOptions();
            var result = window.Finish(arm, i + 1, cpuAtMeasureStart, cpuEnd, target, readBack, hidden, bands, noChange);
            results.Add(result);
            _logger.LogInfo(FarCostTrialRules.WindowLine(result));

            if (FarCostTrialRules.IsPictureWindow(i))
            {
                var file = FarCostTrialRules.PictureFile(arm);
                if (_host.FarCostPicture(file))
                    picturesRequested.Add(file);

                var shotAt = _now;
                while (_now - shotAt < FarCostTrialRules.PictureSettleSeconds)
                    yield return Verdict.Waiting("picture");
            }

            if (arm == FarCostArm.H30 || arm == FarCostArm.H0)
            {
                yield return Verdict.InMissionTick;
                _host.FarCostRestoreAgents();
            }
        }

        yield return Verdict.InMissionTick;
        _host.FarCostRestore();
        var afterRestore = _host.FarCostReadOptions();
        var hiddenAfter = _host.FarCostHiddenCount;
        var picturesExist = picturesRequested.Count == FarCostTrialRules.PictureArmCount
            && picturesRequested.All(_host.FarCostPictureExists);
        var failure = FarCostTrialRules.FirstFailure(results, baseline, afterRestore, hiddenAfter, picturesExist);
        var facts = FarCostTrialRules.StepFacts(failure, results, baseline, afterRestore, hiddenAfter, picturesRequested.Count, picturesExist, paused);
        yield return failure == null ? Verdict.Passed(facts) : Verdict.Failed(facts);
    }
}
