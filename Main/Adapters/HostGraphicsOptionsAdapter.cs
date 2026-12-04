using System;
using System.Collections.Generic;
using TaleWorlds.Engine.Options;
using TaleWorlds.Library;
using TAOM.Features.LightenTheHost;

namespace TAOM.Adapters;

/// <summary>
/// Reads and writes the native graphics options Lighten the Host lowers (ADR-007). The write mirrors
/// what the vanilla options screen does when the player changes these options from the escape menu
/// during a battle (v1.5.7): each selector change calls <c>NativeOptionData.Commit</c>, which is
/// <c>NativeOptions.SetConfig</c> (<c>StringOptionDataVM.UpdateValue</c>, <c>NativeOptionData.cs:20-23</c>);
/// Done then runs <c>OptionsVM.ApplyChangedOptions</c>, which calls <c>NativeOptions.Apply</c> with one
/// flag per option kind that needs a refresh, none of which is one of these six (OptionsVM.cs:880-940),
/// and <c>NativeOptions.SaveConfig</c> (:941). In v1.5.7 native code, <c>NativeOptions.Apply</c>
/// (and <c>ApplyConfigChanges</c>, as well as engine shutdown) always writes <c>engine_config.txt</c>
/// with the live values regardless of arguments; <c>persist</c> controls whether <c>SaveConfig</c> is
/// also called to check the save result. Vanilla calls <c>ApplyConfigChanges</c> only to revert a
/// display mode change (:869, :876), so this adapter does not.
/// </summary>
public sealed class HostGraphicsOptionsAdapter : IHostGraphicsOptionsAdapter
{
    public int Read(HostGraphicsOption option) =>
        GraphicsOptionsAdapter.ToOptionIndex(NativeOptions.GetConfig(NativeType(option)), LightenTheHostRules.MaxLevel(option));

    public bool Write(IReadOnlyList<HostGraphicsSetting> settings, bool persist)
    {
        if (settings.Count == 0) return true;

        foreach (var setting in settings)
            NativeOptions.SetConfig(NativeType(setting.Option), setting.Level);

        NativeOptions.Apply(0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        return !persist || NativeOptions.SaveConfig() == SaveResult.Success;
    }

    internal static NativeOptions.NativeOptionsType NativeType(HostGraphicsOption option) => option switch
    {
        HostGraphicsOption.AnimationSampling => NativeOptions.NativeOptionsType.AnimationSamplingQuality,
        HostGraphicsOption.CharacterDetail => NativeOptions.NativeOptionsType.CharacterDetail,
        HostGraphicsOption.ClothSimulation => NativeOptions.NativeOptionsType.ClothSimulation,
        HostGraphicsOption.Ragdolls => NativeOptions.NativeOptionsType.NumberOfRagDolls,
        HostGraphicsOption.ParticleDetail => NativeOptions.NativeOptionsType.ParticleDetail,
        HostGraphicsOption.ShadowType => NativeOptions.NativeOptionsType.ShadowmapType,
        _ => throw new ArgumentOutOfRangeException(nameof(option), option, null),
    };
}
