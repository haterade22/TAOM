using System.Threading;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// The timed boosts of the melee, charge and stamina auras (#1652 slice 7): "melee +x% until now + 1.5 s" for an ally an aura pulse touched. The pulse
/// writes on the main thread, once a second for each source and ally; the damage hook (any thread, 10 to 14 calls a second measured) and Stamina read
/// back with a few array reads and no lookup, no allocation and no lock.
/// <para>
/// Keyed by the engine's agent index, which is a number in a fixed range: <c>CompressionMission.AgentCompressionInfo = new CompressionInfo.Integer(-1, 11)</c>
/// carries an agent index in 11 bits above -1, so no index passes 2046 and 2048 slots cover it. The engine hands a deleted agent's index to the next agent
/// it builds, so an index alone is never trusted: each slot keeps the agent object it was written for, and a read for any other object finds nothing.
/// </para>
/// <para>
/// Two sources that reach one ally give the stronger value, not the sum: within one round (<see cref="BeginRound"/>) a write keeps the larger value for the
/// same ally; a write in a later round replaces it, so the stronger value of a source that has since died or routed does not outlive its window.
/// A slot is read without a lock: each slot has a version that the writer makes odd before it changes the slot and even after, and a reader gives nothing
/// when the version it read first is odd or is not the one it reads last, so it never gets the value of one tenant for another (a version that counts
/// writes, not a time, because two writes in one frame carry the same time).
/// </para>
/// Generic over the agent object so that every rule has a plain test. A boost holds one reference to an agent for the length of a mission;
/// <see cref="Clear"/> lets them go. The kinds that act through a boost are melee, charge and stamina recovery; morale is written to the soldier directly.
/// </summary>
public sealed class AuraBoostTable<TKey>
    where TKey : class
{
    /// <summary>An agent index travels in this many bits above -1 (<c>CompressionMission.AgentCompressionInfo</c>).</summary>
    public const int AgentIndexBits = 11;

    public const int Slots = 1 << AgentIndexBits;

    /// <summary>How long a boost holds after the pulse that wrote it: a pulse comes every second, so a source that lives keeps the boost without a gap.</summary>
    public const float WindowSeconds = 1.5f;

    private const int Lanes = 3;

    private readonly TKey?[] _owner = new TKey?[Lanes * Slots];
    private readonly float[] _value = new float[Lanes * Slots];
    private readonly float[] _until = new float[Lanes * Slots];
    private readonly int[] _round = new int[Lanes * Slots];
    private readonly int[] _version = new int[Lanes * Slots];
    private int _currentRound = 1;
    private volatile bool _melee;
    private volatile bool _charge;
    private volatile bool _regen;

    /// <summary>True once a source of this kind has been registered this mission: the one bool test a hook makes before it touches the table.</summary>
    public bool IsArmed(AuraKind kind)
    {
        switch (kind)
        {
            case AuraKind.Melee:
                return _melee;
            case AuraKind.Charge:
                return _charge;
            case AuraKind.StaminaRegen:
                return _regen;
            default:
                return false;
        }
    }

    /// <summary>True once any kind is armed: the clock the boosts expire by is kept only then.</summary>
    public bool AnyArmed => _melee || _charge || _regen;

    /// <summary>A source with an aura of this kind exists. Main thread.</summary>
    public void Arm(AuraKind kind)
    {
        switch (kind)
        {
            case AuraKind.Melee:
                _melee = true;
                break;
            case AuraKind.Charge:
                _charge = true;
                break;
            case AuraKind.StaminaRegen:
                _regen = true;
                break;
        }
    }

    /// <summary>A new round of pulses begins: a boost written from here on replaces an older one instead of being compared with it. Main thread.</summary>
    public void BeginRound() => _currentRound++;

    /// <summary>
    /// Boosts <paramref name="owner"/> (at <paramref name="index"/>, his agent index) by <paramref name="value"/> until <paramref name="now"/> plus
    /// <see cref="WindowSeconds"/>. Nothing is written for a kind the table does not hold, an index outside the range, no agent, a value that is not above
    /// zero or a time that is not a number. Main thread only: it is the only writer.
    /// </summary>
    public void Write(AuraKind kind, int index, TKey owner, float value, float now)
    {
        var slot = SlotOf(kind, index);
        if (slot < 0 || owner == null || !(value > 0f) || float.IsInfinity(value) || float.IsNaN(now) || float.IsInfinity(now))
            return;
        var kept = ReferenceEquals(_owner[slot], owner) && _round[slot] == _currentRound && now < _until[slot] ? _value[slot] : 0f;
        var version = _version[slot];
        Volatile.Write(ref _version[slot], version + 1);
        Thread.MemoryBarrier();
        _owner[slot] = owner;
        _value[slot] = value > kept ? value : kept;
        _round[slot] = _currentRound;
        _until[slot] = now + WindowSeconds;
        Volatile.Write(ref _version[slot], version + 2);
    }

    /// <summary>
    /// The boost of this kind that <paramref name="owner"/> has at <paramref name="now"/>, or zero: none written, expired, written for another agent that had
    /// his index, a write in flight, or a time that is not a number. Any thread; no allocation.
    /// </summary>
    public float Read(AuraKind kind, int index, TKey? owner, float now)
    {
        var slot = SlotOf(kind, index);
        if (slot < 0 || owner == null)
            return 0f;
        var version = Volatile.Read(ref _version[slot]);
        if ((version & 1) != 0 || !(now < _until[slot]) || !ReferenceEquals(_owner[slot], owner))
            return 0f;
        var value = _value[slot];
        Thread.MemoryBarrier();
        return version == Volatile.Read(ref _version[slot]) ? value : 0f;
    }

    /// <summary>Forgets every boost, every agent held and every armed kind: no boost of one mission reaches the next. Main thread.</summary>
    public void Clear()
    {
        _melee = false;
        _charge = false;
        _regen = false;
        System.Array.Clear(_owner, 0, _owner.Length);
        System.Array.Clear(_value, 0, _value.Length);
        System.Array.Clear(_until, 0, _until.Length);
        System.Array.Clear(_round, 0, _round.Length);
        System.Array.Clear(_version, 0, _version.Length);
        _currentRound = 1;
    }

    private static int SlotOf(AuraKind kind, int index)
    {
        if ((uint)index >= Slots)
            return -1;
        switch (kind)
        {
            case AuraKind.Melee:
                return index;
            case AuraKind.Charge:
                return Slots + index;
            case AuraKind.StaminaRegen:
                return 2 * Slots + index;
            default:
                return -1;
        }
    }
}
