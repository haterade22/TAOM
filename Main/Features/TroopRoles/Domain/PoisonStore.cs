using System;
using System.Threading;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>What the poison tick asks of the engine, one question at a time, so that the store names no engine type and every rule has a plain test.</summary>
public interface IPoisonWorld<in TAgent>
    where TAgent : class
{
    /// <summary>True when the agent is still the occupant of his slot, alive, a man (not a mount), one this peer may change, and mortal.</summary>
    bool IsLive(TAgent agent);

    float HealthOf(TAgent agent);

    /// <summary>The share of a poison this man takes: the game's damage setting for the player, one for everybody else.</summary>
    float WoundShareOf(TAgent agent);

    /// <summary>The victim's poison resistance percent: below zero is a weakness.</summary>
    float ResistPercentOf(TAgent agent);

    /// <summary>Writes the health through the engine's own setter: no blow, no hit reaction, no kill credit.</summary>
    void SetHealth(TAgent agent, float health);
}

/// <summary>
/// The poison of #1652 slice 9: up to <see cref="Capacity"/> victims, one entry each. The engine's hit callback runs on a thread native chooses
/// (docs/reference/engine/mission-frame-threads-and-native-costs.md), so it only <see cref="Post"/>s into a small inbox under a lock; the main thread
/// moves the inbox into the entries (<see cref="Drain"/>) and lowers health (<see cref="Tick"/>), so no engine write happens off the main thread and no entry is
/// touched by two threads. A victim is found by his agent index in a table of <see cref="IndexSlots"/> (the engine's index is at most 2046) and then verified by
/// object reference, so an index the engine hands to the next agent never inherits poison. A new hit on a poisoned victim keeps the higher rate and the longer
/// time; with all entries in use a new victim replaces the one with the least time left. Everything is allocated once per process and emptied by
/// <see cref="Clear"/> at the mission's end. The engine's health setter rounds a value up to a whole number (<c>Agent.Health</c>, <c>MathF.Ceiling</c>), so a tick
/// writes whole points only and carries the fraction. Poison never kills: no write takes a victim below one health, and the next real blow does the rest.
/// </summary>
public sealed class PoisonStore<TAgent>
    where TAgent : class
{
    /// <summary>Entries and inbox places. A battle of three hundred measured 10 to 14 damage-model calls a second, so the inbox, drained every frame, never fills.</summary>
    public const int Capacity = 128;

    /// <summary>An agent index travels in 11 bits above -1 (<c>CompressionMission.AgentCompressionInfo</c>), so it is at most 2046.</summary>
    public const int IndexSlots = 2048;

    /// <summary>The longest time one tick may pay for: a frame that ran long does not pay a whole second of poison at once.</summary>
    public const float MaxElapsedSeconds = 2f;

    private readonly Entry[] _entries = new Entry[Capacity];
    private readonly int[] _slotOf = new int[IndexSlots];
    private readonly Hit[] _inbox = new Hit[Capacity];
    private readonly Hit[] _drained = new Hit[Capacity];
    private readonly object _gate = new object();
    private int _pending;
    private int _active;
    private int _stoodDown;
    private float _now;
    private long _hits;
    private long _dropped;
    private long _victims;
    private long _ticks;
    private long _healthMilli;

    /// <summary>True while a hit waits in the inbox or a victim is poisoned: the one test the frame makes before it does anything.</summary>
    public bool HasWork => Volatile.Read(ref _pending) > 0 || Volatile.Read(ref _active) > 0;

    public int Active => Volatile.Read(ref _active);

    /// <summary>Hits accepted: poisoning missile hits that were put in the inbox.</summary>
    public long Hits => Interlocked.Read(ref _hits);

    /// <summary>Hits lost to a full table (a new victim replaced the entry with the least time left) or to a full inbox.</summary>
    public long Dropped => Interlocked.Read(ref _dropped);

    /// <summary>Distinct entries started, a refresh not counted.</summary>
    public long Victims => Interlocked.Read(ref _victims);

    /// <summary>Entry ticks that lowered a health.</summary>
    public long Ticks => Interlocked.Read(ref _ticks);

    /// <summary>The total health the ticks removed, as the engine's setter kept it.</summary>
    public double HealthRemoved => Interlocked.Read(ref _healthMilli) / 1000.0;

    /// <summary>
    /// A poisoning hit. Any thread; one lock around a few stores, no engine call. False, and nothing kept, for no agent, an index the store cannot hold, a rate or a
    /// time that is not a positive finite number, and a full inbox (which counts as dropped).
    /// </summary>
    public bool Post(TAgent agent, int index, float damagePerSecond, float seconds)
    {
        if (agent == null || (uint)index >= IndexSlots || !IsPositive(damagePerSecond) || !IsPositive(seconds))
            return false;
        lock (_gate)
        {
            if (_pending >= Capacity)
            {
                Interlocked.Increment(ref _dropped);
                return false;
            }
            _inbox[_pending] = new Hit(agent, index, damagePerSecond, seconds);
            Volatile.Write(ref _pending, _pending + 1);
        }
        Interlocked.Increment(ref _hits);
        return true;
    }

    /// <summary>Moves the inbox into the entries. The main thread only. The clock of a new entry starts at <paramref name="now"/>.</summary>
    public void Drain(float now)
    {
        _now = now;
        if (Volatile.Read(ref _pending) == 0)
            return;
        int count;
        lock (_gate)
        {
            count = _pending;
            Array.Copy(_inbox, _drained, count);
            Array.Clear(_inbox, 0, count);
            Volatile.Write(ref _pending, 0);
        }
        for (var i = 0; i < count; i++)
        {
            Start(in _drained[i], now);
            _drained[i] = default;
        }
    }

    /// <summary>
    /// Lowers the health of every poisoned victim by the poison of the time since his last tick (at most <see cref="MaxElapsedSeconds"/>), through the world's
    /// setter, never below one, and lets go of the victim who is gone, dying or out of time. The main thread only. At most <see cref="Capacity"/> entries.
    /// </summary>
    public void Tick(float now, IPoisonWorld<TAgent> world)
    {
        _now = now;
        for (var slot = 0; slot < Capacity; slot++)
            if (_entries[slot].Agent != null)
                Step(slot, now, world);
    }

    /// <summary>Forgets every hit, every victim and every count, and lets every agent go: no poison of one mission reaches the next. The main thread only.</summary>
    /// <summary>True after <see cref="StandDown"/>, until the next <see cref="Clear"/>: the mission's poison stopped after a throw.</summary>
    public bool StoodDown => Volatile.Read(ref _stoodDown) != 0;

    /// <summary>The tick threw: every poisoned soldier is let go, the counts stay for the check line, and no further hit is taken.</summary>
    public void StandDown()
    {
        var hits = Interlocked.Read(ref _hits);
        var dropped = Interlocked.Read(ref _dropped);
        Clear();
        Interlocked.Exchange(ref _hits, hits);
        Interlocked.Exchange(ref _dropped, dropped);
        Volatile.Write(ref _stoodDown, 1);
    }

    public void Clear()
    {
        Volatile.Write(ref _stoodDown, 0);
        lock (_gate)
        {
            Array.Clear(_inbox, 0, _inbox.Length);
            Volatile.Write(ref _pending, 0);
        }
        Array.Clear(_drained, 0, _drained.Length);
        Array.Clear(_entries, 0, _entries.Length);
        Array.Clear(_slotOf, 0, _slotOf.Length);
        Volatile.Write(ref _active, 0);
        Interlocked.Exchange(ref _hits, 0);
        Interlocked.Exchange(ref _dropped, 0);
        Interlocked.Exchange(ref _victims, 0);
        Interlocked.Exchange(ref _ticks, 0);
        Interlocked.Exchange(ref _healthMilli, 0);
    }

    /// <summary>
    /// The poison this agent has at this index, before his resistance, and the seconds it still runs at the last <see cref="Drain"/> or <see cref="Tick"/>: false when the index holds none or holds another
    /// object's. The entry itself counts whole ticks, so the time since its last one comes off here, or a screen would see the seconds stand still and then jump. Main thread.
    /// </summary>
    public bool TryGetEntry(int index, TAgent agent, out float damagePerSecond, out float remainingSeconds)
    {
        damagePerSecond = 0f;
        remainingSeconds = 0f;
        if ((uint)index >= IndexSlots || _slotOf[index] == 0)
            return false;
        var entry = _entries[_slotOf[index] - 1];
        if (!ReferenceEquals(entry.Agent, agent))
            return false;
        damagePerSecond = entry.Dps;
        remainingSeconds = Math.Max(0f, entry.Remaining - Math.Max(0f, _now - entry.Last));
        return true;
    }

    private static bool IsPositive(float value) => value > 0f && !float.IsInfinity(value);

    /// <summary>
    /// Starts or refreshes the entry of one hit. A held entry for another object at the same index belongs to an agent the engine has since deleted (it hands the index
    /// on), so the new agent takes that place and starts clean.
    /// </summary>
    private void Start(in Hit hit, float now)
    {
        var slot = _slotOf[hit.Index] - 1;
        if (slot >= 0)
        {
            var held = _entries[slot];
            if (ReferenceEquals(held.Agent, hit.Agent))
            {
                held.Dps = Math.Max(held.Dps, hit.Dps);
                held.Remaining = Math.Max(held.Remaining, hit.Seconds + Math.Min(MaxElapsedSeconds, Math.Max(0f, now - held.Last)));
                _entries[slot] = held;
                return;
            }
            Put(slot, in hit, now);
            Interlocked.Increment(ref _victims);
            return;
        }
        slot = FreeSlot();
        if (slot < 0)
        {
            slot = LeastTimeLeft();
            Free(slot);
            Interlocked.Increment(ref _dropped);
        }
        Put(slot, in hit, now);
        Volatile.Write(ref _active, _active + 1);
        Interlocked.Increment(ref _victims);
    }

    private void Put(int slot, in Hit hit, float now)
    {
        _entries[slot] = new Entry { Agent = hit.Agent, Index = hit.Index, Remaining = hit.Seconds, Dps = hit.Dps, Last = now };
        _slotOf[hit.Index] = slot + 1;
    }

    private int FreeSlot()
    {
        for (var i = 0; i < Capacity; i++)
            if (_entries[i].Agent == null)
                return i;
        return -1;
    }

    private int LeastTimeLeft()
    {
        var least = 0;
        for (var i = 1; i < Capacity; i++)
            if (_entries[i].Remaining < _entries[least].Remaining)
                least = i;
        return least;
    }

    private void Free(int slot)
    {
        var index = _entries[slot].Index;
        if (_slotOf[index] == slot + 1)
            _slotOf[index] = 0;
        _entries[slot] = default;
        Volatile.Write(ref _active, _active - 1);
    }

    private void Step(int slot, float now, IPoisonWorld<TAgent> world)
    {
        var entry = _entries[slot];
        var elapsed = Math.Min(MaxElapsedSeconds, now - entry.Last);
        if (!(elapsed > 0f))
            return;
        var agent = entry.Agent!;
        if (!world.IsLive(agent))
        {
            Free(slot);
            return;
        }
        var health = world.HealthOf(agent);
        if (!(health >= 1f))
        {
            Free(slot);
            return;
        }
        var owed = entry.Carry + entry.Dps * PoisonRules.ResistFactor(world.ResistPercentOf(agent)) * world.WoundShareOf(agent) * Math.Min(elapsed, entry.Remaining);
        if (!(owed >= 0f) || float.IsInfinity(owed))
            owed = 0f;
        var whole = (float)Math.Floor(owed);
        entry.Carry = owed - whole;
        if (whole >= 1f && Math.Max(1f, health - whole) < health)
            Lower(world, agent, health, Math.Max(1f, health - whole));
        entry.Remaining -= elapsed;
        entry.Last = now;
        if (entry.Remaining <= 0f)
            Free(slot);
        else
            _entries[slot] = entry;
    }

    private void Lower(IPoisonWorld<TAgent> world, TAgent agent, float before, float to)
    {
        world.SetHealth(agent, to);
        var removed = before - world.HealthOf(agent);
        if (!(removed > 0f))
            return;
        Interlocked.Increment(ref _ticks);
        Interlocked.Add(ref _healthMilli, (long)Math.Round(removed * 1000.0));
    }

    private struct Entry
    {
        public TAgent? Agent;
        public int Index;
        public float Remaining;
        public float Dps;
        public float Carry;
        public float Last;
    }

    private readonly struct Hit
    {
        public Hit(TAgent? agent, int index, float dps, float seconds)
        {
            Agent = agent;
            Index = index;
            Dps = dps;
            Seconds = seconds;
        }

        public TAgent? Agent { get; }

        public int Index { get; }

        public float Dps { get; }

        public float Seconds { get; }
    }
}
