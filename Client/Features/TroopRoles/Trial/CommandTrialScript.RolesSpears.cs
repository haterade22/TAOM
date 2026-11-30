using System.Collections.Generic;
using TAOM.Features.TroopRoles;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>
/// The roles_spears step of the command trial (#1652 slice 10): sixty Gundabad Spearmen are ordered to charge sixty Rohan foot swordsmen and watched for about ninety real seconds, or until
/// a side has lost 70 percent. It reads the same counts as the roles battle once a second and takes one picture in the melee. <see cref="SpearsTrialRules"/> judges it: it passes when it ran.
/// </summary>
internal sealed partial class CommandTrialScript
{
    private IEnumerable<Verdict> RolesSpears()
    {
        var startedAt = _now;
        while (!_host.InBattle)
        {
            if (_now - startedAt > SpearsTrialRules.BattleWaitSeconds)
                yield return Verdict.Failed("reason=no-battle");
            yield return Verdict.Waiting("battle");
        }

        var battleAt = _now;
        while (_now - battleAt < SpearsTrialRules.DeploySeconds)
            yield return Verdict.Waiting("deployed");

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
        var pictures = 0;
        while (true)
        {
            if (pictures == 0 && SpearsTrialRules.PictureDue(_now - chargedAt, reading.Snapshot.Calls))
            {
                pictures++;
                _host.Screenshot(SpearsTrialRules.Picture);
            }

            yield return Verdict.InMissionTick;
            if (_now - readAt >= SpearsTrialRules.ReadEverySeconds)
            {
                readAt = _now;
                reading = _host.ReadRoles();
                alliesLeft = _host.CountRoleSoldiers(false);
                enemiesLeft = _host.CountRoleSoldiers(true);
                var alliesLoss = RolesTrialRules.Loss(alliesStart, alliesLeft);
                var enemiesLoss = RolesTrialRules.Loss(enemiesStart, enemiesLeft);
                byLoss = alliesLoss >= SpearsTrialRules.LossLimit || enemiesLoss >= SpearsTrialRules.LossLimit;
                if (SpearsTrialRules.WatchIsOver(_now - chargedAt, alliesLoss, enemiesLoss))
                    break;
            }

            yield return Verdict.Waiting("fight");
        }

        var fight = new RolesFight(_now - chargedAt, byLoss, alliesStart, alliesLeft, enemiesStart, enemiesLeft, pictures);
        var facts = SpearsTrialRules.Facts(reading, fight);
        yield return SpearsTrialRules.Passes(reading) ? Verdict.Passed(facts) : Verdict.Failed(facts);
    }
}
