using TaleWorlds.Core;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// What a spawn model hands the engine for one troop once the engine's own model has answered (docs/features/troop-roles.md,
/// "Formations by role"). The player's team takes its role slot when it has one. Every other troop takes the formation its
/// doctrine routes it to when that differs from the class the engine would give it, because the campaign's spawn model folds
/// a routed class back into the four default classes whenever the player has saved an Order of Battle; otherwise it keeps
/// the engine's answer. Pure: the engine's index and four facts in, an index of the eight regular formations out.
/// </summary>
public static class SpawnAssignmentRules
{
    /// <summary>The troop is in the player's own team: its side is the player's and the engine names the player team for it.</summary>
    public static bool IsPlayerTeam(bool isPlayerSide, bool originTeamIsPlayerTeam) => isPlayerSide && originTeamIsPlayerTeam;

    /// <summary>
    /// A troop may take a role slot when slots are on, it is in the player's team and it is no hero. The side check stands
    /// apart from the team check: with no ally team the engine names the player team for any origin, enemies included.
    /// </summary>
    public static bool TakesRoleSlot(bool slotsOn, bool isPlayerSide, bool originTeamIsPlayerTeam, bool isHero) =>
        slotsOn && !isHero && IsPlayerTeam(isPlayerSide, originTeamIsPlayerTeam);

    /// <summary>
    /// The role slot a troop may take: a horse archer class troop is never moved to a cavalry slot (Cavalry, LightCavalry,
    /// HeavyCavalry), so the Order of Battle keeps a card for its class and Begin is not blocked (the four Gundabad warg
    /// archers are beast riders of that class). Every other pairing stands, the foot spear and pike troops in LightCavalry
    /// included. One enum compare, no allocation.
    /// </summary>
    public static FormationClass? SlotFor(FormationClass troopClass, FormationClass? roleSlot)
    {
        if (troopClass == FormationClass.HorseArcher
            && (roleSlot == FormationClass.Cavalry || roleSlot == FormationClass.LightCavalry || roleSlot == FormationClass.HeavyCavalry))
            return null;
        return roleSlot;
    }

    /// <param name="engineIndex">What the engine's spawn model answered, a formation index 0 to 7.</param>
    /// <param name="isPlayerTeam">The troop's team is the player's own (not an allied or enemy team).</param>
    /// <param name="roleSlot">The slot the troop's function takes, for the player's team; null for no slot.</param>
    /// <param name="unrouted">The class the engine gives the troop with no doctrine in the way.</param>
    /// <param name="routed">The class the doctrine gives the troop for this team (equal to <paramref name="unrouted"/> when none does).</param>
    public static int Final(int engineIndex, bool isPlayerTeam, FormationClass? roleSlot, FormationClass unrouted, FormationClass routed)
    {
        if (isPlayerTeam && roleSlot.HasValue)
            return (int)roleSlot.Value;
        return routed != unrouted ? (int)routed : engineIndex;
    }
}
