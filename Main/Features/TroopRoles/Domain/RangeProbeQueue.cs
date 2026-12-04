using System.Collections.Generic;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>What the range probe of #1680 asks of the engine, so the queue names no engine type and is tested with fakes.</summary>
public interface IRangeProbeWorld<TAgent>
    where TAgent : class
{
    /// <summary>The check line still wants a reading: no soldier's range has grown yet this mission.</summary>
    bool Wanted { get; }

    /// <summary>The soldier is still the live occupant of his agent slot.</summary>
    bool IsAlive(TAgent agent);

    /// <summary>He holds a missile weapon in the main hand now, so his range can be read.</summary>
    bool IsReady(TAgent agent);

    /// <summary>Reads his range without and with his range percent and hands both to the telemetry.</summary>
    void Probe(TAgent agent);
}

/// <summary>
/// The longbowmen built after the Troop Roles gate whose range the #1680 check line can still read. The gate's own read
/// (<c>TroopRoleHooks.RefreshMarksmen</c>) sees only the soldiers on the field with a missile weapon in hand when it opens, at a mission's first tick,
/// and a battle spawns its soldiers after that tick, so without this queue the check line never had a soldier to read. One soldier of each troop
/// waits, at most <see cref="Capacity"/> at once, so four soldiers of one troop on their bow's speed floor cannot keep the soldiers of another troop
/// out. One is probed in a frame, when he first holds his bow, and his place is then free for a soldier built later; the queue empties as soon as one
/// soldier's range has grown. <see cref="StandDown"/> empties it and refuses every soldier until <see cref="Clear"/>. Main thread. Allocated once per
/// process and emptied by <see cref="Clear"/> at mission end.
/// </summary>
public sealed class RangeProbeQueue<TAgent>
    where TAgent : class
{
    /// <summary>The most soldiers that wait at once: the first longbowman with a gain is the proof, and a probe costs two stat updates.</summary>
    public const int Capacity = 4;

    private readonly List<TAgent> _waiting = new(Capacity);
    private readonly List<object> _troops = new(Capacity);
    private bool _stoodDown;

    public int Count => _waiting.Count;

    public bool StoodDown => _stoodDown;

    /// <summary>
    /// Queues a soldier built while the gate is live who has a range percent, while the check line still wants a reading, the queue has not stood
    /// down, there is room and no soldier of his troop already waits. <paramref name="troop"/> is compared by reference. True when he was queued.
    /// </summary>
    public bool Offer(TAgent agent, object troop, bool live, float rangePercent, bool wanted)
    {
        if (_stoodDown || !live || !(rangePercent > 0f) || !wanted || agent == null || troop == null || _waiting.Count >= Capacity || Waits(troop))
            return false;
        _waiting.Add(agent);
        _troops.Add(troop);
        return true;
    }

    /// <summary>
    /// One frame: with no reading wanted any more the queue empties. Otherwise a soldier who is gone is dropped, and the first one with his bow in hand is
    /// dropped and probed, one a frame. A soldier without his bow in hand waits.
    /// </summary>
    public void Tick(IRangeProbeWorld<TAgent> world)
    {
        if (_waiting.Count == 0)
            return;
        if (!world.Wanted)
        {
            Empty();
            return;
        }
        var i = 0;
        while (i < _waiting.Count)
        {
            var agent = _waiting[i];
            if (!world.IsAlive(agent))
            {
                RemoveAt(i);
                continue;
            }
            if (world.IsReady(agent))
            {
                RemoveAt(i);
                world.Probe(agent);
                return;
            }
            i++;
        }
    }

    /// <summary>After a throw in a probe: the queue empties and refuses every soldier for the rest of the mission, so nothing is queued that no probe drains.</summary>
    public void StandDown()
    {
        _stoodDown = true;
        Empty();
    }

    /// <summary>At mission end: empties the queue and lifts a stand-down for the next mission.</summary>
    public void Clear()
    {
        _stoodDown = false;
        Empty();
    }

    private bool Waits(object troop)
    {
        for (var i = 0; i < _troops.Count; i++)
        {
            if (ReferenceEquals(_troops[i], troop))
                return true;
        }

        return false;
    }

    private void RemoveAt(int i)
    {
        _waiting.RemoveAt(i);
        _troops.RemoveAt(i);
    }

    private void Empty()
    {
        _waiting.Clear();
        _troops.Clear();
    }
}
