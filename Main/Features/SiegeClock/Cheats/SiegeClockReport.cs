using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace TAOM.Features.SiegeClock.Cheats;

public struct SiegeClockRow
{
    public string Name;
    public string Owner;
    public bool IsTown;
    public float SiegeDays;
    public int FoodStore;
    public int FoodLimit;
    public float FoodChange;
    public int MarketFood;
    public float DaysStarving;
    public float ClockHours;
    public float StrengthRatio;
    public int BesiegerFoodDays;
    public float Cohesion;
}

public static class SiegeClockReport
{
    public const string NotAvailable = "n/a";

    public static float Ratio(float besiegerStrength, float defenderStrength) =>
        defenderStrength > 0f ? besiegerStrength / defenderStrength : float.NaN;

    public static float Median(IReadOnlyList<int> values)
    {
        if (values.Count == 0)
            return float.NaN;
        var sorted = values.OrderBy(v => v).ToList();
        int mid = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2f;
    }

    public static string Line(SiegeClockRow row) =>
        $"{row.Name} ({row.Owner}) {(row.IsTown ? "town" : "castle")}: "
        + $"day {Num(row.SiegeDays, "0.0")}, store {row.FoodStore}/{row.FoodLimit}, change {Num(row.FoodChange, "0.0")}/day, "
        + $"market food {row.MarketFood}, starving {Num(row.DaysStarving, "0.0")} days, clock {Num(row.ClockHours, "0")} h, "
        + $"strength {Num(row.StrengthRatio, "0.00")}, besieger food {(row.BesiegerFoodDays < 0 ? NotAvailable : row.BesiegerFoodDays + " days")}, "
        + $"cohesion {Num(row.Cohesion, "0.0")}";

    public static string Summary(IReadOnlyList<SiegeClockRow> rows)
    {
        if (rows.Count == 0)
            return "No fort is under siege.";
        int towns = rows.Count(r => r.IsTown);
        var emptied = rows.Where(r => r.IsTown && r.FoodStore <= 0).Select(r => r.MarketFood).ToList();
        return $"Sieges: {rows.Count} ({towns} towns, {rows.Count - towns} castles). "
            + $"Median market food of the {emptied.Count} towns with an empty store: {Num(Median(emptied), "0.#")}.";
    }

    public static string Report(IReadOnlyList<SiegeClockRow> rows)
    {
        var text = new StringBuilder();
        foreach (var row in rows)
            text.AppendLine(Line(row));
        text.AppendLine(Summary(rows));
        return text.ToString();
    }

    private static string Num(float value, string format) =>
        float.IsNaN(value) || float.IsInfinity(value) ? NotAvailable : value.ToString(format, CultureInfo.InvariantCulture);
}
