using System;
using System.Collections.Generic;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.TroopRoles;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>
/// The warg battle of the command trial (#1717): 180 warg riders and 700 orcs on foot are ordered to charge 880 Rohirrim on foot and watched for about two real minutes, or until a side has lost 70
/// percent, as <c>CommandTrialScript.RolesThousand.cs</c> watches the large battle. The tick profiler runs in its full mode for the run (<c>CommandTrialRun.Arm</c>), so the <c>[TickProfile]</c> lines
/// name each behaviour. Once a second the step reads the live wargs, the live soldiers and the bites, and every <see cref="WargFullTrialRules.WindowSeconds"/> it writes one window line with the
/// frame times of that window. <see cref="WargFullTrialRules"/> judges the step.
/// </summary>
internal sealed partial class CommandTrialScript
{
    private FrameTally? _windowFrames;

    private IEnumerable<Verdict> WargFull()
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

        _host.Screenshot(WargFullTrialRules.Picture);
        var pictureAt = _now;
        while (_now - pictureAt < ThousandTrialRules.PictureLeadSeconds)
            yield return Verdict.Waiting("picture");

        yield return Verdict.InMissionTick;
        var alliesStart = _host.CountRoleSoldiers(false);
        var enemiesStart = _host.CountRoleSoldiers(true);
        if (alliesStart <= 0 || enemiesStart <= 0)
            yield return Verdict.Failed("reason=no-armies allies=" + Whole(alliesStart) + " enemies=" + Whole(enemiesStart));

        var first = _host.ReadWargFull();
        _host.ChargeAll();
        var chargedAt = _now;
        var readAt = _now;
        var windowAt = _now;
        var alliesLeft = alliesStart;
        var enemiesLeft = enemiesStart;
        var byLoss = false;
        var peak = alliesStart + enemiesStart;
        long soldierSum = peak;
        var reads = 1;
        var wargsPeak = first.WargsLive;
        var last = first;
        var windowFrom = first;
        var windows = 0;
        var contactAt = float.NaN;
        var frames = new FrameTally();
        _watchFrameFrom = double.NaN;
        _watchFrames = frames;
        _windowFrames = new FrameTally();
        while (true)
        {
            yield return Verdict.InMissionTick;
            if (_now - readAt >= ThousandTrialRules.ReadEverySeconds)
            {
                readAt = _now;
                last = _host.ReadWargFull();
                alliesLeft = _host.CountRoleSoldiers(false);
                enemiesLeft = _host.CountRoleSoldiers(true);
                peak = Math.Max(peak, alliesLeft + enemiesLeft);
                soldierSum += alliesLeft + enemiesLeft;
                reads++;
                wargsPeak = Math.Max(wargsPeak, last.WargsLive);
                if (float.IsNaN(contactAt) && last.BitesStarted > first.BitesStarted)
                    contactAt = _now - chargedAt;
                if (_now - windowAt >= WargFullTrialRules.WindowSeconds)
                {
                    windows++;
                    _logger.LogInfo(WargFullTrialRules.WindowLine(windows, _now - chargedAt, _windowFrames!, last.WargsLive, alliesLeft + enemiesLeft,
                        last.BitesStarted - windowFrom.BitesStarted, last.BitesLanded - windowFrom.BitesLanded));
                    windowFrom = last;
                    windowAt = _now;
                    _windowFrames = new FrameTally();
                }

                var alliesLoss = RolesTrialRules.Loss(alliesStart, alliesLeft);
                var enemiesLoss = RolesTrialRules.Loss(enemiesStart, enemiesLeft);
                byLoss = alliesLoss >= ThousandTrialRules.LossLimit || enemiesLoss >= ThousandTrialRules.LossLimit;
                if (ThousandTrialRules.WatchIsOver(_now - chargedAt, alliesLoss, enemiesLoss))
                    break;
            }

            yield return Verdict.Waiting("fight");
        }

        _watchFrames = null;
        _windowFrames = null;
        var watch = new WargFullWatch(frames, peak, (float)soldierSum / reads, first.WargsLive, wargsPeak, last.WargsLive,
            last.BitesStarted - first.BitesStarted, last.BitesLanded - first.BitesLanded, contactAt, windows);
        var fight = new RolesFight(_now - chargedAt, byLoss, alliesStart, alliesLeft, enemiesStart, enemiesLeft, 1);
        var facts = WargFullTrialRules.Facts(watch, fight);
        yield return WargFullTrialRules.Passes(watch) ? Verdict.Passed(facts) : Verdict.Failed(facts);
    }
}
