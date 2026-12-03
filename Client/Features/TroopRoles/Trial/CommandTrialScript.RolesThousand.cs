using System;
using System.Collections.Generic;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.TroopRoles;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>
/// The two thousand-soldier steps of the command trial (#1649): five hundred Gundabad troops are ordered to charge five hundred Rohirrim and watched for about two real minutes, or
/// until a side has lost 70 percent. The screen tick counts the length of every frame of the watch from the host's own clock (a stopwatch), not from the engine's frame time, which
/// the game runs show to stop at one fifteenth of a second. The counts and the live soldiers are read once a second. The one picture is taken two seconds before the charge, and the
/// first counted frame starts at the screen tick after the charge order, so neither the picture nor the order is a measured frame. <see cref="ThousandTrialRules"/> judges the step:
/// it passes when it measured the state its name says.
/// </summary>
internal sealed partial class CommandTrialScript
{
    private double _watchFrameFrom = double.NaN;

    private void CountWatchFrame()
    {
        if (_watchFrames == null)
            return;

        var now = _host.RealSeconds;
        if (!double.IsNaN(_watchFrameFrom))
        {
            var frame = (float)(now - _watchFrameFrom);
            _watchFrames.Add(frame);
            _windowFrames?.Add(frame);
        }

        _watchFrameFrom = now;
    }

    private IEnumerable<Verdict> RolesThousand(bool off, int field = ThousandTrialRules.MinFieldSoldiers)
    {
        var startedAt = _now;
        while (!_host.InBattle)
        {
            if (_now - startedAt > ThousandTrialRules.BattleWaitSeconds)
                yield return Verdict.Failed("reason=no-battle");
            yield return Verdict.Waiting("battle");
        }

        var battleAt = _now;
        while (_now - battleAt < ThousandTrialRules.DeploySeconds)
            yield return Verdict.Waiting("deployed");

        _host.Screenshot(ThousandTrialRules.Picture);
        var pictureAt = _now;
        while (_now - pictureAt < ThousandTrialRules.PictureLeadSeconds)
            yield return Verdict.Waiting("picture");

        yield return Verdict.InMissionTick;
        var alliesStart = _host.CountRoleSoldiers(false);
        var enemiesStart = _host.CountRoleSoldiers(true);
        if (alliesStart <= 0 || enemiesStart <= 0)
            yield return Verdict.Failed("reason=no-armies allies=" + Whole(alliesStart) + " enemies=" + Whole(enemiesStart));

        _host.ChargeAll();
        var chargedAt = _now;
        var readAt = _now;
        var reading = _host.ReadRoles();
        var alliesLeft = alliesStart;
        var enemiesLeft = enemiesStart;
        var byLoss = false;
        var peak = alliesStart + enemiesStart;
        long soldierSum = peak;
        var reads = 1;
        var frames = new FrameTally();
        _watchFrameFrom = double.NaN;
        _watchFrames = frames;
        while (true)
        {
            yield return Verdict.InMissionTick;
            if (_now - readAt >= ThousandTrialRules.ReadEverySeconds)
            {
                readAt = _now;
                reading = _host.ReadRoles();
                alliesLeft = _host.CountRoleSoldiers(false);
                enemiesLeft = _host.CountRoleSoldiers(true);
                peak = Math.Max(peak, alliesLeft + enemiesLeft);
                soldierSum += alliesLeft + enemiesLeft;
                reads++;
                var alliesLoss = RolesTrialRules.Loss(alliesStart, alliesLeft);
                var enemiesLoss = RolesTrialRules.Loss(enemiesStart, enemiesLeft);
                byLoss = alliesLoss >= ThousandTrialRules.LossLimit || enemiesLoss >= ThousandTrialRules.LossLimit;
                if (ThousandTrialRules.WatchIsOver(_now - chargedAt, alliesLoss, enemiesLoss))
                    break;
            }

            yield return Verdict.Waiting("fight");
        }

        _watchFrames = null;
        var watch = new ThousandWatch(frames, peak, (float)soldierSum / reads);
        var fight = new RolesFight(_now - chargedAt, byLoss, alliesStart, alliesLeft, enemiesStart, enemiesLeft, 1);
        var facts = ThousandTrialRules.Facts(reading, off, watch, fight, field);
        yield return ThousandTrialRules.Passes(reading, off, watch, field) ? Verdict.Passed(facts) : Verdict.Failed(facts);
    }
}
