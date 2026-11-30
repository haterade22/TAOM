using System.Collections.Generic;
using TaleWorlds.Core;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>The mission kinds a role can pick a formation in: a field battle, a siege, or neither (the player's team keeps the engine's split).</summary>
public enum PlayerFormationMission
{
    None,
    Field,
    Siege,
}

/// <summary>
/// The playerFormations block of troop_roles.json, validated: the formation each troop function of the player's own team
/// forms up in, per mission kind. An entry that failed validation is not here. Enabled is false when the block is absent.
/// </summary>
public sealed class PlayerFormationsConfig
{
    public bool Enabled { get; set; }

    public Dictionary<TroopRoleFunction, FormationClass> Field { get; } = new Dictionary<TroopRoleFunction, FormationClass>();

    public Dictionary<TroopRoleFunction, FormationClass> Siege { get; } = new Dictionary<TroopRoleFunction, FormationClass>();
}
