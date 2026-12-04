namespace TAOM.Features.AgentCapacity;

/// <summary>The Host Size Limit setting, read once at the first main menu.</summary>
public interface IAgentCapacitySettingsProvider
{
    /// <summary>The selected dropdown index (0 Off, 1 to 6 the raised capacities, <see cref="AgentCapacityChoice"/>); null when the settings are not readable yet.</summary>
    int? SelectedIndex { get; }
}
