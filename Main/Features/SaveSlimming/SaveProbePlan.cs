using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace TAOM.Features.SaveSlimming;

/// <summary>One file a probe writes. <paramref name="Filter"/>: true leaves the empty links out, false does not, null does what the build does.</summary>
internal sealed record ProbeSave(string Name, bool? Filter);

/// <summary>
/// The parsed arguments of <c>taom.save_probe</c>. Every file name starts with <see cref="Prefix"/>; only files that carry the probe's
/// metadata marker are written over or deleted.
/// </summary>
internal sealed record SaveProbePlan(int Day, IReadOnlyList<ProbeSave> Saves, bool Compare, bool Keep)
{
    internal const string Prefix = "taom_probe";
    internal const int LastDay = 100000;

    private const string FullSuffix = "_full";
    private const string SlimSuffix = "_slim";

    private static readonly Regex NameShape = new Regex("^[A-Za-z0-9_]{1,32}$", RegexOptions.Compiled);

    internal static SaveProbePlan? Parse(IReadOnlyList<string> arguments, out string error)
    {
        error = string.Empty;
        if (arguments.Count == 0 || !int.TryParse(arguments[0], NumberStyles.None, CultureInfo.InvariantCulture, out var day) || day > LastDay)
        {
            error = $"The first argument is the campaign day, a whole number from 0 to {LastDay}; 0 saves at once.";
            return null;
        }

        string? name = null, mode = null;
        var keep = false;
        foreach (var word in arguments.Skip(1).Select(a => a.Trim()).Where(a => a.Length > 0))
        {
            switch (word.ToLowerInvariant())
            {
                case "keep":
                    keep = true;
                    break;
                case "full":
                case "slim":
                case "compare":
                    if (mode != null)
                    {
                        error = $"Both '{mode}' and '{word}' are given; choose one of full, slim and compare.";
                        return null;
                    }

                    mode = word.ToLowerInvariant();
                    break;
                default:
                    if (name != null || !NameShape.IsMatch(word))
                    {
                        error = name != null
                            ? $"'{word}' is not full, slim, compare or keep, and the name is already '{name}'."
                            : $"'{word}' is not a file name: use 1 to 32 letters, digits and underscores.";
                        return null;
                    }

                    name = word;
                    break;
            }
        }

        var file = name == null ? Prefix : Prefix + "_" + name;
        var saves = mode switch
        {
            "compare" => new[] { new ProbeSave(file + FullSuffix, false), new ProbeSave(file + SlimSuffix, true) },
            "full" => new[] { new ProbeSave(file, false) },
            "slim" => new[] { new ProbeSave(file, true) },
            _ => new[] { new ProbeSave(file, null) },
        };
        return new SaveProbePlan(day, saves, mode == "compare", keep);
    }

    internal static bool IsProbeFile(string name) => name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);
}
