using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features;
using TAOM.Features.LightenTheHost;

namespace TAOM.Tests.Features.LightenTheHost;

/// <summary>
/// The provider's fallbacks (MCM absent) agree with the compiled MCM defaults, the switch ships off,
/// the slider spans exactly the rules' range, and each dropdown shows exactly the rules' choices.
/// </summary>
[TestClass]
public class LightenTheHostSettingsProviderTests
{
    private static readonly string[] SettingNames =
    {
        nameof(TaomSettings.EnableLightenTheHost), nameof(TaomSettings.LightenTheHostAgentThreshold),
        nameof(TaomSettings.LightenTheHostAnimationSampling), nameof(TaomSettings.LightenTheHostCharacterDetail),
        nameof(TaomSettings.LightenTheHostClothSimulation), nameof(TaomSettings.LightenTheHostRagdolls),
        nameof(TaomSettings.LightenTheHostParticleDetail), nameof(TaomSettings.LightenTheHostShadowType),
    };

    [TestMethod]
    public void Fallbacks_MatchTheCompiledDefaults()
    {
        var provider = new LightenTheHostSettingsProvider();
        var compiled = new TaomSettings();

        Assert.AreEqual(compiled.EnableLightenTheHost, provider.IsEnabled);
        Assert.AreEqual(compiled.LightenTheHostAgentThreshold, provider.AgentThreshold);
        foreach (var option in LightenTheHostRules.Options)
            Assert.AreEqual(LightenTheHostRules.TargetFromChoice(option, LightenTheHostChoices.DefaultChoice(option)),
                provider.TargetLevel(option), option.ToString());
    }

    [DataTestMethod]
    [DataRow(0, LightenTheHostRules.LeaveAsIs)]
    [DataRow(1, 0)]
    [DataRow(2, 1)]
    public void TargetLevel_OfShadowType_IsThePlayersOwnChoiceAndNoOtherDropdowns(int choice, int expected)
    {
        var provider = new LightenTheHostSettingsProvider();
        var settings = new TaomSettings();
        typeof(LightenTheHostSettingsProvider).GetField("_settings", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(provider, settings);

        settings.LightenTheHostShadowType.SelectedIndex = choice;
        settings.LightenTheHostParticleDetail.SelectedIndex = 0;

        Assert.AreEqual(expected, provider.TargetLevel(HostGraphicsOption.ShadowType));
        Assert.AreEqual(LightenTheHostRules.LeaveAsIs, provider.TargetLevel(HostGraphicsOption.ParticleDetail));
    }

    [TestMethod]
    public void CompiledDefaults_SwitchOff_ThresholdTheRulesDefault()
    {
        var compiled = new TaomSettings();

        Assert.IsFalse(compiled.EnableLightenTheHost);
        Assert.AreEqual(LightenTheHostRules.DefaultAgentThreshold, compiled.LightenTheHostAgentThreshold);
    }

    [TestMethod]
    public void Dropdowns_ShowTheRulesChoices_AtTheRulesDefaults()
    {
        var compiled = new TaomSettings();
        var dropdowns = new[]
        {
            (HostGraphicsOption.AnimationSampling, compiled.LightenTheHostAnimationSampling),
            (HostGraphicsOption.CharacterDetail, compiled.LightenTheHostCharacterDetail),
            (HostGraphicsOption.ClothSimulation, compiled.LightenTheHostClothSimulation),
            (HostGraphicsOption.Ragdolls, compiled.LightenTheHostRagdolls),
            (HostGraphicsOption.ParticleDetail, compiled.LightenTheHostParticleDetail),
            (HostGraphicsOption.ShadowType, compiled.LightenTheHostShadowType),
        };

        foreach (var (option, dropdown) in dropdowns)
        {
            CollectionAssert.AreEqual(LightenTheHostChoices.For(option).ToArray(), dropdown.ToArray(), option.ToString());
            Assert.AreEqual(LightenTheHostChoices.DefaultChoice(option), dropdown.SelectedIndex, option.ToString());
        }
    }

    [TestMethod]
    public void ThresholdSlider_SpansExactlyTheRulesRange()
    {
        var attr = typeof(TaomSettings).GetProperty(nameof(TaomSettings.LightenTheHostAgentThreshold))!
            .GetCustomAttributesData()
            .Single(a => a.AttributeType.Name == "SettingPropertyIntegerAttribute");

        Assert.AreEqual(LightenTheHostRules.MinAgentThreshold, (int)attr.ConstructorArguments[1].Value!);
        Assert.AreEqual(LightenTheHostRules.MaxAgentThreshold, (int)attr.ConstructorArguments[2].Value!);
    }

    [TestMethod]
    public void AllEightSettings_ShareOneGroup_InOrder()
    {
        for (var i = 0; i < SettingNames.Length; i++)
        {
            var data = typeof(TaomSettings).GetProperty(SettingNames[i])!.GetCustomAttributesData();
            var group = data.Single(a => a.AttributeType.Name == "SettingPropertyGroupAttribute");
            StringAssert.Contains((string)group.ConstructorArguments[0].Value!, "{=taom_mcm_group_lighten_the_host}", SettingNames[i]);
            var setting = data.Single(a => a.AttributeType.Name.StartsWith("SettingProperty") && a.AttributeType.Name != "SettingPropertyGroupAttribute");
            var order = setting.NamedArguments.Single(n => n.MemberName == "Order").TypedValue.Value;
            Assert.AreEqual(i, (int)order!, SettingNames[i]);
        }
    }

    [TestMethod]
    public void TrialOff_WinsOverASavedOn_AndGivesTheSavedValueBack()
    {
        var saved = new TaomSettings { EnableLightenTheHost = true };
        var provider = new LightenTheHostSettingsProvider(saved);
        Assert.IsTrue(provider.IsEnabled);

        try
        {
            LightenTheHostSettingsProvider.TrialOff = true;
            Assert.IsFalse(provider.IsEnabled);
        }
        finally
        {
            LightenTheHostSettingsProvider.TrialOff = false;
        }

        Assert.IsTrue(provider.IsEnabled);
    }
}
