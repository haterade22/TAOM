using TAOM.Features.CultureDoctrine.Doctrines;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.WeaponChoice.Hooks;

/// <summary>
/// Is enemy melee cavalry riding at this foot formation, close enough that a soldier should have
/// his polearm out (#1666)? The same test Culture Doctrine and the set-spear behaviour use
/// (<see cref="CavalryThreat"/>: a formation of real size that is on us, or rides at us), with one
/// tighter clause: an inbound formation counts only inside <see cref="ChargeMetres"/>. The doctrine
/// needs 8 to 12 s to form a square and so looks 100 m out; a weapon draw takes about a second, and
/// a spear drawn at 150 m only costs the soldier his sword against the infantry in front of him.
/// Main thread, from the mission tick: one walk over the enemy teams' formations, cached positions
/// and velocities, no allocation.
/// </summary>
internal static class ChargeScan
{
    /// <summary>An inbound horse formation is a charge inside this distance: 3 to 4 s at a gallop.</summary>
    public const float ChargeMetres = 45f;

    /// <summary>True for a formation the rule watches: it has men, it is foot, and it is not ordered to retreat.</summary>
    public static bool IsWatched(Formation formation)
    {
        if (formation.CountOfUnits <= 0)
            return false;
        var query = formation.QuerySystem;
        if (!query.IsInfantryFormation && !query.IsRangedFormation)
            return false;
        return formation.GetReadonlyMovementOrderReference().OrderEnum != MovementOrder.MovementOrderEnum.Retreat;
    }

    public static bool IsCharged(Formation ours)
    {
        var team = ours.Team;
        var ourPosition = ours.CachedAveragePosition;
        var ourCount = ours.CountOfUnits;
        var teams = team.Mission.Teams;
        for (var t = 0; t < teams.Count; t++)
        {
            var other = teams[t];
            if (other == team || !other.IsEnemyOf(team))
                continue;
            var formations = other.FormationsIncludingSpecialAndEmpty;
            for (var i = 0; i < formations.Count; i++)
            {
                var theirs = formations[i];
                if (theirs.CountOfUnits <= 0 || !theirs.QuerySystem.IsCavalryFormation
                    || !CavalryThreat.IsSignificant(theirs.CountOfUnits, ourCount))
                    continue;
                var theirPosition = theirs.CachedMedianPosition.AsVec2;
                var distance = ourPosition.Distance(theirPosition);
                if (CavalryThreat.IsOnUs(distance))
                    return true;
                if (distance <= ChargeMetres && CavalryThreat.IsInbound(ourPosition, theirPosition, theirs.CachedCurrentVelocity))
                    return true;
            }
        }
        return false;
    }
}
