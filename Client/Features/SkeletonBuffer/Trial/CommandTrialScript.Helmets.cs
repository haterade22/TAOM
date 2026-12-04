using System;
using System.Collections.Generic;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.SkeletonBuffer;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>
/// The <c>helmets_full_off</c> and <c>helmets_full</c> steps of the command trial (#1728): seats the camera without
/// <c>enter</c>'s 30 fps floor, pictures the deployed 3,000-dwarf field from ~12 m in front of the first row at head
/// height and from 40 m up, pauses <c>helmets_full</c> for 65 real seconds using the Escape menu's engine calls to
/// verify that <c>[MissionStall]</c> stays silent, waits for a resumed mission tick, charges both armies, watches for
/// 90 real seconds with two fight pictures, and reports starting soldiers, battle FPS, pause seconds, and sampler state.
/// </summary>
internal sealed partial class CommandTrialScript
{
    private static void HelmetsSteps(Dictionary<string, Func<CommandTrialScript, IEnumerable<Verdict>>> into)
    {
        into[HelmetsTrialRows.FullOff] = s => s.Helmets(off: true);
        into[HelmetsTrialRows.Full] = s => s.Helmets(off: false);
    }

    private IEnumerable<Verdict> Helmets(bool off)
    {
        var stepName = off ? HelmetsTrialRows.FullOff : HelmetsTrialRows.Full;
        var battleSince = float.NaN;
        while (true)
        {
            if (!_host.InBattle || !_host.HeroAlive)
                battleSince = float.NaN;
            else if (float.IsNaN(battleSince))
                battleSince = _now;

            if (!float.IsNaN(battleSince) && _now - battleSince >= HelmetsTrialRules.DeploySeconds)
                break;
            yield return Verdict.Waiting("deployed");
        }

        if (!Seated)
        {
            if (_host.Faulted)
                yield return NotSeated();
            _host.SetInput(NoInput);
            foreach (var verdict in TakeTheSeatAgain("state=" + _host.State))
                yield return verdict;
            if (!Seated || _host.Faulted)
                yield return NotSeated();
        }

        _host.SetInput(NoInput);
        yield return Verdict.InMissionTick;
        var field = _host.ReadHelmetsField();
        if (!field.HasArmies)
            yield return Verdict.Failed("reason=no-armies allies=" + Whole(field.Allies) + " enemies=" + Whole(field.Enemies));

        var frontPlan = HelmetsTrialRules.FrontPlan(field);
        var frontPose = HelmetsTrialRules.FrontPose(frontPlan, _host.GroundHeight(frontPlan.X, frontPlan.Y), field.FrontZ);
        if (!_host.PlaceCamera(frontPose))
            yield return Verdict.Failed("reason=place-camera place=front");
        var placedAt = _now;
        while (_now - placedAt < HelmetsTrialRules.CameraSettleSeconds)
            yield return Verdict.Waiting("camera-front");

        var pictures = 0;
        _host.Screenshot(HelmetsTrialRules.PictureFile(stepName, "front"));
        pictures++;
        var shotAt = _now;
        while (_now - shotAt < HelmetsTrialRules.PictureSettleSeconds)
            yield return Verdict.Waiting("picture-front");

        var highPlan = HelmetsTrialRules.HighPlan(field);
        var highPose = HelmetsTrialRules.HighPose(highPlan, _host.GroundHeight(highPlan.X, highPlan.Y), field.MidZ);
        if (!_host.PlaceCamera(highPose))
            yield return Verdict.Failed("reason=place-camera place=high");
        placedAt = _now;
        while (_now - placedAt < HelmetsTrialRules.CameraSettleSeconds)
            yield return Verdict.Waiting("camera-high");

        _host.Screenshot(HelmetsTrialRules.PictureFile(stepName, "high"));
        pictures++;
        shotAt = _now;
        while (_now - shotAt < HelmetsTrialRules.PictureSettleSeconds)
            yield return Verdict.Waiting("picture-high");

        var pauseSeconds = 0;
        if (!off)
        {
            _logger.LogInfo("[SeatTrial] helmets_pause begin");
            var pausedAt = _now;
            _host.HelmetsPauseBattle();
            while (_now - pausedAt < HelmetsTrialRules.PauseSeconds)
                yield return Verdict.Waiting("pause");
            _host.HelmetsUnpauseBattle();
            pauseSeconds = HelmetsTrialRules.WholePauseSeconds(_now - pausedAt);
            _logger.LogInfo("[SeatTrial] helmets_pause end seconds=" + Whole(pauseSeconds));
        }

        yield return Verdict.InMissionTick;
        _host.ChargeAll();
        var chargedAt = _now;
        var readAt = _now;
        var alliesLeft = field.Allies;
        var enemiesLeft = field.Enemies;
        var peak = field.Soldiers;
        long soldierSum = peak;
        var reads = 1;
        var shotIndex = 0;
        var frames = new FrameTally();
        _watchFrameFrom = double.NaN;
        _watchFrames = frames;

        while (true)
        {
            yield return Verdict.Waiting("fight");
            var elapsed = _now - chargedAt;
            if (shotIndex < HelmetsTrialRules.FightPictureSeconds.Length && elapsed >= HelmetsTrialRules.FightPictureSeconds[shotIndex])
            {
                _watchFrames = null;
                var tag = HelmetsTrialRules.FightPictureTags[shotIndex];
                shotIndex++;
                _host.Screenshot(HelmetsTrialRules.PictureFile(stepName, tag));
                pictures++;
                shotAt = _now;
                while (_now - shotAt < HelmetsTrialRules.PictureSettleSeconds)
                    yield return Verdict.Waiting("picture");
                _watchFrameFrom = double.NaN;
                _watchFrames = frames;
            }

            if (_now - readAt >= HelmetsTrialRules.ReadEverySeconds || HelmetsTrialRules.WatchIsOver(_now - chargedAt, alliesLeft, enemiesLeft))
            {
                yield return Verdict.InMissionTick;
                readAt = _now;
                alliesLeft = _host.CountRoleSoldiers(false);
                enemiesLeft = _host.CountRoleSoldiers(true);
                peak = Math.Max(peak, alliesLeft + enemiesLeft);
                soldierSum += alliesLeft + enemiesLeft;
                reads++;
                if (HelmetsTrialRules.WatchIsOver(_now - chargedAt, alliesLeft, enemiesLeft))
                    break;
            }
        }

        _watchFrames = null;
        var endedByWipe = alliesLeft <= 0 || enemiesLeft <= 0;
        var watch = new HelmetsWatch(frames, field.Soldiers, peak, (float)soldierSum / reads, alliesLeft, enemiesLeft, _now - chargedAt, endedByWipe, pictures, pauseSeconds);
        var facts = HelmetsTrialRules.Facts(_host.HelmetFitBudgetEnabled, _host.StallSamplerEnabled, watch);
        yield return HelmetsTrialRules.Passes(watch) ? Verdict.Passed(facts) : Verdict.Failed(facts);
    }
}
