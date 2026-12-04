using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.Engine.Options;
using TAOM.Adapters;
using TAOM.Features.LightenTheHost;

namespace TAOM.Tests.Features.LightenTheHost;

/// <summary>
/// Each Lighten the Host option maps to its own native option, and the rules' top level equals the
/// engine's option count less one, so a game update that adds or removes a level fails here first.
/// </summary>
[TestClass]
public class HostGraphicsOptionsAdapterTests
{
    [DataTestMethod]
    [DataRow(HostGraphicsOption.AnimationSampling, NativeOptions.NativeOptionsType.AnimationSamplingQuality)]
    [DataRow(HostGraphicsOption.CharacterDetail, NativeOptions.NativeOptionsType.CharacterDetail)]
    [DataRow(HostGraphicsOption.ClothSimulation, NativeOptions.NativeOptionsType.ClothSimulation)]
    [DataRow(HostGraphicsOption.Ragdolls, NativeOptions.NativeOptionsType.NumberOfRagDolls)]
    [DataRow(HostGraphicsOption.ParticleDetail, NativeOptions.NativeOptionsType.ParticleDetail)]
    [DataRow(HostGraphicsOption.ShadowType, NativeOptions.NativeOptionsType.ShadowmapType)]
    public void NativeType_MapsEachOptionToItsOwnNativeOption(HostGraphicsOption option, NativeOptions.NativeOptionsType expected)
    {
        Assert.AreEqual(expected, HostGraphicsOptionsAdapter.NativeType(option));
    }

    [DataTestMethod]
    [TestCategory("RequiresGame")]
    [DataRow(HostGraphicsOption.AnimationSampling)]
    [DataRow(HostGraphicsOption.CharacterDetail)]
    [DataRow(HostGraphicsOption.Ragdolls)]
    [DataRow(HostGraphicsOption.ParticleDetail)]
    [DataRow(HostGraphicsOption.ShadowType)]
    public void MaxLevel_EqualsTheEnginesOptionCountLessOne(HostGraphicsOption option)
    {
        var limit = NativeSelectionOptionData.GetOptionsLimit(HostGraphicsOptionsAdapter.NativeType(option));

        Assert.AreEqual(limit - 1, LightenTheHostRules.MaxLevel(option));
    }
}
