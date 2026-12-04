namespace TAOM.Adapters;

/// <summary>
/// The shown name of a character by id (#1716), for the kingdom pages that name a culture's unique troops. The engine's characters are loaded once a game
/// object manager exists, which is so in the culture stage of a new campaign (SandBoxSubModule.RegisterSubModuleObjects loads NPCCharacters before the stage opens);
/// where none exists, or the id is no character, the name is null and the page falls back to the troop's role.
/// </summary>
public interface ITroopNameAdapter
{
    /// <summary>The character's own name in the player's language, or null for an unknown id and when no object manager exists.</summary>
    string? NameOf(string troopId);
}
