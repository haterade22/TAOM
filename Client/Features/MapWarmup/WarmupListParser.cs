using System;
using System.Collections.Generic;
using System.Globalization;

namespace TAOM.Client.Features.MapWarmup;

/// <summary>Parses <c>map_warmup.txt</c> lines in file order, skipping blank, comment and malformed rows (docs/features/map-warmup.md).</summary>
internal static class WarmupListParser
{
    public static IReadOnlyList<WarmupEntry> Parse(IEnumerable<string> lines)
    {
        var entries = new List<WarmupEntry>();
        foreach (var raw in lines)
        {
            var line = raw.TrimEnd('\r', '\n');
            if (line.Trim().Length == 0 || line[0] == '#')
                continue;

            var fields = line.Split('\t');
            if (fields.Length < 4 || fields[0].Length == 0 || fields[1].Length == 0 || fields[2].Length == 0)
                continue;
            if (!double.TryParse(fields[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var ms) || double.IsNaN(ms) || double.IsInfinity(ms) || ms < 0)
                continue;

            entries.Add(new WarmupEntry(fields[0], fields[1], fields[2], ms));
        }
        return entries;
    }
}
