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

    /// <summary>
    /// True for the length of a command trial run that names the control of the thousand-soldier step (#1649): every getter below then reads off, whatever is saved, so the run
    /// measures the frame time without the roles. It wins over <see cref="TrialOn"/>. Set and cleared where <see cref="TrialOn"/> is.
    /// </summary>
    internal static bool TrialOff { get; set; }

    public bool Enabled => !TrialOff && (TrialOn || (Settings?.EnableTroopRoles ?? true));

    /// <summary>AI formations of spearmen stand against a charge (#1652). Read on the main thread when the behaviours are handed out, never by a behaviour.</summary>
    public bool AiSpearBraceEnabled => !TrialOff && (TrialOn || (Settings?.EnableAiSpearBrace ?? true));

    /// <summary>The effects some roles leave on the men they hit (#1690). Read once, when a mission's gate opens.</summary>
    public bool RoleEffectsEnabled => !TrialOff && (TrialOn || (Settings?.EnableRoleEffects ?? true));

    public bool PlayerFormationsEnabled => !TrialOff && (TrialOn || (Settings?.EnablePlayerRoleFormations ?? true));
}
