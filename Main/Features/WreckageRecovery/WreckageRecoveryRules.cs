using System;
using System.Collections.Generic;

namespace TAOM.Features.WreckageRecovery;

/// <summary>One stack of a battle site's wounded, as the patch reads it off a casualty roster.</summary>
public readonly struct WreckageCasualty<T>
{
    public WreckageCasualty(T troop, int tier, bool isHero, int count)
    {
        Troop = troop;
        Tier = tier;
        IsHero = isHero;
        Count = count;
    }

    public T Troop { get; }
    public int Tier { get; }
    public bool IsHero { get; }
    public int Count { get; }
}

/// <summary>A troop type the player can recover, and how many of it fell wounded.</summary>
public sealed class RecoverableTroop<T>
{
    public RecoverableTroop(T troop, int count)
    {
        Troop = troop;
        Count = count;
    }

    public T Troop { get; }
    public int Count { get; internal set; }
}

/// <summary>
/// Who the "recover troops" result of a battle site may return (#1644). Vanilla draws troop types from the dead and the
/// wounded of both sides and never reads how many fell; here only the wounded count, each type up to its wounded count,
/// and a troop that would desert the main party is left on the field.
/// </summary>
public static class WreckageRecoveryRules
{
    /// <summary>
    /// The recoverable wounded: no hero, tier at or below <paramref name="tierLimit"/> (vanilla's test), at least one
    /// wounded, and not a troop <paramref name="wouldDesert"/> names. The same troop in both sides' rosters is one entry.
    /// </summary>
    public static List<RecoverableTroop<T>> Pool<T>(IEnumerable<WreckageCasualty<T>> wounded, int tierLimit, Func<T, bool> wouldDesert)
    {
        var pool = new List<RecoverableTroop<T>>();
        var byTroop = new Dictionary<T, RecoverableTroop<T>>();
        foreach (var stack in wounded)
        {
            if (stack.IsHero || stack.Count <= 0 || stack.Tier > tierLimit || stack.Troop == null)
                continue;
            if (byTroop.TryGetValue(stack.Troop, out var known))
            {
                known.Count += stack.Count;
                continue;
            }

            if (wouldDesert(stack.Troop))
                continue;
            var entry = new RecoverableTroop<T>(stack.Troop, stack.Count);
            byTroop.Add(stack.Troop, entry);
            pool.Add(entry);
        }

        return pool;
    }

    public static int Total<T>(IReadOnlyList<RecoverableTroop<T>> pool)
    {
        var total = 0;
        foreach (var entry in pool)
            total += entry.Count;
        return total;
    }

    /// <summary>
    /// Vanilla's smallest roll of survivors found (<c>MBRandom.RandomInt(2, 5)</c> for a small site, v1.5.7 :1107-1119).
    /// The count formula keeps <c>Round(found x 0.4)</c> whatever the skill, so from 2 found at least one is saved; from 1
    /// found a surgeon below Medicine 75 saves none, and the menu would say "1 wounded survivors".
    /// </summary>
    public const int MinimumFound = 2;

    /// <summary>Whether the result may be offered: at least <see cref="MinimumFound"/> recoverable wounded.</summary>
    public static bool CanOffer(int recoverable) => recoverable >= MinimumFound;

    /// <summary>
    /// The results line for <paramref name="recovered"/> troops: vanilla's "some wounded troops" (v1.5.7 :1087), or for
    /// none vanilla's "nothing of value" (:1357). The draw is empty when the pool shrank after the player accepted (a lost
    /// battle lowers the tier limit, a setting or the clan's kingdom changed); the results menu still needs a line, or
    /// vanilla asserts and shows no option (:1007-1022).
    /// </summary>
    public static string Explanation(int recovered)
        => recovered > 0 ? "{=c7tVGjOl}some wounded troops" : "{=raa8Qxeh}nothing of value";

    /// <summary>The number of survivors the menu reports: vanilla's roll, never more than the recoverable wounded.</summary>
    public static int CapFound(int rolled, int recoverable) => Math.Max(0, Math.Min(rolled, recoverable));

    /// <summary>
    /// Draws up to <paramref name="count"/> troops without replacement, each type weighted by its count.
    /// <paramref name="randomBelow"/> returns a value in [0, n); a value outside it is clamped, because it would match no
    /// entry and the loop would not end. The pool passed in is not changed.
    /// </summary>
    public static List<T> Draw<T>(IReadOnlyList<RecoverableTroop<T>> pool, int count, Func<int, int> randomBelow)
    {
        var left = new List<RecoverableTroop<T>>(pool.Count);
        foreach (var entry in pool)
            left.Add(new RecoverableTroop<T>(entry.Troop, entry.Count));
        var total = Total(left);
        var drawn = new List<T>();
        while (drawn.Count < count && total > 0)
        {
            var roll = Math.Max(0, Math.Min(randomBelow(total), total - 1));
            for (var i = 0; i < left.Count; i++)
            {
                if (roll >= left[i].Count)
                {
                    roll -= left[i].Count;
                    continue;
                }

                drawn.Add(left[i].Troop);
                left[i].Count--;
                total--;
                break;
            }
        }

        return drawn;
    }
}
