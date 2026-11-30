namespace TAOM.Features.TroopRoles.Domain;

/// <summary>Why a mission does or does not form the player's own team by role, for the formations check line. Unknown: no spawn batch asked.</summary>
public enum PlayerFormationGate
{
    Unknown,
    Open,
    ToggleOff,
    NotBattle,
    NotGeneral,
    NotSinglePlayer,
}
