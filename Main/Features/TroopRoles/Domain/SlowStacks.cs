using System;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// The mounts that a hit on them or on their rider slowed (#1690 slice 3, docs/features/role-effects.md): the stacks (<see cref="EffectStackTable{TAgent}"/>), the packed list of the mounts
/// that have one, and for each the percent its engine speed was last built with. A mount's speed changes only when the engine builds its stats again, so a frame asks for that where the
/// stack and the built percent differ, for at most <see cref="RefreshesAFrame"/> mounts, from a cursor that goes round the list. A mount leaves the list only after its end was built too, so no
/// mount stays slow. Nothing is done while no mount is slowed. The main thread is the only writer; <see cref="Read"/> is for any thread.
/// </summary>
internal sealed class SlowStacks<TAgent>
    where TAgent : class
{
    /// <summary>One stat update of a mount costs about 2 us, 2.5 at the 95th percentile (the step roles_slow, 2026-12-02), so a frame costs at most about 5 us.</summary>
    public const int RefreshesAFrame = 2;

    /// <summary>No percent was built yet, whatever the last mount at this index had.</summary>
    private const float Unbuilt = -1f;

    private readonly EffectStackTable<TAgent> _stacks = new EffectStackTable<TAgent>();
    private readonly int[] _list = new int[EffectStackTable<TAgent>.Slots];
    private readonly bool[] _listed = new bool[EffectStackTable<TAgent>.Slots];
    private readonly float[] _built = new float[EffectStackTable<TAgent>.Slots];
    private volatile bool _any;
    private int _next;

    /// <summary>The mounts in the list: slowed now, or waiting for the stat update that ends it.</summary>
    public int Slowed { get; private set; }

    /// <summary>Slows started: a further hit on a slowed mount or its rider is not counted.</summary>
    public long Victims { get; private set; }

    /// <summary>The stat updates asked of the engine.</summary>
    public long Refreshes { get; private set; }

    /// <summary>The most any mount lost, in percent of its speed.</summary>
    public float Strongest { get; private set; }

    /// <summary>The percent of its speed this mount has lost now; zero for nearly every one. Any thread: one flag, then a lock-free read.</summary>
    public float Read(int index, TAgent? mount, float now) => _any ? _stacks.Read(index, mount, now) : 0f;

    /// <summary>The percent this mount has lost now and the seconds that still runs. Main thread.</summary>
    public bool TryHeld(int index, TAgent? mount, float now, out float percent, out float left) => _stacks.TryHeld(index, mount, now, out percent, out left);

    public EffectStackAddResult Add(TAgent mount, int index, StackTrait trait, float now)
    {
        var result = _stacks.Add(index, mount, trait.Step, trait.Cap, trait.Seconds, now);
        if (result == EffectStackAddResult.Refused)
            return result;
        if (result == EffectStackAddResult.Started)
        {
            Victims++;
            _built[index] = Unbuilt;
        }
        if (!_listed[index])
        {
            _listed[index] = true;
            _list[Slowed++] = index;
        }
        Strongest = Math.Max(Strongest, _stacks.Read(index, mount, now));
        _any = true;
        return result;
    }

    /// <summary>
    /// Ends <paramref name="mount"/>'s active slow early under the seqlock (#1760). The mount stays listed, so
    /// <see cref="Refresh"/> rebuilds its speed and then lets it go. It is never unlisted here: an unbuilt mark can hide an
    /// older slow the engine still holds (a cancelled slow renewed before its rebuild). Main thread.
    /// </summary>
    public bool Cancel(int index, TAgent? mount, float now)
    {
        if ((uint)index >= EffectStackTable<TAgent>.Slots)
            return false;
        return _stacks.Expire(index, mount, now);
    }

    /// <summary>One frame: the next mounts whose speed no longer fits their stack get a stat update. One that is gone costs no update.</summary>
    public void Refresh(float now, IRoleEffectWorld<TAgent> world)
    {
        for (int left = Slowed, budget = RefreshesAFrame; left > 0 && budget > 0; left--)
        {
            if (_next >= Slowed)
                _next = 0;
            var index = _list[_next];
            var mount = _stacks.Peek(index, out _, out _);
            var percent = _stacks.Read(index, mount, now);
            if (percent != _built[index])
            {
                if (mount != null && world.CanRebuild(mount))
                {
                    budget--;
                    world.RebuildSpeed(mount);
                    Refreshes++;
                }
                _built[index] = percent;
            }
            if (percent > 0f)
                _next++;
            else
                Remove(_next);
        }
    }

    /// <summary>Lets every mount go. One whose end was not built stays slow until the engine builds its stats again. The counts stay.</summary>
    public void Forget()
    {
        _any = false;
        Array.Clear(_listed, 0, _listed.Length);
        Slowed = 0;
        _next = 0;
        _stacks.Clear();
    }

    public void ResetCounts()
    {
        Victims = Refreshes = 0;
        Strongest = 0f;
    }

    /// <summary>Takes the mount at this place of the list off it: the last one fills its place.</summary>
    private void Remove(int place)
    {
        _listed[_list[place]] = false;
        _list[place] = _list[--Slowed];
    }
}
