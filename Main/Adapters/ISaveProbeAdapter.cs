using System.Collections.Generic;

namespace TAOM.Adapters;

/// <summary>The engine's save files, for the save probe and the check after a load (#1713). Game thread only.</summary>
public interface ISaveProbeAdapter
{
    /// <summary>Whole and part days since the campaign started; NaN with no campaign.</summary>
    double CampaignDay { get; }

    /// <summary>The game writes every save of this campaign into its one Ironman file, whatever name is asked for.</summary>
    bool IsIronman { get; }

    /// <summary>The campaign map is the active game state.</summary>
    bool IsMapStateActive { get; }

    /// <summary>A map conversation is running; the game refuses to save during one.</summary>
    bool IsMapConversationActive { get; }

    /// <summary>Queues a save under this name; the map writes it on its next ticks.</summary>
    void SaveAs(string name);

    /// <summary>The save the main menu's Continue button opens. The engine points it at each save it writes; a set goes to the config file.</summary>
    string LatestSave { get; set; }

    /// <summary>The active save slot that Save, Save and exit, and quick save write into.</summary>
    string? ActiveSaveSlot { get; set; }

    /// <summary>The names of all save files, newest first.</summary>
    IReadOnlyList<string> SaveNames();

    /// <summary>One metadata entry of a save file by name, or null when the file or entry is absent.</summary>
    string? SaveEntry(string name, string key);

    /// <summary>One metadata entry of the save this campaign was loaded from. Null when it has none, and in a new campaign.</summary>
    string? LoadedSaveEntry(string key);

    /// <summary>Deletes one save file. False when the game did not.</summary>
    bool Delete(string name);
}
