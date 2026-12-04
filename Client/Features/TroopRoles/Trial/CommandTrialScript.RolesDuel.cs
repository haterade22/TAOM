using System.Collections.Generic;
using TAOM.Features.TroopRoles;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>
/// The roles_duel step of the command trial (#1670): troop A against troop B, the ids and the counts from the arm file. At the battle's first tick it arms the duel's tally and holds both sides still, so
/// neither moves first, and it gives the hold again once a second through the deploy wait: the team AI turns AI control back on for a formation it splits or that empties. After the deploy wait it reads both sides, starts the counts again, moves the hero out of the fight and orders both sides to charge (a row with the wall keeps A in Shield Wall and still, in the hold and in the charge: CommandTrialHost.OrderBoth). It reads both sides once a second, giving the
/// charge again each time, until a side has no fighting man left or the watch limit, and writes one line with the numbers. <see cref="DuelTrialRules"/> judges it: it passes when it measured.
/// Its clock is the mission's, which the arm file may run faster than the wall clock (#1678): the waits, the reads and the limit are then the same for the men on the field.
/// </summary>
internal sealed partial class CommandTrialScript
{
    private IEnumerable<Verdict> RolesDuel()
    {
        var startedAt = _now;
        while (!_host.InBattle)
        {
            if (_now - startedAt > DuelTrialRules.BattleWaitSeconds)
                yield return Verdict.Failed("reason=no-battle");
            yield return Verdict.Waiting("battle");
        }

        yield return Verdict.InMissionTick;
        var duel = _host.DuelArmies;
        if (duel == null)
            yield return Verdict.Failed("why=no_duel");
        var pace = _host.DuelSetPace();
        _host.DuelArm(duel!.AOnPlayerSide);
        _host.DuelHoldBoth();
        var aFirst = _host.ReadDuelSide(!duel.AOnPlayerSide, duel.A);
        var bFirst = _host.ReadDuelSide(duel.AOnPlayerSide, duel.B);

        var battleAt = _host.MissionTime;
        var heldAt = battleAt;
        while (_host.MissionTime - battleAt < DuelTrialRules.DeploySeconds)
        {
            yield return Verdict.InMissionTick;
            if (_host.MissionTime - heldAt >= DuelTrialRules.ReadEverySeconds)
            {
                heldAt = _host.MissionTime;
                _host.DuelHoldBoth();
            }

            yield return Verdict.Waiting("deployed");
        }

        yield return Verdict.InMissionTick;
        var aStart = _host.ReadDuelSide(!duel.AOnPlayerSide, duel.A);
        var bStart = _host.ReadDuelSide(duel.AOnPlayerSide, duel.B);
        if (aStart.Men <= 0 || bStart.Men <= 0)
            yield return Verdict.Failed("reason=no-armies a_start=" + Whole(aStart.Men) + " b_start=" + Whole(bStart.Men));

        _host.DuelRestartTally();
        var heroMoved = _host.DuelMoveHeroAside();
        _host.DuelChargeBoth();
        var chargedAt = _now;
        var missionAt = _host.MissionTime;
        var readAt = missionAt;
        var aLeft = aStart;
        var bLeft = bStart;
        while (true)
        {
            yield return Verdict.InMissionTick;
            if (!(_host.MissionTime - readAt < DuelTrialRules.ReadEverySeconds))
            {
                readAt = _host.MissionTime;
                aLeft = _host.ReadDuelSide(!duel.AOnPlayerSide, duel.A);
                bLeft = _host.ReadDuelSide(duel.AOnPlayerSide, duel.B);
                if (DuelTrialRules.WatchIsOver(readAt - missionAt, aLeft, bLeft))
                    break;
                _host.DuelChargeBoth();
            }

            yield return Verdict.Waiting("fight");
        }

        var fight = new DuelFight(duel, _host.DuelCulture(duel.A), _host.DuelCulture(duel.B), aFirst, aStart, aLeft, bFirst, bStart, bLeft, _now - chargedAt, _host.MissionTime - missionAt,
            heroMoved, pace);
        var roles = _host.ReadRoles();
        var facts = DuelTrialRules.Facts(fight, _host.ReadDuelTally(), roles);
        yield return DuelTrialRules.Passes(roles) ? Verdict.Passed(facts) : Verdict.Failed(facts);
    }
}
