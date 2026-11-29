namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// When an AI formation sets its spears against a charge (#1652, the AI part of slice 10; docs/features/troop-roles.md "The AI sets its spears"). Pure: counts and
/// flags in, a verdict out. The numbers are start values.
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
    /// (<c>FormationAI.FindBestBehavior</c>), and a vanilla behaviour weighs about one, so ten wins whatever the tactic chose.
    /// </summary>
    public const float SetWeight = 10f;

    /// <summary>True when enough of the formation carries a set spear. A count that is zero or negative, or more spears than soldiers, is no hedge.</summary>
    public static bool IsSpearFormation(int spears, int soldiers) =>
        soldiers > 0 && spears >= MinSpears && spears <= soldiers && spears * 100L >= soldiers * (long)MinSpearPercent;

    /// <summary>True when the count taken at <paramref name="countedAt"/> is too old at <paramref name="now"/>; a time that is not a number counts again.</summary>
    public static bool CountIsStale(float now, float countedAt) => !(now - countedAt < CountKeptSeconds);

    /// <summary>
    /// The behaviour's weight: <see cref="SetWeight"/> for a formation on foot that the AI commands, that is a spear formation and that horse ride at now or did a
    /// moment ago; zero otherwise, so the formation's other behaviours decide.
    /// </summary>
    public static float Weight(bool enabled, bool aiControlled, bool onFoot, bool spearFormation, bool chargeInboundOrRecent) =>
        enabled && aiControlled && onFoot && spearFormation && chargeInboundOrRecent ? SetWeight : 0f;
}
