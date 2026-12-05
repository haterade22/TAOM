using System;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// A role effect that costs its man something once a second (#1690): the stacks (<see cref="EffectStackTable{TAgent}"/>), the packed list of the men who have one, each man's
/// payment clock, and the counts of the check line. A frame walks the list alone, so it costs nothing while nobody is in it. What a payment takes is the subclass's. Main thread only.
/// </summary>
internal abstract class PaidStacks<TAgent>
    where TAgent : class
{
    /// <summary>Seconds between two payments of one man.</summary>
    private const float Interval = 1f;

    /// <summary>The longest time one payment may cover: a frame that ran long does not pay a whole stack at once.</summary>
    private const float MaxElapsedSeconds = 2f;

    /// <summary>The answer of <see cref="Take"/> for a man who can pay no more: he leaves the list.</summary>
    protected const float LetGo = -1f;

    private readonly EffectStackTable<TAgent> _stacks = new EffectStackTable<TAgent>();

    /// <summary>The indices of the men who pay, packed, and for each index whether it is listed and when he last paid.</summary>
    private readonly int[] _paying = new int[EffectStackTable<TAgent>.Slots];
    private readonly int[] _place = new int[EffectStackTable<TAgent>.Slots];
    private readonly bool[] _listed = new bool[EffectStackTable<TAgent>.Slots];
    private readonly float[] _paidTo = new float[EffectStackTable<TAgent>.Slots];

    /// <summary>The men who pay now.</summary>
    public int Paying { get; private set; }

    /// <summary>Stacks started: a further hit on a man who has one is not counted.</summary>
    public long Victims { get; private set; }

    /// <summary>Payments that took something.</summary>
    public long Payments { get; private set; }

    /// <summary>Everything the payments took.</summary>
    public double Taken { get; private set; }

    /// <summary>The highest rate any man had, a second.</summary>
    public float Strongest { get; private set; }

    /// <summary>
    /// The payment clock starts with the stack, and again for a man who has one but left the list while he could not be touched (a man in a cutscene, or one that another peer owned
    /// for a moment): there even a hit too weak to renew his stack puts him back.
    /// </summary>
    public EffectStackAddResult Add(TAgent agent, int index, StackTrait trait, float now)
    {
        var result = _stacks.Add(index, agent, trait.Step, trait.Cap, trait.Seconds, now);
        if (result == EffectStackAddResult.Refused && !_stacks.TryHeld(index, agent, now, out _, out _))
            return result;
        var started = result == EffectStackAddResult.Started;
        if (started)
            Victims++;
        if (started || !_listed[index])
        {
            _paidTo[index] = now;
            Start(index);
        }
        if (!_listed[index])
        {
            _listed[index] = true;
            _place[index] = Paying;
            _paying[Paying++] = index;
        }
        Strongest = Math.Max(Strongest, _stacks.Read(index, agent, now));
        return result;
    }

    /// <summary>The rate this man has now and the seconds it still runs: none for a man who pays no more, though his stack has time left (he was in a cutscene for a moment).</summary>
    public bool TryHeld(int index, TAgent agent, float now, out float rate, out float left) => _stacks.TryHeld(index, agent, now, out rate, out left) && _listed[index];

    /// <summary>One frame: each man whose second has passed, or whose stack has ended, pays for the time since his last payment.</summary>
    public void Pay(float now, IRoleEffectWorld<TAgent> world)
    {
        for (var i = Paying - 1; i >= 0; i--)
            if (!Pay(_paying[i], now, world))
                RemoveAt(i);
    }

    /// <summary>Ends <paramref name="agent"/>'s live stack early without refunding health or morale already taken (#1760). Main thread.</summary>
    public bool Remove(int index, TAgent? agent, float now)
    {
        if ((uint)index >= EffectStackTable<TAgent>.Slots || !_listed[index])
            return false;
        if (!_stacks.Expire(index, agent, now))
            return false;
        RemoveAt(_place[index]);
        return true;
    }

    /// <summary>Lets every man go. The counts stay.</summary>
    public void Forget()
    {
        Array.Clear(_listed, 0, _listed.Length);
        Paying = 0;
        _stacks.Clear();
    }

    public void ResetCounts()
    {
        Victims = Payments = 0;
        Taken = 0d;
        Strongest = 0f;
    }

    /// <summary>A stack starts at this index, for this man or a new one.</summary>
    protected virtual void Start(int index)
    {
    }

    /// <summary>Takes what the man owes and returns how much it was; <see cref="LetGo"/> when he can pay no more.</summary>
    protected abstract float Take(TAgent agent, int index, float owed, bool ended, IRoleEffectWorld<TAgent> world);

    private bool Pay(int index, float now, IRoleEffectWorld<TAgent> world)
    {
        var agent = _stacks.Peek(index, out var rate, out var until);
        var ended = !(now < until);
        if (!ended && now - _paidTo[index] < Interval)
            return true;
        if (agent == null || !world.CanAffect(agent))
            return false;
        var owed = rate * Math.Max(0f, Math.Min(MaxElapsedSeconds, Math.Min(now, until) - _paidTo[index]));
        _paidTo[index] = now;
        var taken = Take(agent, index, owed, ended, world);
        if (taken < 0f)
            return false;
        if (taken > 0f)
        {
            Payments++;
            Taken += taken;
        }
        return !ended;
    }

    /// <summary>Takes the man at this place of the list off it: the last one fills his place.</summary>
    private void RemoveAt(int place)
    {
        var removedIndex = _paying[place];
        _listed[removedIndex] = false;
        var lastPlace = --Paying;
        if (place < lastPlace)
        {
            var movedIndex = _paying[lastPlace];
            _paying[place] = movedIndex;
            _place[movedIndex] = place;
        }
    }
}

/// <summary>
/// Health a second (bleeds and poisons). Neither kills: no write takes a man below one health. The engine's health setter rounds a value up to a whole number, so a payment writes
/// whole points and carries the fraction, and the last payment rounds it.
/// </summary>
internal abstract class HealthStacks<TAgent> : PaidStacks<TAgent>
    where TAgent : class
{
    private readonly float[] _carry = new float[EffectStackTable<TAgent>.Slots];

    protected override void Start(int index) => _carry[index] = 0f;

    protected abstract float ShareOf(TAgent agent, IRoleEffectWorld<TAgent> world);

    protected override float Take(TAgent agent, int index, float owed, bool ended, IRoleEffectWorld<TAgent> world)
    {
        var health = world.HealthOf(agent);
        if (!(health >= 1f))
            return LetGo;
        owed = owed * ShareOf(agent, world) + _carry[index];
        if (!(owed >= 0f) || float.IsInfinity(owed))
            owed = 0f;
        var whole = (float)(ended ? Math.Round(owed) : Math.Floor(owed));
        _carry[index] = owed - whole;
        var left = Math.Max(1f, health - whole);
        if (!(left < health))
            return 0f;
        world.SetHealth(agent, left);
        return Math.Max(0f, health - world.HealthOf(agent));
    }
}

/// <summary>The bleeds: health a second, scaled by the man's wound share.</summary>
internal sealed class BleedStacks<TAgent> : HealthStacks<TAgent>
    where TAgent : class
{
    protected override float ShareOf(TAgent agent, IRoleEffectWorld<TAgent> world) => world.WoundShareOf(agent);
}

/// <summary>The poisons: health a second, scaled by the man's wound share and his poison resistance.</summary>
internal sealed class PoisonStacks<TAgent> : HealthStacks<TAgent>
    where TAgent : class
{
    protected override float ShareOf(TAgent agent, IRoleEffectWorld<TAgent> world) =>
        world.WoundShareOf(agent) * PoisonRules.ResistFactor(world.PoisonPercentOf(agent));
}

/// <summary>
/// The morale drains: morale a second, before the man's rank, race and role lessen it. A drain never routs a man itself: none takes him under <see cref="EffectLimits.MoraleFloor"/>,
/// where the next death beside him may. A man who already runs, or has no morale, is let go.
/// </summary>
internal sealed class MoraleStacks<TAgent> : PaidStacks<TAgent>
    where TAgent : class
{
    private readonly byte[] _mark = new byte[EffectStackTable<TAgent>.Slots];

    /// <summary>Adds or renews a morale drain and stores the mark when accepted; a refused hit keeps the stored mark.</summary>
    public EffectStackAddResult Add(TAgent agent, int index, StackTrait trait, float now, EffectMark mark)
    {
        var result = base.Add(agent, index, trait, now);
        if (result != EffectStackAddResult.Refused)
            _mark[index] = (byte)mark;
        return result;
    }

    /// <summary>The mark and seconds left of this man's live morale drain, or false when none runs.</summary>
    public bool TryHeld(int index, TAgent agent, float now, out EffectMark mark, out float left)
    {
        if (base.TryHeld(index, agent, now, out _, out left))
        {
            mark = (EffectMark)_mark[index];
            return true;
        }
        mark = default;
        left = 0f;
        return false;
    }

    protected override float Take(TAgent agent, int index, float owed, bool ended, IRoleEffectWorld<TAgent> world)
    {
        var morale = world.MoraleOf(agent);
        if (!(morale >= 0f))
            return LetGo;
        if (!(morale > EffectLimits.MoraleFloor))
            return 0f;
        var loss = world.MoraleLossOf(agent, owed);
        if (!FiniteLoss(loss))
            return 0f;
        loss = Math.Min(loss, morale - EffectLimits.MoraleFloor);
        world.LowerMorale(agent, loss);
        return loss;
    }

    private static bool FiniteLoss(float loss) => loss > 0f && !float.IsInfinity(loss);
}
