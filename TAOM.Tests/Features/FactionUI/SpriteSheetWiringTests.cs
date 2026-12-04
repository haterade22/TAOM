using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using DryIoc;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Client.Features.FactionUI.Hooks;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.FactionUI;
using TAOM.Features.FactionUI.Hooks;
using TAOM.Features.FactionUI.Resources;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;
using Arg = NSubstitute.Arg;

namespace TAOM.Tests.Features.FactionUI;

/// <summary>
/// Issue #1712. A picture whose sheet nobody holds draws nothing and logs nothing, so these tests pin who holds the two
/// categories that are no longer always loaded, and that nobody else draws from them.
/// </summary>
[TestClass]
public class SpriteSheetWiringTests
{
    private static readonly string[] OnDemand = { SpriteSheetHolds.LoadingPictures, SpriteSheetHolds.BannerIcons };

    private static XDocument Manifest() => XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "GUI", "TAOMSpriteData.xml"));

    private static HashSet<string> OnDemandSprites() => new(
        Manifest().Descendants("SpritePart").Where(p => OnDemand.Contains((string)p.Element("CategoryName")!)).Select(p => (string)p.Element("Name")!),
        StringComparer.Ordinal);

    [TestCleanup]
    public void Cleanup() => SpriteSheetPatchContext.Initialize(null);

    [TestMethod]
    public void TheTwoCategories_AreNotAlwaysLoaded_AndEveryOtherOneIs()
    {
        var manifest = Manifest().Descendants("SpriteCategory").ToList();
        var config = XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "GUI", "SpriteParts", "Config.xml"));
        var baked = config.Descendants("SpriteCategory").Where(c => c.Element("AlwaysLoad") != null).Select(c => (string)c.Attribute("Name")!).ToList();

        CollectionAssert.AreEquivalent(OnDemand, manifest.Where(c => c.Element("AlwaysLoad") == null).Select(c => (string)c.Element("Name")!).ToList());
        CollectionAssert.AreEquivalent(
            manifest.Select(c => (string)c.Element("Name")!).Except(OnDemand).ToList(), baked,
            "Config.xml is what the sprite generator writes the manifest's AlwaysLoad from: a bake would change the flags");
    }

    /// <summary>Banner icons are drawn by bound names: the editors' icon lists and the HUD's career sigil, which hold the sheets. A
    /// sprite name written anywhere else has no holder. CareerEffectDisplayMap's names reach no prefab (next test).</summary>
    [TestMethod]
    public void NoPrefabBrushOrCode_NamesAnOnDemandSprite()
    {
        var sprites = OnDemandSprites();
        Assert.IsTrue(sprites.Count > 200, "too few on-demand sprites: the manifest scan is broken");
        var gui = RepoPaths.RepoPath("Main", "_Module", "GUI");
        var markup = Directory.EnumerateFiles(gui, "*.xml", SearchOption.AllDirectories)
            .Where(f => Path.GetFileName(f) != "TAOMSpriteData.xml")
            .SelectMany(f => XDocument.Load(f).Descendants().Attributes()
                .Where(a => a.Name.LocalName.Contains("Sprite") && sprites.Contains(a.Value)).Select(a => Path.GetFileName(f) + " " + a));
        var code = RepoPaths.CSharpFiles(RepoPaths.CodeRoots)
            .Where(f => Path.GetFileName(f) != "CareerEffectDisplayMap.cs")
            .SelectMany(f => Regex.Matches(RepoPaths.StripComments(RepoPaths.Text(f)), "\"([^\"\\r\\n]+)\"").Cast<Match>()
                .Where(m => sprites.Contains(m.Groups[1].Value)).Select(m => Path.GetFileName(f) + " " + m.Value));

        var found = markup.Concat(code).ToList();

        Assert.AreEqual(0, found.Count, "these draw from a sheet that nobody holds, so they are blank: " + string.Join("; ", found));
    }

    [TestMethod]
    public void TheCareerScreen_BindsNoBannerIcon()
    {
        foreach (var file in Directory.EnumerateFiles(RepoPaths.RepoPath("Main", "_Module", "GUI", "PreFabs", "CareerSystem"), "*.xml"))
        {
            var text = RepoPaths.Text(file);
            Assert.IsFalse(text.Contains("@IconSprite") || text.Contains("@KeystoneIconSprite"),
                Path.GetFileName(file) + " shows a banner icon: hold its sheet with SpriteSheetHolds while the screen is open, or it is blank");
        }
    }

    [TestMethod]
    public void TheBattleHud_HoldsItsSigilWhenItIsBuiltAndWhenItChanges_AndLetsGoAtTheEnd()
    {
        var source = Regex.Replace(RepoPaths.ReadSource("Client/Features/CareerSystem/UI/MissionAgentStatusCareerMixin.cs", stripComments: true), @"\s+", " ");

        StringAssert.Contains(source, "_sigilSheet = new CareerSigilSheetHold(IoC.Resolve<SpriteSheetHolds>(), this); _sigilSheet.Show(GlyphOf(");
        StringAssert.Contains(source, "_sigilSheet.Show(glyph); CareerGlyphSprite = glyph;", "the sheet is held before the widget hears of its picture");
        StringAssert.Contains(source, "public override void OnFinalize() { _sigilSheet.Release();");
    }

    [TestMethod]
    public void ClientSubModule_OnGameEnd_DropsBannerIconHolds()
    {
        var source = Regex.Replace(RepoPaths.ReadSource("Client/ClientSubModule.cs", stripComments: true), @"\s+", " ");

        StringAssert.Contains(source, "Features.FirstUseHints.TutorialSystemAdapter.OnGameEnd(); SpriteSheetPatchContext.Holds?.OnGameEnd();");
    }

    [TestMethod]
    public void TheModule_IsListedOnce_AndAppliesEachCategoryBeforeItsFirstScreen()
    {
        var module = FeatureModules.All.OfType<SpriteSheetsModule>().Single();

        CollectionAssert.AreEqual(
            new[] { "Patch189_LoadingPictures", "Patch189_BannerIcons" }, module.PatchCategories.Select(c => c.Category).ToArray());
        CollectionAssert.AreEqual(
            new[] { ApplyPhase.ProcessLoad, ApplyPhase.GameInit }, module.PatchCategories.Select(c => c.Phase).ToArray(),
            "the loading window is built on the first tick, the first banner editor in character creation");
    }

    [TestMethod]
    public void TheModule_HandsThePatchesTheHolds_OverTheClientsAdapter()
    {
        var adapter = Substitute.For<ISpriteSheetAdapter>();
        adapter.KeepOnly(SpriteSheetHolds.BannerIcons, Arg.Any<IReadOnlyCollection<int>>()).Returns(Array.Empty<int>());
        using var container = new Container();
        container.RegisterInstance(Substitute.For<IModLogger>());
        container.RegisterInstance(Substitute.For<IOutcomeLog>());
        var module = new SpriteSheetsModule();
        module.RegisterServices(container);
        container.RegisterInstance(adapter, IfAlreadyRegistered.Replace);

        module.InitializeStatics(container);
        SpriteSheetPatchContext.Holds!.Release(this, SpriteSheetHolds.BannerIcons);

        adapter.Received(1).KeepOnly(SpriteSheetHolds.BannerIcons, Arg.Any<IReadOnlyCollection<int>>());
        Assert.AreSame(container.Resolve<SpriteSheetHolds>(), SpriteSheetPatchContext.Holds);
    }

    [TestMethod]
    public void ADedicatedServer_GetsTheAdapterThatDoesNothing()
    {
        using var container = new Container();
        container.RegisterInstance(Substitute.For<IModLogger>());
        new SpriteSheetsModule().RegisterServices(container);

        Assert.IsInstanceOfType(container.Resolve<ISpriteSheetAdapter>(), typeof(NullSpriteSheetAdapter));
        Assert.AreEqual(typeof(TAOM.Client.ClientSubModule).Assembly, typeof(Patch189_LoadingPictureLoad).Assembly, "a server never loads TAOM.Client");
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void OpeningAndClosing_HoldAndReleaseTheSameScreen()
    {
        var adapter = Substitute.For<ISpriteSheetAdapter>();
        adapter.SheetCount(SpriteSheetHolds.BannerIcons).Returns(2);
        var kept = new List<int>();
        adapter.KeepOnly(SpriteSheetHolds.BannerIcons, Arg.Any<IReadOnlyCollection<int>>())
            .Returns(c =>
            {
                var sheets = c.Arg<IReadOnlyCollection<int>>().ToArray();
                kept.Add(sheets.Length);
                return sheets;
            });
        SpriteSheetPatchContext.Initialize(new SpriteSheetHolds(adapter, Substitute.For<IModLogger>(), Substitute.For<IOutcomeLog>()));
        object first = new(), second = new();

        Patch189_BannerIconScreenOpened.Postfix(first);
        Patch189_BannerIconScreenOpened.Postfix(second);
        Patch189_BannerIconScreenClosed.Postfix(first);
        Patch189_BannerIconScreenClosed.Postfix(second);

        CollectionAssert.AreEqual(new[] { 2, 2, 2, 0 }, kept);
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void EveryTarget_Resolves()
    {
        if (!GameAssemblies.EnsureLoaded())
            Assert.Inconclusive("Game assemblies not loaded: " + string.Join("; ", GameAssemblies.Diagnostics));

        var opened = Patch189_BannerIconScreenOpened.TargetMethods().ToList();
        var closed = Patch189_BannerIconScreenClosed.TargetMethods().ToList();
        CollectionAssert.AllItemsAreNotNull(opened);
        CollectionAssert.AllItemsAreNotNull(closed);
        CollectionAssert.AreEqual(opened.Select(m => m.DeclaringType).ToList(), closed.Select(m => m.DeclaringType).ToList(),
            "a screen that holds the sheets and never lets go keeps them for the session");

        var manager = AccessTools.TypeByName("TaleWorlds.MountAndBlade.GauntletUI.GauntletDefaultLoadingWindowManager");
        CollectionAssert.AreEqual(new[] { "index", "imageName" },
            AccessTools.DeclaredMethod(manager, "LoadImage").GetParameters().Select(p => p.Name).ToArray(), "Harmony binds the prefix by name");
        Assert.IsNotNull(AccessTools.DeclaredPropertySetter(AccessTools.TypeByName("TaleWorlds.MountAndBlade.GauntletUI.LoadingWindowViewModel"), "LoadingImageName"),
            "the target of Patch189_LoadingPictureShown");
    }

    /// <summary>The users of the base game's banner icons in SandBox.GauntletUI and TaleWorlds.MountAndBlade.GauntletUI, the two
    /// assemblies that hold the banner screens. A new one needs a hold (or a reason not to have one: the culture stage only preloads,
    /// the options stage only unloads, and the multiplayer lobby does not run with TAOM).</summary>
    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void TheSandBoxAndNativeGauntletUsersOfBannerIcons_AreTheKnownOnes()
    {
        if (!GameAssemblies.EnsureLoaded())
            Assert.Inconclusive("Game assemblies not loaded: " + string.Join("; ", GameAssemblies.Diagnostics));

        var assemblies = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => a.GetName().Name is "SandBox.GauntletUI" or "TaleWorlds.MountAndBlade.GauntletUI")
            .ToList();
        Assert.AreEqual(2, assemblies.Count, "expected SandBox.GauntletUI and TaleWorlds.MountAndBlade.GauntletUI to be loaded");
        var users = assemblies
            .SelectMany(AccessTools.GetTypesFromAssembly)
            .Where(t => AccessTools.GetDeclaredConstructors(t).Cast<MethodBase>().Concat(AccessTools.GetDeclaredMethods(t))
                .Where(m => m.GetMethodBody() != null && !m.ContainsGenericParameters)
                .Any(m => PatchProcessor.GetOriginalInstructions(m).Any(i => i.operand is "ui_bannericons")))
            .Select(t => t.Name)
            .ToList();

        CollectionAssert.AreEquivalent(new[] { "BannerEditorView", "CharacterCreationCultureStageView", "CharacterCreationOptionsStageView", "GauntletBannerBuilderScreen" }, users, string.Join(", ", users));
    }
}
