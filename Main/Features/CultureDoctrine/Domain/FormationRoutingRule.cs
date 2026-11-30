using TaleWorlds.Core;

namespace TAOM.Features.CultureDoctrine.Domain;

/// <summary>
/// The whole of <c>Mission.GetAgentTroopClass</c> (`Mission.cs:2555-2567`) with the doctrine's
/// routing in front of it: a subscriber to <c>GetAgentTroopClass_Override</c> REPLACES the
/// engine's body rather than filtering its result, so the dismount rule for sieges, naval
/// battles and a sally-out's attackers is reproduced here and applied to a routed class too.
/// Pure: the engine's class and flags in, a class out.
/// </summary>
public static class FormationRoutingRule
{
    public static FormationClass Apply(FormationClass engineClass, bool dismount, FormationRouting routing, string? troopId) =>
        Apply(engineClass, dismount, routing, troopId, function: null, RoutingScope.Full);

    /// <summary>
    /// A troop id row first, then, under <see cref="RoutingScope.Full"/>, the row of the troop's role function; with no
    /// row the engine's class stands. <see cref="RoutingScope.TroopIdsOnly"/> reads the id rows alone, and
    /// <see cref="RoutingScope.None"/> reads nothing, so the answer is the class the engine would give with no doctrine.
    /// </summary>
    public static FormationClass Apply(FormationClass engineClass, bool dismount, FormationRouting routing, string? troopId, string? function, RoutingScope scope)
    {
        var formationClass = engineClass;
        if (scope != RoutingScope.None)
        {
            if (routing.TryRoute(troopId, out var routed))
                formationClass = routed;
            else if (scope == RoutingScope.Full && routing.TryRouteFunction(function, out var byFunction))
                formationClass = byFunction;
        }
        return dismount ? formationClass.DismountedClass() : formationClass;
    }

    /// <summary>Vanilla's dismount condition, from the mission flags.</summary>
    public static bool Dismounts(bool isSiege, bool isNaval, bool isNavalRaid, bool isSallyOut, BattleSideEnum side) =>
        isSiege || isNaval || isNavalRaid || (isSallyOut && side == BattleSideEnum.Attacker);
}
