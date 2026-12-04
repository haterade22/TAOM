using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Migration;

/// <summary>
/// Binding-verification gate for TAOM's <b>auxiliary</b> reflection sites — the private/internal
/// engine fields, properties, and methods that TAOM resolves by string name at runtime (via
/// <c>AccessTools.Field/Method/Property</c> or <c>Type.GetField/GetMethod</c>) OUTSIDE of a Harmony
/// patch's target resolution. Those targets are not compiler-checked: a rename/move/removal in a
/// Bannerlord update makes the lookup return null, and the feature silently degrades at runtime
/// (the reflecting code logs-and-survives, so there is no crash to investigate).
///
/// Patch <c>TargetMethod()</c> / attribute targets are NOT duplicated here — they are already covered
/// by <see cref="HarmonyPatchBindingTests"/>. This suite covers the residue: private state accessed
/// from patch bodies, adapters, and services.
///
/// Each row is hand-catalogued (string reflection cannot be auto-discovered from IL) and documented
/// in docs/reference/taleworlds-api-snapshot/reflection-sites.md. Runtime-dynamic sites that resolve
/// a type from a live instance (<c>instance.GetType()</c>) are intentionally excluded — they cannot
/// be verified without a running game; they are listed in the catalogue under "not offline-verifiable".
/// </summary>
[TestClass]
public class ReflectionSiteBindingTests
{
    private static bool _gameLoaded;

    [ClassInitialize]
    public static void Init(TestContext _) => _gameLoaded = GameAssemblies.EnsureLoaded();

    // fullName, simpleName, member, kind (Field|Property|Method|Member|Constructor), sourceSite
    // A Constructor row's member is its parameter types' simple names, comma-separated.
    [DataTestMethod]
    [TestCategory("BindingVerification")]
    // --- CharacterAlert (CharacterAlertAdapter.cs, #1685) ---
    [DataRow("TaleWorlds.CampaignSystem.CampaignBehaviors.ViewDataTrackerCampaignBehavior", "ViewDataTrackerCampaignBehavior", "_isCharacterNotificationActive", "Field", "CharacterAlertAdapter.cs:17")]
    [DataRow("TaleWorlds.CampaignSystem.CampaignBehaviors.ViewDataTrackerCampaignBehavior", "ViewDataTrackerCampaignBehavior", "_numOfPerks", "Field", "CharacterAlertAdapter.cs:18")]
    // --- Target ladder: the engine's geography factor (Ladder/FortStanding.cs, #1688) ---
    [DataRow("TaleWorlds.CampaignSystem.GameComponents.DefaultSettlementValueModel", "DefaultSettlementValueModel", "GeographicalAdvantageForFaction", "Method", "FortStanding.cs:63")]
    // --- EquipPresets / inventory (InventoryScreenAdapter.cs) ---
    [DataRow("TaleWorlds.CampaignSystem.ViewModelCollection.Inventory.SPInventoryVM", "SPInventoryVM", "_currentCharacter", "Field", "InventoryScreenAdapter.cs:29")]
    [DataRow("TaleWorlds.CampaignSystem.ViewModelCollection.Inventory.SPInventoryVM", "SPInventoryVM", "_inventoryLogic", "Field", "InventoryScreenAdapter.cs:32")]
    [DataRow("TaleWorlds.MountAndBlade.DefaultBattleMissionAgentSpawnLogic", "DefaultBattleMissionAgentSpawnLogic", "_battleSize", "Field", "LargeBattleAdapter.cs:40")]
    // --- Kingdom colours follow the ruler's banner edit (BannerHeroAdapter.cs, #1297) ---
    [DataRow("TaleWorlds.CampaignSystem.Kingdom", "Kingdom", "<PrimaryBannerColor>k__BackingField", "Field", "BannerHeroAdapter.cs:40")]
    [DataRow("TaleWorlds.CampaignSystem.Kingdom", "Kingdom", "<SecondaryBannerColor>k__BackingField", "Field", "BannerHeroAdapter.cs:41")]
    // --- A hollow parent takes its registered XML twin as origin (HeroCharacterStateAdapter.cs, #1076) ---
    [DataRow("TaleWorlds.CampaignSystem.CharacterObject", "CharacterObject", "_originCharacter", "Field", "HeroCharacterStateAdapter.cs:13")]
    // --- QuickActions panel refresh after a batch transfer (InventoryVMAdapter.cs, #917) ---
    [DataRow("TaleWorlds.CampaignSystem.ViewModelCollection.Inventory.SPInventoryVM", "SPInventoryVM", "UpdateRightCharacter", "Method", "InventoryVMAdapter.cs:29")]
    [DataRow("TaleWorlds.CampaignSystem.ViewModelCollection.Inventory.SPInventoryVM", "SPInventoryVM", "RefreshInformationValues", "Method", "InventoryVMAdapter.cs:30")]
    // --- Telchar's Mark filter re-run (InventoryUpgradeScreen.cs, #875) ---
    [DataRow("TaleWorlds.CampaignSystem.ViewModelCollection.Inventory.SPInventoryVM", "SPInventoryVM", "UpdateFilteredStatusOfItem", "Method", "InventoryUpgradeScreen.cs:102")]
    // --- Loremaster's Line skill marker (LoremastersLineSkillAccess.cs, #877) ---
    [DataRow("TaleWorlds.CampaignSystem.ViewModelCollection.CharacterDeveloper.SkillVM", "SkillVM", "_heroItem", "Field", "LoremastersLineSkillAccess.cs:40")]
    // --- CompanionTactics formation-preset overlay (OOBOverlayService.cs) ---
    [DataRow("TaleWorlds.MountAndBlade.GauntletUI.Mission.Singleplayer.MissionGauntletOrderOfBattleUIHandler", "MissionGauntletOrderOfBattleUIHandler", "_isActive", "Field", "OOBOverlayService.cs:64")]
    [DataRow("TaleWorlds.MountAndBlade.GauntletUI.Mission.Singleplayer.MissionGauntletOrderOfBattleUIHandler", "MissionGauntletOrderOfBattleUIHandler", "_dataSource", "Field", "OOBOverlayService.cs:65")]
    // --- CompanionTactics role tooltips (RoleTooltipDecorator.cs) + manual patch (ManualPatchApplicator.cs) ---
    [DataRow("TaleWorlds.CampaignSystem.ViewModelCollection.Party.PartyCharacterVM", "PartyCharacterVM", "TypeIconData", "Property", "RoleTooltipDecorator.cs:41")]
    [DataRow("TaleWorlds.MountAndBlade.ViewModelCollection.OrderOfBattle.OrderOfBattleHeroItemVM", "OrderOfBattleHeroItemVM", "_cachedTooltipProperties", "Field", "RoleTooltipDecorator.cs:42")]
    [DataRow("TaleWorlds.MountAndBlade.ViewModelCollection.OrderOfBattle.OrderOfBattleHeroItemVM", "OrderOfBattleHeroItemVM", "GetCaptainTooltip", "Method", "ManualPatchApplicator.cs:85 (manual patch)")]
    // --- Realms encyclopedia Titles page (TitleEncyclopediaPagePatch.cs) ---
    [DataRow("TaleWorlds.CampaignSystem.Encyclopedia.EncyclopediaPage", "EncyclopediaPage", "_identifierTypes", "Field", "TitleEncyclopediaPagePatch.cs:28")]
    [DataRow("TaleWorlds.CampaignSystem.Encyclopedia.EncyclopediaManager", "EncyclopediaManager", "_pages", "Field", "TitleEncyclopediaPagePatch.cs:29")]
    // --- Realms house banners, patches applied by hand (HouseBanners.cs, #1320) ---
    [DataRow("SandBox.View.Map.Visuals.MobilePartyVisual", "MobilePartyVisual", "RefreshPartyIcon", "Method", "HouseBanners.cs:71")]
    [DataRow("SandBox.View.Map.Visuals.MobilePartyVisual", "MobilePartyVisual", "AddTentEntityForParty", "Method", "HouseBanners.cs:73")]
    [DataRow("SandBox.ViewModelCollection.Nameplate.SettlementNameplatePartyMarkerItemVM", "SettlementNameplatePartyMarkerItemVM", "MobileParty", "Constructor", "HouseBanners.cs:76")]
    [DataRow("TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Pages.EncyclopediaClanPageVM", "EncyclopediaClanPageVM", "Refresh", "Method", "HouseBanners.cs:81")]
    [DataRow("TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Items.EncyclopediaFactionVM", "EncyclopediaFactionVM", "IFaction", "Constructor", "HouseBanners.cs:83")]
    [DataRow("SandBox.GauntletUI.BannerEditor.GauntletBannerEditorScreen", "GauntletBannerEditorScreen", "BannerEditorState", "Constructor", "HouseBanners.cs:87")]
    // --- Map tour: the zoom and the tilt of the map camera have protected setters only (MapTourHost.cs, #1709) ---
    [DataRow("SandBox.View.Map.MapCameraView", "MapCameraView", "set_TargetCameraDistance", "Method", "MapTourHost.cs:23")]
    [DataRow("SandBox.View.Map.MapCameraView", "MapCameraView", "set_AdditionalElevation", "Method", "MapTourHost.cs:24")]
    // --- CharacterCreation narrative mount guard, Patch20 prefix (CharacterCreationCampaignBehavior_GetYouthMenuArgs_Patch.cs) ---
    [DataRow("SandBox.GauntletUI.CharacterCreation.CharacterCreationNarrativeStageView", "CharacterCreationNarrativeStageView", "SpawnNonHumanNarrativeMenuCharacter", "Method", "CharacterCreationCampaignBehavior_GetYouthMenuArgs_Patch.cs:154 (TargetMethod)")]
    [DataRow("SandBox.GauntletUI.CharacterCreation.CharacterCreationNarrativeStageView", "CharacterCreationNarrativeStageView", "_characterScene", "Field", "CharacterCreationCampaignBehavior_GetYouthMenuArgs_Patch.cs:158 (____characterScene)")]
    // --- CharacterCreation race selector (FaceGenRaceSelectorRebuilder.cs) ---
    [DataRow("TaleWorlds.MountAndBlade.ViewModelCollection.FaceGenerator.FaceGenVM", "FaceGenVM", "_selectedRace", "Field", "FaceGenRaceSelectorRebuilder.cs:208")]
    // --- SelectorVM<T> backing fields (FaceGen + CustomBattles commander selector) ---
    [DataRow("TaleWorlds.Core.ViewModelCollection.Selector.SelectorVM`1", "SelectorVM`1", "_selectedIndex", "Field", "FaceGenRaceSelectorRebuilder.cs:211")]
    [DataRow("TaleWorlds.Core.ViewModelCollection.Selector.SelectorVM`1", "SelectorVM`1", "_selectedItem", "Field", "FaceGenRaceSelectorRebuilder.cs:212")]
    [DataRow("TaleWorlds.Core.ViewModelCollection.Selector.SelectorVM`1", "SelectorVM`1", "_onChange", "Field", "FaceGenRaceSelectorRebuilder.cs:213 / CommanderSelectorRebuilder.cs:21")]
    // --- CustomBattles faction injection (CustomBattleSideVM_Constructor_Patch.cs) ---
    [DataRow("TaleWorlds.MountAndBlade.CustomBattle.CustomBattleSideVM", "CustomBattleSideVM", "OnCultureSelection", "Method", "CustomBattleSideVM_Constructor_Patch.cs:24")]
    [DataRow("TaleWorlds.MountAndBlade.Agent", "Agent", "SetMountAgent", "Method", "Agent_Die_SpiderDismount_Patch.cs:35 (Patch47)")]
    [DataRow("TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement.Categories.ClanPartiesVM", "ClanPartiesVM", "OnPartySelection", "Method", "RefugeClanScreenPatch.cs:45")]
    // --- AdvancedCombat custom attacks (CustomAttacksUtils.cs) ---
    [DataRow("TaleWorlds.MountAndBlade.Mission", "Mission", "RegisterBlow", "Method", "CustomAttacksUtils.cs:62")]
    // --- MissionPerf tick profiler: the private wait it times at its call site (MissionTickProfilerInstaller.cs) ---
    [DataRow("TaleWorlds.MountAndBlade.Mission", "Mission", "WaitTickCompletion", "Method", "MissionTickProfilerInstaller.cs:31,54")]
    // --- MissionPerf attribution: the protected internal script tick it binds and swaps (MissionAttributionInstaller.cs) ---
    [DataRow("TaleWorlds.Engine.ScriptComponentBehavior", "ScriptComponentBehavior", "OnTick", "Method", "MissionAttributionInstaller.cs:35,66")]
    // --- Agent capacity: the private cache behind MaxNumberOfAgentsForMission is cleared after the native write; the exit box detaches the engine watchdog (AgentCapacityEnvironmentAdapter.cs) ---
    [DataRow("TaleWorlds.MountAndBlade.DefaultBattleMissionAgentSpawnLogic", "DefaultBattleMissionAgentSpawnLogic", "_maxNumberOfAgentsForMissionCache", "Field", "AgentCapacityEnvironmentAdapter.cs:17")]
    [DataRow("TaleWorlds.Engine.Utilities", "Utilities", "DetachWatchdog", "Method", "AgentCapacityEnvironmentAdapter.cs:18")]
    // --- MapPerf map profiler: the TickEvent listener walk (TickEventListenerWalker.cs) ---
    [DataRow("TaleWorlds.CampaignSystem.MbEvent`1", "MbEvent`1", "_nonSerializedListenerList", "Field", "TickEventListenerWalker.cs:47")]
    [DataRow("TaleWorlds.CampaignSystem.MbEvent`1+EventHandlerRec`1", "EventHandlerRec`1", "Next", "Field", "TickEventListenerWalker.cs:51")]
    [DataRow("TaleWorlds.CampaignSystem.MbEvent`1+EventHandlerRec`1", "EventHandlerRec`1", "<Action>k__BackingField", "Field", "TickEventListenerWalker.cs:54")]
    [DataRow("TaleWorlds.CampaignSystem.MbEvent`1+EventHandlerRec`1", "EventHandlerRec`1", "<Owner>k__BackingField", "Field", "TickEventListenerWalker.cs:57")]
    // --- ShaderPrecompilation 1.4.7 headless-battle deployment-NRE guard (ShaderPrecompilePlayerAgentGuard.cs) ---
    [DataRow("TaleWorlds.MountAndBlade.Mission", "Mission", "_initialPlayerAgent", "Field", "ShaderPrecompilePlayerAgentGuard.cs:44")]
    // --- Culture Doctrine / Fell Foes: the team AI's current tactic, read for the horse-stand flag (TeamTacticProbe.cs) ---
    [DataRow("TaleWorlds.MountAndBlade.TeamAIComponent", "TeamAIComponent", "_currentTactic", "Field", "TeamTacticProbe.cs:30")]
    // --- BannerColorPersistence banner-paste (BannerEditorView_OnTick_Patch.cs) ---
    [DataRow("SandBox.GauntletUI.BannerEditor.BannerEditorView", "BannerEditorView", "RefreshShieldAndCharacter", "Method", "BannerEditorView_OnTick_Patch.cs:23")]
    // --- Layered banner editor: the view's refresh callback it calls after each edit (TaomBannerEditorVM.cs) ---
    [DataRow("TaleWorlds.CampaignSystem.ViewModelCollection.BannerEditorVM", "BannerEditorVM", "_refresh", "Field", "TaomBannerEditorVM.cs:39")]
    // --- SpecialResources transactional spend (PartyScreenLogic_AddCommand_Patch.cs) ---
    [DataRow("TaleWorlds.CampaignSystem.Party.PartyScreenLogic+PartyCommand", "PartyCommand", "TotalNumber", "Member", "PartyScreenLogic_AddCommand_Patch.cs:117")]
    // --- SpecialResources encyclopedia troop badge (EncyclopediaUnitBadgeMixin.cs, #590) ---
    [DataRow("TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Items.EncyclopediaUnitVM", "EncyclopediaUnitVM", "_character", "Field", "EncyclopediaUnitBadgeMixin.cs:32")]
    [DataRow("TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Items.EncyclopediaUnitVM", "EncyclopediaUnitVM", "_character", "Field", "EncyclopediaUnitRoleCodeMixin.cs:35")]
    // --- BattleHud crosshair plate: the soldier whose name the engine shows (MissionAgentStatusBattleHudMixin.Crosshair.cs, #1722) ---
    [DataRow("TaleWorlds.MountAndBlade.ViewModelCollection.Missions.Interaction.AgentInteractionInterfaceVM", "AgentInteractionInterfaceVM", "_currentFocusedObject", "Field", "MissionAgentStatusBattleHudMixin.Crosshair.cs:42")]
    // --- Battle HUD effect feed (#1746): the kill feed handler's view model, for the line when the player starts an effect ---
    [DataRow("TaleWorlds.MountAndBlade.GauntletUI.Mission.Singleplayer.MissionGauntletKillNotificationSingleplayerUIHandler", "MissionGauntletKillNotificationSingleplayerUIHandler", "_dataSource", "Field", "EffectFeedAdapter.cs:30")]
    // --- EditorCacheRebuild distance-cache reflection web (NavigationCacheAdapter.cs) ---
    [DataRow("TaleWorlds.CampaignSystem.Map.DistanceCache.NavigationCache`1", "NavigationCache`1", "_settlementToSettlementDistanceWithLandRatio", "Field", "NavigationCacheAdapter.cs:71")]
    [DataRow("TaleWorlds.CampaignSystem.Map.DistanceCache.NavigationCache`1", "NavigationCache`1", "_fortificationNeighbors", "Field", "NavigationCacheAdapter.cs:73")]
    [DataRow("TaleWorlds.CampaignSystem.Map.DistanceCache.NavigationCache`1", "NavigationCache`1", "_navigationType", "Property", "NavigationCacheAdapter.cs:76")]
    [DataRow("TaleWorlds.CampaignSystem.Map.DistanceCache.NavigationCache`1", "NavigationCache`1", "GetAllRegisteredSettlements", "Method", "NavigationCacheAdapter.cs:79")]
    [DataRow("TaleWorlds.CampaignSystem.Map.DistanceCache.NavigationCache`1", "NavigationCache`1", "GetUpdatedSettlementsForNeighborDetection", "Method", "NavigationCacheAdapter.cs:81")]
    [DataRow("TaleWorlds.CampaignSystem.Map.DistanceCache.NavigationCache`1", "NavigationCache`1", "AddClosestEntrancePairBase", "Method", "NavigationCacheAdapter.cs:83")]
    [DataRow("TaleWorlds.CampaignSystem.Map.DistanceCache.NavigationCache`1", "NavigationCache`1", "AddNeighbor", "Method", "NavigationCacheAdapter.cs:85")]
    [DataRow("TaleWorlds.CampaignSystem.Map.DistanceCache.NavigationCache`1", "NavigationCache`1", "CheckBeingNeighbor", "Method", "NavigationCacheAdapter.cs:374")]
    [DataRow("TaleWorlds.CampaignSystem.Map.DistanceCache.NavigationCache`1", "NavigationCache`1", "GetCacheElement", "Method", "NavigationCacheAdapter.cs:388")]
    [DataRow("TaleWorlds.CampaignSystem.Map.DistanceCache.NavigationCache`1", "NavigationCache`1", "GetRealDistanceAndLandRatioBetweenSettlements", "Method", "NavigationCacheAdapter.cs:404")]
    [DataRow("TaleWorlds.CampaignSystem.Map.DistanceCache.NavigationCache`1", "NavigationCache`1", "SetSettlementToSettlementDistanceWithLandRatio", "Method", "NavigationCacheAdapter.cs:420")]
    [DataRow("TaleWorlds.CampaignSystem.Map.DistanceCache.NavigationCache`1", "NavigationCache`1", "GenerateClosestSettlementToFaceCache", "Method", "NavigationCacheAdapter.cs:104")]
    [DataRow("TaleWorlds.CampaignSystem.Map.DistanceCache.NavigationCache`1", "NavigationCache`1", "Serialize", "Method", "NavigationCacheAdapter.cs:110")]
    [DataRow("TaleWorlds.CampaignSystem.Map.DistanceCache.NavigationCache`1", "NavigationCache`1", "Deserialize", "Method", "NavigationCacheAdapter.cs:113")]
    [DataRow("TaleWorlds.CampaignSystem.Map.DistanceCache.NavigationCacheElement`1", "NavigationCacheElement`1", "Sort", "Method", "NavigationCacheAdapter.cs:101")]
    [DataRow("TaleWorlds.CampaignSystem.Map.DistanceCache.SandBoxNavigationCache", "SandBoxNavigationCache", "GetSceneXmlCrcValues", "Method", "NavigationCacheAdapter.cs:107")]
    // --- SettlementGuards patch-body reflection (patch TARGETS are auto-covered by HarmonyPatchBindingTests) ---
    [DataRow("SandBox.CampaignBehaviors.GuardsCampaignBehavior", "GuardsCampaignBehavior", "PrepareGuardAgentDataFromGarrison", "Method", "GuardsCampaignBehavior_TakeGuardAgentData_Patch.cs:32")]
    [DataRow("SandBox.CampaignBehaviors.GuardsCampaignBehavior", "GuardsCampaignBehavior", "_garrisonTroops", "Field", "GuardsCampaignBehavior_InitializeGarrisonCharacters_Patch.cs:33")]
    // --- Player Switcher (#514). The single load-bearing reflection site of the feature.
    // Campaign.PlayerDefaultFaction is internal, Clan.PlayerClan is a computed getter over it, and
    // ChangePlayerCharacterAction never updates it. Without this write the player clan pointer stays
    // on the abandoned character-creation clan, CharacterDeveloperVM throws enumerating its Heroes,
    // and KillCharacterAction's victim.Clan != Clan.PlayerClan guard stops that clan being destroyed.
    [DataRow("TaleWorlds.CampaignSystem.Campaign", "Campaign", "PlayerDefaultFaction", "Property", "PlayerIdentityAdapter.cs:35")]
    // --- Diplomacy Patch80 kingdom-vote deadlock (#547, #550): the members KingdomVoteDeadlockBinding
    // caches once in Initialize. Patch80KingdomVoteDeadlockBindingTests pins their shapes; these pin
    // existence. ExecuteDone is protected and is what seam D runs on a pre-concluded election.
    [DataRow("TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions.KingdomDecisionsVM", "KingdomDecisionsVM", "_examinedDecisionsSinceInit", "Field", "KingdomVoteDeadlockBinding.cs")]
    [DataRow("TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions.KingdomDecisionsVM", "KingdomDecisionsVM", "_shouldCheckForDecision", "Property", "KingdomVoteDeadlockBinding.cs")]
    [DataRow("TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions.ItemTypes.DecisionItemBaseVM", "DecisionItemBaseVM", "_decision", "Field", "KingdomVoteDeadlockBinding.cs")]
    [DataRow("TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions.ItemTypes.DecisionItemBaseVM", "DecisionItemBaseVM", "_onDecisionOver", "Field", "KingdomVoteDeadlockBinding.cs")]
    [DataRow("TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions.ItemTypes.DecisionItemBaseVM", "DecisionItemBaseVM", "ExecuteDone", "Method", "KingdomVoteDeadlockBinding.cs")]
    // --- BanditManagement hideout boss fight (#564): the three private fields Patch86_HideoutAmbushBossFight
    // injects as ____name parameters. HarmonyFieldInjectionNamingTests pins the underscore count; these pin
    // the members, and Patch86HideoutBossFightBindingTests pins their types.
    [DataRow("SandBox.Missions.MissionLogics.Hideout.HideoutAmbushMissionController", "HideoutAmbushMissionController", "_allEnemyTroops", "Field", "Patch86_HideoutAmbushBossFight.cs")]
    [DataRow("SandBox.Missions.MissionLogics.Hideout.HideoutAmbushMissionController", "HideoutAmbushMissionController", "_overriddenHideoutBossAgentOrigin", "Field", "Patch86_HideoutAmbushBossFight.cs")]
    [DataRow("SandBox.Missions.MissionLogics.Hideout.HideoutAmbushMissionController", "HideoutAmbushMissionController", "_allEnemyTroopTypesCache", "Field", "Patch86_HideoutAmbushBossFight.cs")]
    [DataRow("TaleWorlds.CampaignSystem.CampaignBehaviors.BanditSpawnCampaignBehavior", "BanditSpawnCampaignBehavior", "_hideouts", "Field", "Patch125_HideoutClanGuard.cs (____hideouts)")]
    // --- MonsterSize (#646): the size pass writes the private BodyLength setter, then recomputes the item's cached
    // Effectiveness. A missing setter leaves every sized mount at its item's placeholder 1.0x.
    [DataRow("TaleWorlds.Core.HorseComponent", "HorseComponent", "set_BodyLength", "Method", "MonsterSizeCatalogAdapter.cs:23")]
    [DataRow("TaleWorlds.Core.ItemObject", "ItemObject", "CalculateEffectiveness", "Method", "MonsterSizeCatalogAdapter.cs:28")]
    [DataRow("TaleWorlds.Core.ItemObject", "ItemObject", "set_Effectiveness", "Method", "MonsterSizeCatalogAdapter.cs:30")]
    // --- Arachnophobia Mode (#1110): the upgrade edge into a spider troop and the Custom Battle list both go through private setters. Missing: that route stays open, and the game start writes a fail line on taom.arachnophobia.apply.
    [DataRow("TaleWorlds.CampaignSystem.CharacterObject", "CharacterObject", "set_UpgradeTargets", "Method", "TroopMountCatalogAdapter.cs:21")]
    [DataRow("TaleWorlds.Core.BasicCharacterObject", "BasicCharacterObject", "set_IsObsolete", "Method", "TroopMountCatalogAdapter.cs:24")]
    // --- Seat of Seeing (S1): the return glide reads CameraElevation, whose setter is private (SeatScreenAdapter.cs). Missing: CameraElevation keeps the mouse's integral from the stay (MissionScreen:3051-3053, 3249-3251), so the glide's vertical angle starts from an unrelated value (4569), a visible jump.
    [DataRow("TaleWorlds.MountAndBlade.View.Screens.MissionScreen", "MissionScreen", "set_CameraElevation", "Method", "SeatScreenAdapter.cs:52")]
    // --- Seat of Seeing (S2): keep the order panel open reaches the panel's view model through the handler's protected _dataSource. Missing: the reopen cannot run, and the session writes a fail line on taom.seat-of-seeing.panel-reopened.
    [DataRow("TaleWorlds.MountAndBlade.GauntletUI.GauntletOrderUIHandler", "GauntletOrderUIHandler", "_dataSource", "Field", "OrderPanelAccess.cs:14")]
    // --- Seat of Seeing, order panel clicks: a click runs an order with the handler's own execution parameters (its focused formation and the order flag), as a number key does. Missing: the relay reports site-missing and runs no order.
    [DataRow("TaleWorlds.MountAndBlade.GauntletUI.GauntletOrderUIHandler", "GauntletOrderUIHandler", "GetVisualOrderExecutionParameters", "Method", "SeatScreenAdapter.cs:57")]
    // --- Seat of Seeing, the order panel's slowdown: releasing it clears the handler's protected _slowedDownMission with request 864. Missing: the release does nothing, and the battle stays slowed while the panel is held open.
    [DataRow("TaleWorlds.MountAndBlade.GauntletUI.GauntletOrderUIHandler", "GauntletOrderUIHandler", "_slowedDownMission", "Field", "SeatScreenAdapter.cs:392")]
    // --- Seat of Seeing, order panel clicks (Marshal's Word stage M7): the click shield and the relay read the view model a panel widget is bound to through GauntletView's private _viewModel. Missing: the shield falls back to the widget types, the relay is off, and the session writes a fail line on taom.seat-of-seeing.panel-click (reason=site).
    [DataRow("TaleWorlds.GauntletUI.Data.GauntletView", "GauntletView", "_viewModel", "Field", "SeatPanelRelay.cs:37")]
    // --- Seat of Seeing (S2), the field trial only: the focus step reads the handler's reference point (MissionFormationTargetSelectionHandler.cs:36) to see that the pointer reached it. Missing: the step reads NaN and fails.
    [DataRow("TaleWorlds.MountAndBlade.View.MissionViews.MissionFormationTargetSelectionHandler", "MissionFormationTargetSelectionHandler", "_centerOfScreen", "Field", "CommandTrialHost.Seat.cs:24, Patch140_FormationFocusPoint.cs:23")]
    // --- Seat of Seeing (S4): the order panel's transpiler finds the one read of Agent.IsPlayerControlled by its getter, and the classifier asks a view type whether it declares UpdateOverridenCamera. Each is a compile-checked nameof of a public member; a miss fails safe.
    [DataRow("TaleWorlds.MountAndBlade.Agent", "Agent", "get_IsPlayerControlled", "Method", "SeatOrderPanelGate.cs:21")]
    [DataRow("TaleWorlds.MountAndBlade.View.MissionViews.MissionView", "MissionView", "UpdateOverridenCamera", "Method", "SeatMissionClassifier.cs:72")]
    // --- Seat of Seeing (S2): the two equipment-view key ticks are skipped while seated, and each prefix clears the view's pending press and hold time through injected ____ parameters. Missing: Harmony refuses the prefix at apply time.
    [DataRow("TaleWorlds.MountAndBlade.GauntletUI.Mission.MissionGauntletMainAgentEquipmentControllerView", "MissionGauntletMainAgentEquipmentControllerView", "_prevDropKeyDown", "Field", "Patch140_EquipmentViewDropTick.cs:20")]
    [DataRow("TaleWorlds.MountAndBlade.GauntletUI.Mission.MissionGauntletMainAgentEquipmentControllerView", "MissionGauntletMainAgentEquipmentControllerView", "_dropHoldTime", "Field", "Patch140_EquipmentViewDropTick.cs:20")]
    [DataRow("TaleWorlds.MountAndBlade.GauntletUI.Mission.MissionGauntletMainAgentEquipmentControllerView", "MissionGauntletMainAgentEquipmentControllerView", "_prevEquipKeyDown", "Field", "Patch140_EquipmentViewEquipTick.cs:20")]
    [DataRow("TaleWorlds.MountAndBlade.GauntletUI.Mission.MissionGauntletMainAgentEquipmentControllerView", "MissionGauntletMainAgentEquipmentControllerView", "_equipHoldTime", "Field", "Patch140_EquipmentViewEquipTick.cs:20")]
    // --- Creature Bandits route A (#692): the weapon-state probe. Missing: route A is skipped for every creature.
    [DataRow("TaleWorlds.MountAndBlade.Agent", "Agent", "_primaryWieldedItemIndexPointer", "Field", "CreatureRouteAUnmount.cs:22")]
    // --- ArmourAcquisition: the gate marks heavy, elite, lord and named pieces NotMerchandise at every game init
    // through the private setter. A missing setter turns gating off for the game (logged as an error).
    [DataRow("TaleWorlds.Core.ItemObject", "ItemObject", "set_NotMerchandise", "Method", "ArmourItemCatalogAdapter.cs:20")]
    // --- CreatureSaddles (Patch154): the warg, dire wolf and spider rigs and their saddles get their own harness
    // family through the private setters. A missing setter keeps the data's family 1 (logged as an error).
    [DataRow("TaleWorlds.Core.Monster", "Monster", "set_FamilyType", "Method", "CreatureSaddleFamilyWriter.cs:19")]
    [DataRow("TaleWorlds.Core.ArmorComponent", "ArmorComponent", "set_FamilyType", "Method", "CreatureSaddleFamilyWriter.cs:22")]
    // --- FactionUI (#704): Kysaro's front end. Each missing member silently degrades one thing: the themed
    // fonts' glyphs are not drawn, vanilla retries menu mode every frame on the main menu, the face
    // generator skips its fade-in, the backstory Random button presses nothing.
    [DataRow("TaleWorlds.TwoDimension.SpriteCategory", "SpriteCategory", "set_IsLoaded", "Method", "FrontEndResourceAdapter.cs:27")]
    [DataRow("TaleWorlds.MountAndBlade.MBMusicManager", "MBMusicManager", "DeactivateMenuMode", "Method", "MenuMusicAdapter.cs:15")]
    [DataRow("TaleWorlds.MountAndBlade.MBMusicManager", "MBMusicManager", "set_CurrentMode", "Method", "MenuMusicAdapter.cs:12")]
    [DataRow("TaleWorlds.MountAndBlade.ViewModelCollection.FaceGenerator.FaceGenVM", "FaceGenVM", "_faceGeneratorScreen", "Field", "CharacterCreationWidgets.cs:44")]
    [DataRow("TaleWorlds.GauntletUI.BaseTypes.ButtonWidget", "ButtonWidget", "HandleClick", "Method", "NarrativeRandomButton.cs:22")]
    // #1545: a half-built themed movie whose Release threw leaves the layer's list here; missing, the layer
    // releases it again at teardown and throws.
    [DataRow("TaleWorlds.Engine.GauntletUI.GauntletLayer", "GauntletLayer", "_movieIdentifiers", "Field", "GauntletLayerLoadMoviePatch.cs:100")]
    // #1712 (Patch189): the loading window's sprite category, injected as ____sploadingCategory. Missing: the category
    // does not apply, and the engine loads the two loading sheets (170 MB) by itself and keeps them.
    [DataRow("TaleWorlds.MountAndBlade.GauntletUI.GauntletDefaultLoadingWindowManager", "GauntletDefaultLoadingWindowManager", "_sploadingCategory", "Field", "Patch189_LoadingPictureLoad.cs:22")]
    // #1728 (Patch191): the helmet fit budget transpiler finds the one MetaMesh.UseHeadBoneFaceGenScaling call in MissionScreen.OnEquipItemsFromSpawnEquipment.
    [DataRow("TaleWorlds.Engine.MetaMesh", "MetaMesh", "UseHeadBoneFaceGenScaling", "Method", "HelmetFitGate.cs:118")]
    // --- LoadTimeStamps (plan 040): the [Lifecycle] listener swap walks MbEvent's private listener records and
    // sets their private Action. Missing: per-handler timing is off for the session, dispatch totals only.
    [DataRow("TaleWorlds.CampaignSystem.MbEvent`1", "MbEvent`1", "_nonSerializedListenerList", "Field", "CampaignListenerAdapter.cs")]
    [DataRow("TaleWorlds.CampaignSystem.MbEvent`1+EventHandlerRec`1", "EventHandlerRec`1", "Next", "Field", "CampaignListenerAdapter.cs")]
    [DataRow("TaleWorlds.CampaignSystem.MbEvent`1+EventHandlerRec`1", "EventHandlerRec`1", "Action", "Property", "CampaignListenerAdapter.cs")]
    [DataRow("TaleWorlds.CampaignSystem.MbEvent`1+EventHandlerRec`1", "EventHandlerRec`1", "set_Action", "Method", "CampaignListenerAdapter.cs")]
    [DataRow("TaleWorlds.CampaignSystem.MbEvent`1+EventHandlerRec`1", "EventHandlerRec`1", "Owner", "Property", "CampaignListenerAdapter.cs")]
    [DataRow("TaleWorlds.CampaignSystem.MbEvent`2", "MbEvent`2", "_nonSerializedListenerList", "Field", "CampaignListenerAdapter.cs")]
    [DataRow("TaleWorlds.CampaignSystem.MbEvent`2+EventHandlerRec`2", "EventHandlerRec`2", "Next", "Field", "CampaignListenerAdapter.cs")]
    [DataRow("TaleWorlds.CampaignSystem.MbEvent`2+EventHandlerRec`2", "EventHandlerRec`2", "Action", "Property", "CampaignListenerAdapter.cs")]
    [DataRow("TaleWorlds.CampaignSystem.MbEvent`2+EventHandlerRec`2", "EventHandlerRec`2", "set_Action", "Method", "CampaignListenerAdapter.cs")]
    [DataRow("TaleWorlds.CampaignSystem.MbEvent`2+EventHandlerRec`2", "EventHandlerRec`2", "Owner", "Property", "CampaignListenerAdapter.cs")]
    // --- XmlMerge (plan 042): the fast path loads each file through the engine's private loader. A miss turns the fast
    // path off for the session (logged at start); every module XML merge then runs the engine's own code.
    [DataRow("TaleWorlds.ObjectSystem.MBObjectManager", "MBObjectManager", "CreateDocumentFromXmlFile", "Method", "XmlMergeEngineAdapter.cs:53")]
    // --- TournamentRewards (Patch96): the prize the player picks at Join is written through the private setter.
    // Missing: a warning per Join and the advertised prize stands, though the dialog promised the pick.
    [DataRow("TaleWorlds.CampaignSystem.TournamentGames.TournamentGame", "TournamentGame", "set_Prize", "Method", "TournamentJoinAdapter.cs:18")]
    // --- CreatureSiegeRole: a siege tower's navmesh id start is a protected field, read through AccessTools.FieldRefAccess.
    // A miss binds nothing (fail-soft): every tower then reads as having no navmesh (start 0) and the role rules skip it with a named warning.
    [DataRow("TaleWorlds.MountAndBlade.MissionObject", "MissionObject", "DynamicNavmeshIdStart", "Field", "CreatureSiegeMissionAdapter.cs:227")]
    // --- Dependencies foundation probes, resolved by string through Type.GetMethod. A GetActiveModules
    // miss sends IncompatibleModDetector to a directory scan but makes CoopPresence read co-op as absent
    // (a live co-op session then desyncs); a FromParametersFile miss leaves the game version undetected.
    [DataRow("TaleWorlds.ModuleManager.ModuleHelper", "ModuleHelper", "GetActiveModules", "Method", "IncompatibleModDetector.cs:226")]
    [DataRow("TaleWorlds.Library.ApplicationVersion", "ApplicationVersion", "FromParametersFile", "Method", "VersionProbe.cs:78")]
    // --- NameplateCull (Patch104): the three private fields the adapter binds with AccessTools.FieldRefAccess.
    // A miss makes Initialize return a reason, the cull stays off and the vanilla nameplate update runs (one WARNING line).
    [DataRow("SandBox.ViewModelCollection.Nameplate.SettlementNameplatesVM", "SettlementNameplatesVM", "_mapCamera", "Field", "NameplateCullAdapter.cs:49")]
    [DataRow("SandBox.ViewModelCollection.Nameplate.SettlementNameplateVM", "SettlementNameplateVM", "_bindIsVisibleOnMap", "Field", "NameplateCullAdapter.cs:50")]
    [DataRow("SandBox.ViewModelCollection.Nameplate.SettlementNameplateVM", "SettlementNameplateVM", "_worldPos", "Field", "NameplateCullAdapter.cs:51")]
    // --- MissionTickGuard (Patch91b): the private agent-tick flag, read and written through AccessTools.FieldRefAccess.
    // A miss leaves the recovery off with one WARNING line; a mission-tick throw can then still freeze the game, as before.
    [DataRow("TaleWorlds.MountAndBlade.Mission", "Mission", "tickCompleted", "Field", "Patch91b_MissionTickRecovery.cs:31")]
    // --- HiddenHosts (Patch105): four protected bind fields of the party nameplate, read and written through AccessTools.FieldRefAccess.
    // A miss leaves the bind null: the nameplate prefix reports it once, does nothing, and vanilla counts show.
    [DataRow("SandBox.ViewModelCollection.Nameplate.PartyNameplateVM", "PartyNameplateVM", "_countBind", "Field", "PartyNameplateVM_RefreshBinding_HiddenHosts_Patch.cs:26")]
    [DataRow("SandBox.ViewModelCollection.Nameplate.PartyNameplateVM", "PartyNameplateVM", "_extraInfoTextBind", "Field", "PartyNameplateVM_RefreshBinding_HiddenHosts_Patch.cs:27")]
    [DataRow("SandBox.ViewModelCollection.Nameplate.PartyNameplateVM", "PartyNameplateVM", "_fullNameBind", "Field", "PartyNameplateVM_RefreshBinding_HiddenHosts_Patch.cs:28")]
    [DataRow("SandBox.ViewModelCollection.Nameplate.PartyNameplateVM", "PartyNameplateVM", "_isVisibleOnMapBind", "Field", "PartyNameplateVM_RefreshBinding_HiddenHosts_Patch.cs:29")]
    // --- HiddenHosts tooltips (Patch105): the two protected fields of the tooltip base view model that name the subject a
    // tooltip was opened for, read through AccessTools.FieldRefAccess by the OnPeriodicRefresh bracket.
    // A miss leaves the bind null: the bracket reports it once and opens no frame, and the periodic refresh shows vanilla counts.
    [DataRow("TaleWorlds.Library.TooltipBaseVM", "TooltipBaseVM", "_invokedType", "Field", "PropertyBasedTooltipVM_OnPeriodicRefresh_HiddenHosts_Patch.cs:23")]
    [DataRow("TaleWorlds.Library.TooltipBaseVM", "TooltipBaseVM", "_invokedArgs", "Field", "PropertyBasedTooltipVM_OnPeriodicRefresh_HiddenHosts_Patch.cs:24")]
    // --- MissionStartGuard (Patch103): the six start calls the transpiler swaps, found by AccessTools.Method at install.
    // A miss makes AccessTools.Method return null; Rewrite's fit check rejects the null target, so Mission.AfterStart stays vanilla.
    [DataRow("TaleWorlds.MountAndBlade.MBSubModuleBase", "MBSubModuleBase", "OnBeforeMissionBehaviorInitialize", "Method", "MissionStartGuardSwaps.cs:23")]
    [DataRow("TaleWorlds.MountAndBlade.MissionBehavior", "MissionBehavior", "OnBehaviorInitialize", "Method", "MissionStartGuardSwaps.cs:24")]
    [DataRow("TaleWorlds.MountAndBlade.MBSubModuleBase", "MBSubModuleBase", "OnMissionBehaviorInitialize", "Method", "MissionStartGuardSwaps.cs:25")]
    [DataRow("TaleWorlds.MountAndBlade.MissionBehavior", "MissionBehavior", "EarlyStart", "Method", "MissionStartGuardSwaps.cs:26")]
    [DataRow("TaleWorlds.MountAndBlade.MissionBehavior", "MissionBehavior", "AfterStart", "Method", "MissionStartGuardSwaps.cs:27")]
    [DataRow("TaleWorlds.MountAndBlade.MissionObject", "MissionObject", "AfterMissionStart", "Method", "MissionStartGuardSwaps.cs:28")]
    // --- CastleRecruitment (#886): the private CheckRecruiting bound once per campaign to a closed delegate.
    // A miss logs one warning per session launch and the hourly in-castle top-up stops; lords still recruit
    // on entry through vanilla's OnBeforeSettlementEntered.
    [DataRow("TaleWorlds.CampaignSystem.CampaignBehaviors.RecruitmentCampaignBehavior", "RecruitmentCampaignBehavior", "CheckRecruiting", "Method", "CastleAiRecruitDispatcher.cs:42")]
    // --- RedArrow (Patch115): the private text the army-management row shows for a refusal, rewritten by a postfix through
    // AccessTools.FieldRefAccess. A miss logs once in Prepare and skips both Red Arrow patches, so vanilla's siege block stays.
    [DataRow("TaleWorlds.CampaignSystem.ViewModelCollection.ArmyManagement.ArmyManagementItemVM", "ArmyManagementItemVM", "_eligibilityReason", "Field", "ArmyManagementItemVM_UpdateEligibility_RedArrow_Patch.cs:30")]
    // --- BanditVoices (Patch122, #900): vanilla's private record of the bandit parties the player has met, read through
    // AccessTools.FieldRefAccess typed as object and read as the non-generic IDictionary (its value type is a private nested enum). A miss logs one
    // warning and every first-meeting read answers false, so the clan greetings stay off and vanilla's text stands.
    [DataRow("TaleWorlds.CampaignSystem.CampaignBehaviors.BanditInteractionsCampaignBehavior", "BanditInteractionsCampaignBehavior", "_interactedBandits", "Field", "BanditEncounterTextAdapter.cs:57")]
    // --- Quest Log Fast Open (#854): the replay of the private PopulateQuestLog for a finished quest built on demand.
    // A miss makes Bind return a reason, the quest log is never deferred and vanilla builds every quest at open.
    [DataRow("TaleWorlds.CampaignSystem.ViewModelCollection.Quests.QuestItemVM", "QuestItemVM", "PopulateQuestLog", "Method", "QuestJournalAdapter.cs:30")]
    // The guard check resolves QuestsVM.SetSelectedItem by name too; a miss reads as the SetSelectedItem patch not attached.
    [DataRow("TaleWorlds.CampaignSystem.ViewModelCollection.Quests.QuestsVM", "QuestsVM", "SetSelectedItem", "Method", "QuestJournalAdapter.cs:39")]
    // --- Marshal's Word (9.4): vanilla's sticky Advance point, set invalid after each answer the thrower stand moved. Missing: Forget throws, the postfix latches its fault and the stand is off for the mission.
    [DataRow("TaleWorlds.MountAndBlade.MovementOrder", "MovementOrder", "_engageTargetPositionCache", "Field", "MarshalEngagePoint.cs:17")]
    // --- The Long Defeat gate repair (#1079, phase 3 Slice 5, D17): vanilla's own mission reset, protected internal, called by name on a gate the Mission has disabled. Missing: no gate is repaired and gate-repair fails.
    [DataRow("TaleWorlds.MountAndBlade.CastleGate", "CastleGate", "OnMissionReset", "Method", "LongDefeatBattlefieldAdapter.Gates.cs:46")]
    // --- The Long Defeat engine restore (#1160): vanilla's own mission resets of a tower and a ram, protected internal, called by name on an engine the Mission disabled when it fell. Missing: that engine stays
    // destroyed for the rest of the run, and engine-restore fails with problem=<Type>.OnMissionReset_was_not_found.
    [DataRow("TaleWorlds.MountAndBlade.SiegeTower", "SiegeTower", "OnMissionReset", "Method", "LongDefeatBattlefieldAdapter.Engines.cs:146")]
    [DataRow("TaleWorlds.MountAndBlade.BatteringRam", "BatteringRam", "OnMissionReset", "Method", "LongDefeatBattlefieldAdapter.Engines.cs:147")]
    // The tower state a reset in the middle of a mission leaves unlike the boot, set back after the reset and read by engine-restore: the ladder queues (private field, AccessTools.FieldRefAccess), the
    // active wait point (protected field) and the wait points (protected property, read through its getter). Missing: one warning, the restored tower keeps its queues on and its upper wait point, and
    // engine-restore fails with ladders and wait.
    [DataRow("TaleWorlds.MountAndBlade.SiegeTower", "SiegeTower", "_queueManagers", "Field", "LongDefeatBattlefieldAdapter.Engines.cs:148")]
    [DataRow("TaleWorlds.MountAndBlade.UsableMachine", "UsableMachine", "ActiveWaitStandingPoint", "Field", "LongDefeatBattlefieldAdapter.Engines.cs:149")]
    [DataRow("TaleWorlds.MountAndBlade.UsableMachine", "UsableMachine", "WaitStandingPoints", "Property", "LongDefeatBattlefieldAdapter.Engines.cs:150")]
    // --- Siege Retreat Loot (Patch146, #1121): vanilla's private casualty-loot step, called by name when a defender's assault ends by attacker retreat. Missing: the adapter answers false, the service logs an error and the retreat gives no loot, as in vanilla.
    [DataRow("TaleWorlds.CampaignSystem.MapEvents.MapEvent", "MapEvent", "LootDefeatedPartyCasualties", "Method", "SiegeRetreatLootAdapter.cs:28")]
    // --- Hall Seats (Patch148): the lord the player asked to see from the settlement overlay, read so that lord always spawns in the lord's hall. Missing: the field ref is null and that lord is ranked like any other.
    [DataRow("SandBox.Conversation.MissionLogics.MissionConversationLogic", "MissionConversationLogic", "_teleportNearCharacter", "Field", "HallSeatsAdapter.cs:156")]
    // --- Hall Seats (Patch148): the machines vanilla has already marked used, so the seat count skips them. Missing: the field ref is null, the adapter reads no hall and every lord spawns as in vanilla.
    [DataRow("SandBox.Missions.MissionLogics.MissionAgentHandler", "MissionAgentHandler", "_usedSpawnPoints", "Field", "HallSeatsAdapter.cs:143")]
    // --- Encounter Lines (Patch149): vanilla's private records of the caravans and villager parties the player has met, read as
    // the non-generic IDictionary (their value type is a private nested enum). A miss logs one warning and every first-meeting read
    // answers false, so the caravan and villager greetings stay vanilla.
    [DataRow("TaleWorlds.CampaignSystem.CampaignBehaviors.CaravansCampaignBehavior", "CaravansCampaignBehavior", "_interactedCaravans", "Field", "EncounterLinesAdapter.cs:34")]
    [DataRow("Helpers.PartyScreenHelper", "PartyScreenHelper", "GetRosterWithAllGameTroops", "Method", "CheatWorldAdapter.cs:149")]
    // --- Half-finished encounter repair (HalfFinishedEncounterAdapter.cs, Patch170): the load step the event missed ---
    [DataRow("TaleWorlds.CampaignSystem.MapEvents.MapEventComponent", "MapEventComponent", "AfterLoad", "Method", "HalfFinishedEncounterAdapter.cs:18")]
    // --- Orphaned AI battle sweep (HalfFinishedEncounterAdapter.FinishEvent): the component step the crash skipped ---
    [DataRow("TaleWorlds.CampaignSystem.MapEvents.MapEventComponent", "MapEventComponent", "FinalizeComponent", "Method", "HalfFinishedEncounterAdapter.cs:19")]
    // --- Orphaned AI battle sweep (StrandedPartyAdapter.Release): the side reference a throwing setter left behind ---
    [DataRow("TaleWorlds.CampaignSystem.Party.PartyBase", "PartyBase", "_mapEventSide", "Field", "StrandedPartyAdapter.cs:55")]
    // --- Stuck save guard (PendingSaveAdapter.cs, Patch186, #1695): one missing member turns the guard off ---
    [DataRow("TaleWorlds.CampaignSystem.SaveHandler", "SaveHandler", "_saveStep", "Field", "PendingSaveAdapter.cs:18")]
    [DataRow("TaleWorlds.CampaignSystem.SaveHandler", "SaveHandler", "OnSaveCompleted", "Method", "PendingSaveAdapter.cs:19")]
    [DataRow("TaleWorlds.Core.Game", "Game", "_currentActiveSaveData", "Field", "PendingSaveAdapter.cs:20")]
    [DataRow("TaleWorlds.SaveSystem.Save.SaveOutput", "SaveOutput", "_continuingTask", "Field", "PendingSaveAdapter.cs:21")]
    // --- Save slimming (StanceStoreAdapter.cs, SaveProbeAdapter.cs, Patch190, #1713): one missing member turns the filter off and saves are ordinary ---
    [DataRow("TaleWorlds.CampaignSystem.FactionManager", "FactionManager", "_stances", "Field", "StanceStoreAdapter.cs:27")]
    [DataRow("TaleWorlds.CampaignSystem.FactionManagerStancesData", "FactionManagerStancesData", "_stances", "Field", "StanceStoreAdapter.cs:28")]
    [DataRow("TaleWorlds.CampaignSystem.StanceLink", "StanceLink", "_dailyTributeFrom1To2", "Field", "StanceStoreAdapter.cs:29")]
    [DataRow("TaleWorlds.Core.MBSaveLoad", "MBSaveLoad", "set_ActiveSaveSlotName", "Method", "SaveProbeAdapter.cs:15")]
    [DataRow("TaleWorlds.CampaignSystem.CampaignBehaviors.VillagerCampaignBehavior", "VillagerCampaignBehavior", "_interactedVillagers", "Field", "EncounterLinesAdapter.cs:35")]
    // The text seam's three ConversationManager fields, bound once in Initialize. A miss logs one warning and the surrender and
    // hideout boss lines stay vanilla.
    [DataRow("TaleWorlds.CampaignSystem.Conversation.ConversationManager", "ConversationManager", "_sentences", "Field", "EncounterSentenceTextPatch.cs:39")]
    [DataRow("TaleWorlds.CampaignSystem.Conversation.ConversationManager", "ConversationManager", "_currentSentence", "Field", "EncounterSentenceTextPatch.cs:40")]
    [DataRow("TaleWorlds.CampaignSystem.Conversation.ConversationManager", "ConversationManager", "_currentSentenceText", "Field", "EncounterSentenceTextPatch.cs:41")]
    // --- Team Practice (Patch174, #1528): the practice controller's teams and alive count, and the Training Master's reward condition ---
    [DataRow("SandBox.Missions.MissionLogics.Arena.ArenaPracticeFightMissionController", "ArenaPracticeFightMissionController", "_AIParticipantTeams", "Field", "TeamPracticeAccess.cs:29")]
    [DataRow("SandBox.Missions.MissionLogics.Arena.ArenaPracticeFightMissionController", "ArenaPracticeFightMissionController", "_aliveOpponentCount", "Field", "TeamPracticeAccess.cs:31")]
    [DataRow("SandBox.CampaignBehaviors.ArenaMasterCampaignBehavior", "ArenaMasterCampaignBehavior", "conversation_arena_practice_fight_explain_reward_on_condition", "Method", "TeamPracticeDialogBehavior.cs:28")]
    [DataRow("SandBox.ViewModelCollection.Missions.MissionArenaPracticeFightVM", "MissionArenaPracticeFightVM", "_practiceMissionController", "Field", "MissionArenaPracticeFightVM_Tick_TeamPractice_Patch.cs:26")]
    // --- Training Waves (ArenaPracticeControllerAccess.cs, #1529): the four private members of the practice controller that the wave fight reaches. Missing: a binding returns false and the wave refunds the stake.
    [DataRow("SandBox.Missions.MissionLogics.Arena.ArenaPracticeFightMissionController", "ArenaPracticeFightMissionController", "_participantAgents", "Field", "ArenaPracticeControllerAccess.cs:19")]
    [DataRow("SandBox.Missions.MissionLogics.Arena.ArenaPracticeFightMissionController", "ArenaPracticeFightMissionController", "_spawnedOpponentAgentCount", "Field", "ArenaPracticeControllerAccess.cs:22")]
    [DataRow("SandBox.Missions.MissionLogics.Arena.ArenaPracticeFightMissionController", "ArenaPracticeFightMissionController", "StartPractice", "Method", "ArenaPracticeControllerAccess.cs:25")]
    [DataRow("SandBox.Missions.MissionLogics.Arena.ArenaPracticeFightMissionController", "ArenaPracticeFightMissionController", "SpawnPlayerNearTournamentMaster", "Method", "ArenaPracticeControllerAccess.cs:28")]
    // --- Wreckage Recovery, Patch178 (WreckageRecoveryAccess.cs, #1644) ---
    [DataRow("TaleWorlds.CampaignSystem.CampaignBehaviors.BattleWreckageCampaignBehavior", "BattleWreckageCampaignBehavior", "_encounteredBattleWreckage", "Field", "WreckageRecoveryAccess.cs:28")]
    [DataRow("TaleWorlds.CampaignSystem.CampaignBehaviors.BattleWreckageCampaignBehavior", "BattleWreckageCampaignBehavior", "_recoverTroopCountsToAdd", "Field", "WreckageRecoveryAccess.cs:31")]
    [DataRow("TaleWorlds.CampaignSystem.CampaignBehaviors.BattleWreckageCampaignBehavior", "BattleWreckageCampaignBehavior", "_requiredInvestigationDuration", "Field", "WreckageRecoveryAccess.cs:34")]
    [DataRow("TaleWorlds.CampaignSystem.CampaignBehaviors.BattleWreckageCampaignBehavior", "BattleWreckageCampaignBehavior", "GetRecoverTroopsTierLimit", "Method", "WreckageRecoveryAccess.cs:38")]
    [DataRow("TaleWorlds.CampaignSystem.CampaignBehaviors.BattleWreckageCampaignBehavior", "BattleWreckageCampaignBehavior", "GetEffectiveTroopCountToRecover", "Method", "WreckageRecoveryAccess.cs:42")]
    [DataRow("TaleWorlds.CampaignSystem.CampaignBehaviors.BattleWreckageCampaignBehavior", "BattleWreckageCampaignBehavior", "AddLootedTroop", "Method", "WreckageRecoveryAccess.cs:46")]
    [DataRow("TaleWorlds.CampaignSystem.CampaignBehaviors.BattleWreckageCampaignBehavior", "BattleWreckageCampaignBehavior", "AddConsequenceExplanation", "Method", "WreckageRecoveryAccess.cs:50")]
    // --- Adapters with no row before the adapter gate (#1746): remote fief management and the stale character repair ---
    [DataRow("TaleWorlds.CampaignSystem.Party.MobileParty", "MobileParty", "_currentSettlement", "Field", "RemoteFiefSettlementSwapper.cs:25")]
    [DataRow("TaleWorlds.Core.BasicCharacterObject", "BasicCharacterObject", "DefaultCharacterSkills", "Field", "StaleCharacterAdapter.cs:49")]
    [DataRow("TaleWorlds.Core.BasicCharacterObject", "BasicCharacterObject", "_basicName", "Field", "StaleCharacterAdapter.cs:51")]
    public void ReflectionSite_ResolvesAgainstInstalledEngine(string fullName, string simpleName, string member, string kind, string source)
    {
        if (!_gameLoaded)
            Assert.Inconclusive("Game assemblies not loaded: " + string.Join("; ", GameAssemblies.Diagnostics));

        var type = ResolveType(fullName, simpleName);
        Assert.IsNotNull(type,
            $"Type '{fullName}' not found in any loaded engine assembly. The reflection site at {source} " +
            "would resolve null at runtime — the engine type was likely renamed or moved in this Bannerlord version.");
        // The fallback finds a type by its simple name, but AccessTools.TypeByName("Full.Name") does not: a moved type
        // would pass here and resolve null at runtime (#1320).
        Assert.AreEqual(fullName, type.FullName,
            $"'{fullName}' moved to {type.FullName}. Update the type name at {source} and in this DataRow.");

        Assert.IsTrue(HasMember(type, member, kind),
            $"{kind} '{member}' not found on {type.FullName}. The reflection site at {source} would resolve null " +
            "at runtime (silent feature degradation, no crash) — the member was likely renamed or removed in this Bannerlord version.");
    }

    /// <summary>
    /// A "File.cs:N" or "File.cs:N,M" label is only a pointer, and it drifts when code above the site
    /// changes. It shows only in a failure message, so nothing else catches the drift. This reads the
    /// labels off the DataRows above and checks each labelled line still names its member (a property
    /// accessor by its property name). Comments are blanked first, so a doc comment that mentions the
    /// member cannot satisfy a label. No game needed: it reads source files only, so it carries no
    /// BindingVerification category and runs on any machine with the repo.
    ///
    /// Convention: label the line that spells the member (its string literal, its nameof, or the name
    /// filter inside the lookup), not the first line of a multi-line call and not a declaration. A label
    /// with no line number only has to name a file that exists under Main/, Client/ or Dependencies/.
    ///
    /// Limit: RepoPaths.StripComments is not string-aware, so a "//" or "/*" inside a string literal blanks
    /// the code after it. If this test reports a line that does spell its member, look for such a string on
    /// that line or above it, and put the lookup on a line of its own.
    /// </summary>
    [TestMethod]
    public void EveryLineLabel_PointsAtALineThatNamesItsMember()
    {
        var labelPattern = new Regex(@"(?<file>[\w.]+\.cs)(?::(?<lines>\d+(?:,\d+)*))?");
        var failures = new List<string>();
        var checkedLabels = 0;

        foreach (var (member, source) in CatalogueRows())
        {
            var needles = new List<string> { member };
            if (member.StartsWith("get_") || member.StartsWith("set_")) needles.Add(member.Substring(4));

            foreach (Match label in labelPattern.Matches(source))
            {
                var fileName = label.Groups["file"].Value;
                var files = SourceFilesNamed(fileName);
                if (files.Count == 0)
                {
                    failures.Add($"{fileName}: no such file under Main/, Client/ or Dependencies/ (member {member})");
                    continue;
                }
                if (!label.Groups["lines"].Success) continue;

                var fileLines = files
                    .Select(f => RepoPaths.StripComments(File.ReadAllText(f)).Split('\n'))
                    .ToList();
                foreach (var n in label.Groups["lines"].Value.Split(',').Select(int.Parse))
                {
                    checkedLabels++;
                    var ok = fileLines.Any(l => n >= 1 && n <= l.Length && needles.Any(x => l[n - 1].Contains(x)));
                    if (ok) continue;

                    var now = fileLines.SelectMany(l => Enumerable.Range(1, l.Length)
                            .Where(i => needles.Any(x => l[i - 1].Contains(x))))
                        .Distinct().OrderBy(i => i);
                    failures.Add($"{fileName}:{n} -> {member} now appears (outside comments) at line(s): "
                        + (now.Any() ? string.Join(", ", now) : "none"));
                }
            }
        }

        Assert.IsTrue(checkedLabels > 0, "No line labels were found; the label pattern or the DataRow layout changed.");
        Assert.AreEqual(0, failures.Count,
            $"{failures.Count} stale line label(s). Repoint each DataRow and its reflection-sites.md row to the "
            + "line that spells the member in the reflection lookup:\n" + string.Join("\n", failures));
    }

    /// <summary>
    /// Every DataRow's member and source label must be repeated in a row of reflection-sites.md, so the
    /// catalogue cannot lose a site the test pins.
    /// </summary>
    [TestMethod]
    public void EveryDataRow_HasAMatchingRowInTheCatalogue()
    {
        var doc = RepoPaths.ReadSource("docs/reference/taleworlds-api-snapshot/reflection-sites.md")
            .Split('\n');
        var tokenPattern = new Regex(@"[\w.]+\.cs(?::\d+(?:,\d+)*)?");
        var failures = new List<string>();

        foreach (var (member, source) in CatalogueRows())
        {
            var tokens = tokenPattern.Matches(source).Cast<Match>().Select(m => m.Value).ToList();
            var cell = $"| `{member}` |";
            var found = doc.Any(l => l.Contains(cell) && tokens.All(t => HasExactToken(l, t)));
            if (!found)
                failures.Add($"{member} ({source}): no catalogue row with that member and label");
        }

        Assert.AreEqual(0, failures.Count,
            $"{failures.Count} DataRow(s) missing from reflection-sites.md Category B:\n" + string.Join("\n", failures));
    }

    /// <summary>
    /// The other direction: every member that an adapter or an access helper reaches by a literal name on a <c>typeof</c>
    /// type has a DataRow above that names the member and the file. #646, #1685 and #1746 each wrote an adapter that reached
    /// an engine member by name with no row, and only a review found it. It reads Main/Adapters/ and every <c>*Adapter.cs</c>
    /// and <c>*Access.cs</c> under Main/ and Client/. A Harmony target stays with <see cref="HarmonyPatchBindingTests"/>, and
    /// a lookup on a runtime type (<c>obj.GetType().GetField</c>) is Category C. Source only, no game needed.
    /// </summary>
    [TestMethod]
    public void EveryAdapterLookupByLiteralName_HasADataRow()
    {
        var lookup = new Regex(
            @"(?:AccessTools\.(?:Field|FieldRefAccess|StaticFieldRefAccess|Method|DeclaredMethod|Property|DeclaredProperty|PropertyGetter|PropertySetter"
            + @"|DeclaredField|DeclaredPropertyGetter|DeclaredPropertySetter)(?:<[^>()]*>)?\(\s*(?:typeof\([\w.]+\)\s*,\s*)?"
            + @"|typeof\([\w.]+\)\.Get(?:Field|Method|Property)\(\s*)""(?<name>[^""]+)""");
        var rows = CatalogueRows().ToList();
        var failures = new List<string>();
        var sites = 0;

        foreach (var path in RepoPaths.CSharpFiles("Main", "Client").Where(IsAdapterOrAccessFile))
        {
            var fileName = Path.GetFileName(path);
            var text = RepoPaths.StripComments(File.ReadAllText(path));
            foreach (Match m in lookup.Matches(text))
            {
                sites++;
                var name = m.Groups["name"].Value;
                if (rows.Any(r => (r.Member == name || r.Member == "get_" + name || r.Member == "set_" + name) && NamesFile(r.Source, fileName)))
                    continue;
                var line = text.Take(m.Index).Count(c => c == '\n') + 1;
                failures.Add($"{fileName}:{line} reaches '{name}' by name");
            }
        }

        Assert.IsTrue(sites > 0, "No lookups were found; the pattern or the file scope changed.");
        Assert.AreEqual(0, failures.Count,
            $"{failures.Count} lookup(s) by literal name with no DataRow. Add the row to ReflectionSite_ResolvesAgainstInstalledEngine "
            + "and to reflection-sites.md Category B (.claude/rules/adapters.md item 5):\n" + string.Join("\n", failures));
    }

    private static bool IsAdapterOrAccessFile(string path)
    {
        var name = Path.GetFileName(path);
        return name.EndsWith("Adapter.cs", StringComparison.Ordinal) || name.EndsWith("Access.cs", StringComparison.Ordinal)
            || path.Replace('\\', '/').Contains("/Main/Adapters/");
    }

    private static bool NamesFile(string source, string fileName) =>
        Regex.IsMatch(source, @"(?<![\w.])" + Regex.Escape(fileName) + @"(?![\w.])");

    // A label token matches only whole: "File.cs:23" must not match "File.cs:230" or "File.cs:23,30", and
    // "File.cs" must not match "OtherFile.cs" (Codex pass 2, 2026-10-09).
    private static bool HasExactToken(string line, string token) =>
        Regex.IsMatch(line, @"(?<![\w.])" + Regex.Escape(token) + @"(?![\w:,])");

    [TestMethod]
    public void HasExactToken_LongerLineNumberOrLongerFileName_DoesNotMatch()
    {
        Assert.IsTrue(HasExactToken("| `MonsterSizeCatalogAdapter.cs:23` | x |", "MonsterSizeCatalogAdapter.cs:23"));
        Assert.IsFalse(HasExactToken("| `MonsterSizeCatalogAdapter.cs:230` | x |", "MonsterSizeCatalogAdapter.cs:23"));
        Assert.IsFalse(HasExactToken("| `X.cs:35,66,70` | x |", "X.cs:35,66"));
        Assert.IsFalse(HasExactToken("| `OtherAdapter.cs` | x |", "Adapter.cs"));
        Assert.IsFalse(HasExactToken("| `Adapter.cs:12` | x |", "Adapter.cs"));
    }

    private static IEnumerable<(string Member, string Source)> CatalogueRows()
    {
        var method = typeof(ReflectionSiteBindingTests).GetMethod(nameof(ReflectionSite_ResolvesAgainstInstalledEngine));
        return method.GetCustomAttributes<DataRowAttribute>()
            .Select(r => ((string)r.Data[2], (string)r.Data[4]))
            .ToList();
    }

    private static List<string> SourceFilesNamed(string fileName)
    {
        // Main/, Client/ and Dependencies/: TAOM.Dependencies binds engine members by name too (its rows carry the
        // Dependencies file names), and the front-end types moved to TAOM.Client (ADR-013) keep their rows.
        var sep = Path.DirectorySeparatorChar;
        return new[] { "Main", "Client", "Dependencies" }
            .SelectMany(root => Directory.GetFiles(RepoPaths.RepoPath(root), fileName, SearchOption.AllDirectories))
            .Where(f => !f.Contains(sep + "obj" + sep) && !f.Contains(sep + "bin" + sep))
            .ToList();
    }

    // --- helpers ---

    private static Type ResolveType(string fullName, string simpleName)
    {
        var assemblies = AppDomain.CurrentDomain.GetAssemblies();

        foreach (var a in assemblies)
        {
            var t = a.GetType(fullName, throwOnError: false);
            if (t != null) return t;
        }

        // Fallback: simple-name search (resilient to a namespace move that the full-name lookup misses).
        foreach (var a in assemblies)
        {
            Type[] types;
            try { types = a.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(x => x != null).ToArray(); }
            var hit = types.FirstOrDefault(x => x.Name == simpleName);
            if (hit != null) return hit;
        }
        return null;
    }

    private static bool HasMember(Type type, string member, string kind)
    {
        const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic |
                               BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        // A constructor's member is its parameter types' simple names, comma-separated: "MobileParty".
        if (kind == "Constructor")
            return type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .Any(c => string.Join(",", c.GetParameters().Select(p => p.ParameterType.Name)) == member);

        for (var t = type; t != null && t != typeof(object); t = t.BaseType)
        {
            if ((kind == "Field" || kind == "Member") && t.GetField(member, F) != null) return true;
            if ((kind == "Property" || kind == "Member") && t.GetProperty(member, F) != null) return true;
            if ((kind == "Method" || kind == "Member") && t.GetMethods(F).Any(m => m.Name == member)) return true;
        }
        return false;
    }
}
