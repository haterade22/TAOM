using System;
using System.Collections.Generic;
using System.Threading;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// What the reckless beast store asks of the engine on the main thread, so every rule lives in a pure generic class without engine types.
/// </summary>
public interface IRecklessWorld<in TAgent>
    where TAgent : class
{
    /// <summary>True when the agent is live, human, on foot, AI-controlled by this peer, not the player, and still occupies his slot.</summary>
    bool CanAffect(TAgent agent);

    /// <summary>True when the agent is alive and still occupies his engine slot, so his flag and stats may be restored even if the player now drives him.</summary>
    bool IsLiveOccupant(TAgent agent);

    /// <summary>True when the killer and the fallen victim belong to hostile teams.</summary>
    bool AreEnemies(TAgent killer, TAgent victim);

    float MoraleOf(TAgent agent);

    void AddMorale(TAgent agent, float amount);

    bool CanBeInGroup(TAgent agent);

    void SetCanBeInGroup(TAgent agent, bool value);

    void UpdateStats(TAgent agent);

    /// <summary>True while a wall battle's creature siege role drives creatures, so the group flag stays untouched.</summary>
    bool KeepOrders { get; }

    bool IsOnPlayerTeam(TAgent agent);

    void Announce(TAgent agent);
}

/// <summary>One currently reckless agent in the published immutable snapshot read by off-thread damage and stat hooks.</summary>
public readonly struct RecklessEntry<TAgent>
    where TAgent : class
{
    public RecklessEntry(TAgent agent, int index, float damagePercent, float swingPercent)
    {
        Agent = agent;
        Index = index;
        DamagePercent = damagePercent;
        SwingPercent = swingPercent;
    }

    public TAgent Agent { get; }

    public int Index { get; }

    public float DamagePercent { get; }

    public float SwingPercent { get; }
}

/// <summary>
/// Pure mission-time state for fearless beasts with <c>reckless</c>. Off-thread kill callbacks call <see cref="PostKill"/> into a fixed inbox under a lock; the main thread calls <see cref="Frame"/>
/// to apply morale gains, roll starts with a private generator, cap stat rebuilds to at most one start and one end per frame, manage calm windows, and publish an immutable array of active beasts
/// via one volatile reference for lock-free, allocation-free damage and stat reads.
/// </summary>
public sealed class RecklessStore<TAgent>
    where TAgent : class
{
    public const int InboxSize = 256;

    public const float MessageCooldownSeconds = 20f;

    private readonly KillNote[] _inbox = new KillNote[InboxSize];
    private readonly KillNote[] _drained = new KillNote[InboxSize];
    private readonly List<ActiveEntry> _active = new List<ActiveEntry>();
    private readonly List<PendingStart> _pendingStarts = new List<PendingStart>();
    private readonly List<CalmEntry> _calm = new List<CalmEntry>();
    private readonly object _gate = new object();
    private readonly Random _random = new Random();
    private readonly Func<float> _roll;

    private int _pending;
    private float _nextMessageAt = float.NegativeInfinity;
    private volatile bool _stoodDown;
    private volatile RecklessEntry<TAgent>[] _published = Array.Empty<RecklessEntry<TAgent>>();

    public RecklessStore(Func<float>? roll = null)
    {
        _roll = roll ?? (() => (float)_random.NextDouble());
    }

    public long Kills { get; private set; }

    public double MoraleGiven { get; private set; }

    public long Rolls { get; private set; }

    public long Started { get; private set; }

    public long Extended { get; private set; }

    public long Ended { get; private set; }

    public long KeptOrders { get; private set; }

    public int ActiveCount => _active.Count;

    public bool StoodDown => _stoodDown;

    public bool HasWork => Volatile.Read(ref _pending) > 0 || _active.Count > 0 || _pendingStarts.Count > 0 || _calm.Count > 0;

    /// <summary>Effective reckless start chance from the trait's chance and the beast's morale after the kill gain, held to <see cref="EffectLimits.RecklessChanceMax"/>.</summary>
    public static float StartChance(float baseChance, float morale)
    {
        if (!(baseChance > 0f) || !(morale > 0f))
            return 0f;
        var clampedMorale = Math.Min(100f, morale);
        return Math.Min(EffectLimits.RecklessChanceMax, baseChance * (clampedMorale / 100f));
    }

    /// <summary>Posts a beast's enemy human kill from any thread. Returns false when stood down, invalid, or the inbox is full.</summary>
    public bool PostKill(TAgent? killer, int killerIndex, TAgent? victim, RecklessTrait? trait)
    {
        if (_stoodDown || killer == null || victim == null || trait == null)
            return false;
        lock (_gate)
        {
            if (_stoodDown || _pending >= InboxSize)
                return false;
            _inbox[_pending++] = new KillNote(killer, killerIndex, victim, trait);
            return true;
        }
    }

    /// <summary>Lock-free, allocation-free damage percent read for any thread; checks both index and object identity so a reused slot never matches.</summary>
    public float DamagePercentOf(int index, TAgent? agent)
    {
        if (agent == null)
            return 0f;
        var snapshot = _published;
        for (var i = 0; i < snapshot.Length; i++)
        {
            if (snapshot[i].Index == index && ReferenceEquals(snapshot[i].Agent, agent))
                return snapshot[i].DamagePercent;
        }
        return 0f;
    }

    /// <summary>Lock-free, allocation-free swing speed percent read for any thread; checks both index and object identity so a reused slot never matches.</summary>
    public float SwingPercentOf(int index, TAgent? agent)
    {
        if (agent == null)
            return 0f;
        var snapshot = _published;
        for (var i = 0; i < snapshot.Length; i++)
        {
            if (snapshot[i].Index == index && ReferenceEquals(snapshot[i].Agent, agent))
                return snapshot[i].SwingPercent;
        }
        return 0f;
    }

    /// <summary>Main-thread frame step: ends expired or non-affectable entries (at most one stat rebuild), runs at most one waiting start, then drains the kill inbox.</summary>
    public void Frame(float now, IRecklessWorld<TAgent> world)
    {
        if (_stoodDown)
            return;
        ProcessEnds(now, world);
        var startsDone = ProcessPendingStarts(now, world);
        ProcessKills(now, world, ref startsDone);
        PruneCalm(now);
    }

    /// <summary>Ends every active reckless beast immediately, restoring flags and stats on every living occupant. Used at mission end and during stand-down.</summary>
    public void ReleaseAll(IRecklessWorld<TAgent> world, Action<Exception>? onRestoreError = null)
    {
        _published = Array.Empty<RecklessEntry<TAgent>>();
        _pendingStarts.Clear();
        if (_active.Count == 0)
            return;
        var snapshot = _active.ToArray();
        _active.Clear();
        for (var i = 0; i < snapshot.Length; i++)
        {
            var entry = snapshot[i];
            try
            {
                if (!world.IsLiveOccupant(entry.Agent))
                    continue;
                if (entry.ClearedGroupFlag)
                    world.SetCanBeInGroup(entry.Agent, true);
                world.UpdateStats(entry.Agent);
            }
            catch (Exception ex)
            {
                if (onRestoreError == null)
                    throw;
                onRestoreError(ex);
            }
        }
    }

    /// <summary>Stands down for the remainder of the mission, drops queued kills, and restores flags and stats on every living occupant.</summary>
    public void StandDown(IRecklessWorld<TAgent> world, Action<Exception>? onRestoreError = null)
    {
        _stoodDown = true;
        lock (_gate)
        {
            Array.Clear(_inbox, 0, _pending);
            _pending = 0;
        }
        ReleaseAll(world, onRestoreError);
    }

    public void Clear()
    {
        _stoodDown = false;
        _published = Array.Empty<RecklessEntry<TAgent>>();
        lock (_gate)
        {
            Array.Clear(_inbox, 0, _inbox.Length);
            _pending = 0;
        }
        Array.Clear(_drained, 0, _drained.Length);
        _active.Clear();
        _pendingStarts.Clear();
        _calm.Clear();
        _nextMessageAt = float.NegativeInfinity;
        Kills = 0;
        MoraleGiven = 0d;
        Rolls = 0;
        Started = 0;
        Extended = 0;
        Ended = 0;
        KeptOrders = 0;
    }

    private void ProcessEnds(float now, IRecklessWorld<TAgent> world)
    {
        var endsDone = 0;
        var changed = false;
        for (var i = _active.Count - 1; i >= 0; i--)
        {
            var entry = _active[i];
            if (world.CanAffect(entry.Agent))
                continue;
            if (!world.IsLiveOccupant(entry.Agent))
            {
                _active.RemoveAt(i);
                Ended++;
                changed = true;
                continue;
            }
            if (endsDone >= 1)
                continue;
            EndLive(i, entry, now, world);
            endsDone++;
            changed = false;
        }
        if (changed)
            Publish();
        if (endsDone >= 1)
            return;
        for (var i = 0; i < _active.Count; i++)
        {
            var entry = _active[i];
            if (now < entry.EndsAt)
                continue;
            EndLive(i, entry, now, world);
            return;
        }
    }

    /// <summary>The flag goes back before the entry leaves the list, so a throw there leaves him for <see cref="ReleaseAll"/>. The stats follow the list, because their pass reads it.</summary>
    private void EndLive(int index, ActiveEntry entry, float now, IRecklessWorld<TAgent> world)
    {
        var live = world.IsLiveOccupant(entry.Agent);
        if (live && entry.ClearedGroupFlag)
            world.SetCanBeInGroup(entry.Agent, true);
        _active.RemoveAt(index);
        Publish();
        Ended++;
        if (entry.Trait.CalmSeconds > 0f)
            SetCalm(entry.Agent, now + entry.Trait.CalmSeconds);
        if (live)
            world.UpdateStats(entry.Agent);
    }

    private int ProcessPendingStarts(float now, IRecklessWorld<TAgent> world)
    {
        while (_pendingStarts.Count > 0)
        {
            var pending = _pendingStarts[0];
            _pendingStarts.RemoveAt(0);
            if (!world.CanAffect(pending.Agent) || IndexOfActive(pending.Agent) >= 0)
                continue;
            Start(pending.Agent, pending.Index, pending.Trait, now, pending.ExtraSeconds, world);
            return 1;
        }
        return 0;
    }

    private void ProcessKills(float now, IRecklessWorld<TAgent> world, ref int startsDone)
    {
        int count;
        lock (_gate)
        {
            count = _pending;
            if (count == 0)
                return;
            Array.Copy(_inbox, _drained, count);
            Array.Clear(_inbox, 0, count);
            _pending = 0;
        }
        try
        {
            for (var i = 0; i < count; i++)
                HandleKill(in _drained[i], now, world, ref startsDone);
        }
        finally
        {
            Array.Clear(_drained, 0, count);
        }
    }

    private void HandleKill(in KillNote note, float now, IRecklessWorld<TAgent> world, ref int startsDone)
    {
        if (!world.AreEnemies(note.Killer, note.Victim) || !world.CanAffect(note.Killer))
            return;
        Kills++;
        var before = world.MoraleOf(note.Killer);
        if (note.Trait.KillMorale > 0f)
            world.AddMorale(note.Killer, note.Trait.KillMorale);
        var after = world.MoraleOf(note.Killer);
        if (after > before)
            MoraleGiven += after - before;

        var activeIndex = IndexOfActive(note.Killer);
        if (activeIndex >= 0)
        {
            var entry = _active[activeIndex];
            if (entry.Trait.KillSeconds > 0f)
            {
                var cap = entry.StartedAt + entry.Trait.MaxSeconds;
                var nextEnd = Math.Min(cap, entry.EndsAt + entry.Trait.KillSeconds);
                if (nextEnd > entry.EndsAt)
                {
                    entry.EndsAt = nextEnd;
                    _active[activeIndex] = entry;
                    Extended++;
                }
            }
            return;
        }

        var pendingIndex = IndexOfPending(note.Killer);
        if (pendingIndex >= 0)
        {
            var pending = _pendingStarts[pendingIndex];
            if (pending.Trait.KillSeconds > 0f)
            {
                var maxExtra = Math.Max(0f, pending.Trait.MaxSeconds - pending.Trait.Seconds);
                var nextExtra = Math.Min(maxExtra, pending.ExtraSeconds + pending.Trait.KillSeconds);
                if (nextExtra > pending.ExtraSeconds)
                {
                    pending.ExtraSeconds = nextExtra;
                    _pendingStarts[pendingIndex] = pending;
                    Extended++;
                }
            }
            return;
        }

        if (InCalm(note.Killer, now))
            return;

        var chance = StartChance(note.Trait.Chance, after);
        var roll = _roll();
        Rolls++;
        if (!(chance > 0f && roll < chance))
            return;
        if (startsDone < 1)
        {
            Start(note.Killer, note.KillerIndex, note.Trait, now, 0f, world);
            startsDone++;
        }
        else
        {
            _pendingStarts.Add(new PendingStart(note.Killer, note.KillerIndex, note.Trait, 0f));
        }
    }

    private void Start(TAgent agent, int index, RecklessTrait trait, float now, float extraSeconds, IRecklessWorld<TAgent> world)
    {
        var clearedGroupFlag = false;
        var keepsOrders = world.KeepOrders;
        if (keepsOrders)
        {
            KeptOrders++;
        }
        else if (world.CanBeInGroup(agent))
        {
            world.SetCanBeInGroup(agent, false);
            clearedGroupFlag = true;
        }
        var endsAt = Math.Min(now + trait.MaxSeconds, now + trait.Seconds + extraSeconds);
        _active.Add(new ActiveEntry(agent, index, trait, now, endsAt, clearedGroupFlag));
        Publish();
        Started++;
        world.UpdateStats(agent);
        if (!keepsOrders && world.IsOnPlayerTeam(agent) && now >= _nextMessageAt)
        {
            _nextMessageAt = now + MessageCooldownSeconds;
            world.Announce(agent);
        }
    }

    private void Publish()
    {
        if (_active.Count == 0)
        {
            _published = Array.Empty<RecklessEntry<TAgent>>();
            return;
        }
        var next = new RecklessEntry<TAgent>[_active.Count];
        for (var i = 0; i < next.Length; i++)
        {
            var entry = _active[i];
            next[i] = new RecklessEntry<TAgent>(entry.Agent, entry.Index, entry.Trait.DamagePercent, entry.Trait.SwingPercent);
        }
        _published = next;
    }

    private int IndexOfActive(TAgent agent)
    {
        for (var i = 0; i < _active.Count; i++)
            if (ReferenceEquals(_active[i].Agent, agent))
                return i;
        return -1;
    }

    private int IndexOfPending(TAgent agent)
    {
        for (var i = 0; i < _pendingStarts.Count; i++)
            if (ReferenceEquals(_pendingStarts[i].Agent, agent))
                return i;
        return -1;
    }

    private bool InCalm(TAgent agent, float now)
    {
        for (var i = 0; i < _calm.Count; i++)
            if (ReferenceEquals(_calm[i].Agent, agent))
                return now < _calm[i].Until;
        return false;
    }

    private void SetCalm(TAgent agent, float until)
    {
        for (var i = 0; i < _calm.Count; i++)
        {
            if (ReferenceEquals(_calm[i].Agent, agent))
            {
                _calm[i] = new CalmEntry(agent, until);
                return;
            }
        }
        _calm.Add(new CalmEntry(agent, until));
    }

    private void PruneCalm(float now)
    {
        for (var i = _calm.Count - 1; i >= 0; i--)
            if (now >= _calm[i].Until)
                _calm.RemoveAt(i);
    }

    private readonly struct KillNote
    {
        public KillNote(TAgent killer, int killerIndex, TAgent victim, RecklessTrait trait)
        {
            Killer = killer;
            KillerIndex = killerIndex;
            Victim = victim;
            Trait = trait;
        }

        public TAgent Killer { get; }

        public int KillerIndex { get; }

        public TAgent Victim { get; }

        public RecklessTrait Trait { get; }
    }

    private struct ActiveEntry
    {
        public ActiveEntry(TAgent agent, int index, RecklessTrait trait, float startedAt, float endsAt, bool clearedGroupFlag)
        {
            Agent = agent;
            Index = index;
            Trait = trait;
            StartedAt = startedAt;
            EndsAt = endsAt;
            ClearedGroupFlag = clearedGroupFlag;
        }

        public TAgent Agent { get; }

        public int Index { get; }

        public RecklessTrait Trait { get; }

        public float StartedAt { get; }

        public float EndsAt { get; set; }

        public bool ClearedGroupFlag { get; }
    }

    private struct PendingStart
    {
        public PendingStart(TAgent agent, int index, RecklessTrait trait, float extraSeconds)
        {
            Agent = agent;
            Index = index;
            Trait = trait;
            ExtraSeconds = extraSeconds;
        }

        public TAgent Agent { get; }

        public int Index { get; }

        public RecklessTrait Trait { get; }

        public float ExtraSeconds { get; set; }
    }

    private readonly struct CalmEntry
    {
        public CalmEntry(TAgent agent, float until)
        {
            Agent = agent;
            Until = until;
        }

        public TAgent Agent { get; }

        public float Until { get; }
    }
}
