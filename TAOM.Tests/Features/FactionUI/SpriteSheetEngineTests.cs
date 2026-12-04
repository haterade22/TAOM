using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;
using TAOM.Adapters;
using TAOM.Client.Adapters;
using TAOM.Client.Features.FactionUI.Hooks;
using TAOM.Core.Logging;
using TAOM.Features.FactionUI.Hooks;
using TAOM.Features.FactionUI.Resources;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;
using NSubstitute;

namespace TAOM.Tests.Features.FactionUI;

/// <summary>
/// Issue #1712 against the engine's own <see cref="SpriteData"/> and <see cref="SpriteCategory"/>, read from TAOM's shipped
/// manifest: a category that nobody loaded whole can be loaded sheet by sheet, and a picture has its texture then.
/// </summary>
[TestClass]
[TestCategory("RequiresGame")]
public class SpriteSheetEngineTests
{
    private sealed class FakeTexture : ITexture
    {
        public FakeTexture(string name) => Name = name;

        public string Name { get; set; }

        public bool Released { get; private set; }

        bool ITexture.IsValid => !Released;

        int ITexture.Width => 4096;

        int ITexture.Height => 4096;

        bool ITexture.IsLoaded() => !Released;

        void ITexture.Release() => Released = true;
    }

    private sealed class FakeContext : ITwoDimensionResourceContext
    {
        public HashSet<string> Failing { get; } = new(StringComparer.Ordinal);

        public List<FakeTexture> Loaded { get; } = new();

        public int Alive => Loaded.Count(t => !t.Released);

        Texture ITwoDimensionResourceContext.LoadTexture(ResourceDepot resourceDepot, string name)
        {
            if (Failing.Contains(name))
                return null!;
            var texture = new FakeTexture(name);
            Loaded.Add(texture);
            return new Texture(texture);
        }
    }

    private sealed class ManifestAdapter : ISpriteSheetAdapter
    {
        private readonly SpriteData _data;
        private readonly ITwoDimensionResourceContext _context;
        private readonly ResourceDepot _depot;

        public ManifestAdapter(SpriteData data, ITwoDimensionResourceContext context, ResourceDepot depot)
        {
            _data = data;
            _context = context;
            _depot = depot;
        }

        public int KeepOnlyCalls { get; private set; }

        public int SheetCount(string category) =>
            _data.SpriteCategories.TryGetValue(category, out var found) ? found.SpriteSheetCount : 0;

        public int SheetOf(string category, string spriteName) =>
            SpriteSheetAdapter.SheetOf(_data, category, spriteName);

        public IReadOnlyList<int> KeepOnly(string category, IReadOnlyCollection<int> sheets)
        {
            KeepOnlyCalls++;
            return _data.SpriteCategories.TryGetValue(category, out var found)
                ? SpriteSheetAdapter.KeepOnly(found, sheets, _context, _depot)
                : Array.Empty<int>();
        }
    }

    private readonly FakeContext _context = new();
    private readonly ResourceDepot _depot = new();
    private SpriteData _data = null!;

    [ClassInitialize]
    public static void Init(Microsoft.VisualStudio.TestTools.UnitTesting.TestContext _) => GameAssemblies.EnsureLoaded();

    [TestInitialize]
    public void Setup()
    {
        _depot.AddLocation(RepoPaths.RepoPath("Main", "_Module"), "/GUI/");
        _depot.CollectResources();
        _data = new SpriteData("SpriteData");
        _data.Load(_depot);
    }

    [TestCleanup]
    public void Cleanup() => SpriteSheetPatchContext.Initialize(null);

    private SpriteCategory Category(string name) => _data.SpriteCategories[name];

    private int[] Keep(string category, params int[] sheets) => SpriteSheetAdapter.KeepOnly(Category(category), sheets, _context, _depot);

    private Texture TextureOf(string sprite) => ((SpriteGeneric)_data.GetSprite(sprite)).Texture;

    [TestMethod]
    [DataRow(SpriteSheetHolds.LoadingPictures)]
    [DataRow(SpriteSheetHolds.BannerIcons)]
    public void KeepOnly_OfACategoryNobodyLoaded_GivesEveryPictureOfTheSheetItsTexture(string category)
    {
        Assert.IsFalse(Category(category).IsLoaded);

        for (var sheet = 1; sheet <= Category(category).SpriteSheetCount; sheet++)
        {
            Keep(category, sheet);

            Assert.AreEqual(1, _context.Alive, "one sheet in memory at a time");
            foreach (var part in Category(category).SpriteParts)
                Assert.AreEqual(part.SheetID == sheet, TextureOf(part.Name) != null, $"{part.Name} with sheet {sheet} loaded");
        }
    }

    [TestMethod]
    public void KeepOnly_ASheetThatIsLoaded_DoesNotLoadItAgain()
    {
        Keep(SpriteSheetHolds.BannerIcons, 1);
        Keep(SpriteSheetHolds.BannerIcons, 1, 2);
        Keep(SpriteSheetHolds.BannerIcons, 1);

        CollectionAssert.AreEqual(
            new[] { @"SpriteSheets\ui_taom_bannericons\ui_taom_bannericons_1", @"SpriteSheets\ui_taom_bannericons\ui_taom_bannericons_2" },
            _context.Loaded.Select(t => t.Name).ToArray());
        Assert.AreEqual(1, _context.Alive);
    }

    /// <summary>Every themed loading screen asks this of a category that nobody loaded, and the engine's own unload follows it.</summary>
    [TestMethod]
    public void KeepOnly_WithNoSheet_OfACategoryNobodyLoaded_ChangesNothing()
    {
        var category = Category(SpriteSheetHolds.LoadingPictures);

        Keep(SpriteSheetHolds.LoadingPictures);
        category.PartialUnloadAtIndex(1);

        Assert.IsFalse(category.IsLoaded);
        Assert.AreEqual(0, _context.Loaded.Count);
        Keep(SpriteSheetHolds.LoadingPictures, 1);
        Assert.AreEqual(1, _context.Alive, "the next picture still loads");
    }

    [TestMethod]
    public void KeepOnly_WithNoSheet_FreesAllAndLeavesTheCategoryReadyForAFullLoad()
    {
        var category = Category(SpriteSheetHolds.BannerIcons);
        Keep(SpriteSheetHolds.BannerIcons, 1, 2);

        Keep(SpriteSheetHolds.BannerIcons);
        Assert.AreEqual(0, _context.Alive);
        Assert.IsFalse(category.IsLoaded);

        category.Load(_context, _depot);
        Assert.AreEqual(2, _context.Alive);
        Assert.IsNotNull(TextureOf("10003"));
    }

    [TestMethod]
    public void AnEngineResourceRefresh_KeepsTheHeldSheetAndItsPictures()
    {
        Keep(SpriteSheetHolds.BannerIcons, 2);

        _data.Reload(_depot, _context);

        Assert.AreEqual(1, _context.Alive);
        Assert.IsNotNull(TextureOf("17000"), "a picture of the held sheet, through the new sprite table");
        Assert.IsNull(TextureOf("10003"), "a picture of the other sheet");
        Keep(SpriteSheetHolds.BannerIcons);
        Assert.AreEqual(0, _context.Alive, "the holder can still let go after the refresh");
    }

    [TestMethod]
    public void TheEnginesPick_NamesAPictureWhoseSheetIsFound_AndLoadsNothing()
    {
        SpriteSheetPatchContext.Initialize(new SpriteSheetHolds(new NullSpriteSheetAdapter(), Substitute.For<IModLogger>(), Substitute.For<IOutcomeLog>()));
        var category = Category(SpriteSheetHolds.LoadingPictures);

        for (var index = 1; index <= category.SpriteSheetCount; index++)
        {
            Assert.IsFalse(Patch189_LoadingPictureLoad.Prefix(category, index, out var name));

            Assert.AreEqual(category.SpriteParts[index - 1].Name, name);
            Assert.AreEqual(0, _context.Loaded.Count);
            Keep(SpriteSheetHolds.LoadingPictures, _data.SpriteParts[name].SheetID);
            Assert.IsNotNull(TextureOf(name), $"{name}, the engine's picture {index}, would be blank");
            Keep(SpriteSheetHolds.LoadingPictures);
            _context.Loaded.Clear();
        }
    }

    [TestMethod]
    public void TheEnginesPick_WithoutTheService_ForAnotherCategoryOrOutOfRange_RunsTheEngine()
    {
        var pictures = Category(SpriteSheetHolds.LoadingPictures);
        Assert.IsTrue(Patch189_LoadingPictureLoad.Prefix(pictures, 1, out _), "no service");

        SpriteSheetPatchContext.Initialize(new SpriteSheetHolds(new NullSpriteSheetAdapter(), Substitute.For<IModLogger>(), Substitute.For<IOutcomeLog>()));
        Assert.IsTrue(Patch189_LoadingPictureLoad.Prefix(null, 1, out _), "no category");
        Assert.IsTrue(Patch189_LoadingPictureLoad.Prefix(Category(SpriteSheetHolds.BannerIcons), 1, out _), "another category");
        Assert.IsTrue(Patch189_LoadingPictureLoad.Prefix(pictures, 0, out _), "below the first picture");
        Assert.IsTrue(Patch189_LoadingPictureLoad.Prefix(pictures, pictures.SpriteParts.Count + 1, out _), "past the last picture");
    }

    /// <summary>The holds look a picture up by its sprite name, and the engine's sprite parts are keyed by part name.</summary>
    [TestMethod]
    [DataRow(SpriteSheetHolds.LoadingPictures)]
    [DataRow(SpriteSheetHolds.BannerIcons)]
    public void EverySpriteName_IsItsPartName(string category)
    {
        foreach (var part in Category(category).SpriteParts)
            Assert.AreSame(part, ((SpriteGeneric)_data.GetSprite(part.Name)).SpritePart, part.Name);
    }

    [TestMethod]
    public void KeepOnly_WhenASheetTextureIsNull_ReturnsOnlyTheSheetsTheEngineHolds()
    {
        _context.Failing.Add(@"SpriteSheets\ui_taom_bannericons\ui_taom_bannericons_2");

        var loaded = Keep(SpriteSheetHolds.BannerIcons, 1, 2);

        CollectionAssert.AreEqual(new[] { 1 }, loaded);
        Assert.IsNotNull(TextureOf("10003"));
        Assert.IsNull(TextureOf("17000"));
        CollectionAssert.AreEqual(Array.Empty<int>(), Keep(SpriteSheetHolds.BannerIcons));
    }

    [TestMethod]
    public void SheetOf_OnTheShippedManifest_FindsEachPicturesSheetAndRejectsOtherCategoriesAndUnknownNames()
    {
        Assert.AreEqual(2, SpriteSheetAdapter.SheetOf(_data, SpriteSheetHolds.LoadingPictures, "ui_loading_10"));
        Assert.AreEqual(1, SpriteSheetAdapter.SheetOf(_data, SpriteSheetHolds.LoadingPictures, "ui_loading_2"));
        Assert.AreEqual(1, SpriteSheetAdapter.SheetOf(_data, SpriteSheetHolds.BannerIcons, "10003"));
        Assert.AreEqual(2, SpriteSheetAdapter.SheetOf(_data, SpriteSheetHolds.BannerIcons, "17000"));

        foreach (var part in Category(SpriteSheetHolds.LoadingPictures).SpriteParts)
        {
            Assert.AreEqual(part.SheetID, SpriteSheetAdapter.SheetOf(_data, SpriteSheetHolds.LoadingPictures, part.Name), part.Name);
            Assert.AreEqual(0, SpriteSheetAdapter.SheetOf(_data, SpriteSheetHolds.BannerIcons, part.Name), part.Name);
        }
        foreach (var part in Category(SpriteSheetHolds.BannerIcons).SpriteParts)
        {
            Assert.AreEqual(part.SheetID, SpriteSheetAdapter.SheetOf(_data, SpriteSheetHolds.BannerIcons, part.Name), part.Name);
            Assert.AreEqual(0, SpriteSheetAdapter.SheetOf(_data, SpriteSheetHolds.LoadingPictures, part.Name), part.Name);
        }

        Assert.AreEqual(0, SpriteSheetAdapter.SheetOf(_data, SpriteSheetHolds.LoadingPictures, "not_a_sprite"));
        Assert.AreEqual(0, SpriteSheetAdapter.SheetOf(_data, SpriteSheetHolds.LoadingPictures, "fs_loading_loading_erebor"));
        Assert.AreEqual(0, SpriteSheetAdapter.SheetOf(_data, SpriteSheetHolds.LoadingPictures, ""));
        Assert.AreEqual(0, SpriteSheetAdapter.SheetOf(null, SpriteSheetHolds.LoadingPictures, "ui_loading_10"));
    }

    [TestMethod]
    public void LoadingPictureShown_OnALoadingWindowViewModel_HoldsOnlyWhenEnabledAndSwapsForEachPicture()
    {
        var adapter = new ManifestAdapter(_data, _context, _depot);
        SpriteSheetPatchContext.Initialize(new SpriteSheetHolds(adapter, Substitute.For<IModLogger>(), Substitute.For<IOutcomeLog>()));
        var vmType = AccessTools.TypeByName("TaleWorlds.MountAndBlade.GauntletUI.LoadingWindowViewModel");
        Assert.IsNotNull(vmType);
        var vm = FormatterServices.GetUninitializedObject(vmType!);
        var setEnabled = AccessTools.PropertySetter(vmType, "Enabled");
        var setImage = AccessTools.PropertySetter(vmType, "LoadingImageName");
        var postfix = AccessTools.Method(typeof(Patch189_LoadingPictureShown), nameof(Patch189_LoadingPictureShown.Postfix));
        Assert.IsNotNull(setEnabled);
        Assert.IsNotNull(setImage);
        Assert.IsNotNull(postfix);

        void Show(bool enabled, string name)
        {
            setEnabled!.Invoke(vm, new object[] { enabled });
            setImage!.Invoke(vm, new object[] { name });
            postfix!.Invoke(null, new[] { vm });
        }

        Show(false, "ui_loading_10");
        Assert.AreEqual(0, adapter.KeepOnlyCalls, "hidden window must not load or release a sheet");
        Assert.AreEqual(0, _context.Alive);

        Show(true, "ui_loading_10");
        Assert.AreEqual(1, _context.Alive);
        Assert.IsNotNull(TextureOf("ui_loading_10"));
        Assert.IsNull(TextureOf("ui_loading_2"));

        Show(true, "unknown_loading_picture");
        Assert.AreEqual(0, _context.Alive, "unknown picture frees the held sheet");

        Show(true, "ui_loading_2");
        Assert.AreEqual(1, _context.Alive);
        Assert.IsNotNull(TextureOf("ui_loading_2"));

        Show(true, "fs_loading_loading_erebor");
        Assert.AreEqual(0, _context.Alive, "themed painting frees the baked loading sheet");
    }
}
