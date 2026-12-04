using System;
using System.Linq;
using System.Reflection;
using DryIoc;
using MCM.Abstractions.Attributes;
using MCM.Abstractions.Attributes.v2;
using MCM.Common;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features;
using TAOM.Features.AgentCapacity;
using TAOM.Features.CoopInterop;
using TAOM.Features.SkeletonBuffer;

namespace TAOM.Tests.Features.AgentCapacity;

[TestClass]
public class AgentCapacityModuleTests
{
    private static readonly AgentCapacityModule Sut = new();

    [TestMethod]
    public void Module_IsEnabledNamedAndListedOnceBeforeTheSkeletonGuard()
    {
        var all = FeatureModules.All.ToList();

        Assert.AreEqual("AgentCapacity", Sut.Id);
        Assert.IsNull(Sut.ParkedReason);
        Assert.AreEqual(1, all.OfType<AgentCapacityModule>().Count());
        Assert.IsTrue(all.FindIndex(m => m is AgentCapacityModule) < all.FindIndex(m => m is SkeletonBufferModule));
    }

    [TestMethod]
    public void Module_HasNoPatchNoBehaviorAndNoModel()
    {
        Assert.AreEqual(0, Sut.PatchCategories.Count);
        Assert.AreEqual(0, Sut.CampaignBehaviors.Count);
        Assert.AreEqual(0, Sut.GameModels.Count);
        Assert.AreEqual(0, Sut.MissionBehaviors.Count);
        Assert.IsFalse(Sut.OwnsSaveData);
    }

    [TestMethod]
    public void RegisterServices_TheServiceResolvesWithItsFiveAdaptersAndTheProvider()
    {
        var container = new Container();
        container.RegisterInstance(Substitute.For<IDedicatedServerProvider>());
        container.RegisterInstance(Substitute.For<ICoopPresenceProvider>());
        container.RegisterInstance(Substitute.For<IPathService>());
        container.RegisterInstance(Substitute.For<IModLogger>());
        container.RegisterInstance(Substitute.For<IOutcomeLog>());

        Sut.RegisterServices(container);

        var service = container.Resolve<AgentCapacityApplyService>();
        Assert.AreSame(service, container.Resolve<AgentCapacityApplyService>(), "singleton");
        Assert.IsInstanceOfType(container.Resolve<IAgentCapacitySettingsProvider>(), typeof(AgentCapacitySettingsProvider));
        Assert.IsInstanceOfType(container.Resolve<INativeImageAdapter>(), typeof(NativeImageAdapter));
        Assert.IsInstanceOfType(container.Resolve<INativeCodeWriterAdapter>(), typeof(NativeCodeWriterAdapter));
        Assert.IsInstanceOfType(container.Resolve<IAgentCapacityEnvironmentAdapter>(), typeof(AgentCapacityEnvironmentAdapter));
        Assert.IsInstanceOfType(container.Resolve<IAgentCapacityMarkerAdapter>(), typeof(AgentCapacityMarkerAdapter));
    }

    [TestMethod]
    public void OnPhase_OtherPhases_ResolveNothing()
    {
        var empty = new Container();

        foreach (var phase in new[] { ApplyPhase.ProcessLoad, ApplyPhase.GameInit, ApplyPhase.FirstMission })
            Sut.OnPhase(phase, empty);
    }

    [TestMethod]
    public void OnPhase_MainMenu_ResolvesTheServiceToRunIt()
    {
        Assert.ThrowsException<ContainerException>(() => Sut.OnPhase(ApplyPhase.MainMenu, new Container()));
    }

    [TestMethod]
    public void SettingsProvider_NoMcmInstance_IsUnreadable()
    {
        Assert.IsNull(new AgentCapacitySettingsProvider().SelectedIndex);
    }

    [TestMethod]
    public void SettingsProvider_TrialSelectedIndex_OverridesTheSettingInMemory_AndRestoresWhenCleared()
    {
        var sut = new AgentCapacitySettingsProvider();
        Assert.IsNull(sut.SelectedIndex);
        try
        {
            AgentCapacitySettingsProvider.TrialSelectedIndex = 1;
            Assert.AreEqual(1, sut.SelectedIndex);
        }
        finally
        {
            AgentCapacitySettingsProvider.TrialSelectedIndex = null;
        }

        Assert.IsNull(sut.SelectedIndex);
    }

    private static PropertyInfo Property() => typeof(TaomSettings).GetProperty(nameof(TaomSettings.NativeAgentCapacity))!;

    [TestMethod]
    public void Setting_DefaultsToOffWithTheSevenChoices()
    {
        var settings = (TaomSettings)Activator.CreateInstance(typeof(TaomSettings))!;

        var dropdown = settings.NativeAgentCapacity;

        Assert.AreEqual(0, dropdown.SelectedIndex);
        CollectionAssert.AreEqual(new[] { "Off (2,040)", "4,080", "6,120", "8,160", "12,240", "16,320", "20,400" }, dropdown.ToArray());
    }

    [TestMethod]
    public void Setting_EachLabel_NamesTheCapacityItsIndexGives()
    {
        var dropdown = ((TaomSettings)Activator.CreateInstance(typeof(TaomSettings))!).NativeAgentCapacity;

        for (int index = 0; index < dropdown.Count; index++)
            StringAssert.Contains(dropdown[index], AgentCapacityChoice.CapacityFor(index).ToString("N0", System.Globalization.CultureInfo.InvariantCulture));
    }

    [TestMethod]
    public void Setting_NeedsARestartAndSitsInTheBattleSizeGroup()
    {
        var dropdown = Property().GetCustomAttributes().OfType<SettingPropertyDropdownAttribute>().Single();
        var group = Property().GetCustomAttributes().OfType<SettingPropertyGroupAttribute>().Single();

        Assert.IsTrue(dropdown.RequireRestart);
        Assert.AreEqual("{=taom_mcm_NativeAgentCapacity}Host Size Limit", dropdown.DisplayName);
        Assert.AreEqual("{=taom_mcm_group_battle_size}Battle Size", group.GroupName);
    }

    [TestMethod]
    public void Setting_HintNamesTheKeyAndNoOtherMod()
    {
        var hint = Property().GetCustomAttributes().OfType<SettingPropertyDropdownAttribute>().Single().HintText;

        StringAssert.StartsWith(hint, "{=taom_mcm_NativeAgentCapacity_hint}");
        StringAssert.Contains(hint, "2,040");
        StringAssert.Contains(hint, "Takes effect at the next launch");
    }
}
