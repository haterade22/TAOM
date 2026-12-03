namespace TAOM.Features.HeroRace;

/// <summary>
/// Production wire-up of <see cref="IHeroRaceSettingsProvider"/> over the MCM
/// <c>TaomSettings</c> singleton.
///
/// <para>Defaults match the slider defaults in TaomSettings so a missing MCM instance behaves
/// exactly as the previous compile-time constants did, rather than silently disabling the
/// feature.</para>
///
/// <para>The MCM reference is taken lazily on the first non-null read and read through so live
/// settings edits still apply without a restart.</para>
/// </summary>
public class HeroRaceSettingsProvider : IHeroRaceSettingsProvider
{
    private TaomSettings? _settings;
    private TaomSettings? Settings => _settings ??= TaomSettings.Instance;

    public bool EyeHeightEnabled => Settings?.EnableDwarfEyeHeight ?? true;

    public float DwarfEyeHeightAdjuster =>
        Settings?.DwarfEyeHeightAdjuster ?? EyeHeightAdjustment.DefaultAdjuster;
}
