namespace TAOM.Features.AgentCapacity;

/// <summary>The engine agent limit setting, read once at the first main menu. Its implementation comes with the setting.</summary>
public interface IAgentCapacitySettingsProvider
{
    /// <summary>The selected dropdown index (0 Off, 1 to 3 the raised capacities); null when the settings are not readable yet.</summary>
    int? SelectedIndex { get; }
}
