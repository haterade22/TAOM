using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Features.BoardIsSet.Autorun;

/// <summary>
/// What an unattended match should do, from a <c>key=value</c> file. Only the environment variable arms it, with the file's path, so a file left behind can never take over a
/// player's session. Never throws: a file that cannot be used leaves the plan unarmed with the reason.
/// </summary>
internal sealed class BoardAutorunPlan
{
    internal const string EnvVar = "TAOM_BOARD_AUTORUN";
    private const double DefaultWallLimit = 1500;

    /// <summary>The launcher set the variable for this process, so nobody sits at the keyboard.</summary>
    internal static bool ArmedInThisProcess { get; } = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(EnvVar));

    public bool Armed { get; private init; }

    public string? Problem { get; private init; }

    public string West { get; private init; } = "";

    public string East { get; private init; } = "";

    public string? Scene { get; private init; }

    public uint Seed { get; private init; } = 1;

    public string OutFolder { get; private init; } = "";

    /// <summary>The most pictures of fights the run may save.</summary>
    public int Pictures { get; private init; }

    public double WallLimitSeconds { get; private init; } = DefaultWallLimit;

    /// <summary>The speed of the mission's clock: 1, 2, 4 or 10.</summary>
    public int Speed { get; private init; } = 1;

    /// <summary>The West side is played by the clicks of a player, and not by the AI's orders.</summary>
    public bool ByHand { get; private init; }

    /// <summary>The seconds between two clicks of the scripted player: short for a check, long for a film.</summary>
    public float ClickSeconds { get; private init; } = 0.7f;

    /// <summary>The squads of the West side by troop id, comma separated; empty for a drafted army.</summary>
    public string WestTroops { get; private init; } = "";

    /// <summary>The same for the East side.</summary>
    public string EastTroops { get; private init; } = "";

    /// <summary>Asks for another battle after the first, and leaves when it stands.</summary>
    public bool Again { get; private init; }

    /// <summary>For pictures of the field alone.</summary>
    public bool NoPanel { get; private init; }

    /// <summary>The height of the camera in metres; null for the run's own.</summary>
    public float? ViewHeight { get; private init; }

    /// <summary>Near pictures of each blow.</summary>
    public bool StrikeCamera { get; private init; }

    /// <summary>Fields to look at one after the other, with two pictures each, in place of a match unless <see cref="ThenMatch"/> asks for it too.</summary>
    public IReadOnlyList<string> Looks { get; private init; } = Array.Empty<string>();

    /// <summary>After the looks, the match too, in the same start of the game: one run answers more.</summary>
    public bool ThenMatch { get; private init; }

    /// <summary>The starts from the main menu: one for each look, and the match when there are no looks or <see cref="ThenMatch"/> asks for it.</summary>
    internal int Steps => Looks.Count + (Looks.Count == 0 || ThenMatch ? 1 : 0);

    internal static BoardAutorunPlan Resolve() => Resolve(Environment.GetEnvironmentVariable(EnvVar), File.ReadAllText);

    internal static BoardAutorunPlan Resolve(string? path, Func<string, string> read)
    {
        if (string.IsNullOrWhiteSpace(path))
            return new BoardAutorunPlan();

        try
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in read(path!.Trim()).Split('\n'))
                if (line.IndexOf('=') is var at and > 0)
                    values[line.Substring(0, at).Trim()] = line.Substring(at + 1).Trim();

            string Text(string key) => values.TryGetValue(key, out var v) ? v : "";
            double Number(string key, double fallback) => double.TryParse(Text(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v >= 0 && v < 1e9 ? v : fallback;
            if (Text("out").Length == 0 || Text("west").Length == 0 || Text("east").Length == 0)
                return new BoardAutorunPlan { Problem = "the arm file needs west, east and out" };

            return new BoardAutorunPlan
            {
                Armed = true,
                West = Text("west"),
                East = Text("east"),
                Scene = Text("scene").Length == 0 ? null : Text("scene"),
                Seed = uint.TryParse(Text("seed"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var seed) ? seed : 1u,
                OutFolder = Text("out"),
                Pictures = (int)Math.Min(400, Number("pictures", 0)),
                WallLimitSeconds = Number("wall_limit_seconds", DefaultWallLimit),
                WestTroops = Text("west_troops"),
                EastTroops = Text("east_troops"),
                NoPanel = Text("no_panel") == "1",
                Again = Text("again") == "1",
                ViewHeight = Number("view_height", 0) is var height and > 0 ? (float)height : null,
                ByHand = Text("by_hand") == "1",
                StrikeCamera = Text("strike_camera") == "1",
                ClickSeconds = (float)Number("click_seconds", 0.7),
                Speed = (int)Number("speed", 1),
                Looks = Text("looks").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries),
                ThenMatch = Text("then_match") == "1",
            };
        }
        catch (Exception ex)
        {
            return new BoardAutorunPlan { Problem = $"the arm file could not be read ({ex.GetType().Name}: {ex.Message})" };
        }
    }

    /// <summary>The setup of one start from the menu: a look at a field, where nobody begins, then the match, where the hand or the AI plays the West.</summary>
    internal BoardMatchSetup Setup(string firstScene, int step = 0) => step < Looks.Count
        ? new(Looks[step], West, East, BoardAiLevel.Captain, Seed, WestAi: false, WestTroops, EastTroops, Look: true)
        : new(Scene ?? firstScene, West, East, BoardAiLevel.Captain, Seed, WestAi: !ByHand, WestTroops, EastTroops);
}
