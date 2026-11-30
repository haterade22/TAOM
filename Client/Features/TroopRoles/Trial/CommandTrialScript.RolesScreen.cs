using System.Collections.Generic;
using TAOM.Features.TroopRoles;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>
/// The roles_screen step of the command trial (#1649): sixty Rohan riders are ordered to charge forty Gundabad spearmen who stand with thirty Gundabad archers, and the fight is watched for about
/// one hundred real seconds, or until a side has lost 70 percent. It reads the counts once a second, counts the enemy archers by troop id, and takes one picture twenty-five seconds after the charge.
/// <see cref="ScreenTrialRules"/> judges it: it passes when the AI placed a screen or formed a brace.
/// </summary>
internal sealed partial class CommandTrialScript
{
    private const string ScreenArcher = "gundabad_archer";

    private IEnumerable<Verdict> RolesScreen()
    {
        var startedAt = _now;
        while (!_host.InBattle)
        {
            if (_now - startedAt > ScreenTrialRules.BattleWaitSeconds)
                yield return Verdict.Failed("reason=no-battle");
            yield return Verdict.Waiting("battle");
        }

        var battleAt = _now;
        while (_now - battleAt < ScreenTrialRules.DeploySeconds)
            yield return Verdict.Waiting("deployed");

        yield return Verdict.InMissionTick;
        var alliesStart = _host.CountRoleSoldiers(false);
        var enemiesStart = _host.CountRoleSoldiers(true);
        var archersStart = _host.CountEnemyTroop(ScreenArcher);
        if (alliesStart <= 0 || enemiesStart <= 0)
            yield return Verdict.Failed("reason=no-armies allies=" + Whole(alliesStart) + " enemies=" + Whole(enemiesStart));

        _host.ChargeAll();
        var chargedAt = _now;
        var readAt = _now;
        var reading = _host.ReadRoles();
        var alliesLeft = alliesStart;
        var enemiesLeft = enemiesStart;
        var archersLeft = archersStart;
        var byLoss = false;
        var pictures = 0;
        while (true)
        {
            if (pictures == 0 && ScreenTrialRules.PictureDue(_now - chargedAt))
            {
                pictures++;
                _host.Screenshot(ScreenTrialRules.Picture);
            }

            yield return Verdict.InMissionTick;
            if (_now - readAt >= ScreenTrialRules.ReadEverySeconds)
            {
                readAt = _now;
                reading = _host.ReadRoles();
                alliesLeft = _host.CountRoleSoldiers(false);
                enemiesLeft = _host.CountRoleSoldiers(true);
                archersLeft = _host.CountEnemyTroop(ScreenArcher);
                var alliesLoss = RolesTrialRules.Loss(alliesStart, alliesLeft);
                var enemiesLoss = RolesTrialRules.Loss(enemiesStart, enemiesLeft);
                byLoss = alliesLoss >= ScreenTrialRules.LossLimit || enemiesLoss >= ScreenTrialRules.LossLimit;
                if (ScreenTrialRules.WatchIsOver(_now - chargedAt, alliesLoss, enemiesLoss))
                    break;
            }

            yield return Verdict.Waiting("fight");
        }

        var fight = new RolesFight(_now - chargedAt, byLoss, alliesStart, alliesLeft, enemiesStart, enemiesLeft, pictures);
        var facts = ScreenTrialRules.Facts(reading, fight, archersStart, archersLeft);
        yield return ScreenTrialRules.Passes(reading) ? Verdict.Passed(facts) : Verdict.Failed(facts);
    }
}
