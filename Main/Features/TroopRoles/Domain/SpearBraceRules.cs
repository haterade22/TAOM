namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// What the set-spears behaviour does with a formation: nothing, screen the friends the horse threaten (a ring round them, or a line in front), stand fast
/// against a charge, or, for the friends themselves, shelter in the middle of the ring.
/// </summary>
public enum SpearBraceMode
{
    None,
    Screen,
    Set,
    Shelter,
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

    /// <summary>
    /// The spears stand this far in front of the friends, toward the horse, in metres. Ten, not the first build's fifteen: near enough that riders who go for
    /// the friends pass within reach of the square (the design consult of 2026-11-29).
    /// </summary>
    public const float StandoffMetres = 10f;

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

    /// <summary>The weight of a mode. The friends who shelter inside a ring weigh what a screen weighs, so a side in the all-out charge takes its archers with it.</summary>
    public static float WeightOf(SpearBraceMode mode) =>
        mode == SpearBraceMode.Set ? SetWeight : mode == SpearBraceMode.Screen || mode == SpearBraceMode.Shelter ? ScreenWeight : 0f;

    /// <summary>A line screen this near its point holds its post, in metres: the engine's own arrival distance for a ring (<c>BehaviorDefensiveRing.cs:40</c>).</summary>
    public const float AtPostMetres = 10f;

    /// <summary>
    /// True when the spears hold their post, so a charge at the friends they guard sets them where they stand: a ring always, and a line screen within
    /// <see cref="AtPostMetres"/> of its point. A line still on its march keeps marching, and squares up only when the horse turn on it. A distance that is
    /// negative or not a number holds no post.
    /// </summary>
    public static bool HoldsPost(bool ring, bool screening, float toPost) => ring || (screening && toPost >= 0f && toPost <= AtPostMetres);

    /// <summary>
    /// The radius of a ring of <paramref name="spears"/> round a tight block of <paramref name="friends"/>, as the engine's own defensive ring sizes one
    /// (<c>BehaviorDefensiveRing.cs:46-56</c>): half the diagonal of the friends' square block, then ranks outward, each holding its circumference over the pitch,
    /// until every spearman has a place. Never more than one rank of all the spearmen can reach (<c>CircularFormation.cs:222-223</c>). False, and no ring, when
    /// nobody is guarded, the spearmen are no hedge, a spacing is not a positive number, or the spearmen cannot close the first rank round the block: with fewer,
    /// the screen is a line in front. The spearmen's spacings are their own (unit diameter, interval, rank distance), read in the Circle. The friends' block is
    /// sized at line spacing (an interval of one unit diameter), whatever arrangement they hold when it is read: their tight square is smaller than that
    /// (an interval of zero, <c>ArrangementOrder.cs:68-69</c>), so the hole holds it, and the size does not change when they go into it (the review of 2026-11-30).
    /// </summary>
    public static bool TryRingRadius(int spears, int friends, float friendUnit, float unit, float interval, float distance, out float radius)
    {
        radius = 0f;
        var pitch = unit + interval;
        if (friends <= 0 || spears < MinSpears || !(friendUnit > 0f) || !(unit > 0f) || !(pitch > 0f) || !(distance >= 0f)
            || float.IsInfinity(pitch) || float.IsInfinity(distance) || float.IsInfinity(friendUnit))
            return false;
        var side = (int)System.Math.Sqrt(friends);
        var halfDiagonal = (side * friendUnit + (side - 1) * friendUnit) * 0.5f * 1.414213f;
        if (spears < System.Math.Ceiling((halfDiagonal + unit) * 2.0 * System.Math.PI / pitch))
            return false;
        var left = spears;
        var ranks = 0;
        while (left > 0 && ranks < 64)
        {
            left -= (int)System.Math.Ceiling((halfDiagonal + distance * ranks + unit * (ranks + 1)) * 2.0 * System.Math.PI / pitch);
            ranks++;
        }
        radius = System.Math.Min(halfDiagonal + ranks * unit + (ranks - 1) * distance, (float)(spears * pitch / (2.0 * System.Math.PI)));
        return true;
    }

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
