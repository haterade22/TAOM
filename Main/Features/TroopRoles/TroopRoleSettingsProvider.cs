namespace TAOM.Features.TroopRoles;

/// <summary>
/// The MCM switch (Battle Balance/Troop Roles in TaomSettings), read at each gate decision, each spawn question and each
/// routing question; each read is one field read through the cached settings instance. The settings object is taken on the
/// first non-null read and read through (RaceAbilitySettingsProvider pattern);
/// HotPathSettingsProvidersTests holds it to that.
/// </summary>
public class TroopRoleSettingsProvider
{
    private TaomSettings? _settings;
    private TaomSettings? Settings => _settings ??= TaomSettings.Instance;

    public TroopRoleSettingsProvider() { }
    internal TroopRoleSettingsProvider(TaomSettings settings) => _settings = settings;

    /// <summary>
    /// True for the length of a command trial run that names the roles step (#1649): both getters below then read on, so a saved MCM value
    /// cannot fail the step for a reason that has nothing to do with the roles. Set at <c>CommandTrialRun.Arm</c>, cleared at <c>Close</c>.
    /// </summary>
    internal static bool TrialOn { get; set; }

    public bool Enabled => TrialOn || (Settings?.EnableTroopRoles ?? true);

    /// <summary>AI formations of spearmen stand against a charge (#1652). Read on the main thread when the behaviours are handed out, never by a behaviour.</summary>
    public bool AiSpearBraceEnabled => TrialOn || (Settings?.EnableAiSpearBrace ?? true);

    public bool PlayerFormationsEnabled => TrialOn || (Settings?.EnablePlayerRoleFormations ?? true);
}
