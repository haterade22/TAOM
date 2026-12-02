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

    /// <summary>The man's morale, or below zero for one who already runs or has none.</summary>
    float MoraleOf(TAgent agent);

    /// <summary>What this much fear takes from this man: less for his rank, and by his race and his role.</summary>
    float MoraleLossOf(TAgent agent, float fear);

    void LowerMorale(TAgent agent, float by);
}

/// <summary>
/// The effects a hit leaves on its victim (#1690, docs/features/role-effects.md): a bleed, dents in his armour that every attacker then hits through, and a drain on his morale. The engine's
/// hit callback runs on a thread native chooses, so it only <see cref="Post"/>s into a small inbox under a lock. <see cref="Frame"/>, on the main thread, takes each bleed and each drain
/// once a second (<see cref="PaidStacks{TAgent}"/>) and then moves the hits into the stacks, so a hit never takes the place of what its man still owes. Everything is
/// allocated once per process (about 190 KB) and emptied by <see cref="Clear"/> at the mission's end. A frame costs one clock write, a few reads and one pass each over the men who bleed and the men who are shaken.
/// </summary>
public sealed class RoleEffectStore<TAgent>
    where TAgent : class
{
    /// <summary>The hits one frame can hold. A frame of a thousand soldiers has a few; a hit past the last place is dropped and counted.</summary>
    public const int InboxSize = 256;

    private readonly BleedStacks<TAgent> _bleeds = new BleedStacks<TAgent>();
    private readonly MoraleStacks<TAgent> _fears = new MoraleStacks<TAgent>();
    private readonly EffectStackTable<TAgent> _sunders = new EffectStackTable<TAgent>();
    private readonly Hit[] _inbox = new Hit[InboxSize];
    private readonly Hit[] _drained = new Hit[InboxSize];
    private readonly object _gate = new object();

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

    /// <summary>True when a frame has something to do: a hit to move in, or a man who bleeds or is shaken. Main thread.</summary>
    public bool HasWork => Volatile.Read(ref _pending) > 0 || Bleeding > 0 || Shaken > 0;

    /// <summary>The men who bleed now. Main thread, like every count below.</summary>
    public int Bleeding => _bleeds.Paying;

    /// <summary>Bleeds started: a further hit on a man who bleeds is not counted.</summary>
    public long BleedVictims => _bleeds.Victims;

    /// <summary>Payments that lowered a health.</summary>
    public long BleedTicks => _bleeds.Payments;

    /// <summary>The total health the payments removed, as the engine's setter kept it.</summary>
    public double BleedHealth => _bleeds.Taken;

    /// <summary>The highest bleed any man had, in health a second.</summary>
    public float MaxBleed => _bleeds.Strongest;

    /// <summary>The men whose morale is drained now.</summary>
    public int Shaken => _fears.Paying;

    /// <summary>Morale drains started, counted as the bleeds are.</summary>
    public long MoraleVictims => _fears.Victims;

    /// <summary>Payments that lowered a morale.</summary>
    public long MoraleTicks => _fears.Payments;

    /// <summary>The total morale the payments took, after each man's rank, race and role.</summary>
    public double MoraleTaken => _fears.Taken;

    /// <summary>The strongest drain on any man, in morale a second before his rank lessens it.</summary>
    public float MaxMorale => _fears.Strongest;

    /// <summary>Armour stacks started.</summary>
    public long SunderVictims { get; private set; }

    /// <summary>The highest share of armour any man lost, in percent.</summary>
    public float MaxSunder { get; private set; }

    /// <summary>True after <see cref="StandDown"/>, until the next <see cref="Clear"/>.</summary>
    public bool StoodDown => _stoodDown;

    /// <summary>
    /// A hit that leaves a bleed, a dent, a drain on the morale or several of them on <paramref name="agent"/>. Any thread; one lock around a few stores, no engine call. False, and nothing kept, for a hit that
    /// leaves nothing, no agent, an index the tables cannot hold, a store that stood down, and a full inbox (which counts as dropped).
    /// </summary>
    public bool Post(TAgent attacker, TAgent agent, int index, StackTrait? bleed, StackTrait? sunder, StackTrait? morale = null)
    {
        if ((bleed == null && sunder == null && morale == null) || attacker == null || agent == null || (uint)index >= EffectStackTable<TAgent>.Slots || _stoodDown)
            return false;
        lock (_gate)
        {
            if (_pending >= InboxSize)
            {
                Interlocked.Increment(ref _dropped);
                return false;
            }
            _inbox[_pending] = new Hit(attacker, agent, index, bleed, sunder, morale);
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
        _bleeds.Pay(now, world);
        _fears.Pay(now, world);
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
        _bleeds.ResetCounts();
        _fears.ResetCounts();
        SunderVictims = 0;
        MaxSunder = 0f;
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
        _bleeds.Forget();
        _fears.Forget();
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
                _bleeds.Add(hit.Agent!, hit.Index, hit.Bleed, now);
            if (hit.Sunder != null)
                AddSunder(in hit, hit.Sunder, now);
            if (hit.Morale != null && world.MoraleOf(hit.Agent!) >= 0f)
                _fears.Add(hit.Agent!, hit.Index, hit.Morale, now);
        }
    }

    private void AddSunder(in Hit hit, StackTrait trait, float now)
    {
        if (_sunders.Add(hit.Index, hit.Agent!, trait.Step, trait.Cap, trait.Seconds, now))
            SunderVictims++;
        MaxSunder = Math.Max(MaxSunder, _sunders.Read(hit.Index, hit.Agent, now));
        _anySunder = true;
    }

    private readonly struct Hit
    {
        public Hit(TAgent attacker, TAgent agent, int index, StackTrait? bleed, StackTrait? sunder, StackTrait? morale)
        {
            Attacker = attacker;
            Agent = agent;
            Index = index;
            Bleed = bleed;
            Sunder = sunder;
            Morale = morale;
        }

        public TAgent? Attacker { get; }

        public TAgent? Agent { get; }

        public int Index { get; }

        public StackTrait? Bleed { get; }

        public StackTrait? Sunder { get; }

        public StackTrait? Morale { get; }
    }
}
