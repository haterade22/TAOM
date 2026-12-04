using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// The rows of the Troop Roles steps of the command trial's step table (#1649, #1652, docs/features/troop-roles.md). Each is known by name and is
/// not in the list a run with no step list arms, because it fields armies of its own, and the other rows were proved without them. The roles steps
/// field different armies, so they do not share a battle with each other either, and the brace probe fields armies of its own too.
/// </summary>
internal static class RolesTrialRows
{
    internal const string Battle = "roles_battle";

    /// <summary>The step of #1652 slice 4: a small army the team board reads as outnumbered, so that a dynamic rule changes blows.</summary>
    internal const string Outnumbered = "roles_outnumbered";

    /// <summary>The step of #1652 slice 10 that measures the reach trait: sixty spearmen charge sixty swordsmen on foot, and the counts say whether a polearm thrust on a man on foot reached the knock-back seam.</summary>
    internal const string Spears = "roles_spears";

    /// <summary>The step of #1649 that fields the spear behaviour on the AI side: sixty riders of the player charge forty AI spearmen who stand before thirty AI archers, and the counts say whether the AI screened or braced.</summary>
    internal const string Screen = "roles_screen";

    /// <summary>The frame time step of #1649: five hundred Gundabad troops of every role charge five hundred Rohirrim with the roles on, and every frame of the watch is timed.</summary>
    internal const string Thousand = "roles_thousand";

    /// <summary>The control of <see cref="Thousand"/>: the same armies and the same watch with every Troop Roles switch off for the run, so the difference between the two lines is the cost of the feature.</summary>
    internal const string ThousandOff = "roles_thousand_off";

    /// <summary>The step of #1670 that fights one troop against another for the balance runs: the ids and the counts come from the arm file, both sides charge, and one line holds the numbers.</summary>
    internal const string Duel = "roles_duel";

    /// <summary>The probe of #1690: sixty riders of the screen step's army in four groups get a MountSpeed slow of 0, 20, 30 and 50 percent, charge twice and are timed, to learn whether and from what percent a slowed AI mount runs visibly slower.</summary>
    internal const string Slow = "roles_slow";

    /// <summary>The large battle of #1690: 950 Gundabad troops against 900 Rohirrim, the most the default slot budget of Large Battles holds, every one but the riders with a role effect, timed as <see cref="Thousand"/> is.</summary>
    internal const string Full = "roles_full";

    /// <summary>
    /// The large battle of #1717 that holds beasts: 180 Nurn Warg Raiders and 700 orcs on foot against 880 Rohirrim on foot, counted to the same slot total as <see cref="Full"/>, watched as <see cref="Full"/> is. It arms the tick profiler in its
    /// full mode, so the log names each behaviour, and it counts the live wargs and their bites in every window. The older test battles had no beasts among many soldiers, and the cost of the warg trees did not show in them.
    /// </summary>
    internal const string WargFull = "warg_full";

    /// <summary>The showcase step for the battle interface: Gondor with a Fountain Guard hero against Gundabad, picturing the order panel, the player effect bar and the crosshair plate.</summary>
    internal const string Show = "roles_show";

    /// <summary>
    /// The step of #1652 slice 10, an experiment: forty pikemen without shields hold a line against forty riders while twelve of them are asked, through their AI input, to brace, and the counts show
    /// whether the engine keeps an AI soldier braced. It changes no gameplay outside the trial.
    /// </summary>
    internal const string BraceProbe = "brace_probe";

    /// <summary>The same experiment with a spear troop: the first usage of a spear is a plain thrust and its bracing usage is an alternative one, which a pike's is not. It fields armies of its own and shares the handler.</summary>
    internal const string BraceProbeSpear = "brace_probe_spear";

    /// <summary>
    /// Each budget covers the wait for the battle, the settling of the armies, the longest watch and ten seconds for the verdict, in real seconds
    /// (the battle step also takes a picture before the charge, and its watch is the longer).
    /// </summary>
    internal static readonly IReadOnlyList<SeatTrialStep> Rows = new[]
    {
        new SeatTrialStep(Battle, Array.Empty<string>(), 200f),
        new SeatTrialStep(Outnumbered, Array.Empty<string>(), 170f),
        new SeatTrialStep(Spears, Array.Empty<string>(), SpearsTrialRules.BudgetSeconds),
        new SeatTrialStep(Screen, Array.Empty<string>(), ScreenTrialRules.BudgetSeconds),
        new SeatTrialStep(Thousand, Array.Empty<string>(), ThousandTrialRules.BudgetSeconds),
        new SeatTrialStep(ThousandOff, Array.Empty<string>(), ThousandTrialRules.BudgetSeconds),
        new SeatTrialStep(Duel, Array.Empty<string>(), DuelTrialRules.BudgetSeconds),
        new SeatTrialStep(Slow, Array.Empty<string>(), SlowTrialRules.BudgetSeconds),
        new SeatTrialStep(Full, Array.Empty<string>(), ThousandTrialRules.BudgetSeconds),
        new SeatTrialStep(WargFull, Array.Empty<string>(), ThousandTrialRules.BudgetSeconds),
        new SeatTrialStep(Show, Array.Empty<string>(), ShowTrialRules.BudgetSeconds),
        new SeatTrialStep(BraceProbe, Array.Empty<string>(), BraceProbeTrialRules.BudgetSeconds),
        new SeatTrialStep(BraceProbeSpear, Array.Empty<string>(), BraceProbeTrialRules.BudgetSeconds),
    };

    /// <summary>
    /// The first chosen step that is neither the first roles step named nor <c>enter</c>, when the list holds a roles step; null when the
    /// list may run. A roles battle has other armies, formations split by role and a mission end that writes check lines, the other steps were
    /// proved without them, and the other roles step fields armies of its own. The show step does not run beside <c>enter</c> either: that step leaves the view in the Seat,
    /// where the engine clears the focus and the Seat holds the camera, and the show step needs both.
    /// </summary>
    internal static string? StepThatCannotShareARolesBattle(IReadOnlyList<string> chosen)
    {
        var first = chosen.FirstOrDefault(IsRolesStep);
        if (first == null)
            return null;
        return chosen.FirstOrDefault(name => name != first && (name != "enter" || first == Show));
    }

    private static bool IsRolesStep(string name) => Rows.Any(row => row.Name == name);

    /// <summary>True when the step list names any roles step.</summary>
    internal static bool NamedIn(string? steps) => Names(steps).Any(IsRolesStep);

    /// <summary>True when the step list names the roles battle step (150 against 150).</summary>
    internal static bool BattleNamedIn(string? steps) => Names(steps).Contains(Battle);

    /// <summary>True when the step list names the outnumbered step (60 against 180).</summary>
    internal static bool OutnumberedNamedIn(string? steps) => Names(steps).Contains(Outnumbered);

    /// <summary>True when the step list names the spears step (60 spearmen against 60 swordsmen).</summary>
    internal static bool SpearsNamedIn(string? steps) => Names(steps).Contains(Spears);

    /// <summary>True when the step list names the screen step (60 riders against 40 spearmen and 30 archers).</summary>
    internal static bool ScreenNamedIn(string? steps) => Names(steps).Contains(Screen);

    /// <summary>True when the step list names the slow probe (the screen step's 60 riders against its AI side).</summary>
    internal static bool SlowNamedIn(string? steps) => Names(steps).Contains(Slow);

    /// <summary>True when the step list names a step that fields the screen step's armies and swaps its cultures: the screen step and the slow probe.</summary>
    internal static bool ScreenArmiesNamedIn(string? steps) => ScreenNamedIn(steps) || SlowNamedIn(steps);

    /// <summary>True when the step list names either thousand-soldier step (500 against 500): both field the same armies and need the whole field at the start.</summary>
    internal static bool ThousandNamedIn(string? steps) => Names(steps).Any(name => name == Thousand || name == ThousandOff);

    /// <summary>True when the step list names the large battle (950 against 900).</summary>
    internal static bool FullNamedIn(string? steps) => Names(steps).Contains(Full);

    /// <summary>True when the step list names the large battle with wargs (880 against 880, 180 of the first on wargs).</summary>
    internal static bool WargFullNamedIn(string? steps) => Names(steps).Contains(WargFull);

    /// <summary>True when the step list names the battle-interface showcase step (220 Gondor troops with a Fountain Guard hero against 270 Gundabad troops).</summary>
    internal static bool ShowNamedIn(string? steps) => Names(steps).Contains(Show);

    /// <summary>True when the step list names the control of the thousand-soldier step, which runs with the roles off.</summary>
    internal static bool ThousandOffNamedIn(string? steps) => Names(steps).Contains(ThousandOff);

    /// <summary>True when the step list names the duel step (troop A against troop B, from the arm file).</summary>
    internal static bool DuelNamedIn(string? steps) => Names(steps).Contains(Duel);

    /// <summary>True when the step list names the brace probe (40 pikemen against 40 riders).</summary>
    internal static bool BraceProbeNamedIn(string? steps) => Names(steps).Contains(BraceProbe);

    /// <summary>True when the step list names the spear brace probe (40 spearmen against 40 riders).</summary>
    internal static bool BraceProbeSpearNamedIn(string? steps) => Names(steps).Contains(BraceProbeSpear);

    private static IEnumerable<string> Names(string? steps) => (steps ?? "").Split(',').Select(SeatTrialSteps.NameOf);
}
