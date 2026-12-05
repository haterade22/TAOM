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

    /// <summary>True for this peer's own player agent, who has no morale to ask or write.</summary>
    bool IsPlayer(TAgent agent);

    /// <summary>True when the agent can be Unsteadied: on foot, not a mount and not of function beast.</summary>
    bool CanUnsteady(TAgent agent);

    float HealthOf(TAgent agent);

    /// <summary>Writes the health through the engine's own setter: no blow, no hit reaction, no kill credit.</summary>
    void SetHealth(TAgent agent, float health);

    /// <summary>The share of a bleed or a poison this man takes: the game's damage setting for the player, one for everybody else.</summary>
    float WoundShareOf(TAgent agent);

    /// <summary>The victim's poison resistance percent from his profile; below zero is a weakness.</summary>
    float PoisonPercentOf(TAgent agent);

    /// <summary>The man's morale, or below zero for one who already runs or has none.</summary>
    float MoraleOf(TAgent agent);

    /// <summary>What this much fear takes from this man: less for his rank, and by his race and his role.</summary>
    float MoraleLossOf(TAgent agent, float fear);

    void LowerMorale(TAgent agent, float by);

    /// <summary>True when the man stands on foot in an attached Shield Wall formation and either a shield stopped this missile or he holds a shield now.</summary>
    bool BehindShieldWall(TAgent man, bool shieldStoppedIt);

    /// <summary>True when this mount still holds its slot, is alive and is light enough to slow.</summary>
    bool CanSlow(TAgent mount);

    /// <summary>True when the mount still holds its slot and is alive, so the engine may build its stats.</summary>
    bool CanRebuild(TAgent mount);

    /// <summary>Has the engine build the mount's stats again; that pass reads the slow.</summary>
    void RebuildSpeed(TAgent mount);

    /// <summary>Counts one hit whose effect the victim took (started or renewed). Main thread.</summary>
    void CountUse(TAgent attacker, EffectMark mark);

    /// <summary>A hit started this effect on its victim; a renewal never calls it. Main thread.</summary>
    void EffectStarted(TAgent attacker, EffectMark mark);
}

/// <summary>
/// The effects a hit leaves on its victim (#1690, docs/features/role-effects.md): a bleed, a poison, dents in his armour that every attacker then hits through, a drain on his morale, an unsteadiness, and a slow on his mount. The engine's
/// hit callback runs on a thread native chooses, so it only <see cref="Post"/>s into a small inbox under a lock. <see cref="Frame"/>, on the main thread, takes each bleed, each poison and each drain
/// once a second (<see cref="PaidStacks{TAgent}"/>), then moves the hits into the stacks, so a hit never takes the place of what its man still owes, and last has the speed of slowed mounts
/// built again (<see cref="SlowStacks{TAgent}"/>). Everything is allocated once per process (about 5.5 MB) and emptied by <see cref="Clear"/> at the mission's end. A frame costs one clock write, a few reads and one pass each over the men who bleed, the men who are poisoned, the men who are shaken and the mounts that are slowed.
/// </summary>
public sealed class RoleEffectStore<TAgent>
    where TAgent : class
{
    /// <summary>The hits one frame can hold. A frame of a thousand soldiers has a few; a hit past the last place is dropped and counted.</summary>
    public const int InboxSize = 256;

    private readonly BleedStacks<TAgent> _bleeds = new BleedStacks<TAgent>();
    private readonly PoisonStacks<TAgent> _poisons = new PoisonStacks<TAgent>();
    private readonly MoraleStacks<TAgent> _fears = new MoraleStacks<TAgent>();
    private readonly EffectStackTable<TAgent> _sunders = new EffectStackTable<TAgent>();
    private readonly SlowStacks<TAgent> _slows = new SlowStacks<TAgent>();
    private readonly UnsteadyTable<TAgent> _unsteady = new UnsteadyTable<TAgent>();
    private readonly Hit[] _inbox = new Hit[InboxSize];
    private readonly Hit[] _drained = new Hit[InboxSize];
    /// <summary>The kinds one cleanse can end: wound, poison, dented armour, mount slow, morale drain, unsteady.</summary>
    public const int CleanseKinds = 6;

    private readonly byte[] _cleanseSlots = new byte[CleanseKinds];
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

    /// <summary>True when a frame has something to do: a hit to move in, a man who bleeds, is poisoned or is shaken, or a slowed mount. Main thread.</summary>
    public bool HasWork => Volatile.Read(ref _pending) > 0 || Bleeding > 0 || Poisoned > 0 || Shaken > 0 || Slowed > 0;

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

    /// <summary>The men who are poisoned now.</summary>
    public int Poisoned => _poisons.Paying;

    /// <summary>Poisons started: a further hit on a man who is poisoned is not counted.</summary>
    public long PoisonVictims => _poisons.Victims;

    /// <summary>Poison payments that lowered a health.</summary>
    public long PoisonTicks => _poisons.Payments;

    /// <summary>The total health the poison payments removed, as the engine's setter kept it.</summary>
    public double PoisonHealth => _poisons.Taken;

    /// <summary>The highest poison rate any man had, in health a second.</summary>
    public float MaxPoison => _poisons.Strongest;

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

    /// <summary>Suppressing missiles shut out by a shield wall.</summary>
    public long Walled { get; private set; }

    /// <summary>Armour stacks started.</summary>
    public long SunderVictims { get; private set; }

    /// <summary>The highest share of armour any man lost, in percent.</summary>
    public float MaxSunder { get; private set; }

    /// <summary>The mounts that are slowed now, or wait for the stat update that ends it.</summary>
    public int Slowed => _slows.Slowed;

    /// <summary>Slows started, counted as the bleeds are.</summary>
    public long SlowVictims => _slows.Victims;

    /// <summary>The stat updates the slows asked of the engine.</summary>
    public long SlowRefreshes => _slows.Refreshes;

    /// <summary>The most any mount lost, in percent of its speed.</summary>
    public float MaxSlow => _slows.Strongest;

    /// <summary>Men Unsteadied this mission.</summary>
    public long UnsteadyShaken { get; private set; }

    /// <summary>Total morale taken by Unsteadied hits this mission, after each man's rank, race, career and role.</summary>
    public double UnsteadyMoraleTaken { get; private set; }

    /// <summary>True after <see cref="StandDown"/>, until the next <see cref="Clear"/>.</summary>
    public bool StoodDown => _stoodDown;

    /// <summary>
    /// A hit that leaves a bleed, a dent, a drain on the morale, an <paramref name="unsteady"/>, a <paramref name="poison"/> or several of them on <paramref name="agent"/>, or a <paramref name="slow"/> on his <paramref name="mount"/>. For a hit on the mount the agent is
    /// its rider and only the slow is given. Any thread; one lock around a few stores, no engine call. False, and nothing kept, for a hit that
    /// leaves nothing, no agent, an index the tables cannot hold, a store that stood down, and a full inbox (which counts as dropped).
    /// </summary>
    public bool Post(TAgent attacker, TAgent agent, int index, StackTrait? bleed, StackTrait? sunder, StackTrait? morale = null, StackTrait? slow = null, TAgent? mount = null, int mountIndex = -1, EffectHitKind kind = EffectHitKind.Melee, UnsteadyTrait? unsteady = null, bool isPuncture = false, StackTrait? poison = null)
    {
        if (mount == null || (uint)mountIndex >= EffectStackTable<TAgent>.Slots)
            slow = null;
        if ((bleed == null && sunder == null && morale == null && slow == null && unsteady == null && poison == null) || attacker == null || agent == null || (uint)index >= EffectStackTable<TAgent>.Slots || _stoodDown)
            return false;
        lock (_gate)
        {
            if (_pending >= InboxSize)
            {
                Interlocked.Increment(ref _dropped);
                return false;
            }
            _inbox[_pending] = new Hit(attacker, agent, index, bleed, sunder, morale, slow, mount, mountIndex, kind, unsteady, isPuncture, poison);
            Volatile.Write(ref _pending, _pending + 1);
        }
        Interlocked.Increment(ref _hits);
        return true;
    }

    /// <summary>The percent of his armour this man has lost now, zero for nearly everybody. Any thread: one flag, then a lock-free read.</summary>
    public float SunderOf(int index, TAgent? agent) => _anySunder ? _sunders.Read(index, agent, Volatile.Read(ref _now)) : 0f;

    /// <summary>The percent of its speed this mount has lost now, zero for nearly every one. Any thread: one flag, then a lock-free read.</summary>
    public float SlowOf(int index, TAgent? mount) => _slows.Read(index, mount, Volatile.Read(ref _now));

    /// <summary>True when <paramref name="agent"/> is neither shaken nor in his calm seconds now. Any thread: one flag, then a lock-free read.</summary>
    public bool CanBeUnsteadied(int index, TAgent? agent) => !_unsteady.IsBusy(index, agent, Volatile.Read(ref _now));

    /// <summary>The extra fear percent on <paramref name="agent"/> while Unsteadied now, or zero. Any thread: one flag, then a lock-free read.</summary>
    public float UnsteadyFearOf(int index, TAgent? agent) => _unsteady.ReadFear(index, agent, Volatile.Read(ref _now));

    /// <summary>The melee damage percent lost by <paramref name="agent"/> while Unsteadied now, or zero. Any thread: one flag, then a lock-free read.</summary>
    public float UnsteadyMeleeOf(int index, TAgent? agent) => _unsteady.ReadMelee(index, agent, Volatile.Read(ref _now));

    /// <summary>
    /// The effects this man and the mount under him have now, for a screen. Returns how many places of <paramref name="into"/> (<see cref="HeldEffect.Kinds"/> long) it filled.
    /// The bleed is told as he takes it, times <paramref name="woundShare"/>, and the poison times <paramref name="poisonShare"/> (his wound share times his poison resistance). Main thread.
    /// </summary>
    public int Held(TAgent man, int index, TAgent? mount, int mountIndex, float woundShare, float poisonShare, HeldEffect[] into)
    {
        var count = 0;
        if (_bleeds.TryHeld(index, man, _now, out var value, out var left))
            into[count++] = new HeldEffect(HeldEffectKind.Bleed, value * woundShare, left);
        if (_poisons.TryHeld(index, man, _now, out value, out left))
            into[count++] = new HeldEffect(HeldEffectKind.Poison, value * poisonShare, left);
        if (_sunders.TryHeld(index, man, _now, out value, out left))
            into[count++] = new HeldEffect(HeldEffectKind.Sunder, value, left);
        if (_slows.TryHeld(mountIndex, mount, _now, out value, out left))
            into[count++] = new HeldEffect(HeldEffectKind.Slow, value, left);
        if (_unsteady.TryHeld(index, man, _now, out value, out left))
            into[count++] = new HeldEffect(HeldEffectKind.Unsteady, value, left);
        return count;
    }

    /// <summary>True when this man has a live morale drain in the store now. Main thread; reads the stack only.</summary>
    public bool HasFear(TAgent man, int index) => _fears.Paying > 0 && _fears.TryHeld(index, man, _now, out EffectMark _, out _);

    /// <summary>
    /// The mark and seconds left of this man's morale drain; false for a man who runs or has no morale (a <paramref name="morale"/> under zero, or not
    /// a finite number). At <see cref="EffectLimits.MoraleFloor"/> the drain still runs: it takes back the morale the engine returns to him. Main thread.
    /// </summary>
    public bool TryHeldFear(TAgent man, int index, float morale, out EffectMark mark, out float secondsLeft)
    {
        if (morale >= 0f && !float.IsInfinity(morale) && _fears.Paying > 0)
            return _fears.TryHeld(index, man, _now, out mark, out secondsLeft);
        mark = default;
        secondsLeft = 0f;
        return false;
    }

    /// <summary>
    /// Removes up to <paramref name="maxToRemove"/> active bad effects from <paramref name="man"/> (and any active slow
    /// on his <paramref name="mount"/>) without refunding past health or morale losses (#1760). Bleed and Puncture share
    /// one slot, as do Suppressed and Demoralised; at most six slots exist. Zero allocation; main thread only.
    /// </summary>
    public int Cleanse(TAgent man, int index, TAgent? mount, int mountIndex, int maxToRemove, Func<int, int> nextInt)
    {
        if (_stoodDown || man == null || maxToRemove <= 0 || nextInt == null)
            return 0;
        var now = _now;
        var found = 0;
        if (_bleeds.TryHeld(index, man, now, out _, out _))
            _cleanseSlots[found++] = 0;
        if (_poisons.TryHeld(index, man, now, out _, out _))
            _cleanseSlots[found++] = 1;
        if (_anySunder && _sunders.TryHeld(index, man, now, out _, out _))
            _cleanseSlots[found++] = 2;
        if (mount != null && _slows.TryHeld(mountIndex, mount, now, out _, out _))
            _cleanseSlots[found++] = 3;
        if (_fears.Paying > 0 && _fears.TryHeld(index, man, now, out EffectMark _, out _))
            _cleanseSlots[found++] = 4;
        if (_unsteady.TryHeld(index, man, now, out _, out _))
            _cleanseSlots[found++] = 5;
        if (found == 0)
            return 0;
        var target = maxToRemove >= found ? found : maxToRemove;
        var removed = 0;
        for (var i = 0; i < target; i++)
        {
            int pick;
            if (target == found)
            {
                pick = i;
            }
            else
            {
                var remaining = found - i;
                var raw = nextInt(remaining);
                var offset = (uint)raw < (uint)remaining ? raw : 0;
                pick = i + offset;
            }
            var slot = _cleanseSlots[pick];
            _cleanseSlots[pick] = _cleanseSlots[i];
            if (RemoveSlot(slot, man, index, mount, mountIndex, now))
                removed++;
        }
        return removed;
    }

    private bool RemoveSlot(byte slot, TAgent man, int index, TAgent? mount, int mountIndex, float now) => slot switch
    {
        0 => _bleeds.Remove(index, man, now),
        1 => _poisons.Remove(index, man, now),
        2 => _sunders.Expire(index, man, now),
        3 => mount != null && _slows.Cancel(mountIndex, mount, now),
        4 => _fears.Remove(index, man, now),
        5 => _unsteady.EndShaken(index, man, now),
        _ => false,
    };

    /// <summary>One frame of the battle. Main thread.</summary>
    public void Frame(float now, IRoleEffectWorld<TAgent> world)
    {
        Volatile.Write(ref _now, now);
        _bleeds.Pay(now, world);
        _poisons.Pay(now, world);
        _fears.Pay(now, world);
        if (Volatile.Read(ref _pending) > 0)
            Drain(now, world);
        _slows.Refresh(now, world);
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
        _poisons.ResetCounts();
        _fears.ResetCounts();
        _slows.ResetCounts();
        Walled = 0;
        SunderVictims = 0;
        MaxSunder = 0f;
        UnsteadyShaken = 0;
        UnsteadyMoraleTaken = 0d;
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
        _poisons.Forget();
        _fears.Forget();
        _sunders.Clear();
        _slows.Forget();
        _unsteady.Clear();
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
            {
                var bleedResult = _bleeds.Add(hit.Agent!, hit.Index, hit.Bleed, now);
                if (bleedResult != EffectStackAddResult.Refused)
                {
                    var mark = hit.IsPuncture ? EffectMark.Puncture : EffectMark.Bleed;
                    world.CountUse(hit.Attacker!, mark);
                    if (bleedResult == EffectStackAddResult.Started)
                        world.EffectStarted(hit.Attacker!, mark);
                }
            }
            if (hit.Poison != null)
            {
                var poisonResult = _poisons.Add(hit.Agent!, hit.Index, hit.Poison, now);
                if (poisonResult != EffectStackAddResult.Refused)
                {
                    world.CountUse(hit.Attacker!, EffectMark.Poison);
                    if (poisonResult == EffectStackAddResult.Started)
                        world.EffectStarted(hit.Attacker!, EffectMark.Poison);
                }
            }
            if (hit.Sunder != null)
                AddSunder(in hit, hit.Sunder, now, world);
            if (hit.Morale != null && world.MoraleOf(hit.Agent!) >= 0f)
            {
                if (hit.Kind != EffectHitKind.Melee && world.BehindShieldWall(hit.Agent!, hit.Kind == EffectHitKind.MissileOnShield))
                    Walled++;
                else
                {
                    var mark = hit.Kind == EffectHitKind.Melee ? EffectMark.Demoralize : EffectMark.Suppress;
                    var fearResult = _fears.Add(hit.Agent!, hit.Index, hit.Morale, now, mark);
                    if (fearResult != EffectStackAddResult.Refused)
                    {
                        world.CountUse(hit.Attacker!, mark);
                        if (fearResult == EffectStackAddResult.Started)
                            world.EffectStarted(hit.Attacker!, mark);
                    }
                }
            }
            if (hit.Slow != null && world.CanSlow(hit.Mount!))
            {
                var slowResult = _slows.Add(hit.Mount!, hit.MountIndex, hit.Slow, now);
                if (slowResult != EffectStackAddResult.Refused)
                {
                    world.CountUse(hit.Attacker!, EffectMark.Slow);
                    if (slowResult == EffectStackAddResult.Started)
                        world.EffectStarted(hit.Attacker!, EffectMark.Slow);
                }
            }
            if (hit.Unsteady != null)
                ApplyUnsteady(in hit, hit.Unsteady, now, world);
        }
    }

    private void ApplyUnsteady(in Hit hit, UnsteadyTrait trait, float now, IRoleEffectWorld<TAgent> world)
    {
        var agent = hit.Agent!;
        if (_unsteady.IsBusy(hit.Index, agent, now) || !world.CanUnsteady(agent))
            return;
        if (!world.IsPlayer(agent))
        {
            var morale = world.MoraleOf(agent);
            if (!(morale >= 0f))
                return;
            if (morale > EffectLimits.MoraleFloor && trait.Morale > 0f)
            {
                var loss = world.MoraleLossOf(agent, trait.Morale);
                if (loss > 0f && !float.IsInfinity(loss))
                {
                    loss = Math.Min(loss, morale - EffectLimits.MoraleFloor);
                    world.LowerMorale(agent, loss);
                    UnsteadyMoraleTaken += loss;
                }
            }
        }
        if (_unsteady.Set(hit.Index, agent, trait.FearPercent, trait.MeleePercent, trait.Seconds, now))
        {
            UnsteadyShaken++;
            world.CountUse(hit.Attacker!, EffectMark.Unsteady);
            world.EffectStarted(hit.Attacker!, EffectMark.Unsteady);
        }
    }

    private void AddSunder(in Hit hit, StackTrait trait, float now, IRoleEffectWorld<TAgent> world)
    {
        var result = _sunders.Add(hit.Index, hit.Agent!, trait.Step, trait.Cap, trait.Seconds, now);
        if (result == EffectStackAddResult.Refused)
            return;
        if (result == EffectStackAddResult.Started)
            SunderVictims++;
        MaxSunder = Math.Max(MaxSunder, _sunders.Read(hit.Index, hit.Agent, now));
        _anySunder = true;
        world.CountUse(hit.Attacker!, EffectMark.Sunder);
        if (result == EffectStackAddResult.Started)
            world.EffectStarted(hit.Attacker!, EffectMark.Sunder);
    }

    private readonly struct Hit
    {
        public Hit(TAgent attacker, TAgent agent, int index, StackTrait? bleed, StackTrait? sunder, StackTrait? morale, StackTrait? slow, TAgent? mount, int mountIndex, EffectHitKind kind, UnsteadyTrait? unsteady, bool isPuncture, StackTrait? poison)
        {
            Attacker = attacker;
            Agent = agent;
            Index = index;
            Bleed = bleed;
            Sunder = sunder;
            Morale = morale;
            Slow = slow;
            Mount = mount;
            MountIndex = mountIndex;
            Kind = kind;
            Unsteady = unsteady;
            Poison = poison;
            IsPuncture = isPuncture;
        }

        public TAgent? Attacker { get; }

        public TAgent? Agent { get; }

        public int Index { get; }

        public StackTrait? Bleed { get; }

        public StackTrait? Sunder { get; }

        public StackTrait? Morale { get; }

        public StackTrait? Slow { get; }

        public TAgent? Mount { get; }

        public int MountIndex { get; }

        public EffectHitKind Kind { get; }

        public UnsteadyTrait? Unsteady { get; }

        public StackTrait? Poison { get; }

        public bool IsPuncture { get; }
    }
}
