namespace TAOM.Features.HordePlunder;

/// <summary>
/// Merges the MCM values over the JSON defaults. Read on a campaign hot path (the raid loot model is asked once per drawn
/// item while a village burns), so the MCM object is taken once on its first non-null read and read through, never
/// snapshotted: MCM edits its one instance in place. Same contract as <c>RecruitmentAlignmentSettingsProvider</c>.
/// </summary>
public sealed class HordePlunderSettingsProvider : IHordePlunderSettingsProvider
{
    private readonly HordePlunderConfig _defaults;
    private TaomSettings? _settings;
    private TaomSettings? Settings => _settings ??= TaomSettings.Instance;

    public HordePlunderSettingsProvider(IHordePlunderConfigProvider configProvider)
    {
        _defaults = configProvider.GetConfig() ?? new HordePlunderConfig();
    }

    internal HordePlunderSettingsProvider(IHordePlunderConfigProvider configProvider, TaomSettings settings)
        : this(configProvider) => _settings = settings;

    public bool IsEnabled => Settings?.EnableHordePlunder ?? _defaults.Enabled;

    public bool ApplyToPlayer => Settings?.HordePlunderApplyToPlayer ?? _defaults.ApplyToPlayer;

    public bool ApplyToAi => Settings?.HordePlunderApplyToAi ?? _defaults.ApplyToAi;
}
