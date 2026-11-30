using System;
using System.Collections.Generic;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>One valid bane rule with its race names turned into engine race ids: the selectors as sets, the weapon classes as a bit mask, the percents by race id.</summary>
public sealed class CompiledBane
{
    public CompiledBane(HashSet<string> items, HashSet<string> cultures, HashSet<string> wielders, ulong classMask, int[] raceIds, float[] percents)
    {
        WielderCultures = wielders;
        Items = items;
        ItemCultures = cultures;
        ClassMask = classMask;
        RaceIds = raceIds;
        Percents = percents;
    }

    public HashSet<string> Items { get; }

    public HashSet<string> ItemCultures { get; }

    /// <summary>The culture ids of the troops the rule works for; empty means every wielder.</summary>
    public HashSet<string> WielderCultures { get; }

    /// <summary>The weapon classes the culture selector is limited to, as <c>1 &lt;&lt; (int)WeaponClass</c> bits; zero means every class.</summary>
    public ulong ClassMask { get; }

    public int[] RaceIds { get; }

    public float[] Percents { get; }
}

/// <summary>
/// The bane rules of the data with their race names resolved (#1652 slice 8). Built once per process, on first use, because the engine's race registry is empty
/// when the data loads. A race name is resolved through the caller's lookup, the one the resolver uses for every other race name; a rule that names a race
/// that is not one, or whose id does not fit the 64 bits of <see cref="RaceMask"/>, is left out whole and reported in <see cref="Problems"/>. Pure: it reads
/// no engine type and logs nothing.
/// </summary>
public sealed class BaneBook
{
    /// <summary>The engine's race ids are the positions of a race list a few dozen long at most (15 on 2026-09-05); the mask holds ids 0 to 63.</summary>
    public const int MaskBits = 64;

    public static readonly BaneBook Empty = new BaneBook(new List<CompiledBane>(), 0UL, 0, Array.Empty<string>());

    private BaneBook(List<CompiledBane> rules, ulong raceMask, int skipped, IReadOnlyList<string> problems)
    {
        Rules = rules;
        RaceMask = raceMask;
        SkippedRules = skipped;
        Problems = problems;
    }

    /// <summary>The rules that resolved, in file order.</summary>
    public IReadOnlyList<CompiledBane> Rules { get; }

    /// <summary>True when at least one rule resolved: the one bool the damage hook tests first.</summary>
    public bool Any => Rules.Count > 0;

    /// <summary>The races any rule names, one bit for each engine race id.</summary>
    public ulong RaceMask { get; }

    /// <summary>The highest race id any rule names, or -1 for none.</summary>
    public int HighestRaceId
    {
        get
        {
            for (var id = MaskBits - 1; id >= 0; id--)
                if ((RaceMask & (1UL << id)) != 0)
                    return id;
            return -1;
        }
    }

    public int SkippedRules { get; }

    /// <summary>One line for each rule that was left out and why, for the caller to log once.</summary>
    public IReadOnlyList<string> Problems { get; }

    public static BaneBook Build(IReadOnlyList<BaneRuleRow> rows, Func<string, int?> raceIdOf)
    {
        if (rows.Count == 0)
            return Empty;
        var rules = new List<CompiledBane>();
        var problems = new List<string>();
        var mask = 0UL;
        for (var i = 0; i < rows.Count; i++)
        {
            var rule = Compile(rows[i], raceIdOf, out var problem);
            if (rule == null)
            {
                problems.Add("banes[" + i + "] skipped: " + problem);
                continue;
            }
            rules.Add(rule);
            foreach (var id in rule.RaceIds)
                mask |= 1UL << id;
        }
        return new BaneBook(rules, mask, problems.Count, problems);
    }

    private static CompiledBane? Compile(BaneRuleRow row, Func<string, int?> raceIdOf, out string problem)
    {
        problem = "";
        var classMask = 0UL;
        if (row.WeaponClasses is { Count: > 0 } && !WeakToRule.TryParseMask(row.WeaponClasses, out classMask, out var badName))
        {
            problem = "weaponClasses names " + (badName ?? "an empty name") + ", which is not a weapon class";
            return null;
        }
        var items = new HashSet<string>(row.Items ?? new List<string>(), StringComparer.Ordinal);
        var cultures = new HashSet<string>(row.ItemCultures ?? new List<string>(), StringComparer.Ordinal);
        if (items.Count == 0 && cultures.Count == 0)
        {
            problem = "a rule needs items or itemCultures";
            return null;
        }
        if (row.Races == null || row.Races.Count == 0)
        {
            problem = "races needs at least one race";
            return null;
        }
        var ids = new List<int>();
        var percents = new List<float>();
        foreach (var pair in row.Races)
        {
            var id = raceIdOf(pair.Key);
            if (id == null)
            {
                problem = "race '" + pair.Key + "' is not a race";
                return null;
            }
            if (id.Value < 0 || id.Value >= MaskBits)
            {
                problem = "race '" + pair.Key + "' has id " + id.Value + ", which does not fit the 64-race mask";
                return null;
            }
            ids.Add(id.Value);
            percents.Add(pair.Value);
        }
        return new CompiledBane(items, cultures, new HashSet<string>(row.WielderCultures ?? new List<string>(), StringComparer.Ordinal), classMask, ids.ToArray(), percents.ToArray());
    }
}
