using System;
using System.Collections.Concurrent;
using System.Threading;
using TAOM.Core.Collections;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// A troop's profile by its key, found once and then read. The key is an engine object, held by reference identity
/// (<see cref="ReferenceIdentity"/>): an engine type's own Equals is not trusted. A null key is a mount or a missing
/// character and gets <see cref="TroopRoleProfile.None"/>. Concurrent: the models read it from any thread, and two
/// threads that miss together at worst resolve twice, which is harmless because the resolver is pure. A resolve that an
/// <see cref="Invalidate"/> or a <see cref="Clear"/> overtakes is returned to its caller but not kept, so a profile
/// built from state that has since changed (a captain read just before he was named the general) never outlives the
/// change: the store and the invalidate share one lock and one epoch, and a store is made only if the epoch the resolve
/// began under is still the current one. Reads of a kept profile take no lock.
/// </summary>
public sealed class TroopRoleCache<TKey> where TKey : class
{
    private readonly ConcurrentDictionary<TKey, TroopRoleProfile> _profiles = new ConcurrentDictionary<TKey, TroopRoleProfile>(ReferenceIdentity.Instance);
    private readonly Func<TKey, TroopRoleProfile> _resolve;
    private readonly object _gate = new object();
    private int _epoch;

    public TroopRoleCache(Func<TKey, TroopRoleProfile> resolve) => _resolve = resolve;

    public TroopRoleProfile Get(TKey? key)
    {
        if (key == null)
            return TroopRoleProfile.None;
        if (_profiles.TryGetValue(key, out var kept))
            return kept;
        var epoch = Volatile.Read(ref _epoch);
        var made = _resolve(key);
        lock (_gate)
        {
            if (epoch != _epoch)
                return made;
            return _profiles.GetOrAdd(key, made);
        }
    }

    /// <summary>Forgets one key, so its next read resolves again; a resolve in flight is not kept.</summary>
    public void Invalidate(TKey? key)
    {
        if (key == null)
            return;
        lock (_gate)
        {
            _epoch++;
            _profiles.TryRemove(key, out _);
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _epoch++;
            _profiles.Clear();
        }
    }
}
