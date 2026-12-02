namespace TAOM.Adapters;

/// <summary>The engine state the interface tour reads and writes (#882).</summary>
public interface IFirstUseHintsAdapter
{
    /// <summary>False at the main menu and in a custom battle, where there is no tour to start.</summary>
    bool IsCampaignActive { get; }

    /// <summary>True when a popup may open over the campaign map (MapPopupGate).</summary>
    bool IsMapFree();

    /// <summary>
    /// The player's own switch for every tutorial hint, vanilla's and TAOM's (BannerlordConfig.EnableTutorialHints).
    /// The hint bubble's check box writes it too.
    /// </summary>
    bool VanillaHintsEnabled { get; set; }
}
