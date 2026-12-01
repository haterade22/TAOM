using TAOM.Features.TroopRoles;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

internal partial interface ICommandTrialHost
{
    /// <summary>
    /// The Troop Roles layer now: whether its gate is open in this mission, and the mission's counts so far (the blows, the ward and knockdown rolls, the troops placed by
    /// role, the rally and the commanders). Not live when the mission has no Troop Roles logic. It reads the mission logic's counts: call it after the in-mission-tick marker.
    /// </summary>
    RolesReading ReadRoles();

    /// <summary>The soldiers, riders included, who are alive and on the player's side (<paramref name="enemies"/> false) or on the other side. It reads agents: call it after the in-mission-tick marker.</summary>
    int CountRoleSoldiers(bool enemies);

    /// <summary>The live human soldiers, mounted or not, on the other side than the player's, and of the troop <paramref name="troopId"/> (the character's string id). It reads agents: call it after the in-mission-tick marker.</summary>
    int CountEnemyTroop(string troopId);

    /// <summary>
    /// The ratio of enemy soldiers to own that the team board holds for the player's team now (#1652 slice 4); NaN when the board has not published the team, or the team has no soldiers.
    /// A read of the board, which its ticker fills twice a second. It reads the mission's behavior: call it after the in-mission-tick marker.
    /// </summary>
    float ReadPlayerRatio();

    double RealSeconds { get; }
}
