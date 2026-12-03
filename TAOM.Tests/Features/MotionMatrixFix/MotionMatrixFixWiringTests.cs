using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using DryIoc;
using MCM.Abstractions.Attributes;
using MCM.Abstractions.Attributes.v2;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.CrashReport;
using TAOM.Features.MissionPerf.AnimMemory;
using TAOM.Features.MotionMatrixFix;
using TAOM.Features.ServerSettings;
using TAOM.Features.SkeletonBuffer;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.MotionMatrixFix;

/// <summary>
/// Wiring guard for the dynamic shadow motion fix: the module is listed once, installs only at the first main menu, shares
/// the one native memory adapter with the skeleton buffer guard, has a default-off restart-required MCM toggle, and holds no
/// native write of its own. The repo-wide pin on native write calls is in SkeletonBufferWiringTests.
/// </summary>
[TestClass]
[TestCategory("RequiresGame")]
public class MotionMatrixFixWiringTests
{
    private Container _container = null!;
    private readonly MotionMatrixFixModule _sut = new MotionMatrixFixModule();

    [TestInitialize]
    public void Setup()
    {
        _container = new Container();
        _container.RegisterInstance(Substitute.For<IModLogger>());
        _container.RegisterInstance(Substitute.For<IDedicatedServerProvider>());
        _container.RegisterInstance(Substitute.For<IOutcomeLog>());
        _sut.RegisterServices(_container);
    }

    [TestCleanup]
    public void Cleanup() => _container.Dispose();

    private static PropertyInfo Setting => typeof(CrashReportSettings).GetProperty("MotionMatrixFix")!;

    [TestMethod]
    public void FeatureModules_ListTheModuleOnce()
    {
        Assert.AreEqual(1, FeatureModules.All.OfType<MotionMatrixFixModule>().Count());
    }

    [TestMethod]
    public void Module_IsEnabledAndHasNoPatchBehaviorOrModel()
    {
        Assert.AreEqual("MotionMatrixFix", _sut.Id);
        Assert.IsNull(_sut.ParkedReason);
        Assert.IsFalse(_sut.OwnsSaveData);
        Assert.AreEqual(0, _sut.PatchCategories.Count);
        Assert.AreEqual(0, _sut.CampaignBehaviors.Count);
        Assert.AreEqual(0, _sut.GameModels.Count);
        Assert.AreEqual(0, _sut.MissionBehaviors.Count);
    }

    [TestMethod]
    public void RegisterServices_TheServiceResolvesAsASingleton()
    {
        var service = _container.Resolve<IMotionMatrixFixService>();

        Assert.IsInstanceOfType(service, typeof(MotionMatrixFixService));
        Assert.AreSame(service, _container.Resolve<IMotionMatrixFixService>());
    }

    [TestMethod]
    public void RegisterServices_WithTheSkeletonBufferModule_ResolveOneMemoryAdapterAndOneCacheInEitherOrder()
    {
        foreach (var motionFirst in new[] { false, true })
        {
            using var container = new Container();
            container.RegisterInstance(Substitute.For<IModLogger>());
            container.RegisterInstance(Substitute.For<IDedicatedServerProvider>());
            container.RegisterInstance(Substitute.For<IOutcomeLog>());
            if (motionFirst) _sut.RegisterServices(container);
            new SkeletonBufferModule().RegisterServices(container);
            if (!motionFirst) _sut.RegisterServices(container);

            var memory = container.Resolve<ISkeletonBufferMemoryAdapter>();
            Assert.IsInstanceOfType(memory, typeof(SkeletonBufferMemoryAdapter), "motionFirst=" + motionFirst);
            Assert.AreSame(memory, container.Resolve<ISkeletonBufferMemoryAdapter>(), "motionFirst=" + motionFirst);
            Assert.AreSame(container.Resolve<EngineSignatureCache>(), container.Resolve<EngineSignatureCache>());
            Assert.IsNotNull(container.Resolve<IMotionMatrixFixService>());
        }
    }

    [TestMethod]
    public void OnPhase_InstallsOnlyAtMainMenu()
    {
        var service = Substitute.For<IMotionMatrixFixService>();
        _container.RegisterInstance(service, IfAlreadyRegistered.Replace);

        _sut.OnPhase(ApplyPhase.ProcessLoad, _container);
        _sut.OnPhase(ApplyPhase.GameInit, _container);
        _sut.OnPhase(ApplyPhase.FirstMission, _container);
        service.DidNotReceive().Install();

        _sut.OnPhase(ApplyPhase.MainMenu, _container);
        service.Received(1).Install();
    }

    [TestMethod]
    public void Settings_IsOffByDefaultAndNeedsARestart()
    {
        Assert.IsNotNull(Setting);
        Assert.IsFalse((bool)Setting.GetValue(new CrashReportSettings())!);
        var attribute = Setting.GetCustomAttribute<SettingPropertyBoolAttribute>()!;
        Assert.AreEqual("Dynamic Shadow Motion Fix", McmText.Plain(attribute.DisplayName));
        Assert.IsTrue(attribute.RequireRestart, "the fix installs once, at the first main menu");
        Assert.AreEqual("Master", McmText.Plain(Setting.GetCustomAttribute<SettingPropertyGroupAttribute>()!.GroupName));
    }

    [TestMethod]
    public void Settings_HintSaysWhatAPlayerSeesAndThatItNeedsTheNextLaunch()
    {
        var hint = McmText.Plain(Setting.GetCustomAttribute<SettingPropertyBoolAttribute>()!.HintText);

        StringAssert.Contains(hint, "dynamic shadows");
        StringAssert.Contains(hint, "come back into the picture");
        StringAssert.Contains(hint, "next launch");
        StringAssert.Contains(hint, "Default OFF");
    }

    [TestMethod]
    public void Settings_SitAfterTheSkeletonBufferGuard()
    {
        int OrderOf(string name) =>
            typeof(CrashReportSettings).GetProperty(name)!.GetCustomAttribute<SettingPropertyBoolAttribute>()!.Order;

        Assert.IsTrue(OrderOf("MotionMatrixFix") > OrderOf("SkeletonBufferGuard"));
    }

    [TestMethod]
    public void Settings_ArePresentationForCoopParity()
    {
        Assert.IsFalse(CoopSettingsRelevance.IsSimulationRelevant(Setting));
    }

    [TestMethod]
    public void SettingsProvider_NoMcmInstance_DefaultsOff()
    {
        Assert.IsFalse(new MotionMatrixFixSettingsProvider().Enabled);
    }

    [TestMethod]
    public void SettingsProvider_ReadsMotionMatrixFixFromMcmAndIgnoresOtherToggles()
    {
        using var mcm = new CountingMcm();
        var settings = new CrashReportSettings { MotionMatrixFix = true };
        mcm.Register(settings);
        var provider = new MotionMatrixFixSettingsProvider();

        Assert.IsTrue(provider.Enabled);

        settings.MotionMatrixFix = false;
        settings.EnableCrashCapture = true;
        settings.SuspendButterLibHandler = true;
        settings.EnableNativeToManagedCapture = true;
        settings.SurviveMissionStartFailures = true;
        settings.SkeletonBufferGuard = true;
        settings.SkeletonBufferWatch = true;
        settings.WriteCrashBundle = true;
        settings.OfferBugReportAfterUnexpectedEnd = true;
        settings.ThrowOnNextMissionTick = true;
        settings.ThrowOnNextApplicationTick = true;
        settings.ThrowOnNextMissionAfterStart = true;
        Assert.IsFalse(provider.Enabled);
    }

    [TestMethod]
    public void Service_TakesTheSkeletonBufferMemoryAdapterAndNoOtherAdapter()
    {
        var adapters = typeof(MotionMatrixFixService).GetConstructors().Single().GetParameters()
            .Select(p => p.ParameterType)
            .Where(t => t.Namespace == "TAOM.Adapters")
            .ToList();

        CollectionAssert.AreEqual(new[] { typeof(ISkeletonBufferMemoryAdapter) }, adapters);
    }

    [TestMethod]
    public void FeatureFolder_HoldsNoNativeCallOfItsOwn()
    {
        const string native = @"DllImport|Marshal\.|unsafe|VirtualProtect|VirtualAlloc|VirtualFree|WriteProcessMemory|FlushInstructionCache|NtProtect|MemoryCopy|using\s+TaleWorlds\.";
        var files = RepoPaths.CSharpFiles("Main")
            .Where(f => f.Replace('\\', '/').Contains("/Main/Features/MotionMatrixFix/"))
            .ToList();
        Assert.IsTrue(files.Count >= 5, "the floor: the folder must hold the feature, or an empty offender list proves nothing");

        var offenders = files
            .Where(f => Regex.IsMatch(RepoPaths.StripComments(RepoPaths.Text(f)), native))
            .Select(Path.GetFileName)
            .ToList();

        CollectionAssert.AreEqual(new string[0], offenders, "native calls in the feature folder: " + string.Join(", ", offenders));
    }

    [TestMethod]
    public void NewKeys_AreRegisteredInTheModuleStrings()
    {
        var strings = RepoPaths.ReadSource("Main/_Module/ModuleData/taom_module_strings.xml");

        StringAssert.Contains(strings, "id=\"taom_mcm_crash_MotionMatrixFix\"");
        StringAssert.Contains(strings, "id=\"taom_mcm_crash_MotionMatrixFix_hint\"");
    }
}
