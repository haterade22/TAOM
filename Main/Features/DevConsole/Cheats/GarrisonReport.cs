using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TAOM.Features.DevConsole.Cheats;

public struct GarrisonLine
{
    public string? Name;
    public float Value;
}

public struct GarrisonSection
{
    public float Result;
    public IReadOnlyList<GarrisonLine>? Lines;
}

public struct GarrisonFortRow
{
    public bool IsUnknown;
    public string? Id;
    public string? Name;
    public bool IsTown;
    public string? Realm;
    public string? Owner;
    public string? Culture;
    public string? RealmCulture;
    public string? FortCulture;
    public string? Rank;
    public int Men;
    public GarrisonSection SizeLimit;
    public int? EnforcedLimit;
    public GarrisonSection? Wage;
    public GarrisonSection DailyChange;
    public GarrisonSection Food;
}

public static class GarrisonReport
{
    public const string NotAvailable = "n/a";
    public const string None = "none";
    public const string NoName = "(no name)";
    public const string NoGarrison = "no garrison";

    public static readonly string[] DefaultFortIds =
    {
        "town_EW1",
        "town_EW2",
        "castle_EW1",
        "town_EW3",
        "town_M1",
        "town_U1",
        "town_ES1",
        "castle_ES1",
        "town_R1",
        "town_GBC1",
    };

    public static GarrisonFortRow Unknown(string id) => new()
    {
        IsUnknown = true,
        Id = id,
    };

    public static IReadOnlyList<string> TargetIds(IReadOnlyList<string>? args)
    {
        if (args == null || args.Count == 0)
            return DefaultFortIds;
        var ids = new List<string>(args.Count);
        for (int i = 0; i < args.Count; i++)
        {
            var id = args[i]?.Trim();
            if (!string.IsNullOrEmpty(id))
                ids.Add(id!);
        }

        return ids.Count > 0 ? ids : DefaultFortIds;
    }

    public static string Header(GarrisonFortRow row) =>
        $"{ValueOrNone(row.Id)} {FortName(row)} ({(row.IsTown ? "town" : "castle")}) "
        + $"realm={ValueOrNone(row.Realm)} owner={ValueOrNone(row.Owner)} culture={ValueOrNone(row.Culture)} "
        + $"realm_culture={ValueOrNone(row.RealmCulture)} fort_culture={ValueOrNone(row.FortCulture)} "
        + $"rank={ValueOrNone(row.Rank)} men={Int(row.Men)}";

    public static string MachineLine(GarrisonFortRow row)
    {
        var wage = row.Wage.HasValue ? Num(row.Wage.Value.Result) : None;
        var enforced = row.EnforcedLimit.HasValue ? Int(row.EnforcedLimit.Value) : None;
        return $"[Garrison] f={ValueOrNone(row.Id)} realm={ValueOrNone(row.Realm)} culture={ValueOrNone(row.Culture)} "
            + $"realm_culture={ValueOrNone(row.RealmCulture)} fort_culture={ValueOrNone(row.FortCulture)} "
            + $"rank={ValueOrNone(row.Rank)} men={Int(row.Men)} "
            + $"limit={Num(row.SizeLimit.Result)} enforced={enforced} wage={wage} "
            + $"change={Num(row.DailyChange.Result)} food={Num(row.Food.Result)}";
    }

    public static string Report(IReadOnlyList<GarrisonFortRow>? rows)
    {
        if (rows == null || rows.Count == 0)
            return string.Empty;
        var text = new StringBuilder();
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (row.IsUnknown)
            {
                text.AppendLine($"unknown fort: {row.Id}");
                continue;
            }

            text.AppendLine(Header(row));
            AppendSection(text, "Size limit", row.SizeLimit);
            if (row.Wage.HasValue)
                AppendSection(text, "Wage", row.Wage.Value);
            else
                text.AppendLine($"  Wage: {NoGarrison}");
            AppendSection(text, "Daily change", row.DailyChange);
            AppendSection(text, "Food", row.Food);
            text.AppendLine(MachineLine(row));
        }

        return text.ToString();
    }

    public static string Num(float value) =>
        float.IsNaN(value) || float.IsInfinity(value)
            ? NotAvailable
            : value.ToString("0.##", CultureInfo.InvariantCulture);

    private static void AppendSection(StringBuilder text, string title, GarrisonSection section)
    {
        text.AppendLine($"  {title}: {Num(section.Result)}");
        var lines = section.Lines;
        if (lines == null)
            return;
        for (int i = 0; i < lines.Count; i++)
            text.AppendLine($"    {LineName(lines[i].Name)}: {Num(lines[i].Value)}");
    }

    private static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string ValueOrNone(string? value) => string.IsNullOrEmpty(value) ? None : value!;

    private static string FortName(GarrisonFortRow row) =>
        !string.IsNullOrEmpty(row.Name) ? row.Name! : !string.IsNullOrEmpty(row.Id) ? row.Id! : NoName;

    private static string LineName(string? name) => string.IsNullOrWhiteSpace(name) ? NoName : name!;
}
