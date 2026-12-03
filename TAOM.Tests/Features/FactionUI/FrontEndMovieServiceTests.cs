using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.FactionUI;
using TAOM.Features.FactionUI.Menus;
using TAOM.Features.FactionUI.Resources;

namespace TAOM.Tests.Features.FactionUI;

/// <summary>
/// Issue #704. Which vanilla screens get Kysaro's movie, and the bookkeeping that ties a themed
/// screen's lifetime to the images it draws: a swap holds its image groups from just before the movie
/// loads for as long as the engine keeps that movie, however the engine releases it.
/// </summary>
[TestClass]
public class FrontEndMovieServiceTests
{
    private const string Root = @"C:\Game\Modules\TAOM";
    private const FrontEndImageGroups CharacterCreation = FrontEndImageGroups.CharacterCreation;
    private const FrontEndImageGroups CampaignBar = FrontEndImageGroups.CampaignBar;

    private sealed class StubSettings : FactionUISettingsProvider
    {
        public FactionUISettings Value { get; set; } = FactionUISettings.Default;

        public int Reads { get; private set; }

        protected override FactionUISettings ReadSettings()
        {
            Reads++;
            return Value;
        }
    }

    private FakeFrontEndResourceAdapter _adapter = null!;
    private StubSettings _settings = null!;
    private IFrontEndStateAdapter _state = null!;
    private IModLogger _logger = null!;
    private FactionUIPaths _paths = null!;
    private FrontEndSpriteService _sprites = null!;
    private FrontEndMovieService _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleRootPath.Returns(Root);
        pathService.ModuleDataPath.Returns(Path.Combine(Root, "ModuleData"));
        var paths = _paths = new FactionUIPaths(pathService);
        _adapter = new FakeFrontEndResourceAdapter();
        _adapter.AddFile(Path.Combine(paths.RuntimeSprites, "mm_logo.png"));
        _adapter.AddFile(Path.Combine(paths.RuntimeSprites, "cc_panel_bg.png"));
        _adapter.AddFile(Path.Combine(paths.RuntimeSprites, "cb_backplate.png"));
        _adapter.AddFile(Path.Combine(paths.RuntimeSprites, "cb_army_plate.png"));
        _adapter.AddFile(Path.Combine(paths.RuntimeSprites, "co_campaign_options_panel.png"));
        _adapter.AddFile(Path.Combine(paths.RuntimeSprites, "cs_skill_icon_rim.png"));
        _adapter.AddFile(Path.Combine(paths.RuntimeSprites, "ec_panel.png"));
        _adapter.AddFile(Path.Combine(paths.RuntimeSprites, "ec_hero_clan_drape.png"));
        _adapter.AddFile(Path.Combine(paths.RuntimeSprites, "fs_confirm.png"));
        _adapter.AddFile(Path.Combine(paths.RuntimeSprites, "fs_fog_far.png"));
        _adapter.AddFile(Path.Combine(paths.RuntimeSprites, "ld_bar_stone.png"));
        _adapter.AddFile(Path.Combine(paths.RuntimeSprites, "gui_skills_icon_bow.png"));
        _adapter.AddFile(Path.Combine(paths.ConfigDirectory, "sprite_overrides.json"),
            "{ \"gui_skills_icon_bow\": \"SPGeneral\\\\Skills\\\\gui_skills_icon_bow\" }");
        _logger = Substitute.For<IModLogger>();
        _sprites = new FrontEndSpriteService(_adapter, paths, _logger);
        _settings = new StubSettings();
        _state = Substitute.For<IFrontEndStateAdapter>();
        _state.IsInCharacterCreation().Returns(true);
        _sut = new FrontEndMovieService(_sprites, _settings, _state, _adapter, _logger);
    }

    private object LoadThemed(string movie, string viewModel)
    {
        var swap = _sut.BeginLoad(movie, viewModel);
        var handle = new object();
        _sut.LoadSucceeded(swap!, handle);
        return handle;
    }

    // ── Which screens are themed ──────────────────────────────────────────────────────────────

    [DataTestMethod]
    [DataRow("FaceGen", "FaceGenVM", FrontEndMovieService.FaceGenMovie)]
    [DataRow("CharacterCreationNarrativeStage", "CharacterCreationNarrativeStageVM", FrontEndMovieService.NarrativeMovie)]
    [DataRow("CharacterCreationReviewStage", "CharacterCreationReviewStageVM", FrontEndMovieService.ReviewMovie)]
    [DataRow("CharacterCreationClanNamingStage", "CharacterCreationClanNamingStageVM", FrontEndMovieService.ClanNamingMovie)]
    [DataRow("CharacterCreationOptionsStage", "CharacterCreationOptionsStageVM", FrontEndMovieService.OptionsMovie)]
    public void BeginLoad_CharacterCreationStages_SwapToTheThemedMovieAndHoldTheirFrame(string movie, string viewModel, string expected)
    {
        var swap = _sut.BeginLoad(movie, viewModel);

        Assert.AreEqual(expected, swap!.TargetName);
        Assert.AreEqual(CharacterCreation, swap.Holds);
        Assert.IsTrue(_adapter.IsSpriteRegistered("cc_panel_bg"));
    }

    [DataTestMethod]
    [DataRow("EscapeMenu", "EscapeMenuVM", FrontEndImageGroups.EscapeMenu, "fs_confirm")]
    [DataRow("CampaignOptions", "CampaignOptionsVM", FrontEndImageGroups.CampaignOptions, "co_campaign_options_panel")]
    [DataRow("MapBar", "MapBarVM", FrontEndImageGroups.CampaignBar | FrontEndImageGroups.Encyclopedia | FrontEndImageGroups.CharacterScreen, "cb_backplate")]
    [DataRow("CharacterDeveloper", "CharacterDeveloperVM", FrontEndImageGroups.CharacterScreen, "cs_skill_icon_rim")]
    [DataRow("EncyclopediaHeroPage", "EncyclopediaHeroPageVM", FrontEndImageGroups.Encyclopedia, "ec_panel")]
    [DataRow("EncyclopediaUnitPage", "EncyclopediaUnitPageVM", FrontEndImageGroups.Encyclopedia, "ec_panel")]
    [DataRow("EncyclopediaFactionPage", "EncyclopediaFactionPageVM", FrontEndImageGroups.Encyclopedia, "ec_panel")]
    [DataRow("EncyclopediaClanPage", "EncyclopediaClanPageVM", FrontEndImageGroups.Encyclopedia, "ec_panel")]
    public void BeginLoad_CampaignScreens_UseTheThemedMovieAndKeepNativeFallback(
        string movie, string viewModel, FrontEndImageGroups expectedGroups, string expectedSprite)
    {
        var swap = _sut.BeginLoad(movie, viewModel);

        Assert.AreEqual("TAOM" + movie, swap!.TargetName);
        Assert.AreEqual(movie, swap.OriginalName);
        Assert.AreEqual(expectedGroups, swap.Holds);
        Assert.IsTrue(swap.HasVanillaFallback);
        Assert.IsTrue(_adapter.IsSpriteRegistered(expectedSprite));
    }

    [TestMethod]
    public void BeginLoad_CharacterDeveloper_RegistersOnlyTheValleyBeforeTheMovieLoads()
    {
        _adapter.AddFile(Path.Combine(_paths.RuntimeSprites, "fs_bg_default.png"));
        _adapter.AddFile(Path.Combine(_paths.RuntimeSprites, "fs_bg_gondor.png"));

        _sut.BeginLoad("CharacterDeveloper", "CharacterDeveloperVM");

        Assert.IsTrue(_adapter.IsSpriteRegistered("fs_bg_default"), "the page draws the valley by name, so it must exist before the movie binds it");
        Assert.IsFalse(_adapter.IsSpriteRegistered("fs_bg_gondor"), "faction art loads one image at a time, never the whole group");
    }

    [TestMethod]
    public void BeginLoad_CareerScreen_KeepsItsOwnMovieAndHoldsTheChromeAndOnlyTheValley()
    {
        // The Career screen is TAOM's own movie: no swap of name, only the holds its stone, buttons and
        // valley draw from (the chrome group re-reads the Character and Encyclopedia brushes it uses).
        _adapter.AddFile(Path.Combine(_paths.RuntimeSprites, "fs_bg_default.png"));
        _adapter.AddFile(Path.Combine(_paths.RuntimeSprites, "fs_bg_gondor.png"));

        var swap = _sut.BeginLoad("CareerScreen", "CareerScreenVM");

        Assert.AreEqual("CareerScreen", swap!.TargetName);
        Assert.AreEqual(FrontEndImageGroups.CharacterScreen, swap.Holds);
        Assert.IsTrue(_adapter.IsSpriteRegistered("cs_skill_icon_rim"), "the character screen group is loaded");
        Assert.IsFalse(_adapter.IsSpriteRegistered("cc_panel_bg"), "character creation panels are not loaded");
        Assert.IsTrue(_adapter.IsSpriteRegistered("fs_bg_default"), "the valley exists before the movie binds it");
        Assert.IsFalse(_adapter.IsSpriteRegistered("fs_bg_gondor"), "faction art loads one image at a time");
        // The Career brushes name the FS fonts, which register with the chrome: the file is re-read after them.
        CollectionAssert.Contains(_adapter.BrushFileLoads, "CareerSystem");
    }

    [TestMethod]
    public void Tick_CharacterDeveloperReleased_ReleasesTheValleyAfterTheDelay()
    {
        _adapter.AddFile(Path.Combine(_paths.RuntimeSprites, "fs_bg_default.png"));
        var movie = LoadThemed("CharacterDeveloper", "CharacterDeveloperVM");
        _sprites.Tick(_sut.Tick(), FrontEndSpriteService.GroupReleaseDelaySeconds);
        Assert.IsTrue(_adapter.IsSpriteRegistered("fs_bg_default"), "held while the character page is open");

        _state.IsMovieReleased(movie).Returns(true);
        _sprites.Tick(_sut.Tick(), FrontEndSpriteService.GroupReleaseDelaySeconds);

        Assert.IsFalse(_adapter.IsSpriteRegistered("fs_bg_default"));
    }

    // #1093: the first opening of the encyclopedia or the character page must not stop the map for a disk read.
    [DataTestMethod]
    [DataRow("EncyclopediaHome", "EncyclopediaHomeVM")]
    [DataRow("EncyclopediaHeroPage", "EncyclopediaHeroPageVM")]
    [DataRow("CharacterDeveloper", "CharacterDeveloperVM")]
    [DataRow("CareerScreen", "CareerScreenVM")]
    public void BeginLoad_ScreensOpenedFromTheMap_LoadNothingWhileTheMapBarLives(string movie, string viewModel)
    {
        _adapter.AddFile(Path.Combine(_paths.RuntimeSprites, "fs_bg_default.png"));
        LoadThemed("MapBar", "MapBarVM");
        _sprites.Tick(_sut.Tick(), FrontEndSpriteService.GroupReleaseDelaySeconds * 2f);
        var textures = _adapter.LoadedTextures.Count;
        var brushes = _adapter.BrushFileLoads.Count;

        Assert.IsNotNull(_sut.BeginLoad(movie, viewModel));

        Assert.AreEqual(textures, _adapter.LoadedTextures.Count);
        Assert.AreEqual(brushes, _adapter.BrushFileLoads.Count);
    }

    [TestMethod]
    public void BeginLoad_FactionScreen_HoldsTheFrameAndTheFactionArt()
    {
        var swap = _sut.BeginLoad(FrontEndMovieService.FactionScreenMovie, "FactionScreenVM");

        Assert.AreEqual(FrontEndMovieService.FactionScreenMovie, swap!.TargetName);
        Assert.AreEqual(FrontEndImageGroups.FactionScreen | FrontEndImageGroups.FactionArt, swap.Holds);
        Assert.IsTrue(_adapter.IsSpriteRegistered("fs_fog_far"));
        Assert.IsFalse(_adapter.IsSpriteRegistered("cc_panel_bg"), "faction screen does not pull in facegen panels");
    }

    [TestMethod]
    public void BeginLoad_FactionScreen_HasNoVanillaMovieToFallBackTo()
    {
        var swap = _sut.BeginLoad(FrontEndMovieService.FactionScreenMovie, "FactionScreenVM");

        Assert.IsFalse(swap!.HasVanillaFallback,
            "the faction screen is TAOM's own movie: a failed build must reach its launcher, which shows the faction map, not load itself again");
    }

    [TestMethod]
    public void BeginLoad_AVanillaStage_FallsBackToItsVanillaMovie()
    {
        var swap = _sut.BeginLoad("CharacterCreationReviewStage", "CharacterCreationReviewStageVM");

        Assert.IsTrue(swap!.HasVanillaFallback);
    }

    [TestMethod]
    public void BeginLoad_TheBarber_StaysVanilla()
    {
        _state.IsInCharacterCreation().Returns(false);

        Assert.IsNull(_sut.BeginLoad("FaceGen", "FaceGenVM"));
        Assert.IsFalse(_adapter.IsSpriteRegistered("cc_panel_bg"));
    }

    [TestMethod]
    public void BeginLoad_TheCampaignBannerEditor_SwapsToTheLayeredEditor()
    {
        // The clan banner editor in a running campaign (BannerEditorState) uses the same vanilla BannerEditorVM and
        // movie as character creation, so it gets the same layered editor and frame.
        _state.IsInCharacterCreation().Returns(false);

        var swap = _sut.BeginLoad("BannerEditor", "BannerEditorVM");

        Assert.AreEqual(FrontEndMovieService.BannerEditorMovie, swap!.TargetName);
        Assert.AreEqual(FrontEndImageGroups.BannerEditor, swap.Holds);
        Assert.IsTrue(_adapter.IsSpriteRegistered("cc_panel_bg"));
        Assert.IsTrue(_adapter.IsSpriteRegistered("ec_hero_clan_drape"));
    }

    [TestMethod]
    public void BeginLoad_EachCharacterCreationToggleOff_LeavesItsScreenVanilla()
    {
        _settings.Value = new FactionUISettings(true, true, true, true, true, true,
            customFaceGen: false, customNarrativeStage: false, customReviewStage: false,
            customBannerEditor: false, customClanNaming: false, customOptionsStage: false);

        Assert.IsNull(_sut.BeginLoad("FaceGen", "FaceGenVM"));
        Assert.IsNull(_sut.BeginLoad("CharacterCreationNarrativeStage", "CharacterCreationNarrativeStageVM"));
        Assert.IsNull(_sut.BeginLoad("CharacterCreationReviewStage", "CharacterCreationReviewStageVM"));
        Assert.IsNull(_sut.BeginLoad("BannerEditor", "BannerEditorVM"));
        Assert.IsNull(_sut.BeginLoad("CharacterCreationClanNamingStage", "CharacterCreationClanNamingStageVM"));
        Assert.IsNull(_sut.BeginLoad("CharacterCreationOptionsStage", "CharacterCreationOptionsStageVM"));
        Assert.IsFalse(_adapter.IsSpriteRegistered("cc_panel_bg"));
    }

    [TestMethod]
    public void BeginLoad_AStageMovieDrivenByAnotherViewModel_IsLeftAlone()
    {
        Assert.IsNull(_sut.BeginLoad("FaceGen", "SomeOtherModsFaceGenVM"));
    }

    [TestMethod]
    public void BeginLoad_MainMenu_SwapsToTheThemedMenuAndHoldsOnlyTheMenuImages()
    {
        var swap = _sut.BeginLoad("InitialScreen", "InitialMenuVM");

        Assert.AreEqual(FrontEndMovieService.MainMenuMovie, swap!.TargetName);
        Assert.AreEqual(FrontEndImageGroups.MainMenu, swap.Holds);
        Assert.IsTrue(_adapter.IsSpriteRegistered("mm_logo"));
        Assert.IsFalse(_adapter.IsSpriteRegistered("cc_panel_bg"));
    }

    [TestMethod]
    public void BeginLoad_MainMenu_AppliesTheSkillIconsWhenTheyAreOn()
    {
        _sut.BeginLoad("InitialScreen", "InitialMenuVM");

        Assert.IsTrue(_adapter.IsSpriteRegistered(@"SPGeneral\Skills\gui_skills_icon_bow"));
    }

    [TestMethod]
    public void BeginLoad_MainMenu_LeavesVanillaSkillIconsWhenTheyAreOff()
    {
        _settings.Value = new FactionUISettings(true, true, true, true, true, skillIcons: false);

        _sut.BeginLoad("InitialScreen", "InitialMenuVM");

        Assert.IsFalse(_adapter.IsSpriteRegistered(@"SPGeneral\Skills\gui_skills_icon_bow"));
    }

    [TestMethod]
    public void BeginLoad_MainMenuThemeOffSkillIconsOn_StillAppliesTheIcons()
    {
        _settings.Value = new FactionUISettings(customMainMenu: false, true, true, true, true, skillIcons: true);

        Assert.IsNull(_sut.BeginLoad("InitialScreen", "InitialMenuVM"));
        Assert.IsTrue(_adapter.IsSpriteRegistered(@"SPGeneral\Skills\gui_skills_icon_bow"));
    }

    [TestMethod]
    public void BeginLoad_MainMenuWithTheThemeOff_LeavesItAlone()
    {
        _settings.Value = new FactionUISettings(customMainMenu: false, true, true, true, true, true);

        Assert.IsNull(_sut.BeginLoad("InitialScreen", "InitialMenuVM"));
        Assert.IsFalse(_adapter.IsSpriteRegistered("mm_logo"));
    }

    [TestMethod]
    public void BeginLoad_AMovieNamedLikeTheMenuButDrivenByAnotherViewModel_IsLeftAlone()
    {
        Assert.IsNull(_sut.BeginLoad("InitialScreen", "SomeOtherModsVM"));
    }

    [TestMethod]
    public void BeginLoad_GameVersion_SwapsToTheEmptyMovieWithoutImages()
    {
        var swap = _sut.BeginLoad("GameVersion", "GameVersionVM");

        Assert.AreEqual(FrontEndMovieService.EmptyMovie, swap!.TargetName);
        Assert.AreEqual(FrontEndImageGroups.None, swap.Holds);
    }

    [TestMethod]
    public void BeginLoad_GameVersionDrivenByAnotherViewModel_IsLeftAlone()
    {
        Assert.IsNull(_sut.BeginLoad("GameVersion", "SomeOtherModsVM"));
    }

    [TestMethod]
    public void BeginLoad_GameVersionWhenShown_IsLeftAlone()
    {
        _settings.Value = new FactionUISettings(true, hideGameVersion: false, true, true, true, true);

        Assert.IsNull(_sut.BeginLoad("GameVersion", "GameVersionVM"));
    }

    [TestMethod]
    public void BeginLoad_LoadingWindow_SwapsToTheThemedFrameWithItsResidentAssets()
    {
        var swap = _sut.BeginLoad("LoadingWindow", "LoadingWindowViewModel");

        Assert.AreEqual(FrontEndMovieService.LoadingWindowMovie, swap!.TargetName);
        Assert.AreEqual(FrontEndImageGroups.None, swap.Holds, "the loading window lives for the whole process");
        Assert.IsTrue(_adapter.IsSpriteRegistered("ld_bar_stone"));
    }

    [DataTestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("PartyScreen")]
    public void BeginLoad_AnyOtherMovie_IsLeftAloneWithoutReadingTheSettings(string? movieName)
    {
        Assert.IsNull(_sut.BeginLoad(movieName, "AnyVM"));
        Assert.AreEqual(0, _settings.Reads, "BeginLoad runs for every movie the game loads");
    }

    [DataTestMethod]
    [DataRow("InitialScreen", "InitialMenuVM", FrontEndMovieService.MainMenuMovie)]
    [DataRow("FaceGen", "FaceGenVM", FrontEndMovieService.FaceGenMovie)]
    [DataRow("GameVersion", "GameVersionVM", FrontEndMovieService.EmptyMovie)]
    [DataRow("LoadingWindow", "LoadingWindowViewModel", FrontEndMovieService.LoadingWindowMovie)]
    public void BeginLoad_ThemedPrefabMissing_LeavesVanillaAndWarns(string movie, string viewModel, string target)
    {
        _adapter.MissingPrefabs.Add(target);

        Assert.IsNull(_sut.BeginLoad(movie, viewModel));
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains(target)));
    }

    // ── Holding the images for as long as the movie lives ─────────────────────────────────────

    [TestMethod]
    public void Tick_AThemedMovieStillLive_KeepsItsGroupsHeld()
    {
        LoadThemed("InitialScreen", "InitialMenuVM");

        Assert.AreEqual(FrontEndImageGroups.MainMenu, _sut.Tick());
    }

    [TestMethod]
    public void Tick_AThemedMovieTheEngineReleased_GivesUpItsGroups()
    {
        var movie = LoadThemed("InitialScreen", "InitialMenuVM");
        _state.IsMovieReleased(movie).Returns(true);

        Assert.AreEqual(FrontEndImageGroups.None, _sut.Tick());
    }

    [TestMethod]
    public void Tick_TwoLiveScreens_HoldTheUnionOfTheirGroups()
    {
        LoadThemed("InitialScreen", "InitialMenuVM");
        LoadThemed(FrontEndMovieService.FactionScreenMovie, "FactionScreenVM");

        Assert.AreEqual(FrontEndImageGroups.MainMenu | FrontEndImageGroups.FactionScreen | FrontEndImageGroups.FactionArt, _sut.Tick());
    }

    [TestMethod]
    public void Tick_OneOfTwoScreensSharingAGroupReleased_KeepsTheGroupHeld()
    {
        var narrative = LoadThemed("CharacterCreationNarrativeStage", "CharacterCreationNarrativeStageVM");
        LoadThemed("FaceGen", "FaceGenVM");
        _state.IsMovieReleased(narrative).Returns(true);

        Assert.AreEqual(CharacterCreation, _sut.Tick());
    }

    [TestMethod]
    public void Tick_AReleasedMovie_IsForgottenAndNeverAskedAboutAgain()
    {
        var movie = LoadThemed("InitialScreen", "InitialMenuVM");
        _state.IsMovieReleased(movie).Returns(true);
        _sut.Tick();
        _state.ClearReceivedCalls();

        _sut.Tick();

        _state.DidNotReceive().IsMovieReleased(movie);
    }

    [TestMethod]
    public void LoadSucceeded_AMovieThatHoldsNoImages_IsNotTracked()
    {
        var swap = _sut.BeginLoad("GameVersion", "GameVersionVM");
        _sut.LoadSucceeded(swap!, new object());

        Assert.AreEqual(FrontEndImageGroups.None, _sut.Tick());
        _state.DidNotReceive().IsMovieReleased(Arg.Any<object>());
    }

    [TestMethod]
    public void LoadFailed_HoldsNothingAndWarns()
    {
        var swap = _sut.BeginLoad("InitialScreen", "InitialMenuVM");

        _sut.LoadFailed(swap!);

        Assert.AreEqual(FrontEndImageGroups.None, _sut.Tick());
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains(FrontEndMovieService.MainMenuMovie)));
    }

    [TestMethod]
    public void LoadFailed_TheSameScreenLater_StaysVanillaUntilRestart()
    {
        // The engine keeps every failed GauntletMovie subscribed to its resource factories (v1.5.3
        // GauntletMovie.cs:52-53, unsubscribed only by Release), so a build that threw is not tried again.
        _sut.LoadFailed(_sut.BeginLoad("CharacterCreationReviewStage", "CharacterCreationReviewStageVM")!);

        Assert.IsNull(_sut.BeginLoad("CharacterCreationReviewStage", "CharacterCreationReviewStageVM"));
    }

    [TestMethod]
    public void LoadFailed_OneScreen_LeavesTheOthersThemed()
    {
        _sut.LoadFailed(_sut.BeginLoad("CharacterCreationReviewStage", "CharacterCreationReviewStageVM")!);

        Assert.IsNotNull(_sut.BeginLoad("CharacterCreationOptionsStage", "CharacterCreationOptionsStageVM"));
    }

    // ── The face generator decision, shared with its camera ───────────────────────────────────

    [TestMethod]
    public void WillThemeFaceGenerator_InCharacterCreationWithTheToggleOn_IsTrue()
    {
        Assert.IsTrue(_sut.WillThemeFaceGenerator());
    }

    [TestMethod]
    public void WillThemeFaceGenerator_OutsideCharacterCreation_IsFalse()
    {
        _state.IsInCharacterCreation().Returns(false);

        Assert.IsFalse(_sut.WillThemeFaceGenerator());
    }

    [TestMethod]
    public void WillThemeFaceGenerator_WithTheToggleOff_IsFalse()
    {
        _settings.Value = new FactionUISettings(true, true, true, true, true, true, customFaceGen: false);

        Assert.IsFalse(_sut.WillThemeFaceGenerator());
    }

    // ── Field camp overlay: the Camp icon beside the time controls (campaign HUD option A) ──────

    private const string CampOverlayMovie = "TaomFieldCampOverlay";
    private const string ThemedCampOverlayMovie = "TAOMFieldCampOverlay";
    private const string CampOverlayViewModel = "FieldCampOverlayVM";

    [TestMethod]
    public void BeginLoad_FieldCampOverlay_SwapsToTheThemedIconOverlayWithFallback()
    {
        var swap = _sut.BeginLoad(CampOverlayMovie, CampOverlayViewModel);

        Assert.IsNotNull(swap, "the camp overlay is not themed, so the Camp icon never appears beside the clock");
        Assert.AreEqual(ThemedCampOverlayMovie, swap!.TargetName);
        Assert.AreEqual(CampOverlayMovie, swap.OriginalName);
        Assert.IsTrue(swap.HasVanillaFallback, "a failed themed build must fall back to the original text button");
    }

    [TestMethod]
    public void BeginLoad_FieldCampOverlayBeforeTheMapBar_RegistersAndHoldsTheCampaignChrome()
    {
        // The camp layer is built by its own MapView; nothing orders it after the MapBar, so the icon
        // must not depend on the MapBar having loaded the chrome first.
        var swap = _sut.BeginLoad(CampOverlayMovie, CampOverlayViewModel);

        Assert.AreEqual(CampaignBar, swap!.Holds);
        Assert.IsTrue(_adapter.IsSpriteRegistered("cb_backplate"), "campaign bar sprites were not registered for the camp icon");
        Assert.IsFalse(_adapter.IsSpriteRegistered("cc_panel_bg"), "map bar must not pull in character creation");
    }

    [TestMethod]
    public void Tick_MapBarReleasedWhileTheCampOverlayLives_KeepsTheChromeHeld()
    {
        var mapBar = LoadThemed("MapBar", "MapBarVM");
        LoadThemed(CampOverlayMovie, CampOverlayViewModel);
        _state.IsMovieReleased(mapBar).Returns(true);

        Assert.AreEqual(CampaignBar, _sut.Tick(), "the Camp icon's sprite would be released under it");
    }

    [TestMethod]
    public void Tick_CampOverlayReleased_GivesUpItsHold()
    {
        var camp = LoadThemed(CampOverlayMovie, CampOverlayViewModel);
        _state.IsMovieReleased(camp).Returns(true);

        Assert.AreEqual(FrontEndImageGroups.None, _sut.Tick());
    }

    [TestMethod]
    public void BeginLoad_FieldCampOverlayDrivenByAnotherViewModel_IsLeftAlone()
    {
        Assert.IsNull(_sut.BeginLoad(CampOverlayMovie, "SomeOtherVM"));
    }

    /// <summary>Issue #1532: the themed army panel replaces SandBox's ArmyOverlay through the swap, not by file
    /// name, so the movie hook keeps vanilla's panel wherever it keeps vanilla's map bar
    /// (ThemedMapBarCoopPolicyTests).</summary>
    [TestMethod]
    public void BeginLoad_ArmyOverlay_UsesTheThemedPanelAndKeepsNativeFallback()
    {
        var swap = _sut.BeginLoad("ArmyOverlay", "ArmyMenuOverlayVM");

        Assert.AreEqual("TAOMArmyOverlay", swap!.TargetName);
        Assert.AreEqual(FrontEndImageGroups.CampaignArmy, swap.Holds);
        Assert.IsTrue(swap.HasVanillaFallback);
        Assert.IsTrue(_adapter.IsSpriteRegistered("cb_army_plate"));
        Assert.IsFalse(_adapter.IsSpriteRegistered("cc_panel_bg"));
    }

    [TestMethod]
    public void BeginLoad_ArmyOverlayDrivenByAnotherViewModel_IsLeftAlone()
    {
        Assert.IsNull(_sut.BeginLoad("ArmyOverlay", "SomeOtherVM"));
    }

    /// <summary>The themed panel is cut at the themed stats plate, so it stays vanilla where the map bar does.</summary>
    [TestMethod]
    public void BeginLoad_ArmyOverlayAfterTheThemedMapBarFailedToBuild_StaysVanilla()
    {
        _sut.LoadFailed(_sut.BeginLoad("MapBar", "MapBarVM")!);

        Assert.IsNull(_sut.BeginLoad("ArmyOverlay", "ArmyMenuOverlayVM"));
    }

    [TestMethod]
    public void BeginLoad_FieldCampOverlayAfterTheThemedMapBarFailedToBuild_StaysVanilla()
    {
        // The Camp icon sits beside the themed bar's clock; next to vanilla's bar it would stand alone (#1545).
        _sut.LoadFailed(_sut.BeginLoad("MapBar", "MapBarVM")!);

        Assert.IsNull(_sut.BeginLoad("TaomFieldCampOverlay", "FieldCampOverlayVM"));
    }

    [TestMethod]
    public void BeginLoad_ArmyOverlayWithoutTheThemedMapBarInstalled_StaysVanilla()
    {
        _adapter.MissingPrefabs.Add("TAOMMapBar");

        Assert.IsNull(_sut.BeginLoad("ArmyOverlay", "ArmyMenuOverlayVM"));
    }

    [TestMethod]
    public void BeginLoad_ThemedFieldCampOverlayMissing_LeavesTheOriginalAndWarns()
    {
        _adapter.MissingPrefabs.Add(ThemedCampOverlayMovie);

        Assert.IsNull(_sut.BeginLoad(CampOverlayMovie, CampOverlayViewModel));
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains(ThemedCampOverlayMovie)));
    }

    // ── Battle HUD (#1095): the native movie stays, only the image hold is taken ──────────────

    private void AddBattleHudImage()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleRootPath.Returns(Root);
        pathService.ModuleDataPath.Returns(Path.Combine(Root, "ModuleData"));
        _adapter.AddFile(Path.Combine(new FactionUIPaths(pathService).RuntimeSprites, "bh_band_mask.png"));
    }

    [TestMethod]
    public void BeginLoad_MainAgentHud_KeepsTheNativeMovieAndHoldsOnlyTheBattleHud()
    {
        AddBattleHudImage();

        var swap = _sut.BeginLoad("MainAgentHUD", "MissionAgentStatusVM");

        Assert.AreEqual("MainAgentHUD", swap!.TargetName);
        Assert.AreEqual(FrontEndImageGroups.BattleHud, swap.Holds);
        Assert.IsTrue(_adapter.IsSpriteRegistered("bh_band_mask"), "registered before the movie binds its sprites");
        Assert.IsFalse(_adapter.IsSpriteRegistered("cc_panel_bg"));
    }

    [TestMethod]
    public void BeginLoad_MainAgentHudWithAnotherViewModel_IsLeftToVanilla()
    {
        Assert.IsNull(_sut.BeginLoad("MainAgentHUD", "SomeOtherVM"));
    }

    [TestMethod]
    public void Tick_LiveMainAgentHud_HoldsTheBattleHud()
    {
        AddBattleHudImage();
        var handle = LoadThemed("MainAgentHUD", "MissionAgentStatusVM");
        _state.IsMovieReleased(handle).Returns(false);

        Assert.AreEqual(FrontEndImageGroups.BattleHud, _sut.Tick());
    }

    // Issue #1093: popups and encyclopedia pages owned by other features take their own image holds.

    [DataTestMethod]
    [DataRow("TaomEventWindow", "EventWindowVM", FrontEndImageGroups.EventWindow)]
    [DataRow("RealmsTitleTreePopup", "TitleTreePopupVM", FrontEndImageGroups.RealmsPopups)]
    [DataRow("RealmsClaimantsPopup", "ClaimantsPopupVM", FrontEndImageGroups.RealmsPopups)]
    [DataRow("RealmsEncyclopediaTitlePage", "TitleEncyclopediaPageVM", FrontEndImageGroups.Encyclopedia)]
    public void BeginLoad_OtherFeatureMoviesUsingRuntimeChrome_KeepOwnPrefabAndTakeTheirGroupHold(
        string movie, string viewModel, FrontEndImageGroups expectedGroup)
    {
        var swap = _sut.BeginLoad(movie, viewModel);

        Assert.IsNotNull(swap);
        Assert.AreEqual(movie, swap!.TargetName);
        Assert.AreEqual(expectedGroup, swap.Holds);
        Assert.IsFalse(swap.HasVanillaFallback);
    }

    [DataTestMethod]
    [DataRow("TaomEventWindow")]
    [DataRow("RealmsTitleTreePopup")]
    [DataRow("RealmsClaimantsPopup")]
    [DataRow("RealmsEncyclopediaTitlePage")]
    public void BeginLoad_OtherFeatureMoviesWithAnotherViewModel_AreLeftAlone(string movie)
    {
        Assert.IsNull(_sut.BeginLoad(movie, "SomeOtherVM"));
    }

    [DataTestMethod]
    [DataRow("LongDefeatHud")]
    [DataRow("LongDefeatPanel")]
    public void BeginLoad_LongDefeatMovies_HoldOnlyLongDefeatGroup(string movie)
    {
        var swap = _sut.BeginLoad(movie, "LongDefeatHudVM");

        Assert.AreEqual(FrontEndImageGroups.LongDefeat, swap!.Holds);
    }
}
