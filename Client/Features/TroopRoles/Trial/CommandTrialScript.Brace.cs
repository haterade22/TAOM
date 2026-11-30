using System.Collections.Generic;
using TAOM.Features.TroopRoles;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>
/// The brace probe of the command trial (#1652 slice 10, an experiment), and the spear sibling that runs it with spearmen (<c>brace_probe_spear</c>, the same handler): forty foot soldiers hold a line against forty riders, twelve of them are armed through their AI input when the nearest rider
/// is within forty metres, and for six seconds a look once a second counts how many could brace, were asked to, hold the bracing usage, meet the passive usage conditions and play the passive
/// usage action, after one look before the arming that shows what the AI did alone. <see cref="BraceProbeTrialRules"/> judges it: it passes when the probe ran, whatever the counts are.
/// </summary>
internal sealed partial class CommandTrialScript
{
    private static BraceWatch Unarmed(float nearest) => new(0f, nearest, 0);

    private IEnumerable<Verdict> BraceProbe()
    {
        var startedAt = _now;
        while (!_host.InBattle)
        {
            if (_now - startedAt > BraceProbeTrialRules.BattleWaitSeconds)
                yield return Verdict.Failed("reason=no-battle");
            yield return Verdict.Waiting("battle");
        }

        var battleAt = _now;
        while (_now - battleAt < BraceProbeTrialRules.DeploySeconds)
            yield return Verdict.Waiting("deployed");

        yield return Verdict.InMissionTick;
        var alliesStart = _host.CountRoleSoldiers(false);
        var enemiesStart = _host.CountRoleSoldiers(true);
        if (alliesStart <= 0 || enemiesStart <= 0)
            yield return Verdict.Failed("reason=no-armies allies=" + Whole(alliesStart) + " enemies=" + Whole(enemiesStart));

        _host.BraceHoldLine();
        var heldAt = _now;
        while (_now - heldAt < BraceProbeTrialRules.SettleSeconds)
            yield return Verdict.Waiting("settle");

        yield return Verdict.InMissionTick;
        var chosen = _host.BraceChooseProbes(BraceProbeTrialRules.ProbeLimit);
        if (chosen <= 0)
            yield return Verdict.Failed(BraceProbeTrialRules.Facts(default, Unarmed(float.NaN), "no_probes"));

        var chosenAt = _now;
        var readAt = _now;
        var nearest = float.NaN;
        while (true)
        {
            yield return Verdict.Waiting("riders");
            yield return Verdict.InMissionTick;
            if (_now - readAt < BraceProbeTrialRules.ReadEverySeconds)
                continue;

            readAt = _now;
            var distance = _host.BraceNearestRider();
            nearest = BraceProbeTrialRules.Lowest(nearest, distance);
            if (BraceProbeTrialRules.ShouldArm(distance))
                break;
            if (!(_now - chosenAt < BraceProbeTrialRules.ArmWaitSeconds))
                yield return Verdict.Failed(BraceProbeTrialRules.Facts(new BraceCounts(chosen, 0, 0, 0, 0, 0, 0), Unarmed(nearest), "never_armed"));
        }

        var pre = _host.BraceReadBeforeArm();
        var armed = _host.BraceArm();
        if (armed <= 0)
            yield return Verdict.Failed(BraceProbeTrialRules.Facts(new BraceCounts(chosen, 0, 0, 0, 0, 0, 0), Unarmed(nearest), "claim_refused"));

        var armedAt = _now;
        var highest = new BraceCounts(armed, 0, 0, 0, 0, 0, 0);
        var endUsage = 0;
        var first = true;
        var pictures = 0;
        while (true)
        {
            yield return Verdict.Waiting("hold");
            if (BraceProbeTrialRules.PictureDue(_now - armedAt, pictures))
            {
                pictures++;
                _host.Screenshot(BraceProbeTrialRules.Picture);
            }

            yield return Verdict.InMissionTick;
            if (first || _now - readAt >= BraceProbeTrialRules.ReadEverySeconds)
            {
                readAt = _now;
                var look = _host.BraceRead();
                highest = HighestOf(highest, look.Counts);
                endUsage = look.Counts.UsageIsBrace;
                _logger.LogInfo(BraceProbeTrialRules.LogLine(_now - armedAt, look));
                if (!first)
                    nearest = BraceProbeTrialRules.Lowest(nearest, _host.BraceNearestRider());
                first = false;
            }

            if (BraceProbeTrialRules.HoldIsOver(_now - armedAt))
                break;
        }

        var watch = new BraceWatch(_now - armedAt, nearest, pictures, pre, endUsage);
        _host.BraceDisarm();
        var why = BraceProbeTrialRules.FirstUnmet(highest, watch);
        var facts = BraceProbeTrialRules.Facts(highest, watch, why);
        yield return why == null ? Verdict.Passed(facts) : Verdict.Failed(facts);
    }

    /// <summary>The larger of each count, so a soldier who braced for a second and then fell or let go still counts. The probes are the ones armed.</summary>
    private static BraceCounts HighestOf(BraceCounts best, BraceCounts next) => new(
        best.Probes,
        BraceProbeTrialRules.Highest(best.CanBrace, next.CanBrace),
        BraceProbeTrialRules.Highest(best.Toggled, next.Toggled),
        BraceProbeTrialRules.Highest(best.UsageIsBrace, next.UsageIsBrace),
        BraceProbeTrialRules.Highest(best.PassiveMet, next.PassiveMet),
        BraceProbeTrialRules.Highest(best.ActionPassive, next.ActionPassive),
        BraceProbeTrialRules.Highest(best.MountHits, next.MountHits));
}
