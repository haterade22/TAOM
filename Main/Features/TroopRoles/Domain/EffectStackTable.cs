using System;
using System.Threading;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>Outcome of <see cref="EffectStackTable{TAgent}.Add"/>: refused by invalid input or a stronger running stack, renewed on a running stack, or started fresh.</summary>
public enum EffectStackAddResult
{
    Refused,
    Renewed,
    Started,
}

/// <summary>
/// The stacks of one role effect (#1690, docs/features/role-effects.md): one value for each victim. A hit adds its step up to its own cap and refreshes the time.
/// A hit whose cap is under the value already there never raises or lowers it. It keeps the stack alive when its cap is at least <see cref="KeepsFrom"/> of the value, and changes nothing below that: a weak source does not
/// keep a strong stack alive. The whole stack goes when its time runs out. The main thread is the only writer; the damage thread reads the
/// armour stack with a few array reads, no lock and no allocation. The slot rule is <see cref="AuraBoostTable{TKey}"/>'s: keyed by the engine's agent index
/// beside the agent object, because the engine hands an index on, with a version that is odd while a write is in flight.
/// </summary>
public sealed class EffectStackTable<TAgent>
    where TAgent : class
{
    public const int Slots = 1 << AuraBoostTable<object>.AgentIndexBits;

    /// <summary>
    /// The share of the value held from which a lower cap still refreshes the time. Without it the archers of a man whose career gives them a higher cap (5.4) shut out the hits of the plain archers beside them (4.5), the stack ran out and
    /// began again, and the mixed army drained up to 5 percent less than with no career at all. The specialty tiers of a culture mix caps in the same way, so it acts in every battle, a Custom Battle included.
    /// </summary>
    public const float KeepsFrom = 0.75f;

    private readonly TAgent?[] _owner = new TAgent?[Slots];
    private readonly float[] _value = new float[Slots];
    private readonly float[] _until = new float[Slots];
    private readonly int[] _version = new int[Slots];

    /// <summary>
    /// One hit on <paramref name="agent"/>. Returns <see cref="EffectStackAddResult.Started"/> for a new stack, <see cref="EffectStackAddResult.Renewed"/> when a running stack
    /// was raised or refreshed, or <see cref="EffectStackAddResult.Refused"/> when the input was invalid or a stronger running stack shut it out. Main thread.
    /// </summary>
    public EffectStackAddResult Add(int index, TAgent agent, float step, float cap, float seconds, float now)
    {
        if ((uint)index >= Slots || agent == null || !IsPositive(step) || !IsPositive(cap) || !IsPositive(seconds) || float.IsNaN(now) || float.IsInfinity(now))
            return EffectStackAddResult.Refused;
        var running = ReferenceEquals(_owner[index], agent) && now < _until[index];
        var held = running ? _value[index] : 0f;
        if (cap < held * KeepsFrom)
            return EffectStackAddResult.Refused;
        var until = now + seconds;
        var version = _version[index];
        Volatile.Write(ref _version[index], version + 1);
        Thread.MemoryBarrier();
        _owner[index] = agent;
        _value[index] = Math.Max(held, Math.Min(held + step, cap));
        _until[index] = running ? Math.Max(_until[index], until) : until;
        Volatile.Write(ref _version[index], version + 2);
        return running ? EffectStackAddResult.Renewed : EffectStackAddResult.Started;
    }

    /// <summary>The stack <paramref name="agent"/> has at <paramref name="now"/>, or zero: none, run out, another agent's, a write in flight, or no time. Any thread.</summary>
    public float Read(int index, TAgent? agent, float now)
    {
        if ((uint)index >= Slots || agent == null)
            return 0f;
        var version = Volatile.Read(ref _version[index]);
        if ((version & 1) != 0 || !(now < _until[index]) || !ReferenceEquals(_owner[index], agent))
            return 0f;
        var value = _value[index];
        Thread.MemoryBarrier();
        return version == Volatile.Read(ref _version[index]) ? value : 0f;
    }

    /// <summary>The stack <paramref name="agent"/> has at <paramref name="now"/> and the seconds it still runs. Main thread.</summary>
    public bool TryHeld(int index, TAgent? agent, float now, out float value, out float left)
    {
        value = Read(index, agent, now);
        left = value > 0f ? _until[index] - now : 0f;
        return value > 0f;
    }

    /// <summary>The last stack written at this index, run out or not: its agent (null for none), its value and when it runs out. Main thread.</summary>
    public TAgent? Peek(int index, out float value, out float until)
    {
        value = _value[index];
        until = _until[index];
        return _owner[index];
    }

    /// <summary>
    /// Ends <paramref name="agent"/>'s active stack early at <paramref name="now"/> under the seqlock, keeping the owner
    /// reference intact so <see cref="SlowStacks{TAgent}.Refresh"/> can still rebuild the mount's engine speed.
    /// Returns false when the index is out of range, belongs to another agent, or is already expired. Main thread.
    /// </summary>
    public bool Expire(int index, TAgent? agent, float now)
    {
        if ((uint)index >= Slots || agent == null || float.IsNaN(now) || float.IsInfinity(now))
            return false;
        if (!ReferenceEquals(_owner[index], agent) || !(now < _until[index]))
            return false;
        var version = _version[index];
        Volatile.Write(ref _version[index], version + 1);
        Thread.MemoryBarrier();
        _value[index] = 0f;
        _until[index] = float.NegativeInfinity;
        Volatile.Write(ref _version[index], version + 2);
        return true;
    }

    /// <summary>Forgets every stack and lets every agent go. Main thread, with no reader in flight: the mission has ended.</summary>
    public void Clear()
    {
        Array.Clear(_owner, 0, Slots);
        Array.Clear(_value, 0, Slots);
        Array.Clear(_until, 0, Slots);
    }

    private static bool IsPositive(float value) => value > 0f && !float.IsInfinity(value);
}
