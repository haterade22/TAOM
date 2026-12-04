namespace TAOM.Features.RaceAbilities;

// The hero-ability presentation switches in TaomSettings, read live. The settings object is taken once,
// on the first non-null read, and read through (BattleBalanceSettingsProvider pattern; HotPathSettingsProvidersTests).
public class RaceAbilitySettingsProvider
{
    private TaomSettings? _settings;
    private TaomSettings? Settings => _settings ??= TaomSettings.Instance;

    public RaceAbilitySettingsProvider() { }
    internal RaceAbilitySettingsProvider(TaomSettings settings) => _settings = settings;

    public bool WarCries => Settings?.RaceAbilityWarCries ?? true;

    // The outline on a hero whose ability is active and the sparks as he casts. Off by default.
    public bool Glow => Settings?.RaceAbilityGlowEffects ?? false;
}
