namespace TAOM.Features.AgentCapacity;

/// <summary>
/// Reads the Engine Agent Limit dropdown through one lazy accessor, as its siblings do: a non-null instance only is kept, so a
/// read before MCM is up cannot pin the default. MCM builds its settings in its own first-main-menu hook, which runs before
/// TAOM's, so the value is there when the module runs; an absent instance reads as null and the service stays off with its own
/// reason.
/// </summary>
public sealed class AgentCapacitySettingsProvider : IAgentCapacitySettingsProvider
{
    private TaomSettings? _settings;

    private TaomSettings? Settings => _settings ??= TaomSettings.Instance;

    public int? SelectedIndex => Settings?.NativeAgentCapacity?.SelectedIndex;
}
