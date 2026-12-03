using System;
using System.Collections.Generic;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// The aura pulse's clock (#1649 rally, #1652 slice 7 auras): which sources pulse on a frame, rally sources and aura sources alike. Round-robin, so a field full of elite shieldbearers spreads its
/// nearby-agent queries over frames and never spikes one (the engine's query takes a process-wide lock, shared with
/// vanilla's own morale logic). Each source pulses once a second, at most <see cref="MaxQueriesPerFrame"/> sources a
/// frame, and a pulse carries at most <see cref="MaxElapsedSeconds"/> of time: a stall, a pause or a starved source then
/// gives one second of rally, never the whole gap at once (the Dread Aura's DreadPulseScheduler lesson). Sources added
/// together do not pulse together: the n-th source added takes the offset n modulo <see cref="Phases"/> tenths of the
/// interval off its first wait, so nine sources registered at the gate fall due in nine different frames across the first
/// second.
/// Touches no engine type, so every rule has a plain test. The source is held by reference and nothing here keys on an
/// agent's index. Main thread only.
/// </summary>
public sealed class RallyPulseScheduler<TSource> where TSource : class
{
    public const float IntervalSeconds = 1f;
    public const float MaxElapsedSeconds = 1f;
    public const int MaxQueriesPerFrame = 8;

    /// <summary>The first pulses of sources added in turn are spread over this many equal slices of the interval.</summary>
    public const int Phases = 10;

    /// <summary>Allies already rallied are remembered for this long: one round, in which an ally takes one pulse.</summary>
    public const float RoundSeconds = 1f;

    private readonly List<Entry> _entries = new List<Entry>();
    private int _cursor;
    private int _added;
    private float _roundStart = float.NegativeInfinity;

    public int Count => _entries.Count;

    /// <summary>
    /// Adds a source, first pulsing a second after <paramref name="now"/> less its offset (none for the first source, a tenth
    /// of a second more for each source added after it, back to none every <see cref="Phases"/> sources). False for a null or
    /// a source already added.
    /// </summary>
    public bool Add(TSource source, float now)
    {
        if (source == null)
            return false;
        foreach (var entry in _entries)
            if (ReferenceEquals(entry.Source, source))
                return false;
        _entries.Add(new Entry(source, now, FirstWait(_added++)));
        return true;
    }

    /// <summary>
    /// The battle starts: every source is stamped as pulsed at <paramref name="now"/> and takes a first wait by its place, so sources that were added during
    /// deployment, and are all overdue by now, do not fall due in one frame and then stay in step for the whole battle.
    /// </summary>
    public void Restart(float now)
    {
        for (var i = 0; i < _entries.Count; i++)
        {
            _entries[i].LastPulse = now;
            _entries[i].Wait = FirstWait(i);
        }
        _cursor = 0;
    }

    /// <summary>The first wait of the n-th source: the interval less n modulo <see cref="Phases"/> slices of it.</summary>
    private static float FirstWait(int n) => IntervalSeconds - n % Phases * (IntervalSeconds / Phases);

    /// <summary>Drops every source for which <paramref name="gone"/> is true. Returns how many.</summary>
    public int RemoveWhere(Func<TSource, bool> gone)
    {
        var removed = _entries.RemoveAll(entry => gone(entry.Source));
        if (_cursor >= _entries.Count)
            _cursor = 0;
        return removed;
    }

    /// <summary>
    /// Fills <paramref name="due"/> with the sources to pulse now, in turn from where the last frame stopped, and stamps
    /// each as pulsed at <paramref name="now"/>. A positive requirement on the time since the last pulse, so a time that
    /// is not a number, or went backwards, selects nothing.
    /// </summary>
    public void SelectDue(float now, List<Due> due)
    {
        due.Clear();
        var count = _entries.Count;
        if (count == 0)
            return;
        if (_cursor >= count)
            _cursor = 0;
        for (var examined = 0; examined < count && due.Count < MaxQueriesPerFrame; examined++)
        {
            var entry = _entries[_cursor];
            _cursor = (_cursor + 1) % count;
            var elapsed = now - entry.LastPulse;
            if (!(elapsed >= entry.Wait))
                continue;
            entry.LastPulse = now;
            entry.Wait = IntervalSeconds;
            due.Add(new Due(entry.Source, elapsed > MaxElapsedSeconds ? MaxElapsedSeconds : elapsed, entry.AddedAt));
        }
    }

    /// <summary>
    /// True when <paramref name="now"/> opens a new round: the first pulse, and the first one a second or more after the
    /// last round opened. The caller forgets which allies it has rallied when it does. A time that is not a number opens a
    /// round without being kept as the start of one.
    /// </summary>
    public bool StartsRound(float now)
    {
        if (now - _roundStart < RoundSeconds)
            return false;
        if (!float.IsNaN(now))
            _roundStart = now;
        return true;
    }

    public void Clear()
    {
        _entries.Clear();
        _cursor = 0;
        _added = 0;
        _roundStart = float.NegativeInfinity;
    }

    public readonly struct Due
    {
        public Due(TSource source, float elapsed, float addedAt)
        {
            Source = source;
            Elapsed = elapsed;
            AddedAt = addedAt;
        }

        public TSource Source { get; }

        /// <summary>Seconds since this source last pulsed, at most <see cref="MaxElapsedSeconds"/>.</summary>
        public float Elapsed { get; }

        /// <summary>The time the source was added, for an aura that grows with the time the soldier has been a source (#1652 slice 7).</summary>
        public float AddedAt { get; }
    }

    private sealed class Entry
    {
        public Entry(TSource source, float registeredAt, float firstWait)
        {
            Source = source;
            AddedAt = registeredAt;
            LastPulse = registeredAt;
            Wait = firstWait;
        }

        public TSource Source { get; }

        public float AddedAt { get; }

        public float LastPulse { get; set; }

        /// <summary>Seconds since <see cref="LastPulse"/> at which the source is next due: under the interval for a first pulse, the interval after it.</summary>
        public float Wait { get; set; }
    }
}
