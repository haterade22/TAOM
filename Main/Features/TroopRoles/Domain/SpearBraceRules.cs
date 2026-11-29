namespace TAOM.Features.TroopRoles.Domain;

/// <summary>What the set-spears behaviour does with a formation: nothing, stand in a square against a charge, or stand in front of the friends the horse threaten.</summary>
public enum SpearBraceMode
{
    None,
    Screen,
    Set,
}

/// <summary>
/// When an AI formation sets its spears against a charge, and when it moves to screen (#1652, the AI part of slice 10; docs/features/troop-roles.md "The AI sets its
/// spears"). Pure: counts, distances and flags in, a verdict out. The numbers are start values.
/// </summary>
public static class SpearBraceRules
{
    /// <summary>The percent of a formation's soldiers that must have the set-spear trait for the formation to stand against a charge. Whole numbers: 0.3f times 100 is more than 30.</summary>
    public const int MinSpearPercent = 30;

    /// <summary>The fewest set-spear soldiers a formation needs: three men do not make a hedge.</summary>
    public const int MinSpears = 8;

    /// <summary>The seconds a count of the formation's spears is kept before it is taken again.</summary>
    public const float CountKeptSeconds = 5f;

    /// <summary>
    /// The weight while the spears are set. The engine multiplies a behaviour's weight by its factor (one here) and the running behaviour's by up to two
    /// (<c>FormationAI.FindBestBehavior</c>). Most tactics give factors near one, but <c>TacticCharge</c> gives <c>BehaviorCharge</c> a factor of 10000
    /// (<c>TacticCharge.cs:20-22</c>) and a sally-out gives <c>BehaviorStop</c> 1000, and a charge weighs up to 1.25. A hundred thousand is above twice the
    /// largest of those, so a formation that horse ride at sets its spears whatever its side's tactic is, and goes back to the tactic when the horse are gone.
    /// </summary>
    public const float SetWeight = 100000f;

    /// <summary>
    /// The weight while the formation screens: above a running behaviour of an ordinary tactic, and far under <see cref="SetWeight"/>. A side whose tactic is the
    /// all-out charge (factor 10000) does not screen: its spearmen charge with it.
    /// </summary>
    public const float ScreenWeight = 5f;

    /// <summary>Enemy horse this near the friends count as a threat to them, in metres.</summary>
    public const float ThreatMetres = 100f;

    /// <summary>The spears go to friends at most this far away, in metres: farther, and the horse are there first.</summary>
    public const float ReachMetres = 80f;

    /// <summary>A formation that already screens keeps to it until the distances pass this factor of the two limits, so it does not flap at the edge.</summary>
    public const float KeepFactor = 1.25f;

    /// <summary>The spears stand this far in front of the friends, toward the horse, in metres.</summary>
    public const float StandoffMetres = 15f;

    /// <summary>True when enough of the formation carries a set spear. A count that is zero or negative, or more spears than soldiers, is no hedge.</summary>
    public static bool IsSpearFormation(int spears, int soldiers) =>
        soldiers > 0 && spears >= MinSpears && spears <= soldiers && spears * 100L >= soldiers * (long)MinSpearPercent;

    /// <summary>True when the count taken at <paramref name="countedAt"/> is too old at <paramref name="now"/>; a time that is not a number counts again.</summary>
    public static bool CountIsStale(float now, float countedAt) => !(now - countedAt < CountKeptSeconds);

    /// <summary>
    /// True when the spears should stand in front of a friendly formation: enemy horse are within <see cref="ThreatMetres"/> of the friends and the spears within
    /// <see cref="ReachMetres"/> of them, each limit times <see cref="KeepFactor"/> for a formation that screens already. Positive requirements: a distance that
    /// is negative or not a number screens nobody.
    /// </summary>
    public static bool ShouldScreen(float horseToFriends, float spearsToFriends, bool screening)
    {
        var factor = screening ? KeepFactor : 1f;
        return horseToFriends >= 0f && spearsToFriends >= 0f && horseToFriends <= ThreatMetres * factor && spearsToFriends <= ReachMetres * factor;
    }

    /// <summary>The mode for a spear formation: set when a charge is on it, else a screen when one is wanted, else none.</summary>
    public static SpearBraceMode ModeOf(bool spearFormation, bool chargeInboundOrRecent, bool screenWanted) =>
        !spearFormation ? SpearBraceMode.None : chargeInboundOrRecent ? SpearBraceMode.Set : screenWanted ? SpearBraceMode.Screen : SpearBraceMode.None;

    /// <summary>The weight of a mode.</summary>
    public static float WeightOf(SpearBraceMode mode) => mode == SpearBraceMode.Set ? SetWeight : mode == SpearBraceMode.Screen ? ScreenWeight : 0f;

    /// <summary>
    /// The point the screen stands on: <see cref="StandoffMetres"/> from the friends toward the horse, or halfway when the horse are nearer than twice that.
    /// False when a coordinate is not a number or the horse stand on the friends, and the formation then stays where it is.
    /// </summary>
    public static bool TryScreenPoint(float friendsX, float friendsY, float horseX, float horseY, out float x, out float y)
    {
        x = friendsX;
        y = friendsY;
        var dx = horseX - friendsX;
        var dy = horseY - friendsY;
        var distance = (float)System.Math.Sqrt(dx * dx + dy * dy);
        if (!(distance > 0.01f) || float.IsInfinity(distance))
            return false;
        var step = distance < StandoffMetres * 2f ? distance / 2f : StandoffMetres;
        x = friendsX + dx / distance * step;
        y = friendsY + dy / distance * step;
        return true;
    }
}
