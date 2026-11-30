namespace TAOM.Features.MarshalsWord.Domain;

/// <summary>When the selected companies wear their gold outline.</summary>
internal static class MarshalOutlineRule
{
    /// <summary>
    /// The setting (default off) and the panel or the indicators key, as before; and always while the Seat's command mouse is live, because the
    /// outline is how a click or a box on the field shows what it selected, and a Seat view cannot read the panel's troop list from afar.
    /// </summary>
    internal static bool Show(bool setting, bool panelOpen, bool indicatorsDown, bool commandMouseLive) =>
        commandMouseLive || (setting && (panelOpen || indicatorsDown));
}
