using System;

namespace TAOM.Adapters;

/// <summary>
/// The war state of all pairs of factions as one short text (#1713). Two campaigns with the same factions and the same wars give the same
/// text, in whatever order the pairs and their sides are added.
/// </summary>
public sealed class WarStateSum
{
    private const ulong FnvOffset = 14695981039346656037;
    private const ulong FnvPrime = 1099511628211;

    private ulong _sum;

    public int Pairs { get; private set; }

    public int Wars { get; private set; }

    public void Add(string sideA, string sideB, bool atWar)
    {
        Pairs++;
        if (!atWar)
            return;

        Wars++;
        var ordered = string.CompareOrdinal(sideA, sideB) <= 0;
        unchecked
        {
            _sum += Hash(Hash(Hash(FnvOffset, ordered ? sideA : sideB), "|"), ordered ? sideB : sideA);
        }
    }

    public override string ToString() => FormattableString.Invariant($"pairs={Pairs} wars={Wars} sum={_sum:x16}");

    private static ulong Hash(ulong hash, string text)
    {
        unchecked
        {
            foreach (var character in text)
                hash = (hash ^ character) * FnvPrime;
        }

        return hash;
    }
}
