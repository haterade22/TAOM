namespace TAOM.Features.AgentCapacity;

/// <summary>
/// Reads the Host Size Limit dropdown through one lazy accessor, as its siblings do: a non-null instance only is kept, so a
/// read before MCM is up cannot pin the default. MCM builds its settings in its own first-main-menu hook, which runs before
/// TAOM's, so the value is there when the module runs; an absent instance reads as null and the service stays off with its own
/// reason.
/// </summary>
public sealed class AgentCapacitySettingsProvider : IAgentCapacitySettingsProvider
{
    private TaomSettings? _settings;

    private TaomSettings? Settings => _settings ??= TaomSettings.Instance;

    /// <summary>
    /// In-memory override for a command trial run that needs a raised Host Size Limit (#1728): set by
    /// <c>CommandTrialRun.Arm</c> during <c>ClientSubModule.OnSubModuleLoad</c> before the first main menu reads it,
    /// and cleared on <c>Close</c> or <c>Reset</c>. Always null in a player session.
    /// </summary>
    internal static int? TrialSelectedIndex { get; set; }

    public int? SelectedIndex => TrialSelectedIndex ?? Settings?.NativeAgentCapacity?.SelectedIndex;
}
