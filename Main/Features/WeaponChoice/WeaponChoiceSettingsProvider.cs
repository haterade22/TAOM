using TAOM.Core.Validation;

namespace TAOM.Features.WeaponChoice;

/// <summary>
/// The MCM values of Weapon Choice (Battle Tactics/Weapon Choice in TaomSettings, #1666). Read per
/// agent stat update, so the settings object is taken on the first non-null read and read through
/// (BattleBalanceSettingsProvider pattern); HotPathSettingsProvidersTests holds it to that. A slider
/// value outside its range, or not a number (a settings file edited by hand, the dedicated server's
/// JSON), reads as its compiled default.
/// </summary>
public class WeaponChoiceSettingsProvider
{
    private TaomSettings? _settings;
    private TaomSettings? Settings => _settings ??= TaomSettings.Instance;

    public WeaponChoiceSettingsProvider() { }
    internal WeaponChoiceSettingsProvider(TaomSettings settings) => _settings = settings;

    /// <summary>The favour by battle kind and skill. On without MCM, as the compiled default is.</summary>
    public virtual bool IsSituationEnabled => Settings?.WeaponFavorBySituation ?? true;

    /// <summary>Polearms against a charge. On without MCM, as the compiled default is.</summary>
    public virtual bool IsChargeEnabled => Settings?.PolearmsAgainstCavalry ?? true;

    public virtual WeaponChoiceTuning Tuning
    {
        get
        {
            var settings = Settings;
            if (settings == null)
                return WeaponChoiceTuning.Default;
            return new WeaponChoiceTuning(
                InRangeOr(settings.WeaponSkillFavor, 1f, WeaponFavorRules.MaxSkillFavor, WeaponChoiceTuning.DefaultSkillFavor),
                InRangeOr(settings.SiegePolearmFavor, WeaponFavorRules.MinFavor, 1f, WeaponChoiceTuning.DefaultSiegePolearmFavor),
                InRangeOr(settings.ChargePolearmFavor, 1f, WeaponFavorRules.MaxFavor, WeaponChoiceTuning.DefaultChargePolearmFavor));
        }
    }

    private static float InRangeOr(float value, float min, float max, float fallback)
        => FiniteFloatValidator.IsFiniteInRange(value, min, max) ? value : fallback;
}
