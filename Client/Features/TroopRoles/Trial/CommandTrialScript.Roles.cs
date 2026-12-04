using System;
using System.Collections.Generic;
using TAOM.Features.TroopRoles;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>The roles steps of the command trial (#1649, #1652): <see cref="RolesTrialRows"/> names them, <see cref="RolesTrialRules"/> judges the battle, <see cref="OutnumberedTrialRules"/> the outnumbered step (<c>CommandTrialScript.RolesOutnumbered.cs</c>), <see cref="SpearsTrialRules"/> the spears step (<c>CommandTrialScript.RolesSpears.cs</c>), <see cref="ThousandTrialRules"/> the two thousand-soldier steps (<c>CommandTrialScript.RolesThousand.cs</c>), <see cref="ScreenTrialRules"/> the screen step (<c>CommandTrialScript.RolesScreen.cs</c>), <see cref="DuelTrialRules"/> the duel step (<c>CommandTrialScript.RolesDuel.cs</c>), <see cref="SlowTrialRules"/> the slow probe (<c>CommandTrialScript.RolesSlow.cs</c>), <see cref="ShowTrialRules"/> the showcase step (<c>CommandTrialScript.RolesShow.cs</c>), <see cref="BraceProbeTrialRules"/> the brace probe (<c>CommandTrialScript.Brace.cs</c>), and <see cref="WargFullTrialRules"/> the warg battle (<c>CommandTrialScript.WargFull.cs</c>).</summary>
internal sealed partial class CommandTrialScript
{
    private static void RolesSteps(Dictionary<string, Func<CommandTrialScript, IEnumerable<Verdict>>> into)
    {
        into[RolesTrialRows.Battle] = s => s.RolesBattle();
        into[RolesTrialRows.Outnumbered] = s => s.RolesOutnumbered();
        into[RolesTrialRows.Spears] = s => s.RolesSpears();
        into[RolesTrialRows.Screen] = s => s.RolesScreen();
        into[RolesTrialRows.Thousand] = s => s.RolesThousand(off: false);
        into[RolesTrialRows.ThousandOff] = s => s.RolesThousand(off: true);
        into[RolesTrialRows.Duel] = s => s.RolesDuel();
        into[RolesTrialRows.Slow] = s => s.RolesSlow();
        into[RolesTrialRows.Full] = s => s.RolesThousand(off: false, ThousandTrialRules.MinFullFieldSoldiers);
        into[RolesTrialRows.WargFull] = s => s.WargFull();
        into[RolesTrialRows.Show] = s => s.RolesShow();
        into[RolesTrialRows.BraceProbe] = s => s.BraceProbe();
        into[RolesTrialRows.BraceProbeSpear] = s => s.BraceProbe();
    }

    private IEnumerable<Verdict> RolesBattle()
    {
        var startedAt = _now;
        while (!_host.InBattle)
        {
            if (_now - startedAt > RolesTrialRules.BattleWaitSeconds)
                yield return Verdict.Failed("reason=no-battle");
            yield return Verdict.Waiting("battle");
        }

        var battleAt = _now;
        while (_now - battleAt < RolesTrialRules.StartPictureSeconds)
            yield return Verdict.Waiting("deployed");

        _host.Screenshot(RolesTrialRules.StartPicture);
        var pictures = 1;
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
        while (true)
        {
            if (pictures == 1 && RolesTrialRules.FightPictureDue(_now - chargedAt, reading.Snapshot.Scaled))
            {
                pictures++;
                _host.Screenshot(RolesTrialRules.FightPicture);
            }

            yield return Verdict.InMissionTick;
            if (_now - readAt >= RolesTrialRules.ReadEverySeconds)
            {
                readAt = _now;
                reading = _host.ReadRoles();
                alliesLeft = _host.CountRoleSoldiers(false);
                enemiesLeft = _host.CountRoleSoldiers(true);
                var alliesLoss = RolesTrialRules.Loss(alliesStart, alliesLeft);
                var enemiesLoss = RolesTrialRules.Loss(enemiesStart, enemiesLeft);
                byLoss = alliesLoss >= RolesTrialRules.LossLimit || enemiesLoss >= RolesTrialRules.LossLimit;
                if (RolesTrialRules.WatchIsOver(_now - chargedAt, alliesLoss, enemiesLoss))
                    break;
            }

            yield return Verdict.Waiting("fight");
        }

        var fight = new RolesFight(_now - chargedAt, byLoss, alliesStart, alliesLeft, enemiesStart, enemiesLeft, pictures);
        var facts = RolesTrialRules.Facts(reading, fight);
        yield return RolesTrialRules.Passes(reading) ? Verdict.Passed(facts) : Verdict.Failed(facts);
    }
}
