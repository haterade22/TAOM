using System.IO;
using System.Linq;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.XmlMerge;

namespace TAOM.Tests.Features.XmlMerge;

/// <summary>
/// Wiring regression guard for the XmlMerge fast path (plan 042): the module is listed, declares Patch99 at process
/// load (a game's merges run before the late batch), and a fresh DryIoc container can build the service. The last
/// catches a non-public constructor, which the tests would reach through InternalsVisibleTo but the game's container
/// could not.
/// </summary>
[TestClass]
public class XmlMergeWiringTests
{
    [TestMethod]
    public void FeatureModules_ListTheXmlMergeModuleOnce()
    {
        Assert.AreEqual(1, FeatureModules.All.OfType<XmlMergeModule>().Count(),
            "XmlMergeModule must be listed exactly once in Main/Composition/FeatureModules.cs.");
    }

    [TestMethod]
    public void Module_DeclaresTheCategoryAtProcessLoad()
    {
        var decls = new XmlMergeModule().PatchCategories;

        Assert.AreEqual(1, decls.Count);
        Assert.AreEqual("Patch99_XmlMergeFastPath", decls[0].Category);
        Assert.AreEqual(ApplyPhase.ProcessLoad, decls[0].Phase);
    }

    [TestMethod]
    public void Module_RegistersAServiceTheContainerCanBuild()
    {
        var container = new Container();
        container.RegisterInstance(Substitute.For<IModLogger>());
        new XmlMergeModule().RegisterServices(container);
        // The real adapter's constructor reflects on the engine; this test is about the container.
        container.RegisterInstance<IXmlMergeEngineAdapter>(new RecordingXmlMergeEngine(), IfAlreadyRegistered.Replace);

        var service = container.Resolve<XmlMergeService>();

        Assert.IsNotNull(service);
        Assert.AreSame(service, container.Resolve<XmlMergeService>(), "the once-only latches only work as a singleton");
    }

    [TestMethod]
    public void Module_OnPhaseMainMenu_Client_WarmsUpLordsXslt()
    {
        var folder = Path.Combine(Path.GetTempPath(), "taom-xmlmerge-wiring-" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllText(Path.Combine(folder, "lords.xslt"), XmlMergeFixtures.Drop);
            var container = new Container();
            var paths = Substitute.For<IPathService>();
            paths.ModuleDataPath.Returns(folder + "/");
            var dedicated = Substitute.For<IDedicatedServerProvider>();
            dedicated.IsDedicatedServer.Returns(false);
            container.RegisterInstance(Substitute.For<IModLogger>());
            container.RegisterInstance(paths);
            container.RegisterInstance(dedicated);
            var module = new XmlMergeModule();
            module.RegisterServices(container);

            module.OnPhase(ApplyPhase.MainMenu, container);
            var cache = container.Resolve<XsltTransformCache>();
            Assert.IsTrue(cache.WaitForWarmupForTests(Path.Combine(folder, "lords.xslt"), 5000));
            Assert.AreEqual(1L, cache.Compiles);
            Assert.IsFalse(cache.StartWarmup(Path.Combine(folder, "lords.xslt")), "a compiled stylesheet needs no second warm-up");
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void Module_OnPhase_AnotherPhase_StartsNoWarmup()
    {
        var container = new Container();
        var paths = Substitute.For<IPathService>();
        container.RegisterInstance(Substitute.For<IModLogger>());
        container.RegisterInstance(paths);
        container.RegisterInstance(Substitute.For<IDedicatedServerProvider>());
        var module = new XmlMergeModule();
        module.RegisterServices(container);

        foreach (var phase in new[] { ApplyPhase.ProcessLoad, ApplyPhase.GameInit, ApplyPhase.FirstMission })
            module.OnPhase(phase, container);

        _ = paths.DidNotReceive().ModuleDataPath;
    }

    [TestMethod]
    public void Module_OnPhaseMainMenu_DedicatedServer_SkipsWarmup()
    {
        var container = new Container();
        var paths = Substitute.For<IPathService>();
        var dedicated = Substitute.For<IDedicatedServerProvider>();
        dedicated.IsDedicatedServer.Returns(true);
        container.RegisterInstance(Substitute.For<IModLogger>());
        container.RegisterInstance(paths);
        container.RegisterInstance(dedicated);
        var module = new XmlMergeModule();
        module.RegisterServices(container);

        module.OnPhase(ApplyPhase.MainMenu, container);

        _ = paths.DidNotReceive().ModuleDataPath;
        Assert.AreEqual(0L, container.Resolve<XsltTransformCache>().Compiles);
    }
}
