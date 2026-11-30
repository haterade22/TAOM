namespace TAOM.Features.TrollSkills;

public interface ITrollSkillsSettingsProvider
{
    /// <summary>The Roar and the Ground Slams.</summary>
    bool SkillsEnabled { get; }

    /// <summary>The Stomp on the kick.</summary>
    bool StompEnabled { get; }
}

/// <summary>
/// The two MCM toggles over the JSON (the CombatMechanicsSettingsProvider pattern): MCM wins while its settings are loaded,
/// the JSON's <c>enabled</c> answers before that. The JSON's own <c>stomp.enabled</c> stays a second switch for the stomp. The
/// settings reference is cached on its first non-null read and read through, so a live MCM edit applies.
/// </summary>
public sealed class TrollSkillsSettingsProvider : ITrollSkillsSettingsProvider
{
    private readonly TrollSkillsConfig _defaults;
    private TaomSettings? _settings;
    private TaomSettings? Settings => _settings ??= TaomSettings.Instance;

    public TrollSkillsSettingsProvider(ITrollSkillsConfigProvider configProvider)
    {
        _defaults = configProvider.GetConfig();
    }

    internal TrollSkillsSettingsProvider(ITrollSkillsConfigProvider configProvider, TaomSettings settings)
        : this(configProvider) => _settings = settings;

    public bool SkillsEnabled => Settings?.EnableTrollSkills ?? _defaults.Enabled;

    public bool StompEnabled => _defaults.Stomp.Enabled && (Settings?.EnableTrollStomp ?? _defaults.Enabled);
}
