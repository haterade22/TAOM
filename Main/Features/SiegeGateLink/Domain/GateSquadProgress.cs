using System;

namespace TAOM.Features.SiegeGateLink.Domain;

public sealed class GateSquadProgress
{
    private const float UnreachableSeconds = 10f;
    private const float ArrivalSeconds = 120f;
    private readonly double _giveUpSeconds;
    private bool _started;
    private bool _squadActive;
    private float _lastProgressTime;
    private float _lastDamageTime;
    private float _lastHitPoints;
    private float? _unreachableSince;

    public GateSquadProgress(double giveUpSeconds) => _giveUpSeconds = giveUpSeconds;

    public void Start(float time, float hp)
    {
        _started = true;
        _squadActive = true;
        _lastProgressTime = time;
        _lastDamageTime = time;
        _lastHitPoints = hp;
        _unreachableSince = null;
    }

    public string? Observe(float time, float hp, bool frontManned, bool atGate = true)
    {
        if (!_started || !IsFinite(time)) return null;

        if (frontManned)
            _unreachableSince = null;
        else
            _unreachableSince ??= time;

        if (_unreachableSince.HasValue && time - _unreachableSince.Value >= UnreachableSeconds)
            return "unreachable";

        var damaged = IsFinite(hp) && IsFinite(_lastHitPoints) && hp < _lastHitPoints;
        if (damaged) _lastDamageTime = time;
        if (damaged || (atGate && !_squadActive)) _lastProgressTime = time;

        _squadActive = atGate;
        if (IsFinite(hp)) _lastHitPoints = hp;

        if (atGate) return time - _lastProgressTime >= _giveUpSeconds ? "no-progress" : null;
        return time - _lastDamageTime >= Math.Max(ArrivalSeconds, _giveUpSeconds) ? "no-arrival" : null;
    }

    public void Reset()
    {
        _started = false;
        _squadActive = false;
        _lastProgressTime = 0;
        _lastDamageTime = 0;
        _lastHitPoints = 0;
        _unreachableSince = null;
    }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}
