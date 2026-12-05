using System;
using System.Collections.Generic;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// The hearten pulse's clock (#1760): reference-keyed leaders, each rolling once every <c>intervalSeconds</c> after a full
/// initial wait plus a small per-slot stagger (<c>(slot % 10) * 0.25 s</c>). Tracks <see cref="SoonestDue"/> so frames
/// between rolls cost a single float comparison (<see cref="IsDue"/>). Touches no engine type; main thread only.
/// </summary>
public sealed class HeartenScheduler<TSource>
    where TSource : class
{
    public const int Phases = 10;
    public const float StaggerSeconds = 0.25f;

    private readonly List<Entry> _entries = new List<Entry>();
    private int _added;
    private float _soonestDue = float.PositiveInfinity;

    public int Count => _entries.Count;

    public float SoonestDue => _soonestDue;

    /// <summary>O(1) between-roll check: false in one float compare whenever no leader is due yet.</summary>
    public bool IsDue(float now) => now >= _soonestDue && !float.IsInfinity(now);

    /// <summary>Adds a leader scheduled a full interval plus slot stagger after <paramref name="now"/>. False for null, duplicate or invalid time.</summary>
    public bool Add(TSource source, float now, float intervalSeconds)
    {
        if (source == null || !(intervalSeconds > 0f) || float.IsInfinity(intervalSeconds) || float.IsNaN(now) || float.IsInfinity(now))
            return false;
        for (var i = 0; i < _entries.Count; i++)
            if (ReferenceEquals(_entries[i].Source, source))
                return false;
        var nextRollAt = now + intervalSeconds + (_added++ % Phases) * StaggerSeconds;
        _entries.Add(new Entry(source, intervalSeconds, nextRollAt));
        if (nextRollAt < _soonestDue)
            _soonestDue = nextRollAt;
        return true;
    }

    /// <summary>Updates the interval for an already registered leader (for example a captain upgraded to commander). The roll already
    /// set keeps its time; the new interval counts from that roll, or from <see cref="Restart"/>.</summary>
    public void UpdateInterval(TSource source, float intervalSeconds)
    {
        if (source == null || !(intervalSeconds > 0f) || float.IsInfinity(intervalSeconds))
            return;
        for (var i = 0; i < _entries.Count; i++)
            if (ReferenceEquals(_entries[i].Source, source))
            {
                _entries[i].IntervalSeconds = intervalSeconds;
                return;
            }
    }

    /// <summary>
    /// The battle starts: every deployment-registered leader waits a full interval from <paramref name="now"/>, staggered
    /// by <c>(slot % 10) * 0.25 s</c>, so leaders do not all roll together on the first frame of battle.
    /// </summary>
    public void Restart(float now)
    {
        if (float.IsNaN(now) || float.IsInfinity(now))
            return;
        var soonest = float.PositiveInfinity;
        for (var i = 0; i < _entries.Count; i++)
        {
            var entry = _entries[i];
            var nextRollAt = now + entry.IntervalSeconds + (i % Phases) * StaggerSeconds;
            entry.NextRollAt = nextRollAt;
            if (nextRollAt < soonest)
                soonest = nextRollAt;
        }
        _soonestDue = soonest;
    }

    /// <summary>Fills <paramref name="due"/> with every leader due at <paramref name="now"/> and advances each by one interval (no stall catch-up).</summary>
    public void SelectDue(float now, List<TSource> due)
    {
        due.Clear();
        if (!IsDue(now) || _entries.Count == 0)
            return;
        var soonest = float.PositiveInfinity;
        for (var i = 0; i < _entries.Count; i++)
        {
            var entry = _entries[i];
            if (now >= entry.NextRollAt)
            {
                due.Add(entry.Source);
                entry.NextRollAt = now + entry.IntervalSeconds;
            }
            if (entry.NextRollAt < soonest)
                soonest = entry.NextRollAt;
        }
        _soonestDue = soonest;
    }

    /// <summary>Drops every leader for which <paramref name="gone"/> is true and recomputes <see cref="SoonestDue"/> without allocating.</summary>
    public int RemoveWhere(Func<TSource, bool> gone)
    {
        var removed = 0;
        var soonest = float.PositiveInfinity;
        for (var i = _entries.Count - 1; i >= 0; i--)
        {
            if (gone(_entries[i].Source))
            {
                _entries.RemoveAt(i);
                removed++;
            }
            else if (_entries[i].NextRollAt < soonest)
            {
                soonest = _entries[i].NextRollAt;
            }
        }
        _soonestDue = soonest;
        return removed;
    }

    public void Clear()
    {
        _entries.Clear();
        _added = 0;
        _soonestDue = float.PositiveInfinity;
    }

    private sealed class Entry
    {
        public Entry(TSource source, float intervalSeconds, float nextRollAt)
        {
            Source = source;
            IntervalSeconds = intervalSeconds;
            NextRollAt = nextRollAt;
        }

        public TSource Source { get; }

        public float IntervalSeconds { get; set; }

        public float NextRollAt { get; set; }
    }
}
