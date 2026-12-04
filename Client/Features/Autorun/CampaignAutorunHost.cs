using System.Collections.Generic;
using System.IO;
using System.Linq;
using SandBox;
using SandBox.AdvancedStartOptions;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterCreationContent;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.SaveSystem.Load;
using TAOM.Client.Features.EventWindow;
using TAOM.Client.Features.MapTour;
using TAOM.Features.Autorun.Scenario;
using TAOM.Features.SaveLoadDiagnostics;
using TAOM.Features.StoryMissions.Domain;
using TAOM.Features.StoryMissions.Hooks;

namespace TAOM.Client.Features.Autorun;

/// <summary>
/// The engine half of the unattended campaign driver (#1075, <see cref="ScenarioAutorunDriver"/>). It lives in TAOM.Client, so a
/// dedicated server never loads it and can never be armed. Only the client's application tick calls it, so every call runs on the
/// main thread. Each engine fact is cited in docs/features/scenario-autorun.md "Engine facts" (v1.5.7).
/// For a story mission (#1368) it opens the dev story menu through <see cref="StoryDevMenuBehavior"/>'s own Open and picks the menu's options on
/// the path a person's click takes (<c>MenuContext.InvokeConsequence</c> after <c>GameMenu.GetMenuOptionConditionsHold</c>), from the application
/// tick: never from the console and never inside the campaign tick. It skips the console command's cheat-mode gate, which is safe because only
/// the arm file starts the driver.
/// For the story offer (#1105 slices 3 to 5) it presses the offer popup's accept button as the popup's own view model does, and picks the offer
/// menu's options on the same click path, with <see cref="StoryOfferBehavior"/> set to let the bot play the lord. The accept presses only the
/// inquiry that matches the behavior's pending offer when it is shown (the behavior sets the offer before it shows the popup), because a later
/// popup of the same campaign tick is queued by the engine but still raises OnShowInquiry.
/// </summary>
internal sealed class CampaignAutorunHost : ICampaignAutorunHost
{
    private readonly string _outFolder;
    private readonly MapTourControl _mapTour;
    private readonly ISaveLoadDiagnosticsService _saveLoadDiagnostics;
    private string? _lastInquiryTitle;
    private InquiryData? _lastInquiry;
    private InquiryData? _offerInquiry;
    private bool? _focusSettingBefore;
    private bool? _completedKingBefore;
    private bool? _completedVassalBefore;
    private bool? _completedMercenaryBefore;
    private string? _latestSaveBefore;
    private StoryOutcome? _storyVerdict;
    private int _births, _oldAgeDeaths;

    public CampaignAutorunHost(ScenarioPlan plan, MapTourControl mapTour, ISaveLoadDiagnosticsService saveLoadDiagnostics)
    {
        _outFolder = plan.OutFolder;
        _mapTour = mapTour;
        _saveLoadDiagnostics = saveLoadDiagnostics;
        // The engine does not expose the open inquiry, so the title is taken when one is shown. Only an armed run builds this host.
        InformationManager.OnShowInquiry += (data, _, _) =>
        {
            _lastInquiryTitle = data?.TitleText ?? "";
            _lastInquiry = data;
            if (OfferBehavior?.Pending is { } offer && data?.TitleText == StoryOfferPopup.Line(offer.Window.Title, offer.Window).ToString())
                _offerInquiry = data;
        };
        InformationManager.OnShowTextInquiry += (data, _, _) => _lastInquiryTitle = data?.TitleText ?? "";
    }

    public AutorunScreen Screen =>
        GameStateManager.Current?.ActiveState switch
        {
            InitialState when Game.Current == null => AutorunScreen.MainMenu,
            VideoPlaybackState => AutorunScreen.Video,
            CharacterCreationState => AutorunScreen.CharacterCreation,
            MapState map => map.AtMenu ? AutorunScreen.MapMenu : AutorunScreen.Map,
            MissionState => AutorunScreen.Mission,
            _ => AutorunScreen.Other,
        };

    public string? ActiveStateName => GameStateManager.Current?.ActiveState?.GetType().Name;

    public string? HideInquiry()
    {
        if (!InformationManager.IsAnyInquiryActive())
            return null;

        InformationManager.HideInquiry();
        var title = _lastInquiryTitle ?? "";
        _lastInquiryTitle = null;
        _lastInquiry = null;
        _offerInquiry = null;
        return title;
    }

    public bool SceneNotificationActive => MBInformationManager.GetIsAnySceneNotificationActive() == true;

    public void HideSceneNotification() => MBInformationManager.HideSceneNotification();

    // The story event windows share the Realms popup slot and open one per frame from their queue. In Running, RealmsClient.Tick opens
    // a queued window earlier in this same application tick (ClientSubModule.OnApplicationTick), so the driver closes it before the
    // game state ticks again, outside any layer tick. RealmsPopups.Close runs the same RealmsPopupLayer.Close as the Continue button;
    // its teardown lifts the campaign pause (UnregisterActiveStateDisableRequest).
    public bool CloseEventWindow()
    {
        if (!TAOM.Client.Features.Realms.Popups.RealmsPopups.IsOpen)
            return false;

        TAOM.Client.Features.Realms.Popups.RealmsPopups.Close();
        return true;
    }

    private void SuppressConfigWrites()
    {
        // Focus loss opens the map's escape menu, which stops the campaign tick. Holding the three playthrough flags true prevents the
        // engine from calling BannerlordConfig.Save during a load or kingdom change; RestoreFocusSetting restores all of them in memory.
        _focusSettingBefore ??= BannerlordConfig.StopGameOnFocusLost;
        BannerlordConfig.StopGameOnFocusLost = false;
        _completedKingBefore ??= BannerlordConfig.CompletedKingPlaythrough;
        _completedVassalBefore ??= BannerlordConfig.CompletedVassalPlaythrough;
        _completedMercenaryBefore ??= BannerlordConfig.CompletedMercenaryPlaythrough;
        BannerlordConfig.CompletedKingPlaythrough = true;
        BannerlordConfig.CompletedVassalPlaythrough = true;
        BannerlordConfig.CompletedMercenaryPlaythrough = true;
    }

    // What the start options screen's Confirm does when nothing changed (GauntletCampaignStartingOptionsView.OnConfirm): the menu
    // button opens that screen whenever the options list is not empty (SandBoxViewSubModule.StartGame), and vanilla's provider fills it.
    public bool StartNewCampaign()
    {
        SuppressConfigWrites();
        var options = AdvancedStartOptionsManager.CreateCampaignStartOptions();
        MBGameManager.StartNewGame(new SandBoxGameManager(() => new Campaign(CampaignGameMode.Campaign, options.GetChangedOptions())));
        return true;
    }

    /// <summary>
    /// Loads a save directly without SandBoxSaveHelper.TryLoadSave (which opens a blocking module-mismatch inquiry),
    /// suppressing BannerlordConfig writes in memory and remembering LatestSaveGameName so RestoreFocusSetting restores them before config save.
    /// </summary>
    public bool LoadCampaign(string saveName, out string message)
    {
        SuppressConfigWrites();
        _latestSaveBefore ??= BannerlordConfig.LatestSaveGameName ?? string.Empty;

        var saveInfo = MBSaveLoad.GetSaveFileWithName(saveName);
        if (saveInfo == null)
        {
            message = "save '" + saveName + "' was not found";
            return false;
        }

        var version = FormatSaveVersion(saveInfo);
        _saveLoadDiagnostics.BeginLoadAttempt(saveName);
        var loadResult = MBSaveLoad.LoadSaveGameData(saveName);
        if (loadResult == null)
        {
            message = "MBSaveLoad.LoadSaveGameData returned null for '" + saveName + "' (" + version + ")";
            return false;
        }

        if (!loadResult.Successful)
        {
            var errors = loadResult.Errors != null && loadResult.Errors.Length > 0
                ? string.Join(" | ", loadResult.Errors.Select(e => e?.Message ?? ""))
                : "no error message";
            message = "LoadResult.Successful is false for '" + saveName + "': " + errors + " (" + version + ")";
            return false;
        }

        MBGameManager.StartNewGame(new SandBoxGameManager(loadResult));
        message = "save='" + saveName + "' " + version;
        return true;
    }

    private static string FormatSaveVersion(TaleWorlds.SaveSystem.SaveGameFileInfo saveInfo)
    {
        var meta = saveInfo.MetaData;
        return meta == null
            ? "metadata=none"
            : "appVersion='" + (meta["ApplicationVersion"] ?? "?") + "' taom='" + (meta["Module_TAOM"] ?? "?")
                + "' taomBuild='" + (meta["TAOM_Build"] ?? "<pre-diagnostics>") + "'";
    }

    public bool FinishVideo()
    {
        if (GameStateManager.Current?.ActiveState is not VideoPlaybackState video)
            return false;

        video.OnVideoFinished();
        return true;
    }

    // At the culture stage: pick the culture as the culture screen does, take every later stage out, and advance. With no stage left
    // NextStage runs ApplyFinalEffects (culture, start position, every content handler's finalize, TAOM's included) and finishes
    // creation, as vanilla's last stage does. No narrative option is selected, so TAOM assigns the career itself.
    public bool TryFinishCreation(string cultureId, out string? problem)
    {
        problem = null;
        if (GameStateManager.Current?.ActiveState is not CharacterCreationState state)
            return false;

        var manager = state.CharacterCreationManager;
        if (manager?.CurrentStage is not CharacterCreationCultureStage)
            return false;

        var culture = manager.CharacterCreationContent.GetCultures().FirstOrDefault(c => c.StringId == cultureId);
        if (culture == null)
        {
            problem = "character creation does not offer culture '" + cultureId + "'";
            return false;
        }

        // As the culture screen does (CharacterCreationCultureStageVM): SetSelectedCulture names the clan from the hero's culture.
        Hero.MainHero.Culture = culture;
        manager.CharacterCreationContent.SetSelectedCulture(culture, manager);
        manager.RemoveStage<CharacterCreationFaceGeneratorStage>();
        manager.RemoveStage<CharacterCreationNarrativeStage>();
        manager.RemoveStage<CharacterCreationBannerEditorStage>();
        manager.RemoveStage<CharacterCreationClanNamingStage>();
        manager.RemoveStage<CharacterCreationReviewStage>();
        manager.RemoveStage<CharacterCreationOptionsStage>();
        manager.NextStage();
        return true;
    }

    public string PrepareMap()
    {
        var campaign = Campaign.Current;
        if (campaign == null)
            return "no campaign";

        // Process-local: the player's autosave setting in the config file is not touched.
        campaign.SandBoxManager.SandBoxSaveManager = new NoAutoSaveManager();
        CampaignOptions.IsIronmanMode = false;
        // As the set_main_party_attackable 0 cheat does: an ignored party refuses interaction and no encounter forms around it. The
        // cheat also holds the parties already chasing it; the refusal covers those, and the hold here is the main party's own.
        var main = MobileParty.MainParty;
        main.IgnoreByOtherPartiesTill(CampaignTime.Never);
        main.SetMoveModeHold();
        CampaignEvents.HeroCreated.AddNonSerializedListener(this, (_, bornNaturally) => { if (bornNaturally) _births++; });
        CampaignEvents.HeroKilledEvent.AddNonSerializedListener(this, (_, _, detail, _) =>
        {
            if (detail == KillCharacterAction.KillCharacterActionDetail.DiedOfOldAge)
                _oldAgeDeaths++;
        });
        return "autosave=off ironman=off main_party=ignored,hold";
    }

    public bool KeepFastForward(float speedUpMultiplier)
    {
        var campaign = Campaign.Current;
        if (campaign == null)
            return false;

        var reset = false;
        if (campaign.SpeedUpMultiplier != speedUpMultiplier)
        {
            campaign.SpeedUpMultiplier = speedUpMultiplier;
            reset = true;
        }

        if (GameStateManager.Current?.ActiveState is MapState { AtMenu: true } map
            && map.MenuContext?.GameMenu?.IsWaitActive != true)
            return reset;

        if (!campaign.TimeControlModeLock && campaign.TimeControlMode != CampaignTimeControlMode.UnstoppableFastForward)
        {
            campaign.TimeControlMode = CampaignTimeControlMode.UnstoppableFastForward;
            reset = true;
        }

        return reset;
    }

    public bool TimeLocked => Campaign.Current?.TimeControlModeLock ?? false;

    public double ElapsedDays =>
        Campaign.Current?.Models?.CampaignTimeModel is { } model ? model.CampaignStartTime.ElapsedDaysUntilNow : double.NaN;

    public void RestoreFocusSetting()
    {
        if (_focusSettingBefore is { } before)
        {
            BannerlordConfig.StopGameOnFocusLost = before;
            _focusSettingBefore = null;
        }

        if (_completedKingBefore is { } kingBefore)
        {
            BannerlordConfig.CompletedKingPlaythrough = kingBefore;
            _completedKingBefore = null;
        }

        if (_completedVassalBefore is { } vassalBefore)
        {
            BannerlordConfig.CompletedVassalPlaythrough = vassalBefore;
            _completedVassalBefore = null;
        }

        if (_completedMercenaryBefore is { } mercenaryBefore)
        {
            BannerlordConfig.CompletedMercenaryPlaythrough = mercenaryBefore;
            _completedMercenaryBefore = null;
        }

        if (_latestSaveBefore != null)
        {
            BannerlordConfig.LatestSaveGameName = _latestSaveBefore;
            _latestSaveBefore = null;
        }
    }

    public void EndCampaign()
    {
        if (Campaign.Current != null)
            MBGameManager.EndGame();
    }

    public void WriteFile(string name, string text)
    {
        Directory.CreateDirectory(_outFolder);
        var path = Path.Combine(_outFolder, name);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, text);
        if (File.Exists(path))
            File.Replace(tmp, path, null);
        else
            File.Move(tmp, path);
    }

    public void Quit() => TaleWorlds.Engine.Utilities.QuitGame();

    // EventWindows.Tick opens a queued window whenever a game exists, a mission included, and its layer stops the active state ticking.
    public bool EventWindowOpenOrWaiting => EventWindows.IsOpen;

    public bool OpenStoryMenu(string missionId, out string message)
    {
        _storyVerdict = null;
        var behavior = Campaign.Current?.GetCampaignBehavior<StoryDevMenuBehavior>();
        if (behavior == null)
        {
            message = "the story menu is not loaded in this campaign";
            return false;
        }

        message = behavior.Open(missionId, true, verdict => _storyVerdict = verdict);
        return StoryMenuShown;
    }

    public bool StoryMenuShown => OpenMenuId == StoryDevMenuBehavior.MenuId;

    public string? OpenMenuId => MapMenuContext()?.GameMenu?.StringId;

    public bool ChooseOpenMission() => Choose(StoryDevMenuBehavior.MenuId, StoryDevMenuBehavior.OpenOptionId);

    public bool ChooseBackToMap() => Choose(StoryDevMenuBehavior.MenuId, StoryDevMenuBehavior.BackOptionId);

    public StoryOutcome? StoryVerdict => _storyVerdict ?? OfferBehavior?.Verdict;

    public string? PendingOfferEvent => OfferBehavior?.Pending?.EventId;

    public string PendingOfferChoices => OfferBehavior?.Pending?.Choices.ToString() ?? "";

    public bool InquiryActive => InformationManager.IsAnyInquiryActive();

    // The popup's accept button is SingleQueryPopUpVM.ExecuteAffirmativeAction: _data.AffirmativeAction?.Invoke(), then CloseQuery() (v1.5.7
    // SingleQueryPopUpVM.cs lines 105 to 109). The view model is private to the query manager, which subscribes its own CloseQuery to
    // InformationManager.OnHideInquiry (GauntletQueryManager.Initialize), so HideInquiry is the same close. The button is enabled when
    // GetIsAffirmativeOptionEnabled says so (SingleQueryPopUpVM.UpdateButtonEnabledStates).
    public bool AcceptOfferPopup(out string title)
    {
        var data = _offerInquiry;
        title = data?.TitleText ?? "";
        if (data == null || !data.IsAffirmativeOptionShown || !InformationManager.IsAnyInquiryActive()
            || (data.GetIsAffirmativeOptionEnabled != null && !data.GetIsAffirmativeOptionEnabled().Item1))
            return false;

        _offerInquiry = null;
        data.AffirmativeAction?.Invoke();
        InformationManager.HideInquiry();
        return true;
    }

    public bool OfferMenuShown => OpenMenuId == StoryOfferBehavior.MenuId;

    public string? ChooseOfferOption(IReadOnlyList<string> optionIds, bool botPlays)
    {
        var behavior = OfferBehavior;
        if (behavior == null)
            return null;

        behavior.BotPlaysNextMission = botPlays;
        try
        {
            foreach (var id in optionIds)
                if (Choose(StoryOfferBehavior.MenuId, id))
                    return id;

            return null;
        }
        finally
        {
            behavior.BotPlaysNextMission = false;
        }
    }

    private static StoryOfferBehavior? OfferBehavior => Campaign.Current?.GetCampaignBehavior<StoryOfferBehavior>();

    // The console's own dispatch: the name, then the rest split on spaces (v1.5.7 CommandLineFunctionality.CallFunction :99).
    public string RunConsoleCommand(string commandLine)
    {
        var line = (commandLine ?? "").Trim();
        var space = line.IndexOf(' ');
        var name = space < 0 ? line : line.Substring(0, space);
        var args = space < 0 ? string.Empty : line.Substring(space + 1).Trim();
        return CommandLineFunctionality.CallFunction(name, args, out _) ?? string.Empty;
    }

    // The map's own menu only. Campaign.CurrentMenuContext also returns the MapState's context under a mission (it reads the active state's
    // predecessor), where no menu shows.
    private static MenuContext? MapMenuContext() => (GameStateManager.Current?.ActiveState as MapState)?.MenuContext;

    // A click is GameMenuItemVM.ExecuteAction -> MenuContext.InvokeConsequence(Index) -> GameMenuManager.RunConsequenceOfVirtualMenuOption.
    // InvokeConsequence runs no condition: the menu shows only an option whose condition holds (GameMenuVM, GetVirtualMenuOptionConditionsHold)
    // and enables its button from IsEnabled, which the condition sets. With no repeat objects the virtual index is the list index.
    private bool Choose(string menuId, string optionId)
    {
        var context = MapMenuContext();
        var menu = context?.GameMenu;
        if (context == null || menu == null || menu.StringId != menuId || menu.MenuRepeatObjects.Count > 0)
            return false;

        var options = menu.MenuOptions.ToList();
        var index = options.FindIndex(option => option.IdString == optionId);
        if (index < 0 || !menu.GetMenuOptionConditionsHold(Game.Current, context, index) || !options[index].IsEnabled)
            return false;

        context.InvokeConsequence(index);
        return true;
    }

    /// <summary>The options stage lists the same call's result (CampaignOptionsManager.GetCharacterCreationCampaignOptions), and its toggle calls SetValue.</summary>
    public int SetCreationOption(string optionId, float value)
    {
        var found = CampaignOptionsManager.GetCharacterCreationCampaignOptions().Where(option => option.GetIdentifier() == optionId).ToList();
        foreach (var option in found)
            option.SetValue(value);
        return found.Count;
    }

    public bool StartMapTour(string planJson, out string message) => _mapTour.Start(planJson, out message);

    public string? MapTourEnd => _mapTour.EndReason;

    public LifeDeathFacts LifeDeathFacts =>
        Campaign.Current == null
            ? default
            : new LifeDeathFacts(CampaignOptions.IsLifeDeathCycleDisabled, _births, _oldAgeDeaths, Hero.AllAliveHeroes.Count(hero => hero.IsPregnant));

    // Autosave off for this process: the SaveHandler skips an autosave when the interval is -1 or the manager says disabled.
    private sealed class NoAutoSaveManager : ISaveManager
    {
        public int GetAutoSaveInterval() => -1;

        public bool IsAutoSaveDisabled() => true;

        public void OnSaveOver(bool isSuccessful, string newSaveGameName)
        {
        }
    }
}
