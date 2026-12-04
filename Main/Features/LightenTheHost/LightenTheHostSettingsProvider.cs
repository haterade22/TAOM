using System;

namespace TAOM.Features.LightenTheHost;

/// <summary>
/// Reads the Lighten the Host MCM values. The threshold passes through raw for the rules to check; a
/// dropdown index off its list reads as "leave as is".
/// </summary>
public sealed class LightenTheHostSettingsProvider : ILightenTheHostSettingsProvider
{
    private TaomSettings? _settings;

    private TaomSettings? Settings => _settings ??= TaomSettings.Instance;

    public LightenTheHostSettingsProvider() { }
    internal LightenTheHostSettingsProvider(TaomSettings settings) => _settings = settings;

    /// <summary>True for the length of a far_cost trial run so Lighten the Host does not alter options or write engine_config.txt.</summary>
    internal static bool TrialOff { get; set; }

    public bool IsEnabled => !TrialOff && (Settings?.EnableLightenTheHost ?? false);

    public int AgentThreshold => Settings?.LightenTheHostAgentThreshold ?? LightenTheHostRules.DefaultAgentThreshold;

    public int TargetLevel(HostGraphicsOption option) =>
        LightenTheHostRules.TargetFromChoice(option, SelectedChoice(option) ?? LightenTheHostChoices.DefaultChoice(option));

    private int? SelectedChoice(HostGraphicsOption option)
    {
        var s = Settings;
        if (s == null) return null;
        var dropdown = option switch
        {
            HostGraphicsOption.AnimationSampling => s.LightenTheHostAnimationSampling,
            HostGraphicsOption.CharacterDetail => s.LightenTheHostCharacterDetail,
            HostGraphicsOption.ClothSimulation => s.LightenTheHostClothSimulation,
            HostGraphicsOption.Ragdolls => s.LightenTheHostRagdolls,
            HostGraphicsOption.ParticleDetail => s.LightenTheHostParticleDetail,
            HostGraphicsOption.ShadowType => s.LightenTheHostShadowType,
            _ => throw new ArgumentOutOfRangeException(nameof(option), option, null),
        };
        return dropdown?.SelectedIndex;
    }
}
