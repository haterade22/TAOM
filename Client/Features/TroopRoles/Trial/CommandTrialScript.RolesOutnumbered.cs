using System.Collections.Generic;
using TAOM.Features.TroopRoles;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>
/// The outnumbered step of the command trial (#1652 slice 4): sixty Gundabad troops that the shipped Last Stand entry covers against a hundred eighty Rohirrim, charged and
/// watched for about two minutes, so that the team board reads the player's side as outnumbered and a dynamic rule changes blows. It reads the same counts as the roles battle
/// plus the board's ratio for the player's team, once a second, and keeps the highest.
/// </summary>
internal sealed partial class CommandTrialScript
{
    private IEnumerable<Verdict> RolesOutnumbered()
    {
        var startedAt = _now;
        while (!_host.InBattle)
        {
            if (_now - startedAt > OutnumberedTrialRules.BattleWaitSeconds)
                yield return Verdict.Failed("reason=no-battle");
            yield return Verdict.Waiting("battle");
        }

        var battleAt = _now;
        while (_now - battleAt < OutnumberedTrialRules.DeploySeconds)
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
        var ratio = OutnumberedTrialRules.Highest(float.NaN, _host.ReadPlayerRatio());
        var alliesLeft = alliesStart;
        var enemiesLeft = enemiesStart;
        var byLoss = false;
        var pictures = 0;
        while (true)
        {
            if (pictures == 0 && OutnumberedTrialRules.PictureDue(_now - chargedAt, reading.Snapshot.Calls))
            {
                pictures++;
                _host.Screenshot(OutnumberedTrialRules.Picture);
            }

            yield return Verdict.InMissionTick;
            if (_now - readAt >= OutnumberedTrialRules.ReadEverySeconds)
            {
                readAt = _now;
                reading = _host.ReadRoles();
                ratio = OutnumberedTrialRules.Highest(ratio, _host.ReadPlayerRatio());
                alliesLeft = _host.CountRoleSoldiers(false);
                enemiesLeft = _host.CountRoleSoldiers(true);
                var alliesLoss = RolesTrialRules.Loss(alliesStart, alliesLeft);
                var enemiesLoss = RolesTrialRules.Loss(enemiesStart, enemiesLeft);
                byLoss = alliesLoss >= OutnumberedTrialRules.AlliesLossLimit || enemiesLoss >= OutnumberedTrialRules.EnemiesLossLimit;
                if (OutnumberedTrialRules.WatchIsOver(_now - chargedAt, alliesLoss, enemiesLoss))
                    break;
            }

            yield return Verdict.Waiting("fight");
        }

        var fight = new RolesFight(_now - chargedAt, byLoss, alliesStart, alliesLeft, enemiesStart, enemiesLeft, pictures);
        var outcome = new OutnumberedReading(reading.Live, reading.Snapshot, ratio);
        var facts = OutnumberedTrialRules.Facts(outcome, fight);
        yield return OutnumberedTrialRules.Passes(outcome) ? Verdict.Passed(facts) : Verdict.Failed(facts);
    }
}
