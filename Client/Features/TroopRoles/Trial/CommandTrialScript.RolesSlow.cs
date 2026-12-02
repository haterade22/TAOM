using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Features.TroopRoles;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>
/// The roles_slow probe of the command trial (#1690): sixty riders in four groups of fifteen, whose mounts get a MountSpeed slow of 0, 20, 30 and 50 percent, hold, charge for 8 s with the engine's formation speed limiter on, hold, charge for 8 s with it off,
/// and then the free group is slowed while it gallops and the time to its new ceiling is taken. The limiter goes first because it slows a rider by his distance ahead of his place: it needs the formed line, and a charge without it leaves none. Last, <c>UpdateAgentProperties</c> is timed on each mount. <see cref="SlowTrialRules"/> holds the arithmetic and the lines; the step passes when the
/// measurement is complete and valid, whatever the speeds say.
/// </summary>
internal sealed partial class CommandTrialScript
{
    private sealed class SlowRun
    {
        internal readonly List<SlowRow> Rows = new();
        internal SlowBraking Brake;
    }

    private IEnumerable<Verdict> RolesSlow()
    {
        var startedAt = _now;
        while (!_host.InBattle)
        {
            if (_now - startedAt > SlowTrialRules.BattleWaitSeconds)
                yield return Verdict.Failed("reason=no-battle");
            yield return Verdict.Waiting("battle");
        }

        var battleAt = _now;
        while (_now - battleAt < SlowTrialRules.DeploySeconds)
            yield return Verdict.Waiting("deployed");

        yield return Verdict.InMissionTick;
        var riders = _host.SlowEnrol();
        if (riders < SlowTrialRules.RidersNeeded)
            yield return Verdict.Failed("reason=no-riders riders=" + Whole(riders) + " needed=" + Whole(SlowTrialRules.RidersNeeded));

        var run = new SlowRun();
        var limiterOff = false;
        try
        {
            foreach (var verdict in SlowHold(SlowTrialRules.HoldSeconds))
                yield return verdict;
            yield return Verdict.InMissionTick;
            var missed = 0;
            for (var group = SlowTrialRules.Percents.Count - 1; group > 0; group--)
            {
                var written = _host.SlowWrite(group, SlowTrialRules.PercentOf(group));
                _logger.LogInfo(SlowTrialRules.WriteLine(group, SlowTrialRules.PercentOf(group), written));
                missed = written == 0 ? group : missed;
            }

            if (missed > 0)
                yield return Verdict.Failed(SlowTrialRules.NotWritten(missed));

            foreach (var verdict in SlowRest())
                yield return verdict;
            foreach (var verdict in SlowCharge(SlowTrialRules.LimiterOn, run))
                yield return verdict;
            foreach (var verdict in SlowHold(SlowTrialRules.StopSeconds))
                yield return verdict;

            limiterOff = true;
            _host.SlowLimiter(false);
            foreach (var verdict in SlowCharge(SlowTrialRules.LimiterOff, run))
                yield return verdict;
            foreach (var verdict in SlowBrake(run))
                yield return verdict;
            _host.SlowLimiter(true);
            limiterOff = false;

            yield return Verdict.InMissionTick;
            var micros = _host.SlowRefreshTimes();
            _logger.LogInfo(SlowTrialRules.RefreshLine(micros));
            var facts = SlowTrialRules.Facts(run.Rows, micros.Count, SlowTrialRules.Percentile95(micros), run.Brake);
            yield return SlowTrialRules.Passes(run.Rows, micros.Count, run.Brake) ? Verdict.Passed(facts) : Verdict.Failed(facts);
        }
        finally
        {
            if (limiterOff)
                _host.SlowLimiter(true);
        }
    }

    private IEnumerable<Verdict> SlowHold(float seconds)
    {
        yield return Verdict.InMissionTick;
        _host.HoldAll();
        var heldAt = _host.MissionTime;
        while (true)
        {
            yield return Verdict.InMissionTick;
            if (_host.MissionTime - heldAt >= seconds)
                yield break;
            yield return Verdict.Waiting("hold");
        }
    }

    private IEnumerable<Verdict> SlowRest()
    {
        var from = _host.MissionTime;
        do
            yield return Verdict.InMissionTick;
        while (_host.MissionTime - from < SlowTrialRules.RestSeconds);

        var free = _host.ReadSlow(0).Ceiling;
        for (var group = 0; group < SlowTrialRules.Percents.Count; group++)
            _logger.LogInfo(SlowTrialRules.RestLine(group, _host.ReadSlow(group).Ceiling, free));
    }

    private IEnumerable<Verdict> SlowCharge(string phase, SlowRun run)
    {
        yield return Verdict.InMissionTick;
        _host.SlowMark();
        _host.ChargeAll();
        var chargedAt = _host.MissionTime;
        var watches = SlowTrialRules.Percents.Select(_ => new SlowWatch()).ToArray();
        while (true)
        {
            yield return Verdict.InMissionTick;
            var since = _host.MissionTime - chargedAt;
            for (var group = 0; group < watches.Length; group++)
                watches[group].Add(_host.ReadSlow(group), since);
            if (since >= SlowTrialRules.ChargeSeconds)
                break;
            yield return Verdict.Waiting("charge " + phase);
        }

        for (var group = 0; group < watches.Length; group++)
        {
            var row = watches[group].Row(phase, group, watches[0].Ceiling);
            run.Rows.Add(row);
            _logger.LogInfo(SlowTrialRules.RowLine(row));
        }
    }

    private IEnumerable<Verdict> SlowBrake(SlowRun run)
    {
        yield return Verdict.InMissionTick;
        var before = _host.ReadSlow(0);
        var target = SlowTrialRules.BrakeTarget(before.Ceiling, SlowTrialRules.BrakePercent);
        var brake = new SlowBraking(SlowTrialRules.BrakeFast(before.Speed, target), true, double.PositiveInfinity, null);
        var written = _host.SlowWrite(0, SlowTrialRules.BrakePercent);
        _logger.LogInfo(SlowTrialRules.WriteLine(0, SlowTrialRules.BrakePercent, written));
        if (written == 0)
            yield return Verdict.Failed(SlowTrialRules.NotWritten(0));
        var wroteAt = _host.MissionTime;
        SlowReading last;
        while (true)
        {
            yield return Verdict.InMissionTick;
            var now = _host.MissionTime;
            last = _host.ReadSlow(0);
            brake = brake with { Kept = brake.Kept && SlowTrialRules.BrakeKept(last), EnemyMin = Math.Min(brake.EnemyMin, last.EnemyMin) };
            if (SlowTrialRules.BrakeReached(before.Ceiling, last, SlowTrialRules.BrakePercent))
                brake = brake with { Ms = SlowTrialRules.BrakeMs(wroteAt, now) };
            if (brake.Ms.HasValue || now - wroteAt >= SlowTrialRules.BrakeLimitSeconds)
                break;
            yield return Verdict.Waiting("brake");
        }

        run.Brake = brake;
        _logger.LogInfo(SlowTrialRules.BrakeLine(SlowTrialRules.BrakePercent, before.Speed, target, last, brake.Ms));
    }
}
