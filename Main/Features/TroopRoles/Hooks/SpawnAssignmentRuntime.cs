using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// The engine boundary of the player's formations by role (#1649): what the two spawn models and the two Order of Battle
/// patches ask about the current mission. The rules are <see cref="PlayerFormationService"/>'s and
/// <see cref="SpawnAssignmentRules"/>'s. A singleton that keeps no mission state of its own: every question reads the mission it is handed, and the counts for the check lines go to the shared <see cref="TroopRoleTelemetry"/>.
/// Boundary code, game-tested (ADR-008).
/// </summary>
public sealed class SpawnAssignmentRuntime
{
    public SpawnAssignmentRuntime(PlayerFormationService service, ICoopSessionProvider coop, IDedicatedServerProvider dedicated, IModLogger logger,
        TroopRoleTelemetry telemetry)
    {
        Service = service;
        Coop = coop;
        Dedicated = dedicated;
        Logger = logger;
        Telemetry = telemetry;
    }

    public PlayerFormationService Service { get; }

    public ICoopSessionProvider Coop { get; }

    public IDedicatedServerProvider Dedicated { get; }

    public IModLogger Logger { get; }

    /// <summary>The mission's check counts: the troops placed by role, the routes put back and the last gate answer.</summary>
    public TroopRoleTelemetry Telemetry { get; }

    /// <summary>A field battle or a siege; anything else (a naval battle, a hideout, a lord's hall, an arena) is None, and the engine's split stands.</summary>
    public static PlayerFormationMission KindOf(Mission mission) =>
        mission.IsSiegeBattle ? PlayerFormationMission.Siege : mission.IsFieldBattle ? PlayerFormationMission.Field : PlayerFormationMission.None;

    /// <summary>
    /// True when this mission forms the player's own team by role: the switches and the table are on, the game is single
    /// player (<see cref="CoopSessionPolicy.IsSinglePlayerAuthority"/>, read live: a co-op team can hold other humans'
    /// parties, which this feature has not been checked against), the mission is a field battle or a siege, and the player is
    /// his team's general. Read at spawn, and again by the Order of Battle patches, so a screen that opens later gives the
    /// same answer.
    /// </summary>
    public bool PlayerFormationsActive(Mission? mission) => GateOf(mission) == PlayerFormationGate.Open;

    /// <summary>The answer <see cref="PlayerFormationsActive"/> is made from, with the first reason it is no.</summary>
    public PlayerFormationGate GateOf(Mission? mission)
    {
        if (mission == null)
            return PlayerFormationGate.NotBattle;
        var team = mission.PlayerTeam;
        return Service.Gate(KindOf(mission), team != null && team.IsPlayerGeneral, CoopSessionPolicy.IsSinglePlayerAuthority(Coop, Dedicated));
    }
}
