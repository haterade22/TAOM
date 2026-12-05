using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace TAOM.Features.Autorun.Scenario;

/// <summary>
/// What an unattended campaign run should do (#1075), read from a UTF-8 <c>key=value</c> arm file. Armed only by the environment
/// variable <c>TAOM_AUTORUN</c> holding the file's absolute path: no file fallback, so a stray file can never take over a player's
/// session. Pure: the environment, the existence check and the read are injected. Never throws; a bad value becomes a warning and
/// the default, a set variable that cannot be used becomes <see cref="Problem"/> and leaves the plan unarmed.
/// </summary>
internal sealed class ScenarioPlan
{
    internal const string EnvVar = "TAOM_AUTORUN";
    internal const string KindCampaignNew = "campaign-new";
    internal const string KindCampaignLoad = "campaign-load";
    internal const string KindStoryMission = "story-mission";
    internal const string KindStoryOffer = "story-offer";
    internal const string ChoiceDefend = "defend";
    internal const string ChoiceAttack = "attack";
    internal const string ChoiceFate = "fate";
    internal const string DefaultCulture = "gondor";
    internal const int DefaultDays = 3;
    internal const int MaxDays = 1000;
    internal const float DefaultSpeed = 15f;
    internal const float MaxSpeed = 30f;
    internal const double DefaultStallSeconds = 600.0;
    internal const double DefaultWallLimitSeconds = 3600.0;
    internal const double DefaultMissionLimitSeconds = 1200.0;
    internal const int LifeDeathUnset = -1;

    // Each of these also drives the game from the main menu (CommandTrialAutostart is the Seat's field trial), so two would both start one.
    private static readonly string[] OtherEnvVars = { "TAOM_FORDS_AUTORUN", "TAOM_LONGDEFEAT_AUTORUN", "TAOM_BOARD_AUTORUN", "TAOM_COMMAND_TRIAL" };

    public bool Armed { get; internal init; }

    /// <summary>Why a set variable could not arm the run; null when it was unset or the plan is armed.</summary>
    public string? Problem { get; internal init; }

    public IReadOnlyList<string> Warnings { get; internal init; } = Array.Empty<string>();

    public string ArmPath { get; internal init; } = "";

    public string Kind { get; internal init; } = "";

    /// <summary>The folder the done and status files are written to.</summary>
    public string OutFolder { get; internal init; } = "";

    /// <summary>A free label, echoed in the log and the done file.</summary>
    public string Scenario { get; internal init; } = "-";

    /// <summary>The story mission id the <see cref="KindStoryMission"/> kind opens; "-" for any other kind.</summary>
    public string MissionId { get; internal init; } = "-";

    /// <summary>The War Chronicle event id the <see cref="KindStoryOffer"/> kind waits to be offered; "-" for any other kind.</summary>
    public string EventId { get; internal init; } = "-";

    /// <summary>What the <see cref="KindStoryOffer"/> kind picks in the offer menu: <see cref="ChoiceDefend"/>, <see cref="ChoiceAttack"/> or <see cref="ChoiceFate"/>; "-" for any other kind.</summary>
    public string Choice { get; internal init; } = "-";

    /// <summary>How long the story mission may run before the driver gives up on it.</summary>
    public double MissionLimitSeconds { get; internal init; } = DefaultMissionLimitSeconds;

    /// <summary>The culture StringId; the game judges it at start, not the plan.</summary>
    public string Culture { get; internal init; } = DefaultCulture;

    /// <summary>The save name (without path or .sav) the <see cref="KindCampaignLoad"/> kind loads; "-" for any other kind.</summary>
    public string SaveName { get; internal init; } = "-";

    public int Days { get; internal init; } = DefaultDays;

    public float Speed { get; internal init; } = DefaultSpeed;

    public double StallSeconds { get; internal init; } = DefaultStallSeconds;

    public double WallLimitSeconds { get; internal init; } = DefaultWallLimitSeconds;

    public bool Quit { get; internal init; }

    /// <summary>Console command lines (<c>command=</c>, repeatable) run once when the map is ready, in order (#1434).</summary>
    public IReadOnlyList<string> Commands { get; internal init; } = Array.Empty<string>();

    /// <summary>
    /// The <see cref="KindStoryOffer"/> kind arms no open command and waits, on fast forward, for the event's window to open on its own day
    /// (<c>open_by_date=1</c>). A siege window opens only in the Full War, which no console command can bring.
    /// </summary>
    public bool OpenByDate { get; internal init; }

    /// <summary>
    /// Console command lines (<c>after=</c>, repeatable) run once, in order: after the story offer finished, or when a campaign kind's wanted
    /// days are done (#1755); the <see cref="KindStoryMission"/> kind ignores them.
    /// </summary>
    public IReadOnlyList<string> AfterCommands { get; internal init; } = Array.Empty<string>();

    /// <summary>
    /// The value a <see cref="KindCampaignNew"/> run gives the "Enable Birth and Aging" box at character creation (<c>life_death=</c>): 0 off, 1 on, or
    /// <see cref="LifeDeathUnset"/> to leave it alone. A set value also writes the <see cref="ScenarioOutcomes.LifeDeathId"/> check when the run ends.
    /// </summary>
    public int LifeDeath { get; internal init; } = LifeDeathUnset;

    /// <summary>The JSON plan of the map tour a <see cref="KindCampaignNew"/> run makes after its days (<c>map_tour=</c>, one line), or null. The game's tour parser judges it.</summary>
    public string? MapTour { get; internal init; }

    internal static ScenarioPlan Resolve() =>
        Resolve(Environment.GetEnvironmentVariable, File.Exists, path => File.ReadAllText(path, Encoding.UTF8));

    internal static ScenarioPlan Resolve(Func<string, string?> env, Func<string, bool> exists, Func<string, string> read)
    {
        var path = env(EnvVar);
        if (string.IsNullOrWhiteSpace(path))
            return new ScenarioPlan();

        foreach (var other in OtherEnvVars)
            if (!string.IsNullOrWhiteSpace(env(other)))
                return Unarmed("two autorun variables are set: " + EnvVar + " and " + other);

        path = path!.Trim();
        if (!exists(path))
            return Unarmed(EnvVar + " points to a missing file: " + path);

        string text;
        try
        {
            text = read(path);
        }
        catch (Exception ex)
        {
            return Unarmed("the arm file " + path + " could not be read: " + ex.GetType().Name + ": " + ex.Message);
        }

        return ScenarioArmFile.Parse(path, text);
    }

    /// <summary>One line for the log: every value the run will use.</summary>
    internal string Describe() =>
        "kind=" + Kind + " scenario=" + Scenario + " mission=" + MissionId + " mission_limit_seconds=" + Num(MissionLimitSeconds) + " culture=" + Culture + " save=" + SaveName + " days=" + Days + " speed=" + Num(Speed)
        + " stall_seconds=" + Num(StallSeconds) + " wall_limit_seconds=" + Num(WallLimitSeconds) + " quit=" + (Quit ? 1 : 0) + " commands=" + Commands.Count
        + " event=" + EventId + " choice=" + Choice + " open_by_date=" + (OpenByDate ? 1 : 0) + " after=" + AfterCommands.Count + " life_death=" + LifeDeath + " map_tour=" + (MapTour == null ? 0 : 1) + " out=" + OutFolder + " arm=" + ArmPath;

    internal static string Num(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    internal static ScenarioPlan Unarmed(string problem) => new() { Problem = problem };
}
