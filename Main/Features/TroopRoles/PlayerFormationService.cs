using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// Troop Roles' formations by role (docs/features/troop-roles.md): the slot a troop function takes in the player's own
/// team. Pure over the validated table: a function, a mission kind and the player's rank in, a slot or nothing out. It
/// reads the table and the two MCM switches (the roles themselves and this one) and nothing from the engine, so any thread
/// may call it. A troop with no role, a hero, a team the player is not the general of and a mission that is neither a field
/// battle nor a siege all get no slot, which leaves the engine's own assignment.
/// </summary>
public class PlayerFormationService
{
    private readonly ITroopRolesConfigProvider _config;
    private readonly TroopRoleSettingsProvider _settings;

    public PlayerFormationService(ITroopRolesConfigProvider config, TroopRoleSettingsProvider settings)
    {
        _config = config;
        _settings = settings;
    }

    /// <summary>True when roles, this switch and the table's own flag are all on.</summary>
    public bool Enabled => _settings.Enabled && _settings.PlayerFormationsEnabled && _config.GetConfig().PlayerFormations.Enabled;

    /// <summary>
    /// Whether this mission forms the player's own team by role, and the first reason it does not: a switch or the table off, a
    /// mission that is no field battle or siege, a player who is not his team's general, a game that is not single player.
    /// </summary>
    public PlayerFormationGate Gate(PlayerFormationMission mission, bool playerIsGeneral, bool singlePlayer)
    {
        if (!Enabled)
            return PlayerFormationGate.ToggleOff;
        if (mission == PlayerFormationMission.None)
            return PlayerFormationGate.NotBattle;
        if (!playerIsGeneral)
            return PlayerFormationGate.NotGeneral;
        return singlePlayer ? PlayerFormationGate.Open : PlayerFormationGate.NotSinglePlayer;
    }

    /// <summary>The formation the function takes, or null for none.</summary>
    public FormationClass? SlotFor(TroopRoleFunction? function, PlayerFormationMission mission, bool playerIsGeneral)
    {
        if (!function.HasValue || !playerIsGeneral || mission == PlayerFormationMission.None || !Enabled)
            return null;
        var formations = _config.GetConfig().PlayerFormations;
        var table = mission == PlayerFormationMission.Siege ? formations.Siege : formations.Field;
        return table.TryGetValue(function.Value, out var slot) ? slot : (FormationClass?)null;
    }

    /// <summary>
    /// The troop's function as the data files name it, for a doctrine that routes by function; null with roles off, for no
    /// row and for no id. Not tied to this feature's own switch: the doctrine is the AI's, and the switch is the player's.
    /// </summary>
    public string? FunctionName(string? troopId)
    {
        var function = _settings.Enabled ? FunctionOf(troopId) : null;
        return function.HasValue ? TroopRoleNames.NameOf(function.Value) : null;
    }

    /// <summary>The function of a troop that has a generated row; null for any other. One dictionary read, no allocation.</summary>
    public TroopRoleFunction? FunctionOf(string? troopId) =>
        troopId != null && _config.GetConfig().Troops.TryGetValue(troopId, out var row) ? row.Function : (TroopRoleFunction?)null;
}
