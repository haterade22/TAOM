using System.Collections.Generic;
using System.Linq;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Features.Chariot;

/// <summary>
/// The chariot row of the command trial's step table: one custom battle step that fields chariot riders, holds them, charges them,
/// holds them again and reports their speeds and the identity of the mount's skeleton. It is known by name and is not in the list a run
/// with no step list arms, because it puts chariots on the field and the other rows were proved in a battle without them.
/// </summary>
internal static class ChariotTrialRows
{
    internal const string Gaits = "chariot_gaits";

    /// <summary>The troop whose riders the step watches: its Horse and HorseHarness slots in the troop file are the mount under test.</summary>
    internal const string TroopId = "wainrider_warlord_chariot";

    /// <summary>The budget covers the wait for the riders, the keep, the three phases and the verdict, in real seconds.</summary>
    internal static readonly IReadOnlyList<SeatTrialStep> Rows = new[]
    {
        new SeatTrialStep(Gaits, new[] { "enter" }, 240f),
    };

    /// <summary>
    /// The riders the step adds to the player's army (<c>troops/troops_rhun_new.xml</c>, Wainrider Warlord Chariot). The horse and the harness
    /// the troop wears in the data are the mount under test, so the step names the troop and never an item: a test of another team edits
    /// those two slots of the troop.
    /// </summary>
    internal static readonly IReadOnlyList<SeatTrialGroup> Riders = new[]
    {
        new SeatTrialGroup(TroopId, 6),
    };

    /// <summary>The first chosen step that is not <c>enter</c>, when the list also holds the chariot step; null when the list may run.</summary>
    internal static string? StepThatCannotShareAChariotBattle(IReadOnlyList<string> chosen)
    {
        if (!chosen.Any(IsChariotStep))
            return null;
        return chosen.FirstOrDefault(name => !IsChariotStep(name) && name != "enter");
    }

    private static bool IsChariotStep(string name) => Rows.Any(row => row.Name == name);

    /// <summary>True when the step list names the chariot step.</summary>
    internal static bool NamedIn(string? steps) =>
        (steps ?? "").Split(',').Select(SeatTrialSteps.NameOf).Any(IsChariotStep);
}
