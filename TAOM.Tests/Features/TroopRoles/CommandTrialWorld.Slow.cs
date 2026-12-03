using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Features.TroopRoles;

namespace TAOM.Tests.Features.SeatOfSeeing;

// The roles_slow probe of the stand-in (#1690): sixty riders in four groups of fifteen. A charging group runs up to its ceiling, a held one stands, and a slow written while a group gallops brakes it to its new ceiling.
// The formation limiter is a cap on every group's speed while it is on. The knobs break one fact at a time.
internal sealed partial class CommandTrialWorld
{
    internal int SlowRidersAvailable = 60;
    internal int SlowAlivePerGroup = 15;
    internal int SlowLostMounts;
    internal float SlowCeiling = 14f;
    internal float SlowAcceleration = 5f;
    internal float SlowBrakeDecel = 10f;
    internal float SlowLimiterCap = float.PositiveInfinity;
    internal float SlowSlopeAfterBrake = 1f;
    internal bool SlowBrakeWriteHasNoEffect;
    internal int SlowLostMountsAtTheBrake;
    internal float SlowEnemyMetres = 120f;
    internal int? SlowReadThrowsAfterOffReads;
    internal bool SlowLimiterOn = true;
    internal int SlowRefreshCalls;
    internal readonly List<bool> SlowLimiterCalls = new();
    internal readonly List<(int Group, int Percent)> SlowWriteLog = new();
    internal readonly List<(float Time, bool Limiter)> SlowReadLimiter = new();
    internal readonly List<float> SlowWriteTimes = new();

    private readonly float[] _slowFactor = { 1f, 1f, 1f, 1f };
    private readonly double[] _slowMoved = new double[4];
    private readonly (float Speed, float At)?[] _slowBraking = new (float, float)?[4];
    private readonly HashSet<int> _slowWritten = new();
    private bool _slowCharging;
    private float _slowOrderAt;
    private float _slowIntegratedAt;

    private void SlowOrder(bool charging)
    {
        SlowIntegrate();
        _slowCharging = charging;
        _slowOrderAt = Time;
    }

    private float SlowCeilingOf(int group) => SlowCeiling * _slowFactor[group] * (_slowBraking[group].HasValue ? SlowSlopeAfterBrake : 1f);

    private float SlowSpeedOf(int group)
    {
        if (!_slowCharging)
            return 0f;
        if (_slowBraking[group] is { } braking)
            return Math.Max(SlowCeilingOf(group), braking.Speed - SlowBrakeDecel * (Time - braking.At));
        var speed = Math.Min(SlowAcceleration * (Time - _slowOrderAt), SlowCeilingOf(group));
        return SlowLimiterOn ? Math.Min(speed, SlowLimiterCap) : speed;
    }

    private void SlowIntegrate()
    {
        var dt = Time - _slowIntegratedAt;
        for (var group = 0; group < _slowMoved.Length; group++)
            _slowMoved[group] += SlowSpeedOf(group) * dt;
        _slowIntegratedAt = Time;
    }

    private void SlowResetFactors()
    {
        for (var group = 0; group < _slowFactor.Length; group++)
            _slowFactor[group] = 1f;
    }

    private int SlowAliveOf(int group) => Math.Min(SlowAlivePerGroup, Enumerable.Range(0, SlowRidersAvailable).Count(order => SlowTrialRules.GroupOf(order) == group));

    public int SlowEnrol()
    {
        SlowResetFactors();
        _slowWritten.Clear();
        return Math.Min(SlowRidersAvailable, SlowTrialRules.Percents.Count * SlowTrialRules.GroupSize);
    }

    public void SlowMark()
    {
        SlowIntegrate();
        Array.Clear(_slowMoved, 0, _slowMoved.Length);
    }

    public SlowReading ReadSlow(int group)
    {
        if (SlowReadThrowsAfterOffReads.HasValue && SlowReadLimiter.Count(r => !r.Limiter) >= SlowReadThrowsAfterOffReads.Value)
            throw new InvalidOperationException("a read failed");
        if (!InMissionTick)
            WritesOutsideTheMissionTick.Add("read-slow");
        SlowIntegrate();
        SlowReadLimiter.Add((Time, SlowLimiterOn));
        var speed = SlowSpeedOf(group);
        return new SlowReading(SlowAliveOf(group), SlowCeilingOf(group), speed, speed + 0.5d, _slowMoved[group], SlowEnemyMetres, _slowBraking[group].HasValue ? SlowLostMountsAtTheBrake : group == 2 ? SlowLostMounts : 0);
    }

    public int SlowWrite(int group, int percent)
    {
        Note("slow-write");
        SlowIntegrate();
        if (percent <= 0 || !_slowWritten.Add(group))
            return 0;
        SlowWriteLog.Add((group, percent));
        SlowWriteTimes.Add(Time);
        var before = SlowSpeedOf(group);
        if (!_slowCharging || !SlowBrakeWriteHasNoEffect)
            _slowFactor[group] *= SlowTrialRules.Factor(percent);
        if (_slowCharging)
            _slowBraking[group] = (before, Time);
        return SlowAliveOf(group);
    }

    public void SlowLimiter(bool on)
    {
        SlowLimiterCalls.Add(on);
        SlowLimiterOn = on;
    }

    public IReadOnlyList<double> SlowRefreshTimes()
    {
        Note("slow-refresh");
        SlowRefreshCalls++;
        SlowResetFactors();
        return Enumerable.Repeat(12.5d, SlowRidersAvailable).ToList();
    }
}
