using TAOM.Core.Validation;

namespace TAOM.Features.FiefGranting;

/// <summary>
/// Reads the fief-grant knobs off MCM (#458, #565). Standard TAOM recipe: <c>TaomSettings.Instance?.Knob</c>
/// so the compiled default applies when the instance is null (in tests, before MCM initializes, or on a client
/// whose MCM failed to load; a dedicated server always gets the instance built from taom-server-settings.json),
/// then <see cref="SettingClamp"/> for the
/// null-safe, NaN-safe clamp to the knob's valid range.
///
/// The ranges here MUST match the MCM attribute ranges in <c>TaomSettings</c>. They are duplicated on
/// purpose rather than shared: MCM's attributes take compile-time constants, so the clamp is the only
/// place a hand-edited settings JSON gets checked at all.
/// </summary>
public sealed class FiefGrantSettingsProvider : IFiefGrantSettingsProvider
{
    private TaomSettings? _settings;
    private TaomSettings? Settings => _settings ??= TaomSettings.Instance;

    public bool IsEnabled => Settings?.EnableFiefGrantRebalance ?? true;

    public float CapturerBonus =>
        SettingClamp.Clamp(Settings?.FiefGrantCapturerBonus, 2.5f, 1.0f, 5.0f);

    public float AbsentFromSiegeFactor =>
        SettingClamp.Clamp(Settings?.FiefGrantAbsentFromSiegeFactor, 0.5f, 0.1f, 1.0f);

    public float LandlessBonus =>
        SettingClamp.Clamp(Settings?.FiefGrantLandlessBonus, 2.0f, 1.0f, 5.0f);

    public float ConcentrationPenalty =>
        SettingClamp.Clamp(Settings?.FiefGrantConcentrationPenalty, 0.35f, 0.0f, 1.0f);

    public float CultureMatchBonus =>
        SettingClamp.Clamp(Settings?.FiefGrantCultureMatchBonus, 1.5f, 1.0f, 3.0f);

    public float CultureMismatchPenalty =>
        SettingClamp.Clamp(Settings?.FiefGrantCultureMismatchPenalty, 0.6f, 0.1f, 1.0f);

    public float RulingClanFactor =>
        SettingClamp.Clamp(Settings?.FiefGrantRulingClanFactor, 0.75f, 0.1f, 2.0f);

    public float KingsVoteFiefShareCap =>
        SettingClamp.Clamp(Settings?.FiefGrantKingsVoteFiefShareCap, 0.34f, 0.0f, 1.0f);

    // Inverted on purpose. The knob used to be "Apply Penalties To Your Clan", default OFF, which
    // shipped every player exempt and let a landed player out-score any AI clan for fiefs they never
    // fought for (#565). MCM keeps a saved value per property, so flipping that default would have
    // reached fresh installs only; the property was renamed to "Exempt Your Clan From Penalties",
    // default off, so every install picks the new default up. Do not "simplify" this back.
    public bool ApplyPenaltiesToPlayerClan =>
        !(Settings?.FiefGrantExemptPlayerClanFromPenalties ?? false);
}
