using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace TAOM.Features.FortProduction.Cheats;

public struct VillageOutputRow
{
    public string VillageId;
    public string VillageType;
    public string BoundId;
    public bool BoundIsCastle;
    public int Garrison;
    public bool BoundUnderSiege;
    public string TradeTownId;
    public string OwnerCulture;
    public float CastleFactor;
    public float BaseValue;
    public float TotalValue;
}

public struct VillageOutputSnapshot
{
    public int Day;
    public IReadOnlyList<VillageOutputRow> Rows;
    public bool Enabled;
    public int MinGarrison;
    public string? Filter;
}

/// <summary>
/// The text of <c>taom.print_village_output</c> (#1689): each village's daily output at base item value, the share the castle village
/// bonus adds (base times its factor: the engine sums factors, <c>ExplainedNumber</c> result = base x (1 + sum)), and where it goes. Pure.
/// </summary>
public static class VillageOutputReport
{
    private const string Prefix = "[VillageOutput] ";
    private const int TradeTownsShown = 10;
    private const string NoTrade = "-";

    public static string Report(VillageOutputSnapshot snapshot)
    {
        var rows = snapshot.Rows ?? Array.Empty<VillageOutputRow>();
        var text = new StringBuilder();
        if (rows.Count == 0)
            return Prefix + "day=" + Int(snapshot.Day) + ": no villages to read";

        if (!string.IsNullOrWhiteSpace(snapshot.Filter))
            return Detail(rows, snapshot.Filter!.Trim());

        var castle = rows.Where(r => r.BoundIsCastle).ToList();
        var on = castle.Count(r => r.CastleFactor > 0f);
        var off = castle.Where(r => !(r.CastleFactor > 0f)).ToList();
        var disabled = snapshot.Enabled ? 0 : off.Count;
        var besieged = snapshot.Enabled ? off.Count(r => r.BoundUnderSiege) : 0;
        var lowGarrison = snapshot.Enabled ? off.Count(r => !r.BoundUnderSiege && r.Garrison < snapshot.MinGarrison) : 0;
        var other = off.Count - disabled - besieged - lowGarrison;
        text.Append(Prefix).Append("day=").Append(Int(snapshot.Day)).Append(" villages=").Append(Int(rows.Count))
            .Append(" town_villages=").Append(Int(rows.Count - castle.Count)).Append(" castle_villages=").Append(Int(castle.Count))
            .Append(" castle_bonus_on=").Append(Int(on)).Append(" off: garrison_under_").Append(Int(snapshot.MinGarrison)).Append('=')
            .Append(Int(lowGarrison)).Append(" besieged=").Append(Int(besieged)).Append(" disabled=").Append(Int(disabled))
            .Append(" other=").Append(Int(other)).Append('\n');

        var all = rows.Sum(r => r.TotalValue);
        var castleValue = castle.Sum(r => r.TotalValue);
        var bonus = rows.Sum(Bonus);
        var share = all > 0f ? 100f * bonus / all : float.NaN;
        text.Append(Prefix).Append("daily output at base item value: all=").Append(N0(all)).Append(" town_villages=").Append(N0(all - castleValue))
            .Append(" castle_villages=").Append(N0(castleValue)).Append("; castle bonus ").Append(Signed(bonus)).Append(" (")
            .Append(IsFinite(share) ? share.ToString("0.0", CultureInfo.InvariantCulture) : "n/a").Append(" pct of all)\n");

        text.Append(Prefix).Append("output over base, median: town villages ").Append(OverBase(rows.Where(r => !r.BoundIsCastle)))
            .Append(", castle villages with the bonus ").Append(OverBase(castle.Where(r => r.CastleFactor > 0f)))
            .Append(", castle villages without it ").Append(OverBase(off)).Append('\n');

        foreach (var culture in rows.GroupBy(r => string.IsNullOrEmpty(r.OwnerCulture) ? NoTrade : r.OwnerCulture)
                     .OrderByDescending(g => g.Sum(r => r.TotalValue)).ThenBy(g => g.Key, StringComparer.Ordinal))
        {
            var cultureBonus = culture.Sum(Bonus);
            text.Append(Prefix).Append("culture=").Append(culture.Key).Append(" villages=").Append(Int(culture.Count()))
                .Append(" output=").Append(N0(culture.Sum(r => r.TotalValue)))
                .Append(" other_factors=").Append(Signed(culture.Sum(r => r.TotalValue - r.BaseValue) - cultureBonus))
                .Append(" castle_bonus=").Append(Signed(cultureBonus)).Append('\n');
        }

        var towns = castle.Where(r => r.CastleFactor > 0f && !string.IsNullOrEmpty(r.TradeTownId) && r.TradeTownId != NoTrade)
            .GroupBy(r => r.TradeTownId).OrderByDescending(g => g.Sum(Bonus)).ThenBy(g => g.Key, StringComparer.Ordinal).ToList();
        foreach (var town in towns.Take(TradeTownsShown))
        {
            text.Append(Prefix).Append("trade town ").Append(town.Key).Append(": castle bonus ").Append(Signed(town.Sum(Bonus)))
                .Append(" a day from ").Append(Int(town.Count())).Append(" village(s)\n");
        }

        if (towns.Count > TradeTownsShown)
            text.Append(Prefix).Append("trade towns: the top ").Append(Int(TradeTownsShown)).Append(" of ").Append(Int(towns.Count)).Append(" shown\n");

        return text.ToString().TrimEnd('\n');
    }

    private static string Detail(IReadOnlyList<VillageOutputRow> rows, string filter)
    {
        var matches = rows.Where(r => Same(r.VillageId, filter) || Same(r.BoundId, filter) || Same(r.TradeTownId, filter)).ToList();
        if (matches.Count == 0)
            return Prefix + "no village matches '" + filter + "' (give a village, a fort or a trade town id)";

        var text = new StringBuilder();
        foreach (var r in matches)
        {
            text.Append(Prefix).Append("village ").Append(r.VillageId).Append(" (").Append(r.VillageType).Append(") bound=").Append(r.BoundId)
                .Append(" castle=").Append(r.BoundIsCastle ? 1 : 0).Append(" garrison=").Append(Int(r.Garrison))
                .Append(" siege=").Append(r.BoundUnderSiege ? 1 : 0).Append(" trade=").Append(r.TradeTownId).Append(" owner=").Append(r.OwnerCulture)
                .Append(" base=").Append(N0(r.BaseValue)).Append(" total=").Append(N0(r.TotalValue))
                .Append(" castle_factor=").Append(r.CastleFactor.ToString("0.##", CultureInfo.InvariantCulture)).Append('\n');
        }

        return text.ToString().TrimEnd('\n');
    }

    private static float Bonus(VillageOutputRow r) => r.CastleFactor > 0f ? r.BaseValue * r.CastleFactor : 0f;

    private static string OverBase(IEnumerable<VillageOutputRow> rows)
    {
        var ratios = rows.Where(r => r.BaseValue > 0f).Select(r => r.TotalValue / r.BaseValue).Where(IsFinite).OrderBy(x => x).ToList();
        if (ratios.Count == 0)
            return "n/a (n=0)";

        var mid = ratios.Count / 2;
        var median = ratios.Count % 2 == 1 ? ratios[mid] : (ratios[mid - 1] + ratios[mid]) / 2f;
        return "x" + median.ToString("0.00", CultureInfo.InvariantCulture) + " (n=" + Int(ratios.Count) + ")";
    }

    private static string N0(float value) => IsFinite(value) ? value.ToString("N0", CultureInfo.InvariantCulture) : "n/a";

    private static string Signed(float value) => !IsFinite(value) ? "n/a" : value < 0f ? N0(value) : "+" + N0(value);

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    private static bool Same(string? id, string filter) => string.Equals(id, filter, StringComparison.OrdinalIgnoreCase);

    private static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);
}
