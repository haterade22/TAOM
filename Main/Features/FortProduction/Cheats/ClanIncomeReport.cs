using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TAOM.Features.SiegeClock.Cheats;

namespace TAOM.Features.FortProduction.Cheats;

public struct ClanIncomeRow
{
    public string Kind;
    public int Income;
    public int FiefIncome;
}

public struct ClanIncomeSnapshot
{
    public int Day;
    public IReadOnlyList<ClanIncomeRow> Rows;
    public int UnreadableClans;
    public int TownsAtZeroGold;
    public int TotalTowns;
    public int CastleVillagesNoTrade;
    public int TotalCastleVillages;
}

public static class ClanIncomeReport
{
    public const string TownKind = "town";
    public const string CastleKind = "castle";
    public const string NoFiefKind = "none";
    public const string NotAvailable = "n/a";

    public static string Kind(bool ownsTown, int fiefCount) =>
        ownsTown ? TownKind : fiefCount > 0 ? CastleKind : NoFiefKind;

    public static bool FitsInt(float value) => value > int.MinValue && value < int.MaxValue;

    public static float Ratio(float castleMedian, float townMedian) =>
        !(townMedian > 0f) || float.IsNaN(castleMedian) ? float.NaN : castleMedian / townMedian;

    public static string MachineLine(ClanIncomeSnapshot snapshot) =>
        FormatMachineLine(Compute(snapshot));

    public static string Report(ClanIncomeSnapshot snapshot)
    {
        var s = Compute(snapshot);
        var text = new StringBuilder();
        text.AppendLine($"Day {Int(s.Day)} AI clan daily income (fief income: towns, castles and their villages only):");
        text.AppendLine($"Town clans ({Int(s.Town.Count)}): median {Num(s.Town.Median, "0.#")}, fief income {Num(s.Town.FiefMedian, "0.#")}");
        text.AppendLine($"Castle-only clans ({Int(s.Castle.Count)}): median {Num(s.Castle.Median, "0.#")}, fief income {Num(s.Castle.FiefMedian, "0.#")}");
        text.AppendLine($"No-fief clans ({Int(s.NoFief.Count)}): median {Num(s.NoFief.Median, "0.#")}");
        text.AppendLine($"Castle/town median ratio: {Num(s.Ratio, "0.00")} (healthy 0.50 to 0.90, overshoot above 1.10)");
        text.AppendLine($"Castle/town fief income ratio: {Num(s.FiefRatio, "0.00")} (without kingdom support and tribute)");
        text.AppendLine($"Towns at zero gold: {Int(s.TownsAtZeroGold)}/{Int(s.TotalTowns)} ({SharePercent(s.TownsAtZeroGold, s.TotalTowns)})");
        text.AppendLine($"Castle villages with no trade bound: {Int(s.CastleVillagesNoTrade)}/{Int(s.TotalCastleVillages)} ({SharePercent(s.CastleVillagesNoTrade, s.TotalCastleVillages)})");
        text.AppendLine($"Clans left out, income not a whole number in range: {Int(s.UnreadableClans)}");
        text.AppendLine(FormatMachineLine(s));
        return text.ToString();
    }

    private static string FormatMachineLine(Stats s) =>
        $"[ClanIncome] day={Int(s.Day)} town_clans={Int(s.Town.Count)} town_median={Num(s.Town.Median, "0.#")} "
        + $"castle_clans={Int(s.Castle.Count)} castle_median={Num(s.Castle.Median, "0.#")} ratio={Num(s.Ratio, "0.00")} "
        + $"nofief_clans={Int(s.NoFief.Count)} nofief_median={Num(s.NoFief.Median, "0.#")} "
        + $"towns_zero_gold={Int(s.TownsAtZeroGold)}/{Int(s.TotalTowns)} "
        + $"castle_villages_no_trade={Int(s.CastleVillagesNoTrade)}/{Int(s.TotalCastleVillages)} "
        + $"town_fief_median={Num(s.Town.FiefMedian, "0.#")} castle_fief_median={Num(s.Castle.FiefMedian, "0.#")} "
        + $"fief_ratio={Num(s.FiefRatio, "0.00")} unreadable_clans={Int(s.UnreadableClans)}";

    private static Stats Compute(ClanIncomeSnapshot snapshot)
    {
        var rows = snapshot.Rows ?? Array.Empty<ClanIncomeRow>();
        var town = Group.Of(rows, TownKind);
        var castle = Group.Of(rows, CastleKind);
        return new Stats
        {
            Day = snapshot.Day,
            Town = town,
            Castle = castle,
            NoFief = Group.Of(rows, NoFiefKind),
            Ratio = Ratio(castle.Median, town.Median),
            FiefRatio = Ratio(castle.FiefMedian, town.FiefMedian),
            UnreadableClans = snapshot.UnreadableClans,
            TownsAtZeroGold = snapshot.TownsAtZeroGold,
            TotalTowns = snapshot.TotalTowns,
            CastleVillagesNoTrade = snapshot.CastleVillagesNoTrade,
            TotalCastleVillages = snapshot.TotalCastleVillages,
        };
    }

    private static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Num(float value, string format) =>
        float.IsNaN(value) || float.IsInfinity(value) ? NotAvailable : value.ToString(format, CultureInfo.InvariantCulture);

    private static string SharePercent(int count, int total) =>
        total > 0 ? ((count * 100f) / total).ToString("0.0", CultureInfo.InvariantCulture) + "%" : NotAvailable;

    private struct Group
    {
        public int Count;
        public float Median;
        public float FiefMedian;

        public static Group Of(IReadOnlyList<ClanIncomeRow> rows, string kind)
        {
            var income = new List<int>();
            var fief = new List<int>();
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Kind != kind)
                    continue;
                income.Add(rows[i].Income);
                fief.Add(rows[i].FiefIncome);
            }

            return new Group { Count = income.Count, Median = SiegeClockReport.Median(income), FiefMedian = SiegeClockReport.Median(fief) };
        }
    }

    private struct Stats
    {
        public int Day;
        public Group Town;
        public Group Castle;
        public Group NoFief;
        public float Ratio;
        public float FiefRatio;
        public int UnreadableClans;
        public int TownsAtZeroGold;
        public int TotalTowns;
        public int CastleVillagesNoTrade;
        public int TotalCastleVillages;
    }
}
