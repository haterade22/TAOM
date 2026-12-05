using System;
using System.Threading;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// The Unsteadied state of men on foot (#1719), keyed by agent index beside the agent reference, with a per-slot seqlock version so
/// damage, fear and hit threads read lock-free with no allocation and never see a torn write across two agents sharing a reused index.
/// One end time holds both phases: shaken while <c>now &lt; end - 4</c>, calm while <c>now &lt; end</c>. One volatile flag skips all array reads until the first man of a mission is shaken.
/// </summary>
public sealed class UnsteadyTable<TAgent>
    where TAgent : class
{
    public const int Slots = EffectStackTable<TAgent>.Slots;

    private readonly TAgent?[] _owner = new TAgent?[Slots];
    private readonly float[] _fearPercent = new float[Slots];
    private readonly float[] _meleePercent = new float[Slots];
    private readonly float[] _end = new float[Slots];
    private readonly int[] _version = new int[Slots];
    private volatile bool _any;

    /// <summary>True when <paramref name="agent"/> is shaken or in his calm seconds at <paramref name="now"/>. Any thread: one flag, then a lock-free read.</summary>
    public bool IsBusy(int index, TAgent? agent, float now)
    {
        if (!_any || (uint)index >= Slots || agent == null)
            return false;
        var version = Volatile.Read(ref _version[index]);
        if ((version & 1) != 0)
            return false;
        var busy = ReferenceEquals(_owner[index], agent) && now < _end[index];
        Thread.MemoryBarrier();
        return version == Volatile.Read(ref _version[index]) && busy;
    }

    /// <summary>The extra fear percent on <paramref name="agent"/> while shaken at <paramref name="now"/>, or zero. Any thread: one flag, then a lock-free read.</summary>
    public float ReadFear(int index, TAgent? agent, float now) => Read(index, agent, now, _fearPercent);

    /// <summary>The melee damage percent lost by <paramref name="agent"/> while shaken at <paramref name="now"/>, or zero. Any thread: one flag, then a lock-free read.</summary>
    public float ReadMelee(int index, TAgent? agent, float now) => Read(index, agent, now, _meleePercent);

    /// <summary>
    /// Sets <paramref name="agent"/> Unsteadied for <paramref name="seconds"/>, followed by <see cref="EffectLimits.UnsteadyCalmSeconds"/> calm seconds.
    /// Returns false and changes nothing when he is already shaken or calm, or any input is out of range. Main thread.
    /// </summary>
    public bool Set(int index, TAgent agent, float fearPercent, float meleePercent, float seconds, float now)
    {
        if ((uint)index >= Slots || agent == null || !IsPositive(seconds) || float.IsNaN(now) || float.IsInfinity(now)
            || float.IsNaN(fearPercent) || float.IsInfinity(fearPercent) || fearPercent < 0f
            || float.IsNaN(meleePercent) || float.IsInfinity(meleePercent) || meleePercent < 0f)
            return false;
        if (ReferenceEquals(_owner[index], agent) && now < _end[index])
            return false;
        var end = now + seconds + EffectLimits.UnsteadyCalmSeconds;
        var version = _version[index];
        Volatile.Write(ref _version[index], version + 1);
        Thread.MemoryBarrier();
        _owner[index] = agent;
        _fearPercent[index] = fearPercent;
        _meleePercent[index] = meleePercent;
        _end[index] = end;
        Volatile.Write(ref _version[index], version + 2);
        _any = true;
        return true;
    }

    /// <summary>The melee damage percent lost by <paramref name="agent"/> and the shaken seconds left at <paramref name="now"/>. Main thread.</summary>
    public bool TryHeld(int index, TAgent? agent, float now, out float meleePercent, out float left)
    {
        if (!_any || (uint)index >= Slots || agent == null || !ReferenceEquals(_owner[index], agent))
        {
            meleePercent = 0f;
            left = 0f;
            return false;
        }
        var shakenUntil = _end[index] - EffectLimits.UnsteadyCalmSeconds;
        if (!(now < shakenUntil))
        {
            meleePercent = 0f;
            left = 0f;
            return false;
        }
        meleePercent = _meleePercent[index];
        left = shakenUntil - now;
        return true;
    }

    /// <summary>
    /// Ends <paramref name="agent"/>'s shaken phase early at <paramref name="now"/> under the seqlock (#1760), keeping
    /// the <see cref="EffectLimits.UnsteadyCalmSeconds"/> calm window (<c>_end = now + 4</c>) so nearby cavalry cannot
    /// re-unsteady him on the next frame. Returns false when he is not shaken (including during his calm window). Main thread.
    /// </summary>
    public bool EndShaken(int index, TAgent? agent, float now)
    {
        if (!_any || (uint)index >= Slots || agent == null || float.IsNaN(now) || float.IsInfinity(now))
            return false;
        if (!ReferenceEquals(_owner[index], agent))
            return false;
        var shakenUntil = _end[index] - EffectLimits.UnsteadyCalmSeconds;
        if (!(now < shakenUntil))
            return false;
        var end = now + EffectLimits.UnsteadyCalmSeconds;
        if (now < end - EffectLimits.UnsteadyCalmSeconds)
            end -= Math.Max(1e-6f, (end - EffectLimits.UnsteadyCalmSeconds - now) * 2f);
        var version = _version[index];
        Volatile.Write(ref _version[index], version + 1);
        Thread.MemoryBarrier();
        _fearPercent[index] = 0f;
        _meleePercent[index] = 0f;
        _end[index] = end;
        Volatile.Write(ref _version[index], version + 2);
        return true;
    }

    /// <summary>Forgets every entry and lets every agent go. The version numbers stay, so none comes twice and a reader across a clear and a new write sees the change. Main thread.</summary>
    public void Clear()
    {
        _any = false;
        Array.Clear(_owner, 0, Slots);
        Array.Clear(_fearPercent, 0, Slots);
        Array.Clear(_meleePercent, 0, Slots);
        Array.Clear(_end, 0, Slots);
    }

    private float Read(int index, TAgent? agent, float now, float[] values)
    {
        if (!_any || (uint)index >= Slots || agent == null)
            return 0f;
        var version = Volatile.Read(ref _version[index]);
        if ((version & 1) != 0 || !(now < _end[index] - EffectLimits.UnsteadyCalmSeconds) || !ReferenceEquals(_owner[index], agent))
            return 0f;
        var value = values[index];
        Thread.MemoryBarrier();
        return version == Volatile.Read(ref _version[index]) ? value : 0f;
    }

    private static bool IsPositive(float value) => value > 0f && !float.IsInfinity(value);
}
