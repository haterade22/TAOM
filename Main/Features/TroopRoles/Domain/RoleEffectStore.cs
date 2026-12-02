using System;
using System.Threading;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>What the role effects ask of the engine, one question at a time, so that the store names no engine type and every rule has a plain test.</summary>
public interface IRoleEffectWorld<in TAgent>
    where TAgent : class
{
    /// <summary>True when the agent still holds his slot and is alive, a man, one this peer may change, and mortal.</summary>
    bool CanAffect(TAgent agent);

    /// <summary>True when the two fight on sides that are at war: a blow that strays into a friend leaves nothing on him.</summary>
    bool AreEnemies(TAgent attacker, TAgent victim);

    float HealthOf(TAgent agent);

    /// <summary>Writes the health through the engine's own setter: no blow, no hit reaction, no kill credit.</summary>
    void SetHealth(TAgent agent, float health);
}

/// <summary>
/// The effects a hit leaves on its victim (#1690, docs/features/role-effects.md): a bleed, and dents in his armour that every attacker then hits through. The engine's
/// hit callback runs on a thread native chooses, so it only <see cref="Post"/>s into a small inbox under a lock. <see cref="Frame"/>, on the main thread, pays each bleed
/// once a second and then moves the hits into the stacks (<see cref="EffectStackTable{TAgent}"/>), so a hit never takes the place of what its man still owes. Bleed never kills: no write takes a victim below one health. The engine's
/// health setter rounds a value up to a whole number, so a payment writes whole points and carries the fraction, and the last payment rounds it. Everything is
/// allocated once per process (about 130 KB) and emptied by <see cref="Clear"/> at the mission's end. A frame costs one clock write, two reads and, while somebody bleeds, one pass over the men who do.
/// </summary>
public sealed class RoleEffectStore<TAgent>
    where TAgent : class
{
    /// <summary>The hits one frame can hold. A frame of a thousand soldiers has a few; a hit past the last place is dropped and counted.</summary>
    public const int InboxSize = 256;

    /// <summary>Seconds between two payments of one man's bleed.</summary>
    public const float BleedInterval = 1f;

    /// <summary>The longest time one payment may cover: a frame that ran long does not pay a whole bleed at once.</summary>
    public const float MaxElapsedSeconds = 2f;

    private readonly EffectStackTable<TAgent> _bleeds = new EffectStackTable<TAgent>();
    private readonly EffectStackTable<TAgent> _sunders = new EffectStackTable<TAgent>();
    private readonly Hit[] _inbox = new Hit[InboxSize];
    private readonly Hit[] _drained = new Hit[InboxSize];
    private readonly object _gate = new object();

    /// <summary>The indices of the men who bleed, packed, and for each index whether it is listed, when he last paid and the fraction he still owes.</summary>
    private readonly int[] _bleeding = new int[EffectStackTable<TAgent>.Slots];
    private readonly bool[] _listed = new bool[EffectStackTable<TAgent>.Slots];
    private readonly float[] _paidTo = new float[EffectStackTable<TAgent>.Slots];
    private readonly float[] _carry = new float[EffectStackTable<TAgent>.Slots];

    private int _pending;
    private float _now;
    private volatile bool _stoodDown;
    private volatile bool _anySunder;
    private long _hits;
    private long _dropped;

    /// <summary>Hits taken into the inbox.</summary>
    public long Hits => Interlocked.Read(ref _hits);

    /// <summary>Hits lost to a full inbox.</summary>
    public long Dropped => Interlocked.Read(ref _dropped);

    /// <summary>True when a frame has something to do: a hit to move in, or a man who bleeds. Main thread.</summary>
    public bool HasWork => Volatile.Read(ref _pending) > 0 || Bleeding > 0;

    /// <summary>The men who bleed now. Main thread, like every count below.</summary>
    public int Bleeding { get; private set; }

    /// <summary>Bleeds started: a further hit on a man who bleeds is not counted.</summary>
    public long BleedVictims { get; private set; }

    /// <summary>Payments that lowered a health.</summary>
    public long BleedTicks { get; private set; }

    /// <summary>The total health the payments removed, as the engine's setter kept it.</summary>
    public double BleedHealth { get; private set; }

    /// <summary>The highest bleed any man had, in health a second.</summary>
    public float MaxBleed { get; private set; }

    /// <summary>Armour stacks started.</summary>
    public long SunderVictims { get; private set; }

    /// <summary>The highest share of armour any man lost, in percent.</summary>
    public float MaxSunder { get; private set; }

    /// <summary>True after <see cref="StandDown"/>, until the next <see cref="Clear"/>.</summary>
    public bool StoodDown => _stoodDown;

    /// <summary>
    /// A hit that leaves a bleed, a dent or both on <paramref name="agent"/>. Any thread; one lock around a few stores, no engine call. False, and nothing kept, for a hit that
    /// leaves nothing, no agent, an index the tables cannot hold, a store that stood down, and a full inbox (which counts as dropped).
    /// </summary>
    public bool Post(TAgent attacker, TAgent agent, int index, StackTrait? bleed, StackTrait? sunder)
    {
        if ((bleed == null && sunder == null) || attacker == null || agent == null || (uint)index >= EffectStackTable<TAgent>.Slots || _stoodDown)
            return false;
        lock (_gate)
        {
            if (_pending >= InboxSize)
            {
                Interlocked.Increment(ref _dropped);
                return false;
            }
            _inbox[_pending] = new Hit(attacker, agent, index, bleed, sunder);
            Volatile.Write(ref _pending, _pending + 1);
        }
        Interlocked.Increment(ref _hits);
        return true;
    }

    /// <summary>The percent of his armour this man has lost now, zero for nearly everybody. Any thread: one flag, then a lock-free read.</summary>
    public float SunderOf(int index, TAgent? agent) => _anySunder ? _sunders.Read(index, agent, Volatile.Read(ref _now)) : 0f;

    /// <summary>One frame of the battle. Main thread.</summary>
    public void Frame(float now, IRoleEffectWorld<TAgent> world)
    {
        Volatile.Write(ref _now, now);
        for (var i = Bleeding - 1; i >= 0; i--)
            if (!Pay(_bleeding[i], now, world))
                StopBleeding(i);
        if (Volatile.Read(ref _pending) > 0)
            Drain(now, world);
    }

    /// <summary>A frame threw: every victim is let go, the counts stay for the check line, and no further hit is taken this mission. Main thread.</summary>
    public void StandDown()
    {
        _stoodDown = true;
        Forget();
    }

    /// <summary>Forgets every hit, stack and count and lets every agent go: nothing of one mission reaches the next. Main thread.</summary>
    public void Clear()
    {
        Forget();
        Interlocked.Exchange(ref _hits, 0);
        Interlocked.Exchange(ref _dropped, 0);
        BleedVictims = BleedTicks = SunderVictims = 0;
        BleedHealth = 0d;
        MaxBleed = MaxSunder = 0f;
        _stoodDown = false;
    }

    private void Forget()
    {
        _anySunder = false;
        lock (_gate)
        {
            Array.Clear(_inbox, 0, InboxSize);
            Volatile.Write(ref _pending, 0);
        }
        Array.Clear(_drained, 0, InboxSize);
        Array.Clear(_listed, 0, _listed.Length);
        Bleeding = 0;
        _bleeds.Clear();
        _sunders.Clear();
    }

    private void Drain(float now, IRoleEffectWorld<TAgent> world)
    {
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
            var hit = _drained[i];
            _drained[i] = default;
            if (!world.CanAffect(hit.Agent!) || !world.AreEnemies(hit.Attacker!, hit.Agent!))
                continue;
            if (hit.Bleed != null)
                AddBleed(in hit, hit.Bleed, now);
            if (hit.Sunder != null)
                AddSunder(in hit, hit.Sunder, now);
        }
    }

    /// <summary>The payment clock starts with the stack, and again for a man who bleeds but left the list while he could not be touched (a soldier the player drove for a moment).</summary>
    private void AddBleed(in Hit hit, StackTrait trait, float now)
    {
        var started = _bleeds.Add(hit.Index, hit.Agent!, trait.Step, trait.Cap, trait.Seconds, now);
        if (started)
            BleedVictims++;
        if (started || !_listed[hit.Index])
        {
            _paidTo[hit.Index] = now;
            _carry[hit.Index] = 0f;
        }
        if (!_listed[hit.Index])
        {
            _listed[hit.Index] = true;
            _bleeding[Bleeding++] = hit.Index;
        }
        MaxBleed = Math.Max(MaxBleed, _bleeds.Read(hit.Index, hit.Agent, now));
    }

    private void AddSunder(in Hit hit, StackTrait trait, float now)
    {
        if (_sunders.Add(hit.Index, hit.Agent!, trait.Step, trait.Cap, trait.Seconds, now))
            SunderVictims++;
        MaxSunder = Math.Max(MaxSunder, _sunders.Read(hit.Index, hit.Agent, now));
        _anySunder = true;
    }

    /// <summary>Pays for the time since the last payment when a second has passed or the bleed has ended. False when the man stops bleeding.</summary>
    private bool Pay(int index, float now, IRoleEffectWorld<TAgent> world)
    {
        var agent = _bleeds.Peek(index, out var rate, out var until);
        var ended = !(now < until);
        if (!ended && now - _paidTo[index] < BleedInterval)
            return true;
        if (agent == null || !world.CanAffect(agent))
            return false;
        var health = world.HealthOf(agent);
        if (!(health >= 1f))
            return false;
        var owed = _carry[index] + rate * Math.Max(0f, Math.Min(MaxElapsedSeconds, Math.Min(now, until) - _paidTo[index]));
        var whole = (float)(ended ? Math.Round(owed) : Math.Floor(owed));
        _carry[index] = owed - whole;
        _paidTo[index] = now;
        var left = Math.Max(1f, health - whole);
        if (left < health)
        {
            world.SetHealth(agent, left);
            var removed = health - world.HealthOf(agent);
            if (removed > 0f)
            {
                BleedTicks++;
                BleedHealth += removed;
            }
        }
        return !ended;
    }

    /// <summary>Takes the man at this place of the list off it: the last one fills his place.</summary>
    private void StopBleeding(int place)
    {
        _listed[_bleeding[place]] = false;
        _bleeding[place] = _bleeding[--Bleeding];
    }

    private readonly struct Hit
    {
        public Hit(TAgent attacker, TAgent agent, int index, StackTrait? bleed, StackTrait? sunder)
        {
            Attacker = attacker;
            Agent = agent;
            Index = index;
            Bleed = bleed;
            Sunder = sunder;
        }

        public TAgent? Attacker { get; }

        public TAgent? Agent { get; }

        public int Index { get; }

        public StackTrait? Bleed { get; }

        public StackTrait? Sunder { get; }
    }
}
