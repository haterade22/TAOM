using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using TAOM.Core.Collections;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>What the table needs to know of a weapon item to match it against the rules: its id and its culture's id (null for an item with none).</summary>
public readonly struct BaneItemInfo
{
    public BaneItemInfo(string? id, string? cultureId)
    {
        Id = id;
        CultureId = cultureId;
    }

    public string? Id { get; }

    public string? CultureId { get; }
}

/// <summary>One part of an item's answer: percents by race id, for the weapon classes in <see cref="Mask"/> (zero means every class) and the wielders in <see cref="Wielders"/> (null means anyone).</summary>
internal readonly struct BanePart
{
    public BanePart(ulong mask, HashSet<string>? wielders, float[] percents)
    {
        Mask = mask;
        Wielders = wielders;
        Percents = percents;
    }

    public ulong Mask { get; }

    public HashSet<string>? Wielders { get; }

    public float[] Percents { get; }
}

/// <summary>What the rules give one item: its parts. Immutable, so any thread may read it.</summary>
internal sealed class BaneEntry
{
    /// <summary>The one entry shared by every item no rule matches.</summary>
    public static readonly BaneEntry None = new BaneEntry(Array.Empty<BanePart>());

    private readonly BanePart[] _parts;

    public BaneEntry(BanePart[] parts) => _parts = parts;

    /// <summary>The highest percent of the parts that fit the class and the wielder. The wielder's culture is compared last, and only for a part that would raise the answer.</summary>
    public float PercentFor(int raceId, ulong classBit, string? wielderCultureId)
    {
        var best = 0f;
        for (var i = 0; i < _parts.Length; i++)
        {
            var part = _parts[i];
            if ((part.Mask == 0UL || (part.Mask & classBit) != 0UL) && (uint)raceId < (uint)part.Percents.Length && part.Percents[raceId] > best
                && (part.Wielders == null || (wielderCultureId != null && part.Wielders.Contains(wielderCultureId))))
                best = part.Percents[raceId];
        }
        return best;
    }
}

/// <summary>
/// The bane rules as the damage hook asks them (#1652 slice 8, docs/features/troop-roles.md "Bane weapons and poisoned missiles"), in an order that lets almost
/// every blow leave after one test: <see cref="Any"/> (one bool), then <see cref="MayApply"/> (the victim's race against a mask of every race any rule names),
/// and only then the weapon item, looked up in a cache keyed by the item OBJECT, never its id. An item is read the first time it is seen: its id and culture
/// are matched against every rule once, and the answer is kept as a few arrays of percents by race id, or as one shared empty entry for an item no rule
/// matches. The one string compared after that is the wielder's culture id, for a part of a rule that names its wielders. Generic over the item so that every rule
/// has a plain test; the cache holds one entry for each distinct weapon item seen since <see cref="ForgetItems"/>. Any thread may ask: the cache is concurrent, two threads that see an item together at worst build its entry twice, and an entry is
/// immutable. When several rules match one item and race the highest percent wins; they never add.
/// </summary>
public sealed class BaneTable<TItem>
    where TItem : class
{
    private readonly BaneBook _book;
    private readonly Func<TItem, BaneItemInfo> _read;
    private readonly Func<TItem, BaneEntry> _build;
    private readonly ConcurrentDictionary<TItem, BaneEntry> _cache = new ConcurrentDictionary<TItem, BaneEntry>(ReferenceIdentity.Instance);
    private readonly int _arrayLength;

    public BaneTable(BaneBook book, Func<TItem, BaneItemInfo> read)
    {
        _book = book;
        _read = read;
        _build = Build;
        _arrayLength = book.HighestRaceId + 1;
    }

    /// <summary>True when at least one rule resolved. The first test of the hot path.</summary>
    public bool Any => _book.Any;

    /// <summary>The number of weapon items the cache holds. Counts under the dictionary's locks: for tests and checks, never for a blow.</summary>
    public int CachedItems => _cache.Count;

    /// <summary>
    /// The second test: some rule names this race. A race id that is negative or beyond the 64 bits of the mask is never named, so it fails here and the item
    /// is not read.
    /// </summary>
    public bool MayApply(int raceId) => _book.Any && (uint)raceId < BaneBook.MaskBits && ((_book.RaceMask >> raceId) & 1UL) != 0UL;

    /// <summary>
    /// The percent more damage the weapon deals a victim of this race, or zero. <paramref name="classBit"/> is the bit <c>1 &lt;&lt; (int)WeaponClass</c> of the
    /// weapon's current usage, zero for none. The item is not touched unless the race is in the mask and the item is not null.
    /// </summary>
    public float PercentFor(TItem? item, int raceId, ulong classBit, string? wielderCultureId = null)
    {
        if (item == null || !MayApply(raceId))
            return 0f;
        return Entry(item).PercentFor(raceId, classBit, wielderCultureId);
    }

    /// <summary>
    /// Empties the item cache. The engine builds new item objects for each game it starts, so an entry of an earlier game is never asked again and only keeps
    /// its item alive; the mission's end calls this, and an item's entry is built again the first time the next mission sees it.
    /// </summary>
    public void ForgetItems() => _cache.Clear();

    /// <summary>The cache entry of an item, built on first sight. Internal so a test can see which entries are shared.</summary>
    internal object EntryOf(TItem item) => Entry(item);

    private BaneEntry Entry(TItem item)
    {
        if (_cache.TryGetValue(item, out var entry))
            return entry;
        return _cache.GetOrAdd(item, _build);
    }

    private BaneEntry Build(TItem item)
    {
        var info = _read(item);
        Dictionary<ulong, float[]>? open = null;
        List<BanePart>? parts = null;
        foreach (var rule in _book.Rules)
        {
            var byId = info.Id != null && rule.Items.Contains(info.Id);
            var byCulture = !byId && info.CultureId != null && rule.ItemCultures.Contains(info.CultureId);
            if (!byId && !byCulture)
                continue;
            var mask = byId ? 0UL : rule.ClassMask;
            if (rule.WielderCultures.Count > 0)
            {
                var own = new float[_arrayLength];
                Raise(own, rule);
                (parts ??= new List<BanePart>()).Add(new BanePart(mask, rule.WielderCultures, own));
                continue;
            }
            open ??= new Dictionary<ulong, float[]>();
            if (!open.TryGetValue(mask, out var percents))
                open[mask] = percents = new float[_arrayLength];
            Raise(percents, rule);
        }
        if (open == null && parts == null)
            return BaneEntry.None;
        parts ??= new List<BanePart>();
        if (open != null)
            foreach (var pair in open)
                parts.Add(new BanePart(pair.Key, null, pair.Value));
        return new BaneEntry(parts.ToArray());
    }

    /// <summary>The highest percent wins where two rules name one race of one item.</summary>
    private static void Raise(float[] percents, CompiledBane rule)
    {
        for (var i = 0; i < rule.RaceIds.Length; i++)
            if (rule.Percents[i] > percents[rule.RaceIds[i]])
                percents[rule.RaceIds[i]] = rule.Percents[i];
    }
}
