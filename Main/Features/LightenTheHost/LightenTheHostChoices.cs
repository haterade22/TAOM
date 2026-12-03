using System;
using System.Collections.Generic;

namespace TAOM.Features.LightenTheHost;

/// <summary>
/// The MCM dropdown lists, one per option. Choice 0 is "Leave as is"; choice N is option level N - 1,
/// in the order of the game's own options screen (<c>str_options_type_*</c> in Native
/// <c>global_strings.xml</c>). A list stops one below the option's top level, which would never lower
/// anything. MCM persists the index: never reorder a list.
/// </summary>
public static class LightenTheHostChoices
{
    public const string LeaveAsIs = "Leave as is";

    public static readonly IReadOnlyList<string> AnimationSampling = new[] { LeaveAsIs, "Low" };

    public static readonly IReadOnlyList<string> CharacterDetail = new[] { LeaveAsIs, "Very Low", "Low", "Medium", "High" };

    public static readonly IReadOnlyList<string> ClothSimulation = new[] { LeaveAsIs, "Off" };

    public static readonly IReadOnlyList<string> Ragdolls = new[] { LeaveAsIs, "0", "1", "3", "5", "10" };

    public static readonly IReadOnlyList<string> ParticleDetail = new[] { LeaveAsIs, "Low", "Medium" };

    public static readonly IReadOnlyList<string> ShadowType = new[] { LeaveAsIs, "None", "Static Only" };

    /// <summary>Low.</summary>
    public const int DefaultAnimationSampling = 1;

    /// <summary>Low.</summary>
    public const int DefaultCharacterDetail = 2;

    /// <summary>Off.</summary>
    public const int DefaultClothSimulation = 1;

    /// <summary>3 ragdolls.</summary>
    public const int DefaultRagdolls = 3;

    /// <summary>Low.</summary>
    public const int DefaultParticleDetail = 1;

    /// <summary>Leave as is until a large-battle measurement gives another default.</summary>
    public const int DefaultShadowType = 0;

    public static IReadOnlyList<string> For(HostGraphicsOption option) => option switch
    {
        HostGraphicsOption.AnimationSampling => AnimationSampling,
        HostGraphicsOption.CharacterDetail => CharacterDetail,
        HostGraphicsOption.ClothSimulation => ClothSimulation,
        HostGraphicsOption.Ragdolls => Ragdolls,
        HostGraphicsOption.ParticleDetail => ParticleDetail,
        HostGraphicsOption.ShadowType => ShadowType,
        _ => throw new ArgumentOutOfRangeException(nameof(option), option, null),
    };

    public static int DefaultChoice(HostGraphicsOption option) => option switch
    {
        HostGraphicsOption.AnimationSampling => DefaultAnimationSampling,
        HostGraphicsOption.CharacterDetail => DefaultCharacterDetail,
        HostGraphicsOption.ClothSimulation => DefaultClothSimulation,
        HostGraphicsOption.Ragdolls => DefaultRagdolls,
        HostGraphicsOption.ParticleDetail => DefaultParticleDetail,
        HostGraphicsOption.ShadowType => DefaultShadowType,
        _ => throw new ArgumentOutOfRangeException(nameof(option), option, null),
    };
}
