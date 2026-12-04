using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.FactionUI;
using TAOM.Features.FactionUI.Menus;
using TAOM.Features.FactionUI.Resources;
using static TAOM.Tests.Infrastructure.RepoPaths;

namespace TAOM.Tests.Features.FactionUI;

/// <summary>
/// Issue #1093 guard: reads the real brush and prefab XML files and fails whenever any runtime picture
/// a movie can show (directly, through a sub-prefab, through a brush, or through a custom widget) is not
/// registered by that movie's group, or whenever a brush file naming a runtime sprite or font used by
/// that movie is not reloaded on acquire.
/// </summary>
[TestClass]
public class FrontEndMovieSpriteCoverageTests
{
    private const string Root = @"C:\Game\Modules\TAOM";

    private sealed class StubSettings : FactionUISettingsProvider
    {
        protected override FactionUISettings ReadSettings() => FactionUISettings.Default;
    }

    private static readonly (string Movie, string ViewModel)[] TrackedMovies =
    {
        ("InitialScreen", "InitialMenuVM"),
        ("LoadingWindow", "LoadingWindowViewModel"),
        ("FaceGen", "FaceGenVM"),
        ("CharacterCreationNarrativeStage", "CharacterCreationNarrativeStageVM"),
        ("CharacterCreationReviewStage", "CharacterCreationReviewStageVM"),
        ("BannerEditor", "BannerEditorVM"),
        ("CharacterCreationClanNamingStage", "CharacterCreationClanNamingStageVM"),
        ("CharacterCreationOptionsStage", "CharacterCreationOptionsStageVM"),
        (FrontEndMovieService.FactionScreenMovie, "FactionScreenVM"),
        ("CharacterDeveloper", "CharacterDeveloperVM"),
        ("CareerScreen", "CareerScreenVM"),
        ("EscapeMenu", "EscapeMenuVM"),
        ("CampaignOptions", "CampaignOptionsVM"),
        ("MapBar", "MapBarVM"),
        ("TaomFieldCampOverlay", "FieldCampOverlayVM"),
        ("ArmyOverlay", "ArmyMenuOverlayVM"),
        ("EncyclopediaBar", "EncyclopediaNavigatorVM"),
        ("EncyclopediaHome", "EncyclopediaHomeVM"),
        ("EncyclopediaItemList", "EncyclopediaListVM"),
        ("EncyclopediaSettlementPage", "EncyclopediaSettlementPageVM"),
        ("EncyclopediaHeroPage", "EncyclopediaHeroPageVM"),
        ("EncyclopediaUnitPage", "EncyclopediaUnitPageVM"),
        ("EncyclopediaFactionPage", "EncyclopediaFactionPageVM"),
        ("EncyclopediaClanPage", "EncyclopediaClanPageVM"),
        ("RealmsEncyclopediaTitlePage", "TitleEncyclopediaPageVM"),
        ("LongDefeatHud", "LongDefeatHudVM"),
        ("LongDefeatPanel", "LongDefeatHudVM"),
        ("BoardHud", "BoardHudVM"),
        (FrontEndMovieService.CustomBattleMovie, "TcbVM"),
        ("TaomEventWindow", "EventWindowVM"),
        ("RealmsTitleTreePopup", "TitleTreePopupVM"),
        ("RealmsClaimantsPopup", "ClaimantsPopupVM"),
    };

    private static readonly string[] EncyclopediaWindowCategories =
    {
        "ec_window_clans",
        "ec_window_concepts",
        "ec_window_heroes",
        "ec_window_kingdoms",
        "ec_window_settlements",
        "ec_window_troops",
    };

    [TestMethod]
    public void EveryMovie_AcquiresEveryRuntimeSpriteAndBrushFileItsPrefabTreeCanShow()
    {
        var runtimeSprites = LoadRuntimeSpriteNames();
        var brushes = LoadBrushIndex(runtimeSprites);
        var prefabs = LoadPrefabIndex();
        Assert.IsTrue(runtimeSprites.Count > 200, "runtime sprites scan returned too few entries");
        Assert.IsTrue(brushes.Count > 100, "brush scan returned too few entries");
        Assert.IsTrue(prefabs.Count > 30, "prefab scan returned too few entries");

        var missing = new List<string>();
        foreach (var (movie, viewModel) in TrackedMovies)
        {
            var adapter = BuildRealRuntimeAdapter(out var paths);
            var state = Substitute.For<IFrontEndStateAdapter>();
            state.IsInCharacterCreation().Returns(true);
            var logger = Substitute.For<IModLogger>();
            var sprites = new FrontEndSpriteService(adapter, paths, logger);
            var movies = new FrontEndMovieService(sprites, new StubSettings(), state, adapter, logger);

            var swap = movies.BeginLoad(movie, viewModel);
            Assert.IsNotNull(swap, $"FrontEndMovieService did not match ({movie}, {viewModel})");

            if (!prefabs.TryGetValue(swap!.TargetName, out _))
            {
                missing.Add($"{movie} ({swap.TargetName}): target prefab XML not found in GUI/PreFabs");
                continue;
            }

            var neededSprites = new SortedSet<string>(StringComparer.Ordinal);
            var neededBrushFiles = new SortedSet<string>(StringComparer.Ordinal);
            CollectPrefabRequirements(swap.TargetName, prefabs, brushes, runtimeSprites, neededSprites, neededBrushFiles, new HashSet<string>(StringComparer.Ordinal));

            if (swap.TargetName == FrontEndMovieService.CustomBattleMovie)
                neededSprites.Add("ec_stone_landscape");
            if (swap.TargetName == "TAOMEncyclopediaItemList")
            {
                foreach (var w in EncyclopediaWindowCategories)
                    neededSprites.Add(w);
            }

            foreach (var sprite in neededSprites)
            {
                if (!adapter.IsSpriteRegistered(sprite))
                    missing.Add($"{movie} ({swap.TargetName}) missing sprite: {sprite}");
            }

            foreach (var brushFile in neededBrushFiles)
            {
                if (!adapter.BrushFileLoads.Contains(brushFile))
                    missing.Add($"{movie} ({swap.TargetName}) missing brush reload: {brushFile}");
            }
        }

        Assert.AreEqual(0, missing.Count, "Movie sprite or brush coverage gaps:\n" + string.Join("\n", missing));
    }

    [TestMethod]
    public void EveryPrefabReferencingARuntimeSprite_IsReachableFromATrackedMovie()
    {
        var runtimeSprites = LoadRuntimeSpriteNames();
        var brushes = LoadBrushIndex(runtimeSprites);
        var prefabs = LoadPrefabIndex();

        var reachable = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (movie, viewModel) in TrackedMovies)
        {
            var adapter = BuildRealRuntimeAdapter(out var paths);
            var state = Substitute.For<IFrontEndStateAdapter>();
            state.IsInCharacterCreation().Returns(true);
            var sprites = new FrontEndSpriteService(adapter, paths, Substitute.For<IModLogger>());
            var movies = new FrontEndMovieService(sprites, new StubSettings(), state, adapter, Substitute.For<IModLogger>());
            var swap = movies.BeginLoad(movie, viewModel);
            if (swap != null && prefabs.ContainsKey(swap.TargetName))
                WalkPrefabTree(swap.TargetName, prefabs, reachable);
        }

        var orphans = new List<string>();
        foreach (var kv in prefabs)
        {
            if (reachable.Contains(kv.Key))
                continue;
            var usedSprites = new SortedSet<string>(StringComparer.Ordinal);
            var usedBrushFiles = new SortedSet<string>(StringComparer.Ordinal);
            CollectPrefabRequirements(kv.Key, prefabs, brushes, runtimeSprites, usedSprites, usedBrushFiles, new HashSet<string>(StringComparer.Ordinal));
            if (usedSprites.Count > 0)
                orphans.Add($"{kv.Key}: {string.Join(", ", usedSprites)}");
        }

        Assert.AreEqual(0, orphans.Count,
            "Prefabs naming runtime sprites that no tracked movie in FrontEndMovieService reaches:\n" + string.Join("\n", orphans));
    }

    private static FakeFrontEndResourceAdapter BuildRealRuntimeAdapter(out FactionUIPaths paths)
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleRootPath.Returns(Root);
        pathService.ModuleDataPath.Returns(Path.Combine(Root, "ModuleData"));
        paths = new FactionUIPaths(pathService);

        var adapter = new FakeFrontEndResourceAdapter();
        var spriteDir = RepoPath("Main", "_Module", "GUI", "FactionUI", "RuntimeSprites");
        foreach (var file in Directory.GetFiles(spriteDir))
        {
            var ext = Path.GetExtension(file);
            if (ext != ".png" && ext != ".nine")
                continue;
            adapter.AddFile(Path.Combine(paths.RuntimeSprites, Path.GetFileName(file)), ext == ".nine" ? File.ReadAllText(file) : "");
        }
        adapter.AddFile(Path.Combine(paths.RuntimeFonts, "FS_Garamond", "FS_Garamond.png"));
        return adapter;
    }

    private static HashSet<string> LoadRuntimeSpriteNames()
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var dir = RepoPath("Main", "_Module", "GUI", "FactionUI", "RuntimeSprites");
        foreach (var file in Directory.GetFiles(dir))
        {
            var ext = Path.GetExtension(file);
            var baseName = Path.GetFileNameWithoutExtension(file);
            if (ext == ".png")
                names.Add(baseName);
            else if (ext == ".nine")
                names.Add(baseName + "_9");
        }
        return names;
    }

    private static Dictionary<string, (string FileName, List<string> Sprites, bool UsesRuntimeFont)> LoadBrushIndex(HashSet<string> runtimeSprites)
    {
        var index = new Dictionary<string, (string, List<string>, bool)>(StringComparer.Ordinal);
        var dir = RepoPath("Main", "_Module", "GUI", "Brushes");
        foreach (var file in Directory.GetFiles(dir, "*.xml", SearchOption.AllDirectories))
        {
            var fileName = Path.GetFileNameWithoutExtension(file);
            var doc = XDocument.Load(file);
            foreach (var brush in doc.Descendants("Brush"))
            {
                var name = (string?)brush.Attribute("Name");
                if (string.IsNullOrEmpty(name))
                    continue;
                var sprites = brush.Descendants()
                    .Select(e => (string?)e.Attribute("Sprite"))
                    .Where(s => !string.IsNullOrEmpty(s) && runtimeSprites.Contains(s!))
                    .Distinct(StringComparer.Ordinal)
                    .Cast<string>()
                    .ToList();
                var usesFont = brush.Attributes("Font").Concat(brush.Descendants().Attributes("Font"))
                    .Any(a => a.Value.StartsWith("FS_", StringComparison.Ordinal));
                index[name!] = (fileName, sprites, usesFont);
            }
        }
        return index;
    }

    private static Dictionary<string, XDocument> LoadPrefabIndex()
    {
        var index = new Dictionary<string, XDocument>(StringComparer.Ordinal);
        var dir = RepoPath("Main", "_Module", "GUI", "PreFabs");
        foreach (var file in Directory.GetFiles(dir, "*.xml", SearchOption.AllDirectories))
            index[Path.GetFileNameWithoutExtension(file)] = XDocument.Load(file);
        return index;
    }

    private static void WalkPrefabTree(string prefabName, Dictionary<string, XDocument> prefabs, HashSet<string> visited)
    {
        if (!visited.Add(prefabName) || !prefabs.TryGetValue(prefabName, out var doc))
            return;
        foreach (var el in doc.Descendants())
        {
            if (prefabs.ContainsKey(el.Name.LocalName))
                WalkPrefabTree(el.Name.LocalName, prefabs, visited);
        }
    }

    private static void CollectPrefabRequirements(
        string prefabName,
        Dictionary<string, XDocument> prefabs,
        Dictionary<string, (string FileName, List<string> Sprites, bool UsesRuntimeFont)> brushes,
        HashSet<string> runtimeSprites,
        SortedSet<string> neededSprites,
        SortedSet<string> neededBrushFiles,
        HashSet<string> visited)
    {
        if (!visited.Add(prefabName) || !prefabs.TryGetValue(prefabName, out var doc))
            return;
        CollectSinglePrefabRequirements(doc, brushes, runtimeSprites, neededSprites, neededBrushFiles);
        foreach (var el in doc.Descendants())
        {
            if (prefabs.ContainsKey(el.Name.LocalName))
                CollectPrefabRequirements(el.Name.LocalName, prefabs, brushes, runtimeSprites, neededSprites, neededBrushFiles, visited);
        }
    }

    private static void CollectSinglePrefabRequirements(
        XDocument doc,
        Dictionary<string, (string FileName, List<string> Sprites, bool UsesRuntimeFont)> brushes,
        HashSet<string> runtimeSprites,
        SortedSet<string> neededSprites,
        SortedSet<string> neededBrushFiles)
    {
        foreach (var el in doc.Descendants())
        {
            foreach (var attr in el.Attributes())
            {
                var attrName = attr.Name.LocalName;
                if ((attrName == "Sprite" || attrName == "FrameMask" || attrName == "FrameRim") && runtimeSprites.Contains(attr.Value))
                    neededSprites.Add(attr.Value);
                if (attrName.IndexOf("Brush", StringComparison.Ordinal) >= 0 && brushes.TryGetValue(attr.Value, out var brush))
                {
                    foreach (var sprite in brush.Sprites)
                        neededSprites.Add(sprite);
                    if (brush.Sprites.Count > 0 || brush.UsesRuntimeFont)
                        neededBrushFiles.Add(brush.FileName);
                }
            }

            switch (el.Name.LocalName)
            {
                case "EncyclopediaStonePanelWidget":
                    neededSprites.Add("ec_stone");
                    neededSprites.Add("ec_stone_landscape");
                    var panelSprite = (string?)el.Attribute("Sprite");
                    neededSprites.Add(panelSprite == "ec_portrait_panel" ? "ec_portrait_mask"
                        : panelSprite == "ec_header" ? "ec_header_mask" : "ec_panel_mask_9");
                    break;
                case "EncyclopediaPictureWidget":
                    if (string.Equals((string?)el.Attribute("PortraitFrame"), "true", StringComparison.OrdinalIgnoreCase))
                    {
                        neededSprites.Add("ec_portrait_mask");
                        neededSprites.Add("ec_portrait_panel");
                    }
                    break;
                case "EncyclopediaCollapseIndicatorWidget":
                    neededSprites.Add("ec_list_collapse");
                    neededSprites.Add("ec_list_expand");
                    break;
                case "EncyclopediaCategoryButtonWidget":
                    foreach (var w in EncyclopediaWindowCategories)
                        neededSprites.Add(w);
                    break;
                case "CampaignStatsPanelWidget":
                    neededSprites.Add("cb_stats_toggle_open");
                    neededSprites.Add("cb_stats_toggle_closed");
                    break;
                case "CharacterFocusWidget":
                    if (string.Equals((string?)el.Attribute("UseSlotSprites"), "true", StringComparison.OrdinalIgnoreCase))
                    {
                        neededSprites.Add("cs_focus_full");
                        neededSprites.Add("cs_focus_empty");
                    }
                    break;
            }
        }
    }
}
