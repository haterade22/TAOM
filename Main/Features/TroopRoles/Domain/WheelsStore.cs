using System;
using System.Collections.Generic;
using System.Threading;
using TAOM.Core.Validation;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>One candidate inside the swept bounding box, with his position already read so the exact strip test asks the engine nothing twice.</summary>
public readonly struct WheelCandidate<TAgent>
    where TAgent : class
{
    public WheelCandidate(TAgent agent, float x, float y, float z)
    {
        Agent = agent;
        X = x;
        Y = y;
        Z = z;
    }

    public TAgent Agent { get; }

    public float X { get; }

    public float Y { get; }

    public float Z { get; }
}

/// <summary>What the wheel knockdown runner asks of the engine, so the schedule and cooldowns name no engine type and are tested with fakes.</summary>
public interface IWheelsWorld<TAgent>
    where TAgent : class
{
    bool IsDriverAlive(TAgent driver);

    bool TryReadCart(TAgent driver, out float x, out float y, out float z, out float fwdX, out float fwdY);

    void GatherCandidates(TAgent driver, in WheelSweepBox box, List<WheelCandidate<TAgent>> into);

    bool TryReadVictim(TAgent victim, out float health, out float woundShare, out float knockdownResistPercent,
        out float raceKnockdownMultiplier, out bool shieldedWall, out bool hasSetSpear, out bool immune);

    /// <summary>Asked again when the blow lands, because a won roll can wait for a frame and two carts can win the same man: false for a man who is no target now, else the health he has left.</summary>
    bool CanDeliver(TAgent driver, TAgent victim, out float health);

    float NextRoll();

    void DeliverBlow(TAgent driver, TAgent victim, int damage, float awayX, float awayY);

    /// <summary>Counts one wheel knockdown blow delivered by <paramref name="driver"/>. Main thread.</summary>
    void CountUse(TAgent driver);
}

/// <summary>
/// Allocation-free mission state and scheduler for chariot wheel knockdowns (#1719): each registered cart looks at 5 Hz (<see cref="LookIntervalSeconds"/>) and its first look only stores its place, at most
/// <see cref="MinCartsPerFrame"/> carts are inspected in one frame round-robin, or as many as keep every cart at its 5 Hz when there are more, and at most <see cref="MaxBlowsPerFrame"/> blows are delivered in one frame with any overflow waiting
/// for the next frame. Horse-charge hits from a cart's own animals are posted from the hit callback thread into a fixed inbox and drained on the main thread into that cart's cooldown ring.
/// Allocated once per process and emptied by <see cref="Clear"/> at mission end.
/// </summary>
public sealed class WheelsStore<TAgent>
    where TAgent : class
{
    /// <summary>Seconds between looks for one cart (5 Hz).</summary>
    public const float LookIntervalSeconds = 0.2f;

    /// <summary>Carts a frame may always inspect. With more carts than two a frame can serve, a frame serves its share: at a low frame rate a fixed two would leave every way older than <see cref="MaxSweepGapSeconds"/>, and no cart would roll at all.</summary>
    public const int MinCartsPerFrame = 2;

    /// <summary>Maximum wheel blows delivered in a single frame; won rolls past this wait for the next frame.</summary>
    public const int MaxBlowsPerFrame = 4;

    /// <summary>Maximum concurrent registered chariot drivers kept in the fixed array.</summary>
    public const int MaxCarts = 64;

    /// <summary>Fixed per-cart cooldown ring size: oldest slot is overwritten when full so steady battle allocates nothing.</summary>
    public const int CooldownSlotsPerCart = 64;

    /// <summary>Fixed FIFO capacity for won blows waiting on the per-frame blow cap.</summary>
    public const int PendingBlowCapacity = 128;

    /// <summary>Fixed inbox capacity for horse-charge hits posted off the main thread.</summary>
    public const int ChargeInboxCapacity = 128;

    /// <summary>Maximum time gap between looks over which the previous position forms a swept segment; a longer gap starts fresh to avoid phantom leaps.</summary>
    private const float MaxSweepGapSeconds = 1.0f;

    private readonly WheelsKnockdownService _service = new WheelsKnockdownService();
    private readonly CartSlot[] _carts = new CartSlot[MaxCarts];
    private readonly List<WheelCandidate<TAgent>> _candidates = new List<WheelCandidate<TAgent>>(256);
    private readonly PendingBlow[] _pendingBlows = new PendingBlow[PendingBlowCapacity];
    private readonly ChargeHit[] _chargeInbox = new ChargeHit[ChargeInboxCapacity];
    private readonly ChargeHit[] _chargeDrained = new ChargeHit[ChargeInboxCapacity];
    private readonly object _chargeGate = new object();

    private int _cartCount;
    private int _cursor;
    private float _lastFrame = float.NaN;
    private int _pendingBlowHead;
    private int _pendingBlowCount;
    private int _pendingChargeCount;
    private volatile bool _hasCarts;
    private volatile bool _stoodDown;

    public WheelsStore()
    {
        for (var i = 0; i < _carts.Length; i++)
            _carts[i] = new CartSlot();
    }

    /// <summary>True while any registered cart or queued blow exists; false with zero carts so empty battles pay one read a frame.</summary>
    public bool HasCarts => _hasCarts;

    public bool StoodDown => _stoodDown;

    public long CartsSeen { get; private set; }

    /// <summary>Drivers who spawned with all <see cref="MaxCarts"/> places taken: their wheels knock nobody down.</summary>
    public long Refused { get; private set; }

    public long Rolls { get; private set; }

    public long Floored { get; private set; }

    public long Resisted { get; private set; }

    /// <summary>Registers a spawned driver whose role carries <see cref="WheelsTrait"/>. Main thread only.</summary>
    public void Register(TAgent driver, WheelsTrait trait)
    {
        if (driver == null || trait == null)
            return;
        for (var i = 0; i < _cartCount; i++)
            if (ReferenceEquals(_carts[i].Driver, driver))
                return;
        if (_cartCount >= MaxCarts)
        {
            Refused++;
            return;
        }
        var slot = _carts[_cartCount++];
        slot.Reset(driver, trait);
        _hasCarts = true;
    }

    /// <summary>
    /// Records that this driver's own mount just struck or floored <paramref name="victim"/> in a horse charge, so the wheels behind the animals do not roll him again during the cooldown.
    /// Thread-safe: called from <c>OnScoreHit</c>. It asks again inside the lock, because Clear may have emptied the inbox since the first look and an entry after it would hold the old mission's agents.
    /// </summary>
    public void PostChargeHit(TAgent driver, TAgent victim)
    {
        if (!_hasCarts || _stoodDown)
            return;
        lock (_chargeGate)
        {
            if (_hasCarts && !_stoodDown && _pendingChargeCount < ChargeInboxCapacity)
                _chargeInbox[_pendingChargeCount++] = new ChargeHit(driver, victim);
        }
    }

    /// <summary>One battle frame on the main thread: drains horse-charge cooldowns, sweeps the due carts of this frame's share, and delivers up to four blows.</summary>
    public void Frame(float now, IWheelsWorld<TAgent> world)
    {
        if (_stoodDown || !_hasCarts || !FiniteFloatValidator.IsFinite(now))
            return;
        DrainChargeHits(now);
        SweepDueCarts(now, world);
        DeliverPending(world);
        _hasCarts = _cartCount > 0 || _pendingBlowCount > 0;
    }

    public void StandDown()
    {
        _stoodDown = true;
        _pendingBlowHead = 0;
        _pendingBlowCount = 0;
        _hasCarts = false;
    }

    /// <summary>Empties every cart, cooldown ring, queue and counter at mission end, releasing all agent references.</summary>
    public void Clear()
    {
        _hasCarts = false;
        _stoodDown = false;
        for (var i = 0; i < _cartCount; i++)
            _carts[i].Clear();
        _cartCount = 0;
        _cursor = 0;
        _lastFrame = float.NaN;
        _candidates.Clear();
        Array.Clear(_pendingBlows, 0, _pendingBlows.Length);
        _pendingBlowHead = 0;
        _pendingBlowCount = 0;
        lock (_chargeGate)
        {
            Array.Clear(_chargeInbox, 0, _pendingChargeCount);
            _pendingChargeCount = 0;
        }
        Array.Clear(_chargeDrained, 0, _chargeDrained.Length);
        CartsSeen = 0;
        Refused = 0;
        Rolls = 0;
        Floored = 0;
        Resisted = 0;
    }

    private void DrainChargeHits(float now)
    {
        if (Volatile.Read(ref _pendingChargeCount) == 0)
            return;
        int count;
        lock (_chargeGate)
        {
            count = _pendingChargeCount;
            if (count == 0)
                return;
            Array.Copy(_chargeInbox, _chargeDrained, count);
            Array.Clear(_chargeInbox, 0, count);
            _pendingChargeCount = 0;
        }
        for (var i = 0; i < count; i++)
        {
            var hit = _chargeDrained[i];
            _chargeDrained[i] = default;
            for (var c = 0; c < _cartCount; c++)
            {
                if (!ReferenceEquals(_carts[c].Driver, hit.Driver))
                    continue;
                _carts[c].StampCooldown(hit.Victim!, now + _carts[c].Trait!.CooldownSeconds);
                break;
            }
        }
    }

    private void SweepDueCarts(float now, IWheelsWorld<TAgent> world)
    {
        var elapsed = Math.Min(LookIntervalSeconds, now - _lastFrame);
        _lastFrame = now;
        var share = elapsed > 0f ? Math.Max(MinCartsPerFrame, (int)Math.Ceiling(_cartCount * elapsed / LookIntervalSeconds)) : MinCartsPerFrame;
        var inspected = 0;
        var checkedCount = 0;
        while (checkedCount < _cartCount && inspected < share)
        {
            if (_cursor >= _cartCount)
                _cursor = 0;
            var slot = _carts[_cursor];
            if (now < slot.NextLook)
            {
                _cursor++;
                checkedCount++;
                continue;
            }
            if (!world.IsDriverAlive(slot.Driver!))
            {
                RemoveCartAt(_cursor);
                continue;
            }
            slot.NextLook = now + LookIntervalSeconds;
            checkedCount++;
            _cursor++;
            if (InspectCart(slot, now, world))
                inspected++;
        }
    }

    /// <summary>False when the driver has no cart under him, which costs no look of this frame's share.</summary>
    private bool InspectCart(CartSlot slot, float now, IWheelsWorld<TAgent> world)
    {
        var driver = slot.Driver!;
        var trait = slot.Trait!;
        if (!world.TryReadCart(driver, out var x, out var y, out var z, out var fwdX, out var fwdY))
        {
            slot.HasPrev = false;
            return false;
        }
        if (!slot.Counted)
        {
            slot.Counted = true;
            CartsSeen++;
        }
        var elapsed = now - slot.PrevTime;
        var usePrev = slot.HasPrev && elapsed > 0f && elapsed <= MaxSweepGapSeconds;
        var prevX = slot.PrevX;
        var prevY = slot.PrevY;
        var prevZ = slot.PrevZ;
        slot.PrevX = x;
        slot.PrevY = y;
        slot.PrevZ = z;
        slot.PrevTime = now;
        slot.HasPrev = FiniteFloatValidator.IsFinite(x) && FiniteFloatValidator.IsFinite(y) && FiniteFloatValidator.IsFinite(z);
        if (!usePrev || !_service.TryBuildSweep(prevX, prevY, prevZ, elapsed, x, y, z, fwdX, fwdY, trait.MinSpeed, trait.Near, trait.Far, trait.Length, out var sweep))
            return true;

        _candidates.Clear();
        var box = sweep.Box;
        world.GatherCandidates(driver, in box, _candidates);
        for (var i = 0; i < _candidates.Count; i++)
        {
            var candidate = _candidates[i];
            if (!_service.TryInStrip(in sweep, candidate.X, candidate.Y, candidate.Z, out var awayX, out var awayY))
                continue;
            if (slot.IsOnCooldown(candidate.Agent, now))
                continue;
            if (!world.TryReadVictim(candidate.Agent, out var health, out var woundShare, out var kdResist, out var raceMult, out var shieldWall, out var setSpear, out var immune))
                continue;
            if (immune)
            {
                slot.StampCooldown(candidate.Agent, now + trait.CooldownSeconds);
                Resisted++;
                continue;
            }
            if (!_service.TryBlowDamage(trait.Damage, woundShare, health, out var damage))
                continue;
            slot.StampCooldown(candidate.Agent, now + trait.CooldownSeconds);
            Rolls++;
            var chance = _service.EffectiveChance(trait.Chance, kdResist, raceMult, shieldWall, setSpear);
            if (chance <= 0f || !_service.RollWins(chance, world.NextRoll()))
            {
                Resisted++;
                continue;
            }
            if (_pendingBlowCount >= PendingBlowCapacity)
            {
                Resisted++;
                continue;
            }
            var tail = (_pendingBlowHead + _pendingBlowCount) % PendingBlowCapacity;
            _pendingBlows[tail] = new PendingBlow(driver, candidate.Agent, damage, awayX, awayY);
            _pendingBlowCount++;
        }
        return true;
    }

    private void DeliverPending(IWheelsWorld<TAgent> world)
    {
        var delivered = 0;
        while (_pendingBlowCount > 0 && delivered < MaxBlowsPerFrame)
        {
            var blow = _pendingBlows[_pendingBlowHead];
            _pendingBlows[_pendingBlowHead] = default;
            _pendingBlowHead = (_pendingBlowHead + 1) % PendingBlowCapacity;
            _pendingBlowCount--;
            if (!world.CanDeliver(blow.Driver!, blow.Victim!, out var health) || !_service.TryBlowDamage(blow.Damage, 1f, health, out var damage))
            {
                Resisted++;
                continue;
            }
            world.DeliverBlow(blow.Driver!, blow.Victim!, damage, blow.AwayX, blow.AwayY);
            Floored++;
            world.CountUse(blow.Driver!);
            delivered++;
        }
    }

    private void RemoveCartAt(int index)
    {
        var last = --_cartCount;
        var removed = _carts[index];
        removed.Clear();
        if (index < last)
        {
            _carts[index] = _carts[last];
            _carts[last] = removed;
        }
        if (_cursor >= _cartCount)
            _cursor = 0;
    }

    private readonly struct ChargeHit
    {
        public ChargeHit(TAgent driver, TAgent victim)
        {
            Driver = driver;
            Victim = victim;
        }

        public TAgent? Driver { get; }

        public TAgent? Victim { get; }
    }

    private readonly struct PendingBlow
    {
        public PendingBlow(TAgent driver, TAgent victim, int damage, float awayX, float awayY)
        {
            Driver = driver;
            Victim = victim;
            Damage = damage;
            AwayX = awayX;
            AwayY = awayY;
        }

        public TAgent? Driver { get; }

        public TAgent? Victim { get; }

        public int Damage { get; }

        public float AwayX { get; }

        public float AwayY { get; }
    }

    private struct CooldownEntry
    {
        public TAgent? Victim;
        public float Until;
    }

    private sealed class CartSlot
    {
        private readonly CooldownEntry[] _cooldowns = new CooldownEntry[CooldownSlotsPerCart];
        private int _cooldownHead;

        public TAgent? Driver;
        public WheelsTrait? Trait;
        public float NextLook;
        public float PrevX;
        public float PrevY;
        public float PrevZ;
        public float PrevTime;
        public bool HasPrev;
        public bool Counted;

        public void Reset(TAgent driver, WheelsTrait trait)
        {
            Driver = driver;
            Trait = trait;
            NextLook = float.NegativeInfinity;
            PrevX = 0f;
            PrevY = 0f;
            PrevZ = 0f;
            PrevTime = 0f;
            HasPrev = false;
            Counted = false;
            _cooldownHead = 0;
            Array.Clear(_cooldowns, 0, _cooldowns.Length);
        }

        public bool IsOnCooldown(TAgent victim, float now)
        {
            for (var i = 0; i < _cooldowns.Length; i++)
                if (ReferenceEquals(_cooldowns[i].Victim, victim) && now < _cooldowns[i].Until)
                    return true;
            return false;
        }

        public void StampCooldown(TAgent victim, float until)
        {
            for (var i = 0; i < _cooldowns.Length; i++)
            {
                if (!ReferenceEquals(_cooldowns[i].Victim, victim))
                    continue;
                if (until > _cooldowns[i].Until)
                    _cooldowns[i].Until = until;
                return;
            }
            _cooldowns[_cooldownHead].Victim = victim;
            _cooldowns[_cooldownHead].Until = until;
            _cooldownHead = (_cooldownHead + 1) % _cooldowns.Length;
        }

        public void Clear()
        {
            Driver = null;
            Trait = null;
            HasPrev = false;
            Counted = false;
            _cooldownHead = 0;
            Array.Clear(_cooldowns, 0, _cooldowns.Length);
        }
    }
}
