namespace TAOM.Features.CultureDoctrine.Domain;

/// <summary>
/// How much of a doctrine's routing a troop-class question reads. <see cref="Full"/> is the default every mission
/// question gets. A spawn model (Troop Roles, #1649) narrows the scope around one call: <see cref="None"/> around the
/// engine's own spawn model, so the engine sees only classes it can index (its reinforcement helper counts in an
/// array of four), and <see cref="TroopIdsOnly"/> for a troop of the player's team, which a role function never
/// regroups. Default zero is Full.
/// </summary>
public enum RoutingScope
{
    /// <summary>Troop id rows, then role function rows.</summary>
    Full = 0,

    /// <summary>Troop id rows only.</summary>
    TroopIdsOnly = 1,

    /// <summary>No routing: the engine's class.</summary>
    None = 2,
}
