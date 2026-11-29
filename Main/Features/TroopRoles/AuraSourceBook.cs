using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using TAOM.Core.Collections;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// The sources of the aura pulse (#1649 rally, #1652 slice 7): ONE <see cref="RallyPulseScheduler{TSource}"/> for every source, rally sources and aura
/// sources together, so the cap of eight nearby-ally queries a frame holds for all of them. A soldier is one entry however many auras he gives.
/// A banner bearer is a source only while he carries the standard, and the engine tells us when a soldier may have taken one up (a deployment, a pickup
/// from the ground, a reinforcement spawn): <see cref="Nominate"/> is safe from any thread and <see cref="Admit"/> adds the nominees on the main thread. A
/// nominee who turns out to carry nothing is marked <see cref="MarkDormant"/> and leaves at the next prune, as does one who fell or routed or lost his slot,
/// so the aura follows the standard from hand to hand. Touches no engine type. Main thread, except <see cref="Nominate"/>.
/// </summary>
public sealed class AuraSourceBook<TSource>
    where TSource : class
{
    private readonly RallyPulseScheduler<TSource> _scheduler = new RallyPulseScheduler<TSource>();
    private readonly ConcurrentQueue<TSource> _nominated = new ConcurrentQueue<TSource>();
    private readonly HashSet<TSource> _dormant = new HashSet<TSource>(ReferenceIdentity.Instance);

    public int Count => _scheduler.Count;

    /// <summary>Adds a source, first pulsing about a second after <paramref name="now"/>. False for null and for one already in the book.</summary>
    public bool Add(TSource source, float now) => _scheduler.Add(source, now);

    /// <summary>A soldier may have taken a standard up. Any thread: it only queues him.</summary>
    public void Nominate(TSource soldier) => _nominated.Enqueue(soldier);

    /// <summary>Adds every nominee <paramref name="wants"/> accepts, and empties the queue. Returns how many were added. Main thread.</summary>
    public int Admit(float now, Func<TSource, bool> wants)
    {
        var added = 0;
        while (_nominated.TryDequeue(out var soldier))
            if (wants(soldier) && _scheduler.Add(soldier, now))
                added++;
        return added;
    }

    /// <summary>The battle starts: the sources added before it take new phases (see the scheduler).</summary>
    public void Restart(float now) => _scheduler.Restart(now);

    public void SelectDue(float now, List<RallyPulseScheduler<TSource>.Due> due) => _scheduler.SelectDue(now, due);

    /// <summary>True when <paramref name="now"/> opens a new round, in which the caller forgets whom it has touched.</summary>
    public bool StartsRound(float now) => _scheduler.StartsRound(now);

    /// <summary>The soldier gave nothing at his pulse (he carries no standard and has no aura of his own): he leaves at the next <see cref="Prune"/>.</summary>
    public void MarkDormant(TSource soldier) => _dormant.Add(soldier);

    /// <summary>Drops every source for which <paramref name="gone"/> is true and every one marked dormant, and forgets the marks. Returns how many were dropped.</summary>
    public int Prune(Func<TSource, bool> gone)
    {
        var removed = _scheduler.RemoveWhere(source => gone(source) || _dormant.Contains(source));
        _dormant.Clear();
        return removed;
    }

    public void Clear()
    {
        _scheduler.Clear();
        _dormant.Clear();
        while (_nominated.TryDequeue(out _))
        {
        }
    }
}
