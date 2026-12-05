using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TAOM.Dependencies.Foundation;
using TAOM.Features.CoopInterop;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ComponentInterfaces;
using TAOM.Features;
using TAOM.Features.BannerInjection;
using TAOM.Features.HeroRace;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.CharacterCreation;
using TAOM.Features.FactionMap;
using TAOM.Features.InitialChildGeneration;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Features.Diplomacy;
using TAOM.Features.Diplomacy.Hooks;
using TAOM.Features.Diplomacy.Models;
using TAOM.Features.Execution;
using TAOM.Features.Execution.Hooks;
using TAOM.Features.PrisonerRecruitment.Models;
using TAOM.Features.RaceAge;
using TAOM.Features.RaceAge.Models;
using TAOM.Features.GeneratedLordKits.Models;
using TAOM.Features.StartupResources;
using TAOM.Features.NamedCompanions;
using TAOM.Features.TroopProgression;
using TAOM.Features.TroopRoles.Models;
using TAOM.Features.TroopWeight;
using TAOM.Features.TroopWeight.Diagnostics;
using TAOM.Features.TroopWeight.Hooks;
using TAOM.Features.AtmospherePersistence.Hooks;
using TAOM.Features.TroopProgression.Models;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.CulturalFeats.Models;
using TAOM.Features.NavalTravel;
using TAOM.Features.NavalTravel.Models;
using TAOM.Features.NazgulFamily;
using TAOM.Features.NazgulFamily.Models;
using TAOM.Features.CustomBattles;
using TAOM.Features.CustomBattles.Hooks;
using TAOM.Features.CultureDoctrine;
using TAOM.Features.CultureDoctrine.Models;
using TAOM.Features.Warg;
using TAOM.Features.Spider;
using TAOM.Features.BattleBalance;
using TAOM.Features.BattleBalance.Models;
using TAOM.Features.Arena.Models;
using TAOM.Features.Encyclopedia;
using TAOM.Features.Encyclopedia.Models;
using TAOM.Features.MainMenuCustomizer;
using TAOM.Features.ShaderPrecompilation;
using TAOM.Features.Siege;
using TAOM.Features.Siege.Models;
using TAOM.Features.ArmyTargeting;
using TAOM.Features.ArmyTargeting.Models;
using TAOM.Features.TimeAcceleration;
using TAOM.Features.BannerColorPersistence;
using TAOM.Features.BannerColorPersistence.Hooks;
using TAOM.Features.LocalizationOverride;
using TAOM.Features.LocalizationOverride.Hooks;
using TAOM.Features.SpecialResources;
using TAOM.Features.SpecialResources.Hooks;
using TAOM.Features.CareerSystem;
using TAOM.Features.BannerBearers.Models;
using TAOM.Features.CareerSystem.Models;
using TAOM.Features.CombatMechanics.Models;
using TAOM.Features.Enlistment.Models;
using TAOM.Features.SettlementGuards;
using TAOM.Features.SettlementGuards.Hooks;
using TAOM.Features.RevoltTuning;
using TAOM.Features.SettlementEconomy;
using TAOM.Features.SettlementEconomy.Models;
using TAOM.Features.SettlementFood;
using TAOM.Features.SettlementFood.Models;
using TAOM.Features.BanditManagement;
using TAOM.Features.BanditManagement.Models;
using TAOM.Features.CastleRecruitment;
using TAOM.Features.CastleRecruitment.Hooks;
using TAOM.Features.SiegeDismount.Hooks;
using TAOM.Features.MixedFormations.Hooks;
using TAOM.Features.SmartCavalryAI.Hooks;
using TAOM.Features.FiefManagement;
using TAOM.Features.FiefManagement.Hooks;
using TAOM.Features.HostilePeace.Models;
using TAOM.Features.SettlementNameplateFade;
using TAOM.Features.SettlementNameplateFade.Hooks;
using TAOM.Features.SettlementNameplateRelation;
using TaleWorlds.MountAndBlade.ViewModelCollection.OrderOfBattle;
using BehaviorTreeWrapper;
using TaleWorlds.CampaignSystem.CampaignBehaviors;

namespace TAOM;

public class SubModule : MBSubModuleBase
{
    private Harmony _harmony;
    // Crash guards that share a method with a feature patch, kept out of PatchShield's strip (CrashGuardHarmony).
    private Harmony _guardHarmony;
    private PatchCategoryApplier _patches;
    private ITimeAccelerationService? _timeAccelerationService;
    private static float _shaderTickAccumulator;
    // Null unless the Patch21 wiring in OnSubModuleLoad resolves it (commented out while
    // ShaderPrecompilation is parked); the explicit initializer keeps CS0649 quiet meanwhile.
    private static ShaderPrecompileRunner _shaderRunner = null;
    private static Features.FactionUI.FactionUITicker _factionUiTicker;
    private static bool _missionTimePatchesApplied;
    private static bool _gameInitPatchesApplied;
    private static bool _basicTableauGuardApplied;

    protected override void OnSubModuleLoad()
    {
        base.OnSubModuleLoad();

        IoC.Configure();

        // #725: TAOM.Dependencies buffers its startup lines until this logger exists; flush them now.
        try { Core.Logging.EarlyLogBridge.Connect(IoC.Resolve<IModLogger>()); }
        catch { /* the early-log flush must never stop the mod loading */ }

        // #1071: the [Check] and [Session] facade for static patches, and the exit summary on ProcessExit.
        try { Core.Logging.Outcomes.Initialize(IoC.Resolve<Core.Logging.IOutcomeLog>()); }
        catch { /* outcome logging must never stop the mod loading */ }
        Core.Logging.Outcomes.SummariseOnProcessExit();

        // First, because the engine starts compiling its shaders about six seconds after TAOM loads
        // (docs/features/shader-compile-notice.md); stopped at the first main menu. The window is TAOM.Client's
        // (ADR-013), resolved here after IoC.Configure has applied the client composition.
        try
        {
            Features.ShaderCompileNotice.ShaderCompileNoticeEntry.Start(
                IoC.Resolve<IModLogger>(),
                IoC.Resolve<TAOM.Features.CoopInterop.IDedicatedServerProvider>().IsDedicatedServer,
                IoC.Resolve<Features.ShaderCompileNotice.IShaderCompileNoticeWindowHost>());
        }
        catch { /* the notice must never stop the mod loading */ }

        // Issue #371: report both modules' build stamps and flag a mismatched pair. TAOM resolves
        // HarmonyLib and UIExtenderEx THROUGH TAOM.Dependencies, so a stale pairing breaks patch
        // application and renders every character in bind pose — a failure that previously left no
        // evidence anywhere, because both assemblies carried frozen versions on every build.
        try
        {
            IoC.Resolve<IModLogger>().LogInfo(
                Core.Diagnostics.BuildStampReport.BuildReport(
                    typeof(SubModule).Assembly,
                    typeof(TAOM.Dependencies.Foundation.PatchShield).Assembly));
        }
        catch { /* a version report must never be the thing that stops the mod loading */ }

        // Engine identity, recorded HERE and not only in MissionDiagnosticService.
        //
        // A 2026-08-19 player report was unattributable because of where this used to live. The
        // Bannerlord version was logged only by LogSessionSnapshot, which runs from OnGameStart, and
        // that player's session never started a game: it sat at the main menu for 28 minutes and
        // ended. Their log named the TAOM build exactly (v2.0.20, pinned Native v1.4.7.*) and the
        // engine build not at all, so "did Steam move their game under a pinned build?" could not be
        // answered from the artifact they sent. Emitting it beside [BuildStamp] makes every log
        // self-identifying from its first lines, including logs from sessions that never load a save.
        //
        // MissionDiagnosticService still logs the fuller per-module breakdown at OnGameStart; this is
        // the one-line floor that is always present. Its own [Engine] tag keeps [BuildStamp] greps
        // about module pairing (#371).
        try
        {
            var descriptors = new System.Collections.Generic.List<string>();
            var activeModules = TaleWorlds.ModuleManager.ModuleHelper.GetActiveModules();
            if (activeModules != null)
            {
                foreach (var mod in activeModules)
                {
                    if (mod != null) descriptors.Add($"{mod.Id} v{mod.Version}");
                }
            }

            IoC.Resolve<IModLogger>().LogInfo(
                Core.Diagnostics.BuildStampReport.EngineReport(
                    TaleWorlds.ModuleManager.ModuleHelper.GetModuleInfo("Native")?.Version.ToString(),
                    descriptors));
        }
        catch { /* a version report must never be the thing that stops the mod loading */ }

        // Save-definer collision preflight. The engine instantiates every SaveableTypeDefiner in
        // every loaded assembly and registers each into a dictionary keyed by save id; a duplicate
        // throws with a message naming neither mod.
        //
        // TIMING IS THE WHOLE POINT, and it must be here, not later. Verified against installed
        // v1.4.7 `TaleWorlds.MountAndBlade.Module`: `Initialize()` calls `LoadSubModules(...)`
        // (line 267) — which loads every module's assemblies and only then fans out
        // `OnSubModuleLoad()` (line 1095) — and afterwards, at line 285, calls
        // `SaveManager.InitializeGlobalDefinitionContext()`, which is where the duplicate-key
        // throw happens. `OnBeforeInitialModuleScreenSetAsRoot` runs from `OnApplicationTick`
        // (line 509) LONG after that, so a preflight there would never execute on the one boot
        // where a collision actually exists. Being in OnSubModuleLoad also makes it a natural
        // once-per-process run; that hook fires on every return to the main menu, this does not.
        // By this point every module's assembly is loaded, so the scan sees the full mod set.
        try
        {
            Features.CoopInterop.SaveDefinerCollisionGuard.Run(
                IoC.Resolve<Features.CoopInterop.ISaveDefinerCollisionDetector>(),
                IoC.Resolve<IModLogger>());
        }
        catch (System.Exception ex)
        {
            IoC.Resolve<IModLogger>().LogWarning($"[SaveDefiners] preflight wiring failed: {ex.GetType().Name}: {ex.Message}");
        }

        // Codex review #46 (2026-05-25) MED-01: attach Patch37_CrashReport first so its tick
        // finalizers (Module.OnApplicationTick, ScreenManager.Tick, Mission.Tick and the rest) are
        // live as early as possible. It does NOT cover this method's own body: its
        // MBSubModuleBase.OnSubModuleLoad finalizer patches the base method, and this override is
        // already on the stack when it attaches. A throw from here reaches the engine's
        // Module.InitializeSubModuleBases catch, which logs it and throws a new exception, and the
        // game does not start. That is why every category goes through TryPatchCategory: one
        // binding that no longer resolves costs its category (Harmony keeps the classes it applied
        // before the failing one) instead of the module load or the rest of a batch. Categories are
        // indexed by PatchCategoryIndex, class by class, not by Harmony's own assembly-wide index:
        // a class whose [HarmonyPatch] names a type the engine no longer has would fail Harmony's
        // index and so every category, where here only that class is skipped and reported (#653).
        // The index reads core, then TAOM.Client when it loaded (ADR-013), so a client patch class
        // joins its category like a core one. On a dedicated server it leaves out every [ClientOnly]
        // class before reading that class's attributes, and the applier says so in one line.
        _harmony = new Harmony(CrashGuardHarmony.MainId);
        _guardHarmony = new Harmony(CrashGuardHarmony.Id);
        var categoryIndex = PatchCategoryIndex.Build(ClientComposition.IsDedicatedServer(), ClientComposition.LoadedTaomAssemblies());
        _patches = new PatchCategoryApplier(
            category => categoryIndex.Apply(CrashGuardHarmony.IsCrashGuard(category) ? _guardHarmony : _harmony, category),
            IoC.Resolve<IModLogger>());
        _patches.RecordSkippedClasses(categoryIndex.SkippedClasses);
        _patches.RecordClientOnlyClasses(categoryIndex.ClientOnlyClasses);
        // Installed unconditionally. CrashReportSettings.Instance is always null here: MCM builds
        // its settings provider in its own OnBeforeInitialModuleScreenSetAsRoot, after every
        // OnSubModuleLoad, so an MCM gate at this point always took its fallback. The toggles are
        // read at capture time instead (CrashReportPatchHelper.HandleAndSwallow,
        // Native2ManagedBridge.Finalizer, AppDomainExceptionHook).
        try
        {
            if (TryPatchCategory("Patch37_CrashReport"))
            {
                IoC.Resolve<TAOM.Features.CrashReport.Hooks.AppDomainExceptionHook>().Subscribe();
                IoC.Resolve<TAOM.Features.CrashReport.Hooks.Native2ManagedPatcher>().AttachAll(_harmony);
            }
        }
        catch (System.Exception ex)
        {
            IoC.Resolve<IModLogger>().LogError($"[CrashReport] init failed: {ex.GetType().Name}: {ex.Message}");
        }

        // TAOM's UIExtenderEx extensions all live in TAOM.Client, which registers them in its own
        // first OnGameStart (ADR-013); a dedicated server never loads them.

        // Patch41_McmLayoutFix — flip MCM's embedded options-screen prefabs from VerticalBottomToTop
        // to VerticalTopToBottom (v1.4.0 layout regression). MCM's prefabs are embedded in
        // Bannerlord.MBOptionScreen and load via WidgetFactoryManager.CreateAndRegister, which bypasses
        // UIExtenderEx's [PrefabExtension] hook — so this is a Harmony Postfix, not a PrefabExtension.
        // MUST be applied here in OnSubModuleLoad: MCM's ResourceInjector.Inject() runs at
        // OnBeforeInitialModuleScreenSetAsRoot (after every module's OnSubModuleLoad), so the Postfix
        // must already be attached when MCM calls CreateAndRegister.
        TryPatchCategory("Patch41_McmLayoutFix");

        // ADR-013: the time controls read MapScreen on every application tick. A server has no map screen and
        // cannot load SandBox.View at boot, so the service stays null there and OnApplicationTick skips it.
        if (!ClientComposition.IsDedicatedServer())
            _timeAccelerationService = IoC.Resolve<ITimeAccelerationService>();

        // ADR-013: game keys belong to a client's Options screen; a server registers none.
        if (!ClientComposition.IsDedicatedServer())
            RegisterHotKeyCategories();

        // Must be first — intercepts GetLocalizedText before any game texts are resolved.
        // Loads English string overrides from taom_module_strings.xml (removes hardcoded "The" articles).
        TryPatchCategory("Patch25_LocalizationOverride");
        var pathService0 = IoC.Resolve<IPathService>();
        var logger0 = IoC.Resolve<IModLogger>();
        var xmlPath = System.IO.Path.Combine(pathService0.ModuleDataPath, "taom_module_strings.xml");
        try
        {
            var overrides = LocalizationOverrideLoader.ParseOverridesFromFile(xmlPath);
            foreach (var kvp in overrides)
                MBTextManager_GetLocalizedText_Patch.RegisterOverride(kvp.Key, kvp.Value);
            logger0.LogInfo($"[LocalizationOverride] Registered {overrides.Count} English string overrides");
        }
        catch (System.Exception ex)
        {
            logger0.LogError($"[LocalizationOverride] Failed to load overrides: {ex.Message}");
        }

        // The main-menu GlobalTextManager reads only ModuleData/global_strings.xml, appends a same-id
        // row behind Native's and returns the first match, so TAOM's rows there (the ASO kingdom
        // names, #604) are re-applied with SetVariationWithId to replace Native's in place. Safe here:
        // Module.Initialize ran LoadDefaultTexts before LoadSubModules.
        try
        {
            var globalRows = GlobalStringsOverrides.ParseFromFile(
                System.IO.Path.Combine(pathService0.ModuleDataPath, "global_strings.xml"));
            var applied = GlobalStringsOverrides.Apply(Module.CurrentModule.GlobalTextManager, globalRows);
            logger0.LogInfo($"[LocalizationOverride] Re-applied {applied} global_strings.xml rows over Native's");
        }
        catch (System.Exception ex)
        {
            logger0.LogError($"[LocalizationOverride] Failed to re-apply global_strings.xml: {ex.Message}");
        }

        TryPatchCategory("Patch18_CulturalFeats");
        TryPatchCategory("Patch19_CustomBattles");

        // Patch58_SkipCampaignIntro — Prefix on SandBoxGameManager.OnLoadFinished that skips the vanilla
        // SandBox campaign intro video on a NEW game (mirrors the engine's own IsDevelopmentMode no-video
        // bypass), dropping straight into character creation; save-loads run vanilla untouched. Applied here
        // in OnSubModuleLoad (process-static one-shot) — NOT the late OnGameInitializationFinished batch —
        // because the target fires during the new-game load sequence (after campaign init but before
        // character creation), so the patch must already be attached before any new game can start. Any
        // binding failure inside the prefix falls back to the vanilla video. See docs/features/skip-campaign-intro.md.
        Features.SkipCampaignIntro.Hooks.Patch58_SkipCampaignIntro.Initialize(IoC.Resolve<IModLogger>());
        TryPatchCategory("Patch58_SkipCampaignIntro");

        // Patch168_NavalLandPathfindGuard: the native nearest-land search behind MapScene's
        // GetNearestFaceCenterForPositionWithPath crashes without NavalDLC (no nav-mesh region map). The prefix
        // returns the nearest settlement gate instead. Applied here so it is attached before the first map
        // tick of a loaded save. See docs/features/naval-travel.md.
        Features.NavalTravel.Hooks.Patch168_NavalLandPathfindGuard.Initialize(IoC.Resolve<IModLogger>());
        TryPatchCategory("Patch168_NavalLandPathfindGuard");
        // Patch160 and Patch161 (#1429, engine bugs from Silas He's fix package; docs/features/engine-bug-guards.md).
        // Applied here because a save load and a 3D scene widget can both run before any campaign exists.
        Features.EngineBugGuards.Hooks.Patch160_LoadRetryStop.Initialize(IoC.Resolve<IModLogger>());
        TryPatchCategory("Patch160_LoadRetryStop");
        Features.EngineBugGuards.Hooks.Patch161_SceneTableauNullSceneGuard.Initialize(IoC.Resolve<IModLogger>());
        TryPatchCategory("Patch161_SceneTableauNullSceneGuard");
        // Patch162 to Patch167 (#1444, display and text bugs from the same package): stateless, applied with the guards.
        // Patch163 and Patch165 patch CampaignUIHelper, so they wait for OnGameInitializationFinished (GameTexts).
        TryPatchCategory("Patch162_ExecutionNoticeClosable");
        TryPatchCategory("Patch164_DecisionRulerName");
        TryPatchCategory("Patch166_FoundedKingdomFormalName");
        TryPatchCategory("Patch167_DeadHeroOutfit"); // its Prepare skips it when a co-op module is loaded

        // Patch95_FactionUI: Kysaro's themed front end (#704): main menu, menu video and music, splash,
        // loading screens, the character-creation screens and the hero presets. Applied HERE because the
        // splash and the main menu render before any campaign, and the loading window's movie is built on
        // the engine's first application tick (GauntletUISubModule.OnApplicationTick, v1.5.3), after this
        // method. GUARDED: resolving the services must not take module load down with it.
        // ADR-013: the front end does not exist on a dedicated server, and its ticker reaches Gauntlet widgets
        // every frame; the ticker stays null there.
        if (!ClientComposition.IsDedicatedServer())
            InitializeFactionUi();

        // Patch83_StaleCharacterRepair — makes a character restored from a save whose ModuleData
        // definition is gone INERT, so the engine's several unguarded dereferences of its null
        // fields cannot fire (crash bundle 065939b6). Applied HERE for the same reason as Patch58
        // above, and the ordering is not negotiable: the target runs at Campaign.OnGameLoaded:683,
        // the crash is at :688, and the load-event dispatch is at :691-692, so the late
        // OnGameInitializationFinished batch is far too late and a campaign behavior could never
        // work at all. See docs/features/stale-character-repair.md.
        //
        // GUARDED, and the guard is load-bearing: the adapter behind Initialize reflects four
        // engine members. A rename would throw out of OnSubModuleLoad and take the rest of module
        // init with it, turning a crash guard into a worse crash than the one it prevents (the
        // Patch61/Patch62 shape). A category that fails to apply is contained by TryPatchCategory.
        try
        {
            Features.StaleCharacterRepair.Hooks.Patch83_StaleCharacterRepair.Initialize(
                IoC.Resolve<Features.StaleCharacterRepair.IStaleCharacterRepairService>());
            TryPatchCategory("Patch83_StaleCharacterRepair");
        }
        catch (System.Exception ex)
        {
            IoC.Resolve<IModLogger>().LogError(
                "[StaleCharacterRepair] Patch83 failed to apply — a save referencing removed "
                + $"troops will crash on load: {ex.GetType().Name}: {ex.Message}");
        }

        // Patch61_SaveLoadDiagnostics — always-on [SaveLoad] lifecycle logging for the "corrupted
        // save" investigation. The engine swallows the real exception behind the generic
        // "A problem occured while trying to load the saved game." dialog (LoadContext.Load catches
        // and prints only ex.Message), so interior Finalizers stamp the actual failing type/SaveId
        // to taom_debug, and save-side hooks catch bad WRITES (the #292 class) at write time.
        // All Finalizers are VOID (true rethrow, stack preserved, structurally can't swallow) at
        // Priority.First — SaveShield (TAOM.Dependencies) finalizes 4 overlapping methods at
        // default priority and SWALLOWS; ours must observe the exception first (review 2026-07-07
        // HIGH). Applied here in OnSubModuleLoad like Patch58: loads are triggered from the main
        // menu, before any game init — the late batch would miss the first load. Each
        // reflection-target hook (internal engine types) gets its OWN category: Harmony aborts a
        // category on the first failing class, so per-hook categories keep one drifted internal
        // type from killing its siblings. Diagnostics must never break startup: TryPatchCategory
        // contains each category's failure, the try/catch covers the Initialize calls, fail = vanilla.
        try
        {
            var saveLoadDiagnostics = IoC.Resolve<Features.SaveLoadDiagnostics.ISaveLoadDiagnosticsService>();
            var saveLoadLogger = IoC.Resolve<IModLogger>();
            Features.SaveLoadDiagnostics.Hooks.SandBoxSaveHelper_TryLoadSave_Patch.Initialize(saveLoadDiagnostics);
            Features.SaveLoadDiagnostics.Hooks.MBSaveLoad_LoadSaveGameData_Patch.Initialize(saveLoadDiagnostics);
            Features.SaveLoadDiagnostics.Hooks.SaveManager_Load_Patch.Initialize(saveLoadDiagnostics);
            Features.SaveLoadDiagnostics.Hooks.LoadContext_CreateLoadData_Patch.Initialize(saveLoadDiagnostics);
            Features.SaveLoadDiagnostics.Hooks.ObjectHeaderLoadData_CreateObject_Patch.Initialize(saveLoadDiagnostics);
            Features.SaveLoadDiagnostics.Hooks.ContainerHeaderLoadData_GetObjectTypeDefinition_Patch.Initialize(saveLoadDiagnostics);
            Features.SaveLoadDiagnostics.Hooks.HeaderLoadData_Readers_Patch.Initialize(saveLoadDiagnostics);
            Features.SaveLoadDiagnostics.Hooks.LoadResult_InitializeCallbacks_Patch.Initialize(saveLoadDiagnostics);
            Features.SaveLoadDiagnostics.Hooks.CampaignBehaviorManager_LoadBehaviorData_Patch.Initialize(saveLoadDiagnostics);
            Features.SaveLoadDiagnostics.Hooks.SaveManager_Save_Patch.Initialize(saveLoadDiagnostics);
            Features.SaveLoadDiagnostics.Hooks.FileDriver_Save_Patch.Initialize(saveLoadDiagnostics);
            Features.SaveLoadDiagnostics.Hooks.SaveOutput_PrintStatus_Patch.Initialize(saveLoadDiagnostics);
            Features.SaveLoadDiagnostics.Hooks.ContainerLoadData_Fill_Patch.Initialize(saveLoadDiagnostics, saveLoadLogger);
            Features.SaveLoadDiagnostics.Hooks.CampaignBehaviorDataStore_LoadBehaviorData_Patch.Initialize(saveLoadDiagnostics, saveLoadLogger);
            Features.SaveLoadDiagnostics.Hooks.ArchiveDeserializer_LoadFrom_Patch.Initialize(saveLoadDiagnostics, saveLoadLogger);
            TryPatchCategory("Patch61_SaveLoadDiagnostics");
            foreach (var category in new[]
            {
                "Patch61_SaveLoadDiagnostics_ContainerFill",
                "Patch61_SaveLoadDiagnostics_BehaviorData",
                "Patch61_SaveLoadDiagnostics_ArchiveParse",
            })
            {
                TryPatchCategory(category);
            }
        }
        catch (System.Exception ex)
        {
            IoC.Resolve<IModLogger>().LogError($"[SaveLoad] init failed — save/load diagnostics inactive: {ex.GetType().Name}: {ex.Message}");
        }

        // Patch89_MapLoadDiagnostics: a per-frame [MapLoad] heartbeat and lifecycle trace on the
        // campaign map, written for the v1.5.0 map-load stall (the map screen is live and
        // Campaign.RealTick is executing while the player sees a frozen loading screen, so a log
        // that simply stops tells us nothing). Numbered 89 on the v1.5.x line: Patch66 belongs to
        // Enlistment here. Own try/catch: a diagnostic must never be the thing that breaks the
        // load it exists to explain.
        try
        {
            var mapLoadLogger = IoC.Resolve<IModLogger>();
            Features.MapLoadDiagnostics.Hooks.Campaign_RealTick_MapLoad_Patch.Initialize(
                IoC.Resolve<Features.MapLoadDiagnostics.IMapLoadHeartbeatService>(), mapLoadLogger);
            Features.MapLoadDiagnostics.MapLoadTracer.Initialize(mapLoadLogger);
            TryPatchCategory("Patch89_MapLoadDiagnostics");

            // Lifecycle trace: state pushes/pops, loading-window raise/lower with caller chains,
            // and the map state/screen seams. Each category applies separately because Harmony
            // aborts a category at its first failing class, and a drifted engine binding here must
            // not take the working heartbeat down with it.
            foreach (var traceCategory in new[]
            {
                "Patch89_MapLoadDiagnostics_Lifecycle",
                "Patch89_MapLoadDiagnostics_MapScreen",
                "Patch89_MapLoadDiagnostics_SceneReady",
            })
            {
                TryPatchCategory(traceCategory);
            }
        }
        catch (System.Exception ex)
        {
            IoC.Resolve<IModLogger>().LogError($"[MapLoad] init failed, map-load diagnostics inactive: {ex.GetType().Name}: {ex.Message}");
        }

        // Patch90_PreloadBodyGuard (#601): a collision-body name no loaded tpac ships spins
        // PreloadHelper.WaitForMeshesToBeLoaded forever on the first frame of any mission that
        // preloads a carrier (#352 twice, #599 the elf start). The prefix drains the names that
        // cannot resolve, with a bounded wait, logs them, and lets vanilla's loop run against a set
        // that can now empty. Applied here in OnSubModuleLoad: the education screen's OnFrameTick
        // and the custom-battle preload call the same wait before any campaign initialises. Own
        // try/catch: a guard must never be the thing that breaks the load it protects.
        try
        {
            Features.PreloadBodyGuard.Hooks.PreloadHelper_WaitForMeshesToBeLoaded_Patch.Initialize(
                IoC.Resolve<Features.PreloadBodyGuard.IPreloadBodyGuardService>(), IoC.Resolve<IModLogger>());
            TryPatchCategory("Patch90_PreloadBodyGuard");
        }
        catch (System.Exception ex)
        {
            IoC.Resolve<IModLogger>().LogError($"[PreloadGuard] init failed, mission loads are unguarded against a missing collision body: {ex.GetType().Name}: {ex.Message}");
        }

        // Patch62 — containment guard (#339): a heap-corruption AccessViolationException inside
        // the Tournament movie's WidgetTemplate release walk CTD'd a player session (fired in
        // Patch60's early release AND again uncaught at the pop-time re-walk of the leaked
        // movie). The finalizer suppresses AV-only on GauntletMovie.Release, converting the
        // crash into one logged leaked movie; suppression on the first (Patch60) attempt also
        // removes the movie from the layer, so the fatal re-walk never happens. Applied here in
        // OnSubModuleLoad (Patch58/Patch61 precedent), NOT the late OnGameInitializationFinished
        // batch: GauntletMovie.Release runs for EVERY movie in the process — main menu, character
        // creation, load screen — all before any game init (the #299 apply-timing lesson).
        try
        {
            Features.Arena.Hooks.GauntletMovie_Release_AvGuard_Patch.Initialize(IoC.Resolve<IModLogger>());
            TryPatchCategory("Patch62_MovieReleaseAvGuard");
        }
        catch (System.Exception ex)
        {
            IoC.Resolve<IModLogger>().LogWarning($"[Arena] Patch62 movie-release AV guard failed to apply: {ex.Message}");
        }

        // Patch79_TooltipDiagnostics: SCAFFOLDING, remove once the map bar tooltip question is
        // answered. Two probes that make silent tooltip failures visible. In v1.4.8 the bar's
        // tooltips became list items whose ExecuteBeginHint is resolved through a binding path and
        // invoked null-conditionally, so a failed resolution is silent; and
        // GauntletInformationView.OnShowTooltip downgrades both of its failure exits to
        // Debug.FailedAssert, which reaches only rgl_log. There is no rgl_log on this install, so
        // without these probes neither failure can be observed at all. Applied here rather than in
        // the late batch because both targets run from the main menu onward. GauntletInformationView
        // lives in Native's module-bin TaleWorlds.MountAndBlade.GauntletUI.dll, not the root bin, so the
        // Patch62 precedent (a root-bin assembly) does not carry; what does is that Native's
        // SubModule.xml declares GauntletUISubModule from that very DLL and TAOM depends on Native
        // LoadBeforeThis, so the assembly is resident before this method runs. Verified 2026-09-04.
        // ADR-013: the probes target a map-bar view model and a Gauntlet view, neither of which resolves when
        // TAOM boots on a dedicated server, and the GauntletInformationView probe's Initialize names its target.
        if (!ClientComposition.IsDedicatedServer())
            ApplyTooltipProbes();

        // Patch0_BattleScenes: loads TAOM's sp_battle_scenes.xml (full 0-255 map_indices coverage) so the
        // TAOM_Map Main_map grid's extended indices (158-255) resolve to real battle terrains instead of
        // FailedAsserting against vanilla's 1-157 table. Re-enabled 2026-06-01 (TAOM_Map ships Main_map +
        // the extended XML exists; 3 patch targets verified against installed 1.4.5). In-game grid validation
        // pending the worldmap_battle_scene_grid re-author. See docs/reference/worldmap-battle-scene-grid.md.
        TryPatchCategory("Patch0_BattleScenes");
        // Remaining patches applied in OnGameInitializationFinished — View assembly must be initialized first

        var pathService = IoC.Resolve<IPathService>();
        var logger = IoC.Resolve<IModLogger>();
        FactionMapPaths.Initialize(pathService.ModuleRootPath, logger);

        var allianceHook = IoC.Resolve<IOnAllianceAction>();
        var peaceHook = IoC.Resolve<IOnPeaceAction>();
        DiplomacyIoC.InitializeHooks(allianceHook, peaceHook);
        AllianceCampaignBehavior_EndAlliance_Patch.Initialize(logger);
        AllianceCampaignBehavior_StartAlliance_Patch.Initialize(logger);
        AllianceCampaignBehavior_AddAllianceDecision_Patch.Initialize(logger);
        DeclareWarAction_ApplyInternal_Patch.Initialize(logger);
        MakePeaceAction_ApplyInternal_Patch.Initialize(logger);

        var executionHook = IoC.Resolve<IOnExecutionAction>();
        ExecutionIoC.InitializeHooks(executionHook, IoC.Resolve<IPlayerContextAdapter>());

        // The weight penalty itself is applied by TaomPartySizeModel (registered in CreateGameModels), not a
        // Harmony patch. Shed-on-upgrade enforces it for AI parties; the five display hooks restate the cap
        // as capacity USED ("19 / 20") rather than a deflated limit ("10 / 11") — 2026-09-06 usage-frame
        // reframe, see docs/features/troop-weight-system.md.
        TroopWeightIoC.InitializeHooks(
            IoC.Resolve<IOnPartyUpgraderUpgradeReadyTroops>(),
            IoC.Resolve<IOnPartyVMRefreshPartyInformation>(),
            IoC.Resolve<IOnClanPartyItemUpdateProperties>(),
            IoC.Resolve<IOnRecruitmentVMRefreshPartyProperties>(),
            IoC.Resolve<IOnCampaignUIHelperGetPartyHealthTooltip>(),
            IoC.Resolve<IOnPartyCharacterVMRefreshValues>(),
            IoC.Resolve<IOnPartyScreenLogicTransfer>(),
            logger);

        // ADR-013: TaleWorlds.MountAndBlade.CustomBattle exists nowhere on a dedicated server, and these hooks name it.
        if (!ClientComposition.IsDedicatedServer())
            InitializeCustomBattleHooks(logger);

        // Patch21_ShaderPrecompilation: PARKED 2026-09-25 with the main-menu option (see
        // OnBeforeInitialModuleScreenSetAsRoot). Its only member postfixes LoadingWindowViewModel.Update
        // to copy a running walk's status line into DescriptionText; vanilla calls Update every frame
        // from a global layer's OnLateTick, so with no walk reachable it would run every frame for nothing.
        // _shaderRunner stays null; OnApplicationTick null-guards it.
        // TryPatchCategory("Patch21_ShaderPrecompilation");
        // _shaderRunner = IoC.Resolve<ShaderPrecompileRunner>();
        // ShaderPrecompilationIoC.InitializeHooks(logger, _shaderRunner);

        TryPatchCategory("Patch22_ArmyTargeting");
        // Patch49: Finalizer (with a state-setting prefix) guarding vanilla
        // Army.FindBestGatheringSettlementAndMoveTheLeader, which NREs (v1.5.5 Army.cs:728
        // settlement.GatePosition / :661 Kingdom.Settlements) when a besieger army can't resolve a
        // gathering fortification: a map-tick CTD on siege start.
        // No TAOM patch is on the stack; aggressive Patch22 targeting just makes it more reachable.
        // Crash report 2026-06-17. See the patch's doc-comment.
        TryPatchCategory("Patch49_ArmyGatheringNreGuard");
        // Patch123 (HeroHelper.GetLastSeenText guard, crash 9b2a103e) retired in v1.5.6: vanilla now
        // null-guards every leader read it protected (#1036).
        // Patch59: CaravanTrade — four postfixes on CaravansCampaignBehavior private methods
        // (war gate, destination re-weight, range envelope, budget-factor floor) so AI/player caravans
        // range past the local town cluster instead of shuttling. Campaign-behavior target, so applied
        // in this campaign-phase block alongside the other AI patches.
        TryPatchCategory("Patch59_CaravanTrade");
        // Patch81 (#542): MarriageAlignment — transpiler narrowing the AI's partner-clan draw in
        // RomanceCampaignBehavior.CheckNpcMarriages to alignment-compatible clans. The Free/Evil
        // BLOCK lives in TaomMarriageModel, not here; this only stops a blocked Free lord from
        // wasting the day's uniform draw on a clan he can never marry into. Campaign-behavior
        // target, so this block alongside Patch59. Self-bails to vanilla IL if the anchor moves.
        TryPatchCategory("Patch81_MarriageAlignment");
        // Patch68: EconomyDiagnostics — read-only town-gold telemetry. One prefix/postfix recorder on
        // SettlementComponent.ChangeGold (the pool's sole mutator, so no flow site can be missed)
        // plus four flow-tag pairs naming the caller. Answers "where does a town's daily mint go",
        // which no engine code logs. Campaign-behavior + action targets, so this block.
        // Guarded like Patch60/61/62/63: this is DIAGNOSTIC-ONLY, and an unguarded throw here would
        // abort the rest of this block — taking Patch30_MixedFormations and everything after it down
        // with it. A read-only instrument must never be able to disable gameplay patches.
        TryPatchCategory("Patch68_EconomyDiagnostics");
        TryPatchCategory("Patch30_MixedFormations");
        // Patch92: troll formations spaced for trolls (Formation.UnitDiameter getter postfix, fed by
        // TrollBruteForceMissionBehavior). Inert until a formation is at least a tenth trolls.
        TryPatchCategory("Patch92_TrollFormationSpacing");
        // Patch63 — guarded reimplementation of BannerBearerLogic.SpawnBannerBearer (issue #360):
        // the engine's reinforcement bearer spawn reads the new agent's ExtraWeaponSlot native
        // entity with no check and AVs when the banner never made it into the slot (validating
        // spawn gate / native wield-time drop). Guarded like Patch60/61/62 — a containment guard
        // must never take startup down; unresolved bindings log + fall open to vanilla.
        try
        {
            Features.BannerBearers.Hooks.BannerBearerLogic_SpawnBannerBearer_Patch.Initialize(
                IoC.Resolve<Features.BannerBearers.IBannerBearerService>(), logger);
            TryPatchCategory("Patch63_BannerBearerSpawnGuard");
        }
        catch (System.Exception ex)
        {
            logger.LogWarning($"[BannerBearers] Patch63 spawn guard failed to apply: {ex.Message}");
        }
        // Patch_MissionTime_SmartCavalryAI (Patch31, Patch31b) and Patch_MissionTime_CompanionTactics
        // (Patch35's Formation.SetMovementOrder hook) are applied in OnMissionBehaviorInitialize, and
        // Marshal's Word's thrower category by its module at the FirstMission phase, because MovementOrder.cctor
        // reads Mission.Current.CurrentTime, which is null during OnSubModuleLoad and would crash JIT prep with NRE.

        var bannerColorConfig = IoC.Resolve<IBannerColorConfigProvider>();
        var bannerColorService = IoC.Resolve<IBannerColorService>();
        var bannerHeroAdapter = IoC.Resolve<IBannerHeroAdapter>();

        Banner_TryGetBannerDataFromCode_Transpiler.Initialize(bannerColorConfig, logger);
        Clan_UpdateBannerColorsAccordingToKingdom_Patch.Initialize(bannerColorService);
        Clan_UpdateBannerColorsAccordingToKingdom_Patch.Initialize(logger);
        Clan_UpdateBannerColor_Patch.Initialize(bannerColorService, bannerHeroAdapter);
        Banner_GetFirstIconColor_Patch.Initialize(bannerColorService);
        // ADR-013: this hook's Initialize names SandBox.GauntletUI, which a server cannot load at boot.
        if (!ClientComposition.IsDedicatedServer())
            InitializeBannerEditorHook(bannerColorService, logger);
        CampaignUIHelper_GetCharacterCode_Patch.Initialize(bannerColorService, bannerHeroAdapter);
        SandBoxUIHelper_GetCharacterCode_Patch.Initialize(bannerColorService, bannerHeroAdapter);
        SPInventoryVM_UpdateCurrentCharacterIfPossible_Patch.Initialize(bannerColorService, bannerHeroAdapter);
        PartyVM_RefreshCurrentCharacterInformation_Patch.Initialize(bannerColorService, bannerHeroAdapter);
        HeroViewModel_FillFrom_Patch.Initialize(bannerColorService, bannerHeroAdapter);
        PartyCharacterVM_GetCharacterCode_Patch.Initialize(bannerColorService, bannerHeroAdapter);
        CampaignSceneNotificationHelper_CreateNotificationCharacter_Transpiler.Initialize(bannerColorService);
        Mission_SpawnAgent_Patch.Initialize(bannerColorService, bannerHeroAdapter);
        AgentVisuals_Create_Patch.Initialize(bannerColorService);
        MapConversationTableau_SpawnOpponentLeader_Patch.Initialize(bannerColorService, bannerHeroAdapter);
        MapConversationTableau_SpawnOpponentBodyguard_Patch.Initialize(bannerColorService, bannerHeroAdapter);
        MobilePartyVisualHelper_GetHumanAgentPartyVisual_Patch.Initialize(bannerColorService, bannerHeroAdapter, IoC.Resolve<IModLogger>());
        OrderOfBattleHeroItemVM_RefreshInformation_Patch.Initialize(bannerColorService, bannerHeroAdapter);

        Mission_Initialize_Patch.Initialize(logger);

        // Patch42_CastleRecruitment — castle notable recruitment. Targets AiVisitSettlementBehavior
        // (TaleWorlds.CampaignSystem, no View/Mission.cctor dependency, safe in OnSubModuleLoad). The
        // transpiler swaps the AI IsCastle gate to a runtime toggle; fail-safe. The in-castle recruit
        // is an event listener in CastleRecruitmentBehavior, not a patch.
        var castleRecruitmentSettings = IoC.Resolve<ICastleRecruitmentSettingsProvider>();
        CastleAiToggle.Initialize(castleRecruitmentSettings);
        Patch42_AiHourlyTick_Transpiler.Initialize(logger);
        TryPatchCategory("Patch42_CastleRecruitment");
        FeatureModuleHooks.RunPhase(ApplyPhase.ProcessLoad, TryPatchCategory);
        // Load-time stamps (docs/features/load-time-stamps.md): phase total now, per-category lines at game init.
        _patches.EndPhase("OnSubModuleLoad");
        // No ReportPatchFailures here: nothing receives a message yet (see the startup report in
        // OnBeforeInitialModuleScreenSetAsRoot), so this phase's failures wait for it.
    }

    protected override void OnBeforeInitialModuleScreenSetAsRoot()
    {
        base.OnBeforeInitialModuleScreenSetAsRoot();
        // Only sets a volatile flag, so it cannot throw.
        Features.ShaderCompileNotice.ShaderCompileNoticeEntry.Stop();
        // The engine calls this hook for every module with no try, and calls it again on every tick while
        // no state is active; Patch37 can swallow the throw, so one throw would re-run every module's hook
        // each tick (#807). CustomizeMenu goes through MainMenuStep.Run (one WARNING, never rethrows) and is
        // safe to repeat. SubModuleMainMenuHookTests pins this shape.
        MainMenuStep.Run("menu customization", () => IoC.Resolve<IMainMenuCustomizerService>().CustomizeMenu(), MainMenuLogger);

        // Patch55_BasicTableauRaceGuard — MUST be applied HERE, not in OnGameInitializationFinished.
        // The Save/Load hero preview (BasicCharacterTableau) renders on the COLD main menu, before any
        // game-init callback fires. The sibling CharacterTableau patches live in Patch2_RefreshTableau,
        // applied in OnGameInitializationFinished (campaign init) — too late to guard the save-list CTD
        // (Codex C1, issue #299). By here, IoC.Configure() (OnSubModuleLoad) has already set the guard,
        // and the initial module screen has not been pushed yet, so the prefix attaches before the save
        // list can render. Process-static one-shot; fail-open (a missing guard is no worse than vanilla).
        if (!_basicTableauGuardApplied)
        {
            _basicTableauGuardApplied = true;
            TryPatchCategory("Patch55_BasicTableauRaceGuard");
            FeatureModuleHooks.RunPhase(ApplyPhase.MainMenu, TryPatchCategory);
            _patches.EndPhase("MainMenu");
            // Reports OnSubModuleLoad's failures and Patch55's together. The earliest a notice can
            // be shown: Native's GauntletUISubModule, which runs before TAOM, creates the chat log
            // and the inquiry manager in this hook, and InformationManager queues nothing sent
            // before them. An inquiry, not a chat line: the initial screen clears the chat log
            // after the splash video (GauntletInitialScreen.OnInitialize, ClearAllMessages).
            ReportPatchFailures(new TextObject("{=taom_patch_apply_phase_startup}startup"), persistent: true);
        }


        // BattleLoadDiagnostics collection: a battle/scene load that hung last session left
        // an inflight marker (phase-4 wrote it; phase-6/end never ran to clear it). If it
        // survived to this main menu, the previous load never finished — surface a notice so
        // the player knows to send the diagnostic log. See docs/features/battle-load-diagnostics.md.
        bool stallShown = false;
        try
        {
            var stallMarker = IoC.Resolve<Features.BattleLoadDiagnostics.IBattleLoadStallMarker>();
            var stale = stallMarker?.TryConsumeStaleMarker();
            if (stale != null)
            {
                stallShown = true;
                Features.BattleLoadDiagnostics.StallReportNotifier.Notify(stale);
            }
        }
        catch { /* never block the main menu over a diagnostic */ }
        // Any other session that ended without the clean unload line: offer the bug report (crash-report.md).
        // Once per launch; a launch that showed the stall notice uses its turn here, so no later menu offers it.
        // A try of its own, so a stall marker that throws does not skip the offer (#1297).
        try
        {
            Features.CrashReport.BugReport.BugReportStartup.CheckPreviousSession(
                IoC.Resolve<IModLogger>(), stallNoticeShown: stallShown);
        }
        catch { /* never block the main menu over a diagnostic */ }

        // Session-wide memory telemetry (#386): periodic [MemSample] lines + low-commit-headroom
        // WARN so a native OOM CTD self-identifies from the log tail (#385 was only diagnosable by
        // parsing the 1.3 GB dump). Gating lives inside Poll on its OWN MCM toggle — the master
        // battle-load toggle must not silently kill session-wide crash forensics.
        //
        // Started HERE, not in OnGameInitializationFinished: that hook only runs once a game is
        // loading, so no [MemSample] line was EVER written at the main menu — and the A-vs-B menu
        // delta is what docs/investigations/native-commit-audit-2026-08.md calls the measurement
        // that most tightens attribution. taom.print_memory cannot fill that gap either, because its
        // RunAnywhere gate returns "Campaign was not started." before a game loads.
        //
        // Safe this early: MemorySampleReader is pure kernel32/psapi P/Invoke with no engine state,
        // the settings provider fails open when MCM has not registered yet, and IoC + FileLogger are
        // both live by here (the block above uses them). Start() is idempotent, which matters
        // because this hook fires on EVERY return to the main menu — pinned by
        // MemoryPressureSamplerTests.Start_CalledTwice_ReusesTheSameTimer.
        try { IoC.Resolve<Features.BattleLoadDiagnostics.MemoryPressureSampler>().Start(); }
        catch { /* never block the main menu over a diagnostic */ }

        // Screen-transition memory anchors (#386 follow-up). ScreenManager.OnPushScreen /
        // OnPopScreen are public static events (verified v1.4.8, ScreenManager.cs:114/116), so this
        // needs no Harmony patch and pays nothing per frame: one line per screen open/close. It
        // labels the map/UI path that the periodic [MemSample] series can only trace anonymously —
        // a measured session grew 10,646 -> 19,032 MB privMB with ZERO missions, and nothing said
        // which screen. Same hook and same MCM toggle as the sampler above, and Start() is likewise
        // idempotent because this hook fires on EVERY return to the main menu — pinned by
        // MemoryStationSamplerTests.Start_CalledTwice_SubscribesOnlyOnce.
        try { IoC.Resolve<Features.BattleLoadDiagnostics.MemoryStationSampler>().Start(); }
        catch { /* never block the main menu over a diagnostic */ }

        // No heap release on screen pop, on purpose: GameStateManager.OnPopState and OnPushState
        // already end with Common.MemoryCleanupGC() (installed v1.4.8, GameStateManager.cs:278/306),
        // and the inventory/party/character screens close through PopState. A release built here on
        // 2026-09-12 was a second full collection right before the engine's own and was removed
        // the same day (docs/reviews/rca-memory-instruments-2026-09-12.md).

        // DevConsole discovery audit: ask the engine whether it actually registered TAOM's taom.*
        // console commands. CollectCommandLineFunctions is invoked from TaleWorlds.Native.dll, so its
        // timing relative to our assembly load is not knowable offline — but HasFunctionForCommand is
        // public, so we can just ask. Queries a vanilla control command too, which is what makes a
        // negative reading distinguishable between "too early" and "our command was dropped".
        // Goes quiet once the answer is conclusive. See docs/features/dev-console.md.
        try
        {
            Features.DevConsole.DevConsoleDiscoveryAudit.Run(IoC.Resolve<IModLogger>());
        }
        catch { /* never block the main menu over a diagnostic */ }

        // Pre-compile Shaders: PARKED again 2026-09-25 (more problems than it is worth for now; earlier
        // park 2026-08-20 to 2026-09-11, #560). This AddInitialStateOption call is the feature's ONLY
        // entry point into ShaderPrecompileRunner.Begin(), so with it commented out no walk can start.
        // Re-enabling: uncomment this block, the Patch21 wiring in OnSubModuleLoad, and the
        // two MCM attribute stacks in TaomSettings.cs. The MCM master toggle cannot do the park on its
        // own: TaomSettings persists as json2, so existing installs keep true on disk.
        // See docs/features/shader-precompilation.md.
        // if (Module.CurrentModule.GetInitialStateOptionWithId("TaomPrecompileShaders") == null)
        // {
        //     Module.CurrentModule.AddInitialStateOption(new InitialStateOption(
        //         id:                  "TaomPrecompileShaders",
        //         name:                new TextObject("{=taom_precompile_shaders}Pre-compile Shaders"),
        //         orderIndex:          100,
        //         action:              () => InformationManager.ShowInquiry(new InquiryData(
        //             new TextObject("{=taom_precompile_inquiry_title}Shader Pre-compilation").ToString(),
        //             // {newline} is a GameTexts variable bound only once a Game has initialized; at the cold
        //             // main menu it would expand to nothing, so it is bound here before ToString().
        //             new TextObject("{=taom_precompile_inquiry_body}Loads a series of hidden battles containing the troops, lords and battle equipment of TAOM and the base game, so their shaders are compiled now instead of during your first battle against each culture.{newline}{newline}This takes a while: expect 20 to 70 minutes on a fresh shader cache. Leave the game running and do not start another battle; progress shows on the loading screen and as a status line. Hold Ctrl+Shift+K at any time to cancel.{newline}{newline}The game clears its compiled shaders whenever your module list changes, so run this again after adding, removing or reordering mods.{newline}{newline}Scene passes (terrain and atmosphere shaders for TAOM's own battle scenes) are off by default because they crash some GPUs. Turn them on under Mod Options, TAOM, Graphics/Shader Precompilation if you want them.{newline}{newline}When you see 'Shader pre-compilation COMPLETE', you can play.")
        //                 .SetTextVariable("newline", "\n").ToString(),
        //             true, true, "Start", "Cancel",
        //             () =>
        //             {
        //                 _shaderTickAccumulator = 0f;
        //                 _shaderRunner?.Begin();
        //             },
        //             () => InformationManager.HideInquiry())),
        //         isDisabledAndReason: () => (false, new TextObject("")),
        //         enabledHint:         new TextObject("{=taom_precompile_hint}Pre-compiles the troop and equipment shaders so first battles do not stutter or stall. Re-run after any change to your mod list: the game clears its compiled shaders when the module list changes."),
        //         // Hidden live when the MCM master toggle is off (no relaunch needed). Defaults to shown
        //         // if settings aren't resolvable yet. The scene-pass toggle is read inside Begin().
        //         isHidden:            () => !(Features.TaomSettings.Instance?.EnableShaderPrecompilation ?? true)));
        // }
    }

    private static IModLogger? MainMenuLogger() => IoC.Resolve<IModLogger>();

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RegisterHotKeyCategories()
    {
        // Publish the time controls as native rebindable game keys so they appear in
        // Options > Keybindings > Campaign Map. Registering here is deliberate: it is after Native's
        // ViewSubModule has called RegisterInitialContexts (which CLEARS every category, so a
        // context registered before it would be silently dropped), and RegisterContext flags the
        // manager for a reload, so the player's saved bindings still land from BannerlordGameKeys.xml
        // on the next tick.
        try
        {
            TaomTimeControlHotKeyCategory.Register();
        }
        catch (System.Exception ex)
        {
            IoC.Resolve<IModLogger>().LogWarning(
                $"[TimeAcceleration] hotkey registration failed, keys fall back to unbound: {ex.GetType().Name}: {ex.Message}");
        }

        // Same deal for the in-mission career ability key, which shipped hardcoded to V. It lands
        // under Options > Keybindings > Action rather than Campaign Map because that is where it is
        // pressed. Registered separately so its Options label and its saved binding both carry the
        // career category id.
        try
        {
            Features.CareerSystem.Abilities.TaomCareerHotKeyCategory.Register();
        }
        catch (System.Exception ex)
        {
            IoC.Resolve<IModLogger>().LogWarning(
                $"[CareerSystem] hotkey registration failed, ability key falls back to unbound: {ex.GetType().Name}: {ex.Message}");
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void InitializeFactionUi()
    {
        try
        {
            Features.FactionUI.Hooks.FactionUIPatchContext.Initialize(
                IoC.Resolve<Features.FactionUI.Menus.FrontEndMovieService>(),
                IoC.Resolve<Features.FactionUI.Resources.FrontEndSpriteService>(),
                IoC.Resolve<Features.FactionUI.Menus.MenuMediaService>(),
                IoC.Resolve<Features.FactionUI.Menus.LoadingImageService>(),
                IoC.Resolve<TAOM.Adapters.IMenuMusicAdapter>(),
                IoC.Resolve<TAOM.Adapters.IFrontEndStateAdapter>(),
                IoC.Resolve<Features.FactionUI.UI.FrontEndScreenEffects>(),
                IoC.Resolve<Features.FactionUI.CharacterCreation.FaceGenCameraService>(),
                IoC.Resolve<Features.FactionUI.Presets.FactionPresetService>(),
                IoC.Resolve<IModLogger>());
            Features.FactionUI.UI.Widgets.FactionUIWidgetContext.Initialize(
                IoC.Resolve<Features.FactionUI.CharacterCreation.NarrativeThemeIconMap>());
            _factionUiTicker = IoC.Resolve<Features.FactionUI.FactionUITicker>();
            TryPatchCategory("Patch95_FactionUI");
        }
        catch (System.Exception ex)
        {
            IoC.Resolve<IModLogger>().LogError($"[FactionUI] init failed, vanilla menus kept: {ex.GetType().Name}: {ex.Message}");
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ApplyTooltipProbes()
    {
        try
        {
            Features.DevConsole.Hooks.Patch79_MapInfoItemVM_ExecuteBeginHint_Probe.Initialize(IoC.Resolve<IModLogger>());
            Features.DevConsole.Hooks.Patch79_GauntletInformationView_OnShowTooltip_Probe.Initialize(IoC.Resolve<IModLogger>());
            TryPatchCategory("Patch79_TooltipDiagnostics");
        }
        catch (System.Exception ex)
        {
            IoC.Resolve<IModLogger>().LogWarning($"[DevConsole] Patch79 tooltip probes failed to apply: {ex.Message}");
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void InitializeCustomBattleHooks(IModLogger logger) =>
        CustomBattlesIoC.InitializeHooks(
            IoC.Resolve<IOnGetCustomBattleCommanders>(),
            IoC.Resolve<IOnGetCustomBattleFactions>(),
            IoC.Resolve<IOnGetDefaultTroopOfFormation>(),
            IoC.Resolve<ISideCommanderFilter>(),
            IoC.Resolve<ICustomBattleFactionSelectionFactory>(),
            logger);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void InitializeBannerEditorHook(IBannerColorService bannerColorService, IModLogger logger) =>
        BannerEditorView_OnTick_Patch.Initialize(bannerColorService, logger);

    public override void OnGameEnd(Game game)
    {
        base.OnGameEnd(game);

        // #425 — the exit-stall window must die with the Game that opened it. A post-battle
        // quit-to-menu leaves the mission-exit window armed with no map tick
        // ever coming, so ExitStallSampler kept firing Thread.Suspend stack captures INTO the
        // next campaign's load (observed live: samples during MBObjectManager.LoadXML, the
        // heaviest allocation phase in the process — the class's own documented suspend-mid-GC
        // hazard). ResetLifecycle's window close is deliberately unconditional, same reasoning
        // as the PlayerEncounter.Start site.
        try
        {
            IoC.Resolve<Features.BattleLoadDiagnostics.IBattleLoadDiagnosticsService>()?.ResetLifecycle();
        }
        catch { /* diagnostic is best-effort, never break OnGameEnd */ }

        // ArmyTargeting holds two process-lifetime singletons that cache Settlement objects
        // and a Campaign reference. Campaign.OnDestroy nulls Campaign.Current but nothing
        // tells them, so without this the finalized campaign stays reachable through the
        // whole of the next campaign's load.
        try
        {
            IoC.Resolve<TAOM.Adapters.IMapReachAdapter>()?.Reset();
            IoC.Resolve<Features.ArmyTargeting.ITargetScoreContextFactory>()?.Reset();
            // Enlistment's singletons cache the commander MobileParty and an Army (field clears only).
            IoC.Resolve<Features.Enlistment.IServiceMaintenanceService>()?.ResetSessionCaches();
        }
        catch { /* teardown is best-effort, never break OnGameEnd */ }

        // #704: quitting from the themed faction screen (its Main Menu button or Esc) pops the
        // character-creation state without finalizing the culture stage's view, so the screen and a
        // pending hero pick would stay referenced into the next campaign; Player Switcher comes back.
        try
        {
            IoC.Resolve<Features.FactionUI.FactionScreen.FactionScreenLauncher>()?.ResetForGameEnd();
        }
        catch { /* teardown is best-effort, never break OnGameEnd */ }

        // [MapProfileSummary] for the campaign session that just ended (Patch101, default off; a no-op when
        // the map profiler is not installed). An in-campaign load can skip OnGameEnd, so the profiler also
        // closes a session when it sees a new campaign.
        try { Features.MapPerf.Hooks.MapSessionHooks.EndSession("gameEnd"); }
        catch { /* diagnostic is best-effort, never break OnGameEnd */ }
    }

    protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
    {
        base.OnGameStart(game, gameStarterObject);
        // Load-time stamps (docs/features/load-time-stamps.md): null unless "Enable Load-Time Stamps" is on.
        var hookStamp = Features.LoadTimeStamps.LoadTimeStampsHooks.StartHook("OnGameStart", game?.GameType?.GetType().Name);

        // Session-level diagnostic snapshot: OS / CLR / mod list / mod-stack
        // assembly versions / campaign context. Runs once per session and is
        // idempotent so OnGameStart on save-load doesn't spam.
        try
        {
            IoC.Resolve<Features.MissionDiagnostic.IMissionDiagnosticService>()?.LogSessionSnapshot();
        }
        catch { /* diagnostic is best-effort, never break OnGameStart */ }
        hookStamp?.Mark("session_snapshot");

        RegisterCustomBattleModels(gameStarterObject);

        if (gameStarterObject is CampaignGameStarter campaignStarter)
        {
            // Campaign start options first: on a new campaign this pins the start screen's choices into the
            // campaign's own options before any feature reads them (docs/features/campaign-start-options.md).
            IoC.Resolve<TAOM.Features.CampaignStartOptions.ICampaignStartSession>().Begin();

            // Registration order is preserved exactly from the pre-extraction inline block:
            // vanilla-behavior removals precede their TAOM replacements, and the LotrIssues suppression
            // must run inside this OnGameStart (after Sandbox registered its behaviors) — so the
            // groups below are invoked in the original statement order.
            // Phase 9b #173 — careerPassives resolved once for the whole CulturalFeats + CareerSystem
            // + TroopProgression model registration block. Replaces all CareerPassiveHelper static
            // calls with instance-injected ICareerPassiveService.
            var careerPassives = IoC.Resolve<TAOM.Features.CareerSystem.ICareerPassiveService>();
            // Resolved once for the cultural-feat model group (RegisterCulturalFeatModels).
            var culturalFeats = IoC.Resolve<TAOM.Features.CulturalFeats.ICulturalFeatsService>();

            RegisterProgressionAndIdentity(campaignStarter, careerPassives);
            RegisterRaceAgeAndFamily(campaignStarter);
            RegisterDiplomacyAndConflict(campaignStarter);
            RegisterCulturalFeatModels(campaignStarter, culturalFeats, careerPassives);
            RegisterBattleBalanceAndTargeting(campaignStarter);
            RegisterSpecialResourcesAndCareers(campaignStarter, careerPassives);
            RegisterCampaignLifeBehaviors(campaignStarter);
        }
        hookStamp?.Mark("hand_wired");

        // Feature modules last: their behaviors and models follow every hand-wired one (a Custom
        // Battle starter gets only CustomBattle-target models).
        FeatureModuleHooks.AddGameStartContent(gameStarterObject);
        hookStamp?.Mark("feature_modules");
        hookStamp?.End();
    }

    // [SaveLoad] campaign-launch memory stamps. Engine order for a saved campaign (installed
    // v1.4.8 Campaign.cs:1420-1452): OnGameLoaded, then LoadBehaviorData (AllBehaviorDataLoaded),
    // RegisterEvents, ..., then OnGameInitializationFinished. The 2026-09-12 live run measured
    // 95 s and +2.7 GB between AllBehaviorDataLoaded and the map screen with nothing in either
    // log (#509 saw the same window stall for 10 minutes); the GameInitializationFinished stamp
    // bisects it, and this one brackets the behavior-data load from above. OnGameLoaded never
    // fires for a NEW campaign. Thin and guarded: a diagnostic must never fail a load. Both
    // virtuals verified public on the installed v1.4.8 MBSubModuleBase.
    public override void OnGameLoaded(Game game, object initializerObject)
    {
        base.OnGameLoaded(game, initializerObject);
        StampSaveLoadPhase(Features.SaveLoadDiagnostics.Domain.SaveLoadPhase.GameLoaded);
    }

    private bool TryPatchCategory(string category) => _patches.TryApply(category);

    // One notice per phase naming every category that failed, so a dead crash guard is never
    // silent: a red chat line, or an inquiry the player dismisses when a screen change would clear
    // the chat log first. The notice itself must never break the phase, hence the catch. The
    // button reuses vanilla's own "Ok" row (Native global_strings.xml str_ok), already translated.
    private void ReportPatchFailures(TextObject phase, bool persistent = false)
    {
        var failures = _patches.TakeFailureSummary(phase);
        if (failures == null) return;
        try
        {
            var summary = failures.ToString();
            if (persistent)
                InformationManager.ShowInquiry(new InquiryData(
                    new TextObject("{=taom_patch_apply_notice_title}TAOM").ToString(), summary, true, false,
                    new TextObject("{=oHaWR73d}Ok").ToString(), string.Empty, null, null));
            else
                InformationManager.DisplayMessage(new InformationMessage(summary, Colors.Red));
        }
        catch (System.Exception ex)
        {
            IoC.Resolve<IModLogger>().LogError($"[PatchApply] failure notice not shown: {ex.Message}");
        }
    }

    // The GameInitializationFinished stamp lives in the existing OnGameInitializationFinished
    // override further down, ahead of its once-per-process patch guard.
    private static void StampSaveLoadPhase(Features.SaveLoadDiagnostics.Domain.SaveLoadPhase phase)
    {
        try
        {
            IoC.Resolve<Features.SaveLoadDiagnostics.ISaveLoadDiagnosticsService>()
                .LogPhase(phase, Features.BattleLoadDiagnostics.ProcessMemoryTokens.Format());
        }
        catch { /* never fail a load over a diagnostic */ }
    }

    // Character identity, creation, and troop-progression registrations (ADR-002 extraction of the
    // former OnGameStart inline block — bodies are verbatim, order unchanged).
    private static void RegisterProgressionAndIdentity(
        CampaignGameStarter campaignStarter,
        ICareerPassiveService careerPassives)
    {
        var racePersistenceService = IoC.Resolve<IRacePersistenceService>();
        campaignStarter.AddBehavior(new RacePersistenceBehavior(racePersistenceService));

        var bannerInjectionService = IoC.Resolve<IBannerInjectionService>();
        var bannerExclusionService = IoC.Resolve<IBannerExclusionService>();
        campaignStarter.AddBehavior(new BannerInjectionBehavior(bannerInjectionService, bannerExclusionService,
            IoC.Resolve<Features.CoopInterop.ICoopSessionProvider>()));

        var ccContentService = IoC.Resolve<ICharacterCreationContentService>();
        var ccLogger = IoC.Resolve<IModLogger>();
        campaignStarter.AddBehavior(new CharacterCreationRegistrationBehavior(ccContentService, ccLogger));

        // #514 Player Switcher. Registers its own character-creation handler at priority 1100,
        // deliberately after the 1050 above: by then every TAOM grant has landed on the throwaway
        // creation hero, so taking over a lord needs no repair. Registration is wrapped inside the
        // behaviour, because a duplicate priority throws out of the engine's handler dispatch.
        campaignStarter.AddBehavior(new TAOM.Features.PlayerSwitcher.PlayerSwitchRegistrationBehavior(
            IoC.Resolve<TAOM.Features.PlayerSwitcher.IHeroSwitchService>(),
            IoC.Resolve<TAOM.Features.PlayerSwitcher.ISwitchPlanner>(),
            IoC.Resolve<TAOM.Features.PlayerSwitcher.IPlayerSwitchSession>(),
            IoC.Resolve<TAOM.Features.PlayerSwitcher.IPlayerSwitchSessionWriter>(),
            IoC.Resolve<TAOM.Features.PlayerSwitcher.IPlayerSwitchPolicyProvider>(),
            IoC.Resolve<Features.CareerSystem.ICareerDataService>(),
            IoC.Resolve<TAOM.Adapters.IPlayerPartyAdapter>(),
            IoC.Resolve<TAOM.Adapters.IInquiryAdapter>(),
            IoC.Resolve<TAOM.Adapters.IPlayerIdentityAdapter>(),
            ccLogger));

        // #704: applies a hero picked on Kysaro's faction screen at character-creation handler priority
        // 1060, after TAOM's own 1050 finalize, as his postfix on that finalize did; skips a taken-over
        // hero's creation to the career choice; clears the pick when a new character creation starts.
        campaignStarter.AddBehavior(new Features.FactionUI.Presets.FactionPresetRegistrationBehavior(
            IoC.Resolve<Features.FactionUI.Presets.FactionPickService>(),
            ccLogger));

        // #514 — offers an adopted player a place in their culture's kingdom, once, after
        // character creation ends. Gated on an actual adoption, unlike the predecessor mod's
        // version which asked every player regardless.
        campaignStarter.AddBehavior(new TAOM.Features.PlayerSwitcher.KingdomJoinOfferBehavior(
            IoC.Resolve<TAOM.Features.PlayerSwitcher.IKingdomJoinOfferService>(),
            ccLogger));

        // #550 — a campaign saved before the takeover reassigned clan leadership has the AI king as
        // Clan.PlayerClan.Leader, so the player can never vote and every kingdom decision popup
        // renders already resolved and unclosable. Promotes the player once, through vanilla
        // succession, at session launch; declines in every other state.
        campaignStarter.AddBehavior(new TAOM.Features.PlayerSwitcher.PlayerClanLeadershipRepairBehavior(
            IoC.Resolve<TAOM.Features.PlayerSwitcher.IPlayerClanLeadershipService>(),
            ccLogger));

        // Re-applies the character-creation package when a multiplayer join swaps the controlled
        // hero out from under it. Inert in single-player. Field report 2026-08-03 §1 + §7.
        campaignStarter.AddBehavior(new TAOM.Features.PlayerPossession.PlayerPossessionBehavior(
            IoC.Resolve<TAOM.Features.PlayerPossession.IPlayerPossessionService>(),
            IoC.Resolve<TAOM.Features.PlayerPossession.IJoinReconciliationService>(),
            IoC.Resolve<ICareerDataService>(),
            ccLogger));

        campaignStarter.RemoveBehaviors<InitialChildGenerationCampaignBehavior>();
        var childGenService = IoC.Resolve<IInitialChildGenerationService>();
        campaignStarter.AddBehavior(new TaomInitialChildGenerationBehavior(childGenService));

        var aiPartySize = IoC.Resolve<TAOM.Features.AiPartySize.IAiPartySizeService>();

        // Party size limits are cached per party on MemberRoster.VersionNo, so an MCM change would
        // otherwise not bite until some unrelated roster event bumped that counter. Idempotent:
        // re-attaching to the same settings object on a second campaign is a no-op.
        IoC.Resolve<TAOM.Features.AiPartySize.IAiPartySizeSettingsWatcher>()
            .EnsureSubscribed(TaomSettings.Instance);

        var costService = IoC.Resolve<ITroopCostService>();
        // Phase 9b #180 / partial #148 — IWageModifierService extraction. Hoists garrison-wage
        // feat loop + Mordor/Gundabad/Umbar party-wage feats + Rohan mounted-wage scaling +
        // recruitment-cost feats out of the model body, satisfying gamemodels.md rule 4.
        var wageModifiers = IoC.Resolve<IWageModifierService>();
        var volunteerService = IoC.Resolve<IVolunteerTierService>();
        var recruitmentService = IoC.Resolve<IVolunteerRecruitmentService>();
        var volunteerContextAdapter = IoC.Resolve<IVolunteerContextAdapter>();
        var recruitmentAlignment = IoC.Resolve<TAOM.Features.AlignmentRecruitment.IRecruitmentAlignmentService>();
        campaignStarter.AddModel(new TaomCharacterStatsModel(careerPassives,
            IoC.Resolve<TAOM.Features.CombatMechanics.IRaceCombatModifiersResolver>()));
        campaignStarter.AddModel(new TaomPartyWageModel(costService, careerPassives, wageModifiers, aiPartySize));
        campaignStarter.AddModel(new TaomVolunteerModel(volunteerService, recruitmentService, volunteerContextAdapter, IoC.Resolve<VolunteerProductionService>(), recruitmentAlignment, IoC.Resolve<ICastleRecruitmentService>(), IoC.Resolve<TAOM.Features.AlignmentDesertion.IDesertionRecruitGuard>()));

        // Prisoner-recruitment morale waiver: no morale lost recruiting a prisoner of your own
        // faction or alignment side (Isengard taking on Mordor/Gundabad/Dunland troops). Vanilla
        // charges -1/-2 regardless. Registering here (OnGameStart) puts TAOM after SandBox's
        // DefaultPrisonerRecruitmentCalculationModel in the backwards model scan, so ours resolves.
        campaignStarter.AddModel(new TaomPrisonerRecruitmentCalculationModel(
            IoC.Resolve<TAOM.Features.PrisonerRecruitment.IPrisonerRecruitmentMoraleService>(), careerPassives, IoC.Resolve<TAOM.Features.AlignmentDesertion.IDesertionRecruitGuard>()));

        // NavalTravel — PARKED 2026-06-26: TAOM_Map's navmesh isn't set up to take advantage of naval
        // travel (no naval region navmesh → AI can't route at sea; #296/#120), so the feature is disabled
        // at the wiring level — registering nothing keeps vanilla DefaultPartyNavigationModel + vanilla
        // navmesh regardless of any persisted MCM toggle. All code/tests/fixes are preserved for re-enable.
        // RE-ENABLE: uncomment this model registration + the Patch54/Patch57 blocks in
        // OnGameInitializationFinished, and flip the `enabled` defaults back to true.
        // campaignStarter.AddModel(new TaomPartyNavigationModel(IoC.Resolve<INavalTravelService>(), IoC.Resolve<IModLogger>()));
    }

    // Race-appropriate aging/pregnancy/hero-creation + the Ringwraith family block.
    private static void RegisterRaceAgeAndFamily(CampaignGameStarter campaignStarter)
    {
        var raceAgeService = IoC.Resolve<IRaceAgeService>();
        var heroAgeAdapter = IoC.Resolve<IHeroAgeAdapter>();
        var raceAgeLogger = IoC.Resolve<IModLogger>();
        campaignStarter.AddBehavior(new RaceAgeBehavior(raceAgeService, heroAgeAdapter, raceAgeLogger,
            IoC.Resolve<Features.CoopInterop.ICoopSessionProvider>()));
        campaignStarter.AddModel(new TaomAgeModel(raceAgeService));
        campaignStarter.AddModel(new TaomPregnancyModel(raceAgeService));
        // Generated lords wear a kit their culture's XML lords of the same race and sex share
        // (LordKitSelector); both models fall back to vanilla's pick when there is none.
        var lordKits = IoC.Resolve<ILordKitDonorAdapter>();
        campaignStarter.AddModel(new TaomHeroCreationModel(lordKits));
        campaignStarter.AddModel(new TaomEquipmentSelectionModel(lordKits));

        // TaomMarriageModel is the mod's ONLY MarriageModel and carries two rules, because the
        // engine resolves exactly one model per type — a second AddModel would silently shadow one
        // of them. (1) Ringwraiths (Witch-King + Nazgûl) take no spouse/parents/children: block
        // their marriage (so no spouse ⇒ no children) + a defensive clear-on-load for pre-feature
        // saves. (2) #542 — a Free-aligned hero may not marry an Evil-aligned one.
        var nazgulRegistry = IoC.Resolve<INazgulRegistry>();
        campaignStarter.AddModel(new TaomMarriageModel(
            nazgulRegistry, IoC.Resolve<Features.MarriageAlignment.IMarriageAlignmentService>()));
        campaignStarter.AddBehavior(new NazgulFamilyBehavior(nazgulRegistry,
            IoC.Resolve<Features.CoopInterop.ICoopSessionProvider>(), IoC.Resolve<IModLogger>()));
    }

    // Diplomacy / War of the Ring / siege defense / execution-relation registrations.
    private static void RegisterDiplomacyAndConflict(CampaignGameStarter campaignStarter)
    {
        var diplomacyService = IoC.Resolve<IDiplomacyService>();
        var wotrService = IoC.Resolve<IWarOfTheRingService>();
        var diplomacyLogger = IoC.Resolve<IModLogger>();
        // ShouldDeferToHost, not raw presence: gating shared-world decisions on "a co-op module is
        // installed" disabled TAOM's diplomacy for a solo player who merely had it enabled, and for
        // the co-op host itself. See ICoopSessionProvider.
        var coopSession = IoC.Resolve<TAOM.Features.CoopInterop.ICoopSessionProvider>();
        // Hostile Peace (docs/features/hostile-peace.md). Block D: the three player alliance paths take the service, so the
        // player's kingdom does not ally across the Free/Evil line unless "Allow Player Alliances With Anyone" is on.
        var hostilePeace = IoC.Resolve<Features.HostilePeace.HostilePeaceService>();
        campaignStarter.AddBehavior(new DiplomacyBehavior(diplomacyService, diplomacyLogger, coopSession));
        campaignStarter.AddBehavior(new PlayerAllianceProposalBehavior(diplomacyService, coopSession, diplomacyLogger, hostilePeace));
        campaignStarter.AddModel(new TaomAllianceModel(diplomacyService, hostilePeace));
        campaignStarter.AddModel(new TaomKingdomDecisionPermissionModel(diplomacyService, wotrService,
            IoC.Resolve<IOnAllianceAction>(), coopSession, hostilePeace));
        campaignStarter.AddModel(new TaomDiplomacyModel(wotrService, coopSession, IoC.Resolve<IOnAllianceAction>(), IoC.Resolve<Features.Relations.IPersonalRelationService>(),
            IoC.Resolve<Features.KingdomAllegiance.KingdomAllegianceService>(), IoC.Resolve<Features.KingdomAllegiance.Models.AllegianceFactsReader>()));
        // Blocks B and C: no trade agreement between Hostile realms, and the player meets their settlements as at war while
        // they are at peace. TAOM overrides neither model anywhere else.
        campaignStarter.AddModel(new TaomTradeAgreementModel(hostilePeace, coopSession));
        campaignStarter.AddModel(new TaomSettlementAccessModel(hostilePeace));
        campaignStarter.AddModel(new TaomCrimeModel(hostilePeace));

        var wotrLogger = IoC.Resolve<IModLogger>();
        // #764: must stay `new` per campaign. Its constructor resets the process-lifetime WotR service;
        // a container singleton would reset it once per process (WarOfTheRingWiringTests).
        campaignStarter.AddBehavior(new WarOfTheRingBehavior(wotrService, wotrLogger,
            IoC.Resolve<Features.CoopInterop.ICoopSessionProvider>()));
        // WotR Momentum #327. #773: must stay `new` per campaign; its constructor resets the
        // process-lifetime momentum store (PerCampaignBehaviorWiringTests).
        campaignStarter.AddBehavior(new Features.WarOfTheRingMomentum.WarOfTheRingMomentumBehavior(
            IoC.Resolve<Features.WarOfTheRingMomentum.IMomentumStateStore>(),
            IoC.Resolve<Features.WarOfTheRingMomentum.IMomentumEventService>(),
            IoC.Resolve<Features.WarOfTheRingMomentum.IMomentumEnrollmentService>(),
            IoC.Resolve<Features.WarOfTheRingMomentum.IMomentumVictoryService>(),
            IoC.Resolve<IWarEventSnapshotAdapter>(),
            IoC.Resolve<Features.WarOfTheRingMomentum.IMomentumSettingsProvider>(),
            wotrService,
            IoC.Resolve<Features.WarOfTheRingMomentum.UI.IMomentumUIService>(),
            IoC.Resolve<IModLogger>(),
            IoC.Resolve<Features.CoopInterop.ICoopSessionProvider>()));

        var siegeDefenseService = IoC.Resolve<ISiegeDefenseService>();
        var siegeDefenseLogger = IoC.Resolve<IModLogger>();
        campaignStarter.AddBehavior(new SiegeDefenseBehavior(siegeDefenseService, siegeDefenseLogger,
            IoC.Resolve<Features.CoopInterop.ICoopSessionProvider>()));
        campaignStarter.AddModel(new TaomSiegeEventModel(IoC.Resolve<ISiegeEngineAvailabilityService>(), IoC.Resolve<Features.SiegeClock.SiegeClockService>(), IoC.Resolve<Features.CoopInterop.IPlayerControlQuery>()));

        // TaomExecutionRelationModel was removed at the v1.5.x bump: vanilla deleted
        // ExecutionRelationModel engine-wide, so there is no base to override. Both halves of the
        // alignment rule now live on the Blood Feud seam: the trait half in
        // TraitLevelingHelper_OnBloodFeudStarted_Patch, the relation half in
        // ExecutionCampaignBehavior_BloodFeudRelationPenalty_Patch (both Patch14_Execution).
    }

    // Cultural feat models — Phase 9b #144/#176: dispatch logic extracted to
    // ICulturalFeatsService. Each model is a thin boundary that converts
    // CultureObject → ICultureFeatAdapter and delegates (gamemodels.md rule 4).
    // `culturalFeats` is passed in (hoisted resolve).
    private static void RegisterCulturalFeatModels(
        CampaignGameStarter campaignStarter,
        TAOM.Features.CulturalFeats.ICulturalFeatsService culturalFeats,
        ICareerPassiveService careerPassives)
    {
        campaignStarter.AddModel(new TaomArmyManagementModel(culturalFeats));
        // #765 M8: the Eye of Sauron hunter's speed floor and host size seams read one shared hook.
        var eyeOfSauron = IoC.Resolve<TAOM.Features.EyeOfSauron.IEyeOfSauronHook>();
        campaignStarter.AddModel(new TaomPartySpeedModel(culturalFeats, careerPassives, eyeOfSauron));
        campaignStarter.AddModel(new TaomSettlementProsperityModel(culturalFeats));
        campaignStarter.AddModel(new TaomSettlementMilitiaModel(culturalFeats));
        campaignStarter.AddModel(new TaomBuildingConstructionModel(culturalFeats));
        campaignStarter.AddModel(new TaomVillageProductionModel(culturalFeats, IoC.Resolve<TAOM.Features.FortProduction.FortProductionService>()));
        campaignStarter.AddModel(new TaomCaravanModel(culturalFeats, IoC.Resolve<TAOM.Features.CaravanTrade.ICaravanTradeService>()));
        campaignStarter.AddModel(new TaomBattleRewardModel(culturalFeats, careerPassives));
        campaignStarter.AddModel(new TaomTournamentModel(IoC.Resolve<TAOM.Features.Arena.ITournamentService>()));
        campaignStarter.AddModel(new TaomPartyTroopUpgradeModel(culturalFeats, careerPassives, IoC.Resolve<ITroopCostService>()));
        var aiPartySize = IoC.Resolve<TAOM.Features.AiPartySize.IAiPartySizeService>();
        campaignStarter.AddModel(new TaomPartySizeModel(culturalFeats, careerPassives, IoC.Resolve<ITroopWeightService>(), aiPartySize, IoC.Resolve<IModLogger>(), eyeOfSauron));
        campaignStarter.AddModel(new TaomFoodConsumptionModel(culturalFeats, aiPartySize, careerPassives, IoC.Resolve<Features.SiegeClock.SiegeClockService>(), IoC.Resolve<Features.CoopInterop.IPlayerControlQuery>()));
        campaignStarter.AddModel(new TaomSettlementLoyaltyModel(culturalFeats, IoC.Resolve<IRevoltTuningConfigProvider>()));
        campaignStarter.AddModel(new TaomSettlementFoodModel(IoC.Resolve<ISettlementFoodService>(), IoC.Resolve<ISettlementFoodConfigProvider>(), IoC.Resolve<IBattleBalanceConfigProvider>(), IoC.Resolve<Features.SiegeClock.SiegeClockService>(), IoC.Resolve<TAOM.Features.CulturalFeats.HomelandStronghold>()));
        campaignStarter.AddModel(new TaomSettlementEconomyModel(IoC.Resolve<ISettlementEconomyService>(), IoC.Resolve<ISettlementEconomyConfigProvider>()));
        campaignStarter.AddModel(new TaomBanditDensityModel(IoC.Resolve<IBanditScalingService>(), IoC.Resolve<IHideoutBossFightService>()));
        campaignStarter.AddModel(new TaomPartyMoraleModel(culturalFeats, careerPassives, IoC.Resolve<TAOM.Features.WarChronicle.Effects.WarMoraleService>(), IoC.Resolve<Features.CoopInterop.IPlayerControlQuery>()));
        campaignStarter.AddModel(new TaomSmithingModel(culturalFeats, careerPassives));
        campaignStarter.AddModel(new TaomClanFinanceModel(
            culturalFeats,
            IoC.Resolve<Features.Enlistment.Content.IEnlistmentWagePreview>(),
            careerPassives));
        campaignStarter.AddModel(new TaomRaidModel(culturalFeats, careerPassives, IoC.Resolve<Features.HordePlunder.HordePlunderService>(),
            IoC.Resolve<Features.CoopInterop.IPlayerControlQuery>()));
        campaignStarter.AddModel(new TaomNotableSpawnModel(culturalFeats));
    }

    // Battle-balance / encyclopedia-visibility / army-targeting model registrations.
    private static void RegisterBattleBalanceAndTargeting(CampaignGameStarter campaignStarter)
    {
        var battleBalanceSettings = IoC.Resolve<IBattleBalanceSettingsProvider>();
        var battleBalanceConfig = IoC.Resolve<IBattleBalanceConfigProvider>();
        campaignStarter.AddModel(new TaomMilitaryPowerModel(battleBalanceSettings, battleBalanceConfig));
        campaignStarter.AddModel(new TaomCombatSimulationModel(battleBalanceSettings, IoC.Resolve<Features.Refuge.IRefugeDefenseService>(), battleBalanceConfig, IoC.Resolve<TAOM.Features.CulturalFeats.HomelandStronghold>()));
        campaignStarter.AddModel(new TaomPartyHealingModel(battleBalanceSettings, battleBalanceConfig, IoC.Resolve<ICareerPassiveService>(), IoC.Resolve<Features.FieldCamp.Activities.CampRestHealing>()));
        campaignStarter.AddModel(new TaomSettlementGarrisonModel(battleBalanceConfig));

        campaignStarter.AddModel(new TaomInformationRestrictionModel(IoC.Resolve<IEncyclopediaSettingsProvider>()));

        campaignStarter.AddModel(new TaomTargetScoreModel(IoC.Resolve<Features.ArmyTargeting.Ladder.ITargetScorer>()));
        // Invalidates the reach cache on fief transfer and repairs a besieged fort's last attacker after a battle.
        // Without it a same-count fief exchange leaves every cached distance measured against the old holdings.
        campaignStarter.AddBehavior(new Features.ArmyTargeting.ArmyTargetingLifecycleBehavior(
            IoC.Resolve<TAOM.Adapters.IMapReachAdapter>(),
            IoC.Resolve<Features.ArmyTargeting.ISiegeSituation>(),
            IoC.Resolve<ITargetScoreContextFactory>(),
            IoC.Resolve<Features.CoopInterop.ICoopSessionProvider>()));
    }

    // Special-resource economy + the career system (behaviors, quests, and career GameModels).
    private static void RegisterSpecialResourcesAndCareers(
        CampaignGameStarter campaignStarter,
        ICareerPassiveService careerPassives)
    {
        var specialResourceService = IoC.Resolve<ISpecialResourceService>();
        var specialResourceStorage = IoC.Resolve<ISpecialResourceStorageService>();
        var specialResourceLogger = IoC.Resolve<IModLogger>();
        var specialResourceEarning = IoC.Resolve<SpecialResourceEarningService>();
        var specialResourceEvents = IoC.Resolve<ISpecialResourceEventAdapter>();
        var specialResourceBehavior = new SpecialResourcesBehavior(
            specialResourceService, specialResourceStorage, specialResourceLogger,
            specialResourceEarning, specialResourceEvents);
        campaignStarter.AddBehavior(specialResourceBehavior);
        PartyScreenLogic_AddCommand_Patch.SetBehavior(specialResourceBehavior);
        // Patch144 charges co-op upgrades with this campaign's earning service, the one the behavior holds.
        Features.CoopInterop.Hooks.CoopUpgradeChargePatch.Initialize(specialResourceEvents, specialResourceEarning);

        // TEMPORARY: troop-count diagnostic (special-currency undercount investigation). Dumps the
        // main party's raw + weighted counts to the log on party-screen open. Remove with the behavior.
        campaignStarter.AddBehavior(IoC.Resolve<TroopCountDiagnosticsBehavior>());

        var careerDataService = IoC.Resolve<ICareerDataService>();
        var careerRegistry = IoC.Resolve<ICareerRegistry>();
        var careerPassiveService = IoC.Resolve<ICareerPassiveService>();
        var careerLogger = IoC.Resolve<IModLogger>();
        campaignStarter.AddBehavior(new CareerPersistenceBehavior(careerDataService, careerLogger));
        var careerLifecycleService = IoC.Resolve<ICareerLifecycleService>();
        var careerAbilityServiceForBehavior = IoC.Resolve<Features.CareerSystem.Abilities.ICareerAbilityService>();
        campaignStarter.AddBehavior(new CareerCampaignBehavior(
            careerDataService, careerRegistry, careerPassiveService, careerLifecycleService, careerAbilityServiceForBehavior, careerLogger));

        var careerAdapterFactory = IoC.Resolve<ICareerHeroAdapterFactory>();
        // CareerSwitchDialogueBehavior used to take ICareerSwitchService too; that dependency
        // moved to GauntletCareerScreen.OnChooseSwitchTarget (Codex Review #32 cleanup).
        campaignStarter.AddBehavior(new CareerSwitchDialogueBehavior(
            careerDataService, careerRegistry, careerAdapterFactory, careerLogger));

        // Career-tied quest system (Phase 6) — offers/starts tier quests; CareerQuest : QuestBase
        // is registered for saving by the auto-discovered CareerQuestSaveableTypeDefiner.
        var careerQuestService = IoC.Resolve<Features.CareerSystem.ICareerQuestService>();
        campaignStarter.AddBehavior(new Features.CareerSystem.Quests.CareerQuestCampaignBehavior(
            careerDataService, careerQuestService, careerLogger));

        // Career system GameModels — reuse the hoisted careerPassives resolve.
        // Phase 9b #142 — agent-stat extraction: TaomAgentStatCalculateModel /
        // TaomAgentApplyDamageModel now delegate UpdateAgentStats + damage-amp/red +
        // shrug-off logic to ICareerAgentStatService (gamemodels.md rule 4).
        var careerAgentStat = IoC.Resolve<Features.CareerSystem.Abilities.ICareerAgentStatService>();
        campaignStarter.AddModel(new TaomMapVisibilityModel(careerPassives, IoC.ResolveAll<TAOM.Core.Domain.IPartySpottingContributor>()));
        campaignStarter.AddModel(new TaomInventoryCapacityModel(careerPassives));
        campaignStarter.AddModel(new TaomPartyTradeModel(careerPassives));
        var elephantAttackService = IoC.Resolve<Features.Elephant.IElephantAttackService>();
        var spiderAttackService = IoC.Resolve<ISpiderAttackService>();
        var mumakilAttackService = IoC.Resolve<Features.Mumakil.IMumakilAttackService>();
        // CultureDoctrine (#608): the same slot scales each soldier's AI decision values by his
        // culture's aggression profile after the career and creature rules have run.
        // CombatMechanics (#610): the same slot multiplies a mount's charge damage by its rider's culture.
        campaignStarter.AddModel<AgentStatCalculateModel>(new TaomAgentStatCalculateModel(careerAgentStat, elephantAttackService, spiderAttackService, mumakilAttackService,
            IoC.Resolve<ICultureAggressionService>(), IoC.Resolve<Features.CombatMechanics.IChargeDamageService>(), IoC.Resolve<IModLogger>()));
        // CombatMechanics (2026-07-02): TaomCombatMechanicsModel DERIVES from the (now abstract)
        // TaomAgentApplyDamageModel — one AgentApplyDamageModel slot, career passives via
        // inheritance + the combat feel pack on top (docs/features/combat-mechanics.md).
        campaignStarter.AddModel<AgentApplyDamageModel>(new TaomCombatMechanicsModel(
            careerAgentStat,
            IoC.Resolve<Features.CombatMechanics.Hooks.CombatMechanicsHooks>(),
            IoC.Resolve<Features.Refuge.IRefugeDefenseService>(),
            // SignatureStrikes (#605): the guaranteed knockdown / knock-back on the struck agent.
            // Optional params on the model, so the two resolves here are what turn them on.
            IoC.Resolve<Features.SignatureStrikes.ISignatureStrikeService>(),
            IoC.Resolve<Features.SignatureStrikes.Hooks.ISignatureAgentRoster>()));
        campaignStarter.AddModel<StrikeMagnitudeCalculationModel>(new TaomStrikeMagnitudeModel(careerAgentStat));
        campaignStarter.AddModel<BattleSpawnModel>(new TaomBattleSpawnModel());
        campaignStarter.AddModel(new TaomClanTierModel(careerPassiveService));
        // BannerBearers: the engine's BannerBearerLogic already runs in every field battle,
        // sally-out and siege — this model supplies TAOM's policy (bearers per formation, the
        // race gate, an unarmed-bearer backstop). Resolved through MissionGameModels, which
        // takes the LAST registered model, so ours wins over SandBox's. Custom Battle builds
        // CustomBattleBannerBearersModel off a BasicGameStarter; RegisterCustomBattleModels adds the
        // race gate there (TaomCustomBattleBannerBearersModel), so no troll carries a standard.
        campaignStarter.AddModel<BattleBannerBearersModel>(new TaomBattleBannerBearersModel(
            IoC.Resolve<Features.BannerBearers.IBannerBearerService>()));
        // Enlistment (#576): the #443 army join makes MapEvent.IsPlayerSergeant() true, which is
        // the third arm of SandboxBattleInitializationModel's Order of Battle gate, so the
        // deployment screen opened for an enlisted soldier and let him captain a formation nobody
        // could then command. Same last-registered-wins resolution as the BannerBearers model
        // above; the override returns base for every battle that is not enlisted service.
        campaignStarter.AddModel<BattleInitializationModel>(new TaomBattleInitializationModel(
            IoC.Resolve<Features.Enlistment.IEnlistmentDeploymentService>()));
        // CultureDoctrine (#608): who routs and who does not, per culture, over the sandbox
        // morale model. Same last-registered-wins resolution; CanPanicDueToMorale is asked on
        // the engine's worker threads, so the service behind it is a dictionary lookup.
        campaignStarter.AddModel<BattleMoraleModel>(new TaomBattleMoraleModel(IoC.Resolve<ICultureMoraleService>()));
    }

    /// <summary>
    /// Custom Battle (and the editor's test battle) hand a BasicGameStarter here after the game
    /// type has added its own models (CustomGame.OnInitialize: InitializeGameModels, then
    /// GameManager.OnGameStart), so a model added now is the one MissionGameModels resolves.
    /// Mirrored: the culture doctrine's mission-side models (what the Custom Battle A/B measures),
    /// the banner bearers' race gate and the damage model (Combat Mechanics, the hero abilities,
    /// Creature Bandits and Creature Siege Role damage hooks, Signature Strikes knockdown and knock-back). The damage
    /// twin extends the engine's Custom Battle base, never SandBox's (it throws on a mounted hit outside
    /// a campaign). Stays campaign-only: the career passives and the Refuge reduction, which read heroes
    /// and parties, and every other model. No feature module may declare a Custom Battle model for a slot
    /// filled here: the module step runs after this one and the last model added wins.
    /// </summary>
    private static void RegisterCustomBattleModels(IGameStarter gameStarterObject)
    {
        if (gameStarterObject is CampaignGameStarter || !(gameStarterObject is BasicGameStarter basicStarter))
            return;
        basicStarter.AddModel<BattleMoraleModel>(new TaomCustomBattleMoraleModel(IoC.Resolve<ICultureMoraleService>()));
        // CombatMechanics (#610): the Custom Battle slot carries the mount charge multiplier too.
        basicStarter.AddModel<AgentStatCalculateModel>(new TaomCustomBattleAgentStatCalculateModel(
            IoC.Resolve<ICultureAggressionService>(), IoC.Resolve<Features.CombatMechanics.IChargeDamageService>()));
        // BannerBearers: trolls never carry a standard, in Custom Battle too (race gate only).
        basicStarter.AddModel<BattleBannerBearersModel>(new TaomCustomBattleBannerBearersModel(
            IoC.Resolve<Features.BannerBearers.IBannerBearerService>()));
        // CombatMechanics (#788): the damage rules run in Custom Battle too, with the same collaborators the campaign
        // registration resolves; the two Signature Strikes resolves are what turn its knockdown and knock-back verdicts on.
        basicStarter.AddModel<AgentApplyDamageModel>(new TaomCustomBattleDamageModel(
            IoC.Resolve<Features.CombatMechanics.Hooks.CombatMechanicsHooks>(),
            IoC.Resolve<Features.SignatureStrikes.ISignatureStrikeService>(),
            IoC.Resolve<Features.SignatureStrikes.Hooks.ISignatureAgentRoster>()));
        basicStarter.AddModel<StrikeMagnitudeCalculationModel>(new TaomCustomBattleStrikeMagnitudeModel());
        basicStarter.AddModel<BattleSpawnModel>(new TaomCustomBattleSpawnModel());
    }

    // Campaign-life behaviors: startup resources, companions, inventory/equipment QoL, fief +
    // formation tooling, messengers, marketplace, castle recruitment, alignment systems, culture
    // conversion, and the LOTR issue takeover (suppression stays inside OnGameStart, last in order).
    private static void RegisterCampaignLifeBehaviors(CampaignGameStarter campaignStarter)
    {
        var goldService = IoC.Resolve<IStartupGoldService>();
        var influenceService = IoC.Resolve<IStartupInfluenceService>();
        var startupLogger = IoC.Resolve<IModLogger>();
        var playerGoldService = IoC.Resolve<IPlayerStartupGoldService>();
        // The player's gold at the end of character creation, a taken-over lord's own treasury included
        // (Mike, 2026-10-02): the engine assigns 1,000 once every handler has run.
        campaignStarter.AddBehavior(new StartupResourcesBehavior(
            goldService, influenceService, playerGoldService,
            IoC.Resolve<TAOM.Features.PlayerSwitcher.ITakeoverTreasuryService>(), startupLogger));
        campaignStarter.AddBehavior(new Features.MapLoadDiagnostics.MapLoadDiagnosticsBehavior(
            IoC.Resolve<Features.MapLoadDiagnostics.IMapLoadHeartbeatService>()));

        var namedCompanionService = IoC.Resolve<INamedCompanionService>();
        campaignStarter.AddBehavior(new NamedCompanionBehavior(namedCompanionService,
            IoC.Resolve<Features.CoopInterop.ICoopSessionProvider>()));

        // QuickActions: per-save inventory-search-box persistence (SyncData round-trips
        // even when EnableInventorySearch is OFF — disabled = inert, not absent).
        campaignStarter.AddBehavior(IoC.Resolve<TAOM.Features.QuickActions.Hooks.InventorySearchCampaignBehavior>());

        // EquipPresets: per-save preset persistence + orphan pruning. Unconditional registration
        // so the SyncData round-trip preserves presets even when EnableEquipmentPresets is OFF
        // (the MCM hint promises "existing presets are inert (preserved in save)").
        campaignStarter.AddBehavior(IoC.Resolve<TAOM.Features.EquipPresets.Hooks.EquipmentPresetCampaignBehavior>());

        // FiefManagement (Patch36) — register UNCONDITIONALLY so the menu is always present
        // and the EnableFiefManagement MCM toggle takes effect immediately at runtime.
        campaignStarter.AddBehavior(new FiefHubCampaignBehavior(
            IoC.Resolve<IFiefHubMenuPresenter>(),
            IoC.Resolve<IFiefManagementSettingsProvider>()));

        // CompanionTactics (Patch35) — FormationPresets persistence behavior. Registered
        // unconditionally so SyncData round-trips even when EnableOobFormationPresets is OFF.
        campaignStarter.AddBehavior(new Features.CompanionTactics.FormationPresets.Hooks.FormationPresetCampaignBehavior(
            IoC.Resolve<Features.CompanionTactics.FormationPresets.IFormationPresetService>(),
            IoC.Resolve<IModLogger>()));

        // Messengers — paid messenger dispatch + dialog hooks + per-save SyncData persistence.
        // Registered unconditionally so saves round-trip pending messengers even when
        // EnableMessengers is OFF (disabled = inert, not absent).
        campaignStarter.AddBehavior(IoC.Resolve<TAOM.Features.Messengers.MessengerCampaignBehavior>());

        // CultureMarketplace (#207) — daily injection of LOTRLOME items into town markets
        // keyed by owner culture. No SyncData (stock lives in vanilla Settlement.ItemRoster).
        campaignStarter.AddBehavior(new Features.CultureMarketplace.CultureMarketplaceBehavior(
            IoC.Resolve<Features.CultureMarketplace.ICultureItemPoolService>(),
            IoC.Resolve<Features.CultureMarketplace.ICultureMarketplaceInjectionService>(),
            IoC.Resolve<Features.CultureMarketplace.ICultureMarketplaceMaintenanceService>(),
            IoC.Resolve<ITownRosterAdapter>(),
            IoC.Resolve<Features.CultureMarketplace.Domain.MarketplaceTuning>(),
            IoC.Resolve<IModLogger>(),
            // Armour acquisition narrows each town's draw to what its armoury allows.
            IoC.Resolve<Features.CultureMarketplace.IMarketplaceStockGate>()));

        // CaravanTrade — per-caravan visit memory feeding the GetTradeScoreForTown recency penalty
        // (fixes caravans shuttling between the nearest two towns). Registered unconditionally so a
        // mid-session master-toggle-on works immediately; no SyncData (ephemeral, rebuilds as caravans move).
        campaignStarter.AddBehavior(IoC.Resolve<Features.CaravanTrade.CaravanVisitMemoryBehavior>());

        // FiefGranting (#565): the siege participation record TaomSettlementClaimantDecision reads.
        // Records every winning-side party's clan and contribution at MapEventEnded (dispatched
        // before the owner change in the same finalize), forgets it on any non-siege owner change,
        // and owns the SyncData halves; the record itself is the singleton
        // IFiefSiegeParticipationService.
        campaignStarter.AddBehavior(new Features.FiefGranting.Hooks.FiefGrantingCampaignBehavior(
            IoC.Resolve<Features.FiefGranting.IFiefSiegeParticipationService>(),
            IoC.Resolve<Features.CoopInterop.ICoopSessionProvider>(),
            IoC.Resolve<IModLogger>()));

        // SupplyLines (#505): resupply convoys ordered from towns/lords. The behavior owns the
        // SyncData halves; the order book itself is the singleton ISupplyOrderService.
        // Refuge (#507): movable player bases raised from field camps.
        campaignStarter.AddBehavior(new Features.Refuge.Hooks.RefugeCampaignBehavior(
            IoC.Resolve<Features.Refuge.IRefugeService>(),
            IoC.Resolve<Features.Refuge.IRefugeSettingsProvider>(),
            IoC.Resolve<Features.Refuge.IRefugeVisualService>(),
            IoC.Resolve<Features.Refuge.IWardenService>(),
            IoC.Resolve<IGameMenuAdapter>(),
            IoC.Resolve<IEncounterAdapter>(),
            IoC.Resolve<IModLogger>()));

        // FieldCamp (#506): campaign-map camps. Behavior owns menus, SyncData and the tick fan-out.
        campaignStarter.AddBehavior(new Features.FieldCamp.Hooks.FieldCampCampaignBehavior(
            IoC.Resolve<Features.FieldCamp.ICampService>(),
            IoC.Resolve<Features.FieldCamp.ICampSettingsProvider>(),
            IoC.Resolve<Features.FieldCamp.ICampVisualService>(),
            IoC.Resolve<Features.SupplyLines.ISupplyLinesSettingsProvider>(),
            IoC.Resolve<IGameMenuAdapter>(),
            IoC.Resolve<IModLogger>()));

        campaignStarter.AddBehavior(new Features.SupplyLines.Hooks.SupplyLinesCampaignBehavior(
            IoC.Resolve<Features.SupplyLines.ISupplyOrderService>(),
            IoC.Resolve<Features.SupplyLines.ISupplyLinesSettingsProvider>(),
            IoC.Resolve<Features.SupplyLines.ISupplyRouteVisualService>(),
            IoC.Resolve<Features.CoopInterop.ICoopSessionProvider>(),
            IoC.Resolve<IModLogger>()));
        // Rolls the town-gold ledger onto a fresh day and clears it between campaigns (#317 follow-up).
        campaignStarter.AddBehavior(IoC.Resolve<Features.EconomyDiagnostics.EconomyDiagnosticsBehavior>());

        // CastleRecruitment (Patch42) — castle notable population + maintenance + volunteer fill +
        // player "Recruit troops" castle menu + issue/quest suppression for castle notables.
        // Registered unconditionally so the MCM master toggle takes effect at runtime.
        campaignStarter.AddBehavior(new CastleRecruitmentBehavior(
            IoC.Resolve<ICastleRecruitmentService>(),
            IoC.Resolve<IModLogger>(),
            IoC.Resolve<Features.CoopInterop.ICoopSessionProvider>()));

        // AlignmentDesertion — opposed-alignment troops (Free vs Evil) desert daily from mobile
        // parties and garrisons. Registered unconditionally so the MCM master toggle takes effect
        // at runtime; stateless (no SyncData). Reuses the Execution IAlignmentService.
        campaignStarter.AddBehavior(new Features.AlignmentDesertion.Hooks.AlignmentDesertionBehavior(
            IoC.Resolve<Features.AlignmentDesertion.IAlignmentDesertionService>(),
            IoC.Resolve<IModLogger>(),
            IoC.Resolve<Features.CoopInterop.IPlayerControlQuery>()));

        // LordRetinue (#1122) — AI lord parties take an idle clan hero along and give it an empty party role.
        // Registered unconditionally so the MCM toggle takes effect at runtime; stateless (no SyncData).
        campaignStarter.AddBehavior(new Features.LordRetinue.Hooks.LordRetinueBehavior(
            IoC.Resolve<Features.LordRetinue.LordRetinueService>(),
            IoC.Resolve<Features.LordRetinue.Hooks.LordRetinueWorld>(),
            IoC.Resolve<Features.CoopInterop.ICoopSessionProvider>(),
            IoC.Resolve<Features.CoopInterop.IPlayerControlQuery>()));

        // EliteEmissary — buy a faction's elite troops for its special resource at key settlements.
        // Registered unconditionally so the MCM master toggle takes effect at runtime; stateless (no SyncData).
        campaignStarter.AddBehavior(new Features.EliteEmissary.Hooks.EliteEmissaryBehavior(
            IoC.Resolve<Features.EliteEmissary.IEliteEmissaryService>(),
            IoC.Resolve<Features.EliteEmissary.IEliteEmissarySettingsProvider>(),
            IoC.Resolve<Features.EliteEmissary.IEliteEmissaryConfigProvider>(),
            IoC.Resolve<ISettlementOwnerAdapter>(),
            IoC.Resolve<Features.CoopInterop.GuestTrade.GuestTradeClient>(),
            IoC.Resolve<IModLogger>()));

        // CultureConversion — conquered cross-culture fiefs gradually adopt the new owner's culture
        // (troops, militia, identity). Registered unconditionally so SyncData round-trips conversion
        // records and completed overrides re-apply on load even when the MCM toggle is off.
        campaignStarter.AddBehavior(new Features.CultureConversion.Hooks.CultureConversionBehavior(
            IoC.Resolve<Features.CultureConversion.ICultureConversionService>(),
            IoC.Resolve<Features.CultureConversion.ICultureConversionStore>(),
            IoC.Resolve<IModLogger>(),
            IoC.Resolve<Features.CoopInterop.ICoopSessionProvider>()));

        // Enlistment (#375) — serve as a soldier in a lord's party. Registered unconditionally so
        // SyncData round-trips the service record and load normalization can rescue an ownerless
        // hidden MainParty even when the feature is later toggled off. World mutations are
        // host-only inside the behavior.
        campaignStarter.AddBehavior(IoC.Resolve<Features.Enlistment.Hooks.EnlistmentBehavior>());
        campaignStarter.AddBehavior(IoC.Resolve<Features.Enlistment.Hooks.EnlistmentMenuBehavior>());
        campaignStarter.AddBehavior(IoC.Resolve<Features.Enlistment.Hooks.EnlistmentBattleBehavior>());
        campaignStarter.AddBehavior(IoC.Resolve<Features.Enlistment.Hooks.EnlistmentMaintenanceBehavior>());
        campaignStarter.AddBehavior(IoC.Resolve<Features.Enlistment.Hooks.EnlistmentDialogBehavior>());
        campaignStarter.AddBehavior(IoC.Resolve<Features.Enlistment.Hooks.EnlistmentReleaseDialogBehavior>());
        campaignStarter.AddBehavior(IoC.Resolve<Features.Enlistment.Hooks.EnlistmentContentBehavior>());
        campaignStarter.AddBehavior(IoC.Resolve<Features.Enlistment.Hooks.EnlistmentQuartermasterBehavior>());
        campaignStarter.AddBehavior(IoC.Resolve<Features.Enlistment.Hooks.EnlistmentDutyBehavior>());
        campaignStarter.AddBehavior(IoC.Resolve<Features.Enlistment.Hooks.EnlistmentAssignmentDialogBehavior>());

        // FieldCommission (#376) — battlefield promotion of ranked troops into companions.
        // Registered unconditionally; merit accrual/offers gate internally on config, co-op
        // authority, and enlisted-state suppression via IEnlistmentStateQuery.
        campaignStarter.AddBehavior(new Features.FieldCommission.Hooks.FieldCommissionBehavior(
            IoC.Resolve<Features.FieldCommission.IFieldCommissionMeritService>(),
            IoC.Resolve<Features.FieldCommission.IFieldCommissionOfferFlowService>(),
            IoC.Resolve<Features.FieldCommission.IFieldCommissionConfigProvider>(),
            IoC.Resolve<Features.Enlistment.IEnlistmentStateQuery>(),
            IoC.Resolve<Features.CoopInterop.ICoopSessionProvider>(),
            IoC.Resolve<Adapters.IHeroCommissionAdapter>()));

        // Dismissal back to the ranks (#540): the companion's own dialogue line and the
        // settlement-menu picker. Both re-read the verdict per use; co-op clients see neither.
        campaignStarter.AddBehavior(IoC.Resolve<Features.FieldCommission.Hooks.FieldCommissionDismissDialogBehavior>());
        campaignStarter.AddBehavior(IoC.Resolve<Features.FieldCommission.Hooks.FieldCommissionDismissMenuBehavior>());

        // LotrIssues — suppress ALL 43 vanilla procedural issue behaviors (Sandbox registered them
        // before this OnGameStart) and register the single LOTR custom-issue dispatcher in their
        // place. New-campaign feature: a pre-suppression save keeps in-flight vanilla issues until
        // they resolve, since their behaviors are only absent for newly-started campaigns here.
        Features.LotrIssues.LotrIssueSuppression.SuppressAll(campaignStarter, IoC.Resolve<IModLogger>());
        campaignStarter.AddBehavior(new Features.LotrIssues.LotrIssuesCampaignBehavior(
            IoC.Resolve<Features.LotrIssues.ILotrIssueService>(),
            IoC.Resolve<Features.CoopInterop.ICoopSessionProvider>(),
            IoC.Resolve<IModLogger>()));
    }

    public override void OnGameInitializationFinished(Game game)
    {
        base.OnGameInitializationFinished(game);
        // Load-time stamps (docs/features/load-time-stamps.md): the every-game part, before the guard.
        var hookStamp = Features.LoadTimeStamps.LoadTimeStampsHooks.StartHook("OnGameInitializationFinished", game?.GameType?.GetType().Name);

        // [SaveLoad] campaign-launch memory stamp, BEFORE the once-per-process guard below so every
        // game init in the process gets one, not just the first.
        StampSaveLoadPhase(Features.SaveLoadDiagnostics.Domain.SaveLoadPhase.GameInitializationFinished);
        hookStamp?.Mark("save_load_stamp");

        // Mount sizes live on the Monster (taom_body_length, docs/features/monster-size.md). Every game init, before
        // the once-per-process guard: each game reloads its items from XML, and no mission has built a mount yet.
        IoC.Resolve<Features.MonsterSize.IMonsterSizeService>().ApplyMonsterSizes();
        hookStamp?.Mark("monster_size");

        // Arachnophobia Mode (docs/features/arachnophobia-mode.md): every game init too, because each game reloads its
        // troops from XML. It runs for Custom Battle as well, and uses the mount items the size pass finished.
        IoC.Resolve<Features.Arachnophobia.IArachnophobiaService>().ApplyForGame(Features.TaomSettings.Instance?.ArachnophobiaMode ?? false, game?.GameType is Campaign);
        hookStamp?.Mark("arachnophobia");

        // Armour acquisition (docs/features/armour-acquisition.md): every game init too, for the same reason, and
        // before a new game's workshops cache their items (OnNewGameCreatedPartialFollowUp runs after this hook).
        // Only a campaign has the markets, workshops and loot the gate reaches.
        IoC.Resolve<Features.ArmourAcquisition.IArmourGateService>().ApplyGating(game?.GameType is Campaign);
        hookStamp?.Mark("armour_gate");
        Features.LoadTimeStamps.LoadTimeStampsHooks.LogLoadXmlSummary();
        hookStamp?.End();

        // Patch101 map frame profiler (default off; docs/features/map-perf-profiler.md): every game init,
        // before the once-per-process guard, because a later game init only reports (restart needed, or the
        // install failed). The installer applies its categories at most once per process and contains its
        // own failures; the four services it takes are registered singletons (BattleLoadDiagnosticsIoC,
        // TimeAccelerationIoC, the logger), resolved here before its try.
        // Not on a dedicated server: there is no map frame to profile, and its core targets name
        // SandBox.View (ADR-013).
        if (!ClientComposition.IsDedicatedServer())
            Features.MapPerf.Hooks.MapFrameProfilerInstaller.OnGameInitialized(
                IoC.Resolve<Features.BattleLoadDiagnostics.IBattleLoadDiagnosticsSettingsProvider>(),
                IoC.Resolve<Features.TimeAcceleration.ITimeControlAdapter>(),
                IoC.Resolve<Features.TimeAcceleration.ITimeAccelerationSettingsProvider>(),
                IoC.Resolve<IModLogger>(),
                TryPatchCategory);

        // [XmlMerge] summary (docs/features/xml-merge-fast-path.md): one line per game for the module-XML merges
        // since the previous one. Every game init, before the once-per-process guard: Campaign.OnInitialize and
        // CustomGame.OnInitialize call this after their XML loads. The hook never throws.
        Features.XmlMerge.Hooks.MBObjectManager_CreateMergedXmlFile_Patch.LogWindowSummary(game?.GameType?.GameTypeStringId);

        // Harmony patches are process-global (applied to methods, persist across games). Apply this
        // whole per-game-init patch block ONCE per process — re-applying on a 2nd game init duplicates
        // every prefix/postfix, restarts the BattleLoad samplers, and CRASHES the non-idempotent
        // DeliverOffSpring transpiler (chained twice, it can't find its already-NOPped anchor). The
        // shader-precompile walk starts N custom games in one process and tripped exactly this on item 2;
        // a player loading a 2nd campaign/custom-battle in one session hits the same crash.
        // Mirrors _missionTimePatchesApplied in OnMissionBehaviorInitialize.
        if (_gameInitPatchesApplied) return;
        _gameInitPatchesApplied = true;

        // ADR-013: which client-only assemblies a dedicated server has loaded by OnGameInitializationFinished, before
        // TAOM's once-per-process batch (the Coop module loads the stage's copies after TAOM boots). First in this once-per-process block, so a throw in the code below,
        // which a server runs for the first time, cannot lose the line.
        if (ClientComposition.IsDedicatedServer())
            Features.CoopInterop.ServerAssemblyReport.Log(IoC.Resolve<IModLogger>());

        var onceStamp = Features.LoadTimeStamps.LoadTimeStampsHooks.StartHook("GameInitOnce", null);

        // Diagnostics 2026-07-31 ("bendy man" / prone tableau): these categories own the entire
        // character-preview path. They were applied unguarded and in sequence, so the FIRST one to
        // throw silently prevented every later one from applying — a state that is indistinguishable,
        // from any log we ship, from all of them working correctly. Each is now isolated and reports
        // its own outcome.
        //
        // Patch67 (2026-08-06, issue #389) is listed here for the same error isolation but is
        // deliberately its OWN category: the black-silhouette investigation calls for disabling
        // Patch2/Patch3 to test whether TAOM's own patches cause the fault, and the instrument has to
        // keep reporting while that A/B runs. Remove the entry to silence it; do not fold it into
        // Patch2.
        foreach (var previewCategory in new[]
        {
            "Patch1_FirstTimeInit",
            "Patch2_RefreshTableau",
            "Patch3_SetRace",
            "Patch4_CharacterSpawner",
            "Patch5_FaceGen",
            "Late_Transpiler",
            "Late_ActionSetOverride",
            "Patch67_TableauResidencyDiag",
            "Patch72_TableauRacePosition",
            "Patch132_ItemIconRacePosition",
        })
        {
            if (TryPatchCategory(previewCategory))
                Features.HeroRace.Diagnostics.TableauDiagnostics.LogAlways($"PatchCategory '{previewCategory}' applied OK.");
            else
                Features.HeroRace.Diagnostics.TableauDiagnostics.LogError(
                    $"PatchCategory '{previewCategory}' FAILED, the character preview will fall back to vanilla resolution; the [PatchApply] line in the TAOM log has the cause.");
        }


        // Repair ActionIndexCache's static indices if they were baked before action types loaded —
        // the bind-pose ("bendy man") fault. Self-gating: it checks MBAnimation (never
        // ActionIndexCache) and defers if action types are not ready, so calling it here cannot
        // cause the poisoning it exists to fix. CharacterSpawnerService retries on the first
        // tableau, which is late enough to always succeed.
        Features.HeroRace.ActionIndexCacheRepair.TryEnsureRepaired("OnGameInitializationFinished");
        TryPatchCategory("Patch6_BannerEditor");
        TryPatchCategory("Patch7_FactionMap");
        TryPatchCategory("Patch9_RaceFilter");
        // The themed encyclopedia's troop names (TAOM.Client, ADR-013). Here, after GameTexts, because patching the campaign
        // tooltip methods can run CampaignUIHelper's static initializer; the patches stay inert until the first themed
        // encyclopedia movie binds (EncyclopediaTroopNames.Active). A server has no client classes, so nothing applies there.
        TryPatchCategory("TAOM.EncyclopediaTroopNames");
        // #1444's tier badge and army food fixes patch CampaignUIHelper too, so they wait here for the same reason
        // (EarlyPatchStaticInitializerGateTests). Both are display only, and no tooltip opens before a game exists.
        TryPatchCategory("Patch163_EliteTierBadge");
        TryPatchCategory("Patch165_ArmyFoodDays");
        // Patch77 (#514) — attaches the Player Switcher panel to the character creation face
        // generator and tears it down again. The constructor postfix binds by arity: if a future
        // engine build declares a second BodyGeneratorView constructor, Prepare returns false and
        // nothing binds. A category that fails to apply disables the switcher through the if below;
        // the try/catch does the same when an Initialize call throws.
        try
        {
            TAOM.Features.PlayerSwitcher.Hooks.Patch77_BodyGeneratorView_Constructor.Initialize(IoC.Resolve<IModLogger>());
            TAOM.Features.PlayerSwitcher.Hooks.Patch77_BodyGeneratorView_OnFinalize.Initialize(IoC.Resolve<IModLogger>());
            if (!TryPatchCategory("Patch77_PlayerSwitcher"))
            {
                IoC.Resolve<TAOM.Features.PlayerSwitcher.IPlayerSwitchPolicyProvider>()
                    .DisableForSession("Patch77 could not be applied; the [PatchApply] line in the TAOM log has the cause");
            }
        }
        catch (System.Exception ex)
        {
            IoC.Resolve<TAOM.Features.PlayerSwitcher.IPlayerSwitchPolicyProvider>()
                .DisableForSession($"Patch77 could not be applied: {ex.Message}");
        }

        // Patch78 (#514) — sends a player who already picked a lord straight to the career choice,
        // past the backstory menus their hero never keeps. Its own try/catch on purpose: the fast
        // path is a convenience, so losing it must not disable the picker, and a Patch77 failure
        // must not stop this binding either.
        try
        {
            TAOM.Features.PlayerSwitcher.Hooks.Patch78_CharacterCreationManager_StartNarrativeStage
                .Initialize(IoC.Resolve<IModLogger>());
            TryPatchCategory("Patch78_PlayerSwitcher_CareerFastPath");
        }
        catch (System.Exception ex)
        {
            IoC.Resolve<IModLogger>().LogError(
                $"Patch78 could not be applied; the backstory questions will not be skipped: {ex.Message}");
        }
        TryPatchCategory("Patch20_NarrativeHorseGuard");
        TryPatchCategory("Patch8_SiegeCampGuard");
        TryPatchCategory("Patch10_WeatherBoundsGuard");
        TryPatchCategory("Patch11_Diplomacy");
        TryPatchCategory("Patch12_WarOfTheRing");

        // Patch80 (#547) — stops a kingdom decision window that can never be closed. Vanilla builds
        // the popup without checking ShouldBeCancelled(), and KingdomElection.ApplySelection() is a
        // silent no-op on a cancelled election, so the popup's auto-close never fires and its only
        // button is already disabled. The kingdom screen is only reachable inside a campaign, so the
        // standard OnGameInitializationFinished batch is early enough.
        // ADR-013: the kingdom decision window is a view model a server never builds, and the binding names it.
        if (!ClientComposition.IsDedicatedServer())
            ApplyKingdomVoteDeadlockFix();

        TryPatchCategory("Patch14_Execution");
        TryPatchCategory("Patch15_BannerLayerLimit");
        TryPatchCategory("Patch16_AtmospherePersistence");
        TryPatchCategory("Patch17_TroopWeight");
        TryPatchCategory("Patch23_BannerColorPersistence");
        TryPatchCategory("Patch24_BannerDriftGuard");
        TryPatchCategory("Patch39_BanditPartySize");
        TryPatchCategory("Patch40_HideoutDescription");
        // Patch86 — the hideout boss fight is exactly boss + N bodyguards on both routes (#564).
        // Targets: MapEventHelper.GetPriorityListForHideoutMission (assault split; sole caller
        // SandBoxMissions.OpenHideoutBattleMission) and the private
        // HideoutAmbushMissionController.SpawnRemainingTroopsForBossFight (sneak-in). Both run
        // inside a campaign mission, so the standard batch is early enough. Resolver, not instance.
        TAOM.Features.BanditManagement.Hooks.Patch86_HideoutBossFight.Initialize(
            IoC.Resolve<IModLogger>(), () => IoC.Resolve<IHideoutBossFightService>());
        TryPatchCategory("Patch86_HideoutBossFight");
        // Patch125 (#1063) — a bandit clan and its culture's hideouts ship in different modules (TAOM and
        // TAOM_Map). Guards GetInfestedHideoutCount (clan without hideouts: new-game stage 11 and the hourly
        // tick) and AddBanditToHideout (hideout without a clan: an old save, the Gold Rush incident). Both
        // first run after Campaign.OnInitialize, so the standard batch is early enough.
        TryPatchCategory("Patch125_HideoutClanGuard");
        // Patch64 — retints game-menu hyperlinks by faction. GameMenuVM is constructed when the
        // map/menu state opens, well after initialization, so the standard batch is early enough.
        TryPatchCategory("Patch64_MenuLinkColors");
        // Patch65 — guards vanilla's unguarded Settlement.All.First(culture) in
        // HeroSpawnCampaignBehavior.SpawnLordParty. TWO listeners reach that target, and the
        // tighter of the two is what constrains this placement: DailyTickClanEvent (the daily
        // clan tick) AND OnNewGameCreatedPartialFollowUpEvent -> TrySpawnHeroesAndParties(
        // isNewGame: true) -> SpawnLordParty. The standard batch is still correct — this method
        // runs as the last statement of Campaign.OnInitialize, and the new-game dispatch runs
        // later from PostInitializeFourthState — but do NOT re-batch this to a lazier hook on the
        // strength of "it only fires on the daily tick": the new-game path would then be
        // unguarded.
        TryPatchCategory("Patch65_LandlessCultureSpawnGuard");
        // Patch147 (#482): skips vanilla SpawnCaravan when its template pick would be null, which
        // vanilla dereferences (a culture with no caravan template that fits the merchant's
        // settlement, such as all land templates in a port town). Same placement argument as
        // Patch65: the first call is the initial caravan spawn at campaign creation, after
        // Campaign.OnInitialize.
        TryPatchCategory("Patch147_CaravanTemplateGuard");
        // Patch88 (#580): a lord named in lord_party_templates.json fields his own party template.
        // Postfix on the Clan.DefaultPartyTemplate getter, live only inside the two spawn scopes
        // (SpawnLordParty and InitializeLordPartyProperties). Same two listeners as Patch65 reach
        // SpawnLordParty, so the same placement argument holds: the standard batch runs before the
        // new-game dispatch, and a lazier hook would leave the new-game roster on the clan binding.
        TAOM.Features.LordPartyTemplates.Hooks.Patch88_LordPartyTemplate.Initialize(
            IoC.Resolve<TAOM.Features.LordPartyTemplates.ILordPartyTemplateService>(),
            IoC.Resolve<IModLogger>());
        TryPatchCategory("Patch88_LordPartyTemplate");
        // Patch82 (#551) — restores the engine's own BattleObserver/TroopUpgradeTracker pairing
        // before MapEventSide.AllocateTroops dereferences the tracker unguarded. The target runs off
        // each map event's simulation timer under MapEventManager.Tick, which Campaign.Tick drives,
        // so the standard batch is early enough: no map event can tick before the campaign exists.
        TAOM.Features.MapEventGuard.Hooks.Patch82_MapEventObserverInvariant.Initialize(
            IoC.Resolve<IModLogger>());
        TryPatchCategory("Patch82_MapEventObserverInvariant");
        // Patch84 (bundle d7d9f7d3) — the siege aftermath menus dereference _besiegerParty and the
        // settlement read off it with no null guard, and vanilla leaves that field unassigned
        // whenever the main party is not among the ending event's parties. Both targets are game
        // menu inits, which cannot open before the campaign exists, so the standard batch is early
        // enough.
        TAOM.Features.MapEventGuard.Hooks.Patch84_SiegeAftermathMenuGuard.Initialize(
            IoC.Resolve<IModLogger>());
        TryPatchCategory("Patch84_SiegeAftermathMenuGuard");
        // Patch142 (#1099): a sally-out check never opens the player's meeting with a party that has nobody
        // to speak for it. The target runs from the hourly settlement tick and MapEventStarted, so the standard batch is early enough.
        TAOM.Features.MapEventGuard.Hooks.Patch142_SallyOutEmptyPartyGuard.Initialize(
            IoC.Resolve<TAOM.Features.MapEventGuard.SallyOutGuardService>(),
            IoC.Resolve<IModLogger>());
        TryPatchCategory("Patch142_SallyOutEmptyPartyGuard");
        // Patch143 (#1099): no route opens the player's meeting with a party nobody can speak for.
        TAOM.Features.MapEventGuard.Hooks.Patch143_EmptyMeetingGuard.Initialize(
            IoC.Resolve<TAOM.Features.MapEventGuard.EmptyMeetingGuardService>(),
            IoC.Resolve<IModLogger>());
        TryPatchCategory("Patch143_EmptyMeetingGuard");
        // Patch159 (#1429): help defenders starts the encounter against the army leader when the siege camp's leader
        // is attached to that army. A game menu consequence, so the standard batch is early enough.
        TAOM.Features.MapEventGuard.Hooks.Patch159_HelpDefendersArmyLeader.Initialize(IoC.Resolve<IModLogger>());
        TryPatchCategory("Patch159_HelpDefendersArmyLeader");
        // Patch170: a save made after a crash in the battle-end hero loop holds a finalized map event the player
        // encounter still points at; the prefix finishes that event once so FinalizeBattle stops throwing every tick.
        TAOM.Features.MapEventGuard.Hooks.Patch170_HalfFinishedEncounterRepair.Initialize(
            IoC.Resolve<TAOM.Features.MapEventGuard.HalfFinishedEncounterService>(), IoC.Resolve<IModLogger>());
        TryPatchCategory("Patch170_HalfFinishedEncounterRepair");
        // Patch87 (#566): "Return to Army" leaves the town or castle when the player is an army
        // member who is NOT attached to the army. Vanilla only ever leaves a village, hides "Leave"
        // for every non-leader member, and the wait menu it opens instead has no exit. The target is
        // a game menu consequence, which cannot run before the campaign exists, so the standard
        // batch is early enough.
        TAOM.Features.ReturnToArmy.Hooks.Patch87_ReturnToArmy.Initialize(IoC.Resolve<IModLogger>());
        TryPatchCategory("Patch87_ReturnToArmy");
        // Patch85 (#557) — defers the enlisted battle-end detach out of the MapEventEnded dispatch
        // into PlayerEncounter.Finish's one-statement window between FinalizeBattle (which dispatches
        // the event) and FinishEncounterInternal (which reads AttachedTo for the post-defeat escape).
        // Campaign-event listeners are LIFO, so TAOM's handler runs BEFORE vanilla's and the old
        // in-dispatch detach was corrupting vanilla's own party-list read. Resolvers, not instances:
        // the enlistment graph must not be constructed this early.
        TAOM.Features.Enlistment.Hooks.Patch85_EnlistedDetachDeferral.Initialize(
            IoC.Resolve<IModLogger>(),
            () => IoC.Resolve<Features.Enlistment.IServiceBattleService>(),
            () => IoC.Resolve<Features.CoopInterop.ICoopSessionProvider>());
        TryPatchCategory("Patch85_EnlistedDetachDeferral");
        // Patch66 — enlistment menu guard (SetNextMenu redirect + EnterMenuMode recovery) and,
        // as the battle layer lands, the four LordConversations condition suppressions. All
        // campaign-runtime targets; menus first open well after this batch. Fail-open prefixes
        // gated on IEnlistmentStateQuery — inert while not enlisted.
        TryPatchCategory("Patch66_Enlistment");
        // Patch70 — swaps vanilla's fief-grant election for TAOM's (#458). Target is
        // Kingdom.AddDecision, the sink all three producers pass through (the daily settlement
        // tick, the annexation follow-up, and KingdomManager.RelinquishSettlementOwnership). All are
        // campaign runtime, so the standard batch is early enough; the prefix is inert until a
        // kingdom actually gains or gives up a fortification.
        TryPatchCategory("Patch70_FiefGrantDecisionSwap");
        // Patch71 — null-guards vanilla's Hero.ResetEquipments (#486). Its only caller is
        // RemoveCompanionAction.ApplyInternal on the fire-a-wanderer path, which is campaign
        // runtime and cannot fire before a conversation exists, so the standard batch is early
        // enough. The prefix defers to vanilla whenever the template supplies all three equipment
        // slots, so it is inert for every hero except a FieldCommission promotion off a troop with
        // no civilian roster.
        TryPatchCategory("Patch71_HeroResetEquipmentsGuard");
        TryPatchCategory("Patch46_TournamentDwarfDismount");
        // Patch47 RE-ENABLED 2026-06-12 after full exoneration: its 06-12 morning indictment
        // ("post-sever tick AV") was actually the CanAttack charge crash at set_attack_entity
        // (0x6BAB4E), which fired with AND without Patch47 and is fixed in data (LOTRLOME
        // monster Flags). Patch47's own job verified working: severed riders die clean on-foot
        // deaths (act_death_by_arrow class) instead of AVing in the native mounted-death path —
        // which 1.4.6 still does on melee deaths (Die-path AV reading float-bits-as-index from
        // a corrupted action record, debugger-proven 06-12). See docs/features/spider.md.
        Features.Spider.Hooks.Agent_Die_SpiderDismount_Patch.Initialize();
        TryPatchCategory("Patch47_SpiderDeathDismount");

        // Patch48: the non-lethal sibling of Patch47. A CanDismount melee hit on a mounted Spider Rider AVs in
        // native HandleBlowAux (reading 0x3) — the same broken non-vanilla mounted-dismount path Patch47 routes
        // around on death. Strips CanDismount for every creature-mount rider since 2026-11-08 so the native dismount
        // never fires (the rider stays mounted; damage still applies). Spider fault debugger-proven 2026-06-15. See docs/features/spider.md.
        TryPatchCategory("Patch48_SpiderHitDismountGuard");

        // Patch50: Finalizer swallowing a vanilla NRE in Agent.CheckToDropFlaggedItem (Agent.cs:3595),
        // reached via the shared synthetic-bite path (CustomAttacksUtils.TakeDamage → RegisterBlow →
        // OnAgentHit → affectedAgent.CheckToDropFlaggedItem) when a warg bites another warg (mount
        // victim with a null wielded Item). Already caught by WargAttackService, but swallowing lets
        // OnAgentHit finish and stops the log spam. Crash report 2026-06-17. See the patch doc-comment.
        TryPatchCategory("Patch50_DropFlaggedItemGuard");

        // Patch63_BlowDiagnostics: toggle-gated (MCM "TAOM — Blow Diagnostics", OFF by default)
        // durable [BlowDiag] stamps on Agent.HandleBlowAux / Agent.Die / RangedSiegeWeapon.ShootProjectileAux.
        // Ships to capture the dwarf-siege native AV (wound + fire-pot impact) that leaves no managed
        // stack: the last durable line before the process dies names the fatal blow. Diagnostic siblings
        // of Patch47/48 — separate classes so the spider guards are untouched. See docs/features/blow-diagnostics.md.
        TryPatchCategory("Patch63_BlowDiagnostics");

        // Patch56_SceneNotificationVisualGuard: Finalizer swallowing a managed NRE in
        // PopupSceneSpawnPoint.InitializeWithAgentVisuals, reached via GauntletSceneNotification.OpenScene
        // when the become-king (or sibling) cinematic builds a character whose human AgentVisuals yields
        // null — the engine derefs the human visual without a null guard (it guards only the mount). The
        // finalizer aborts the cinematic cleanly (HideSceneNotification) so cinematics that CAN render
        // still play. Fourth raw custom-race/visual render path (after Patch55). Crash reports
        // 2026-06-24/25 (become ruler of empire_w/gondor). See the patch doc-comment.
        TryPatchCategory("Patch56_SceneNotificationVisualGuard");

        // Patch13_RaceAge — noise reduction (NOT a crash fix). NOPs the harmless
        // mother.Race == father.Race SilentAssert in DeliverOffSpring that fires on every
        // mixed-race birth (normal in TAOM). Stops the debugger break + debug-log spam.
        TryPatchCategory("Patch13_RaceAge");

        var resourceHook = IoC.Resolve<IOnPartyUpgradeResourceCheck>();
        var specResLogger = IoC.Resolve<IModLogger>();
        PartyCharacterVM_InitializeUpgrades_Patch.Initialize(resourceHook, specResLogger);
        PartyScreenLogic_UpgradeTroop_Patch.Initialize(resourceHook, specResLogger);
        PartyScreenLogic_AddCommand_Patch.Initialize(resourceHook, specResLogger);
        PartyScreenLogic_DoneLogic_ChargePatch.Initialize(resourceHook, specResLogger);
        RecruitmentVM_RecruitGate_Patch.Initialize(IoC.Resolve<IOnRecruitmentResourceGate>(), specResLogger);
        TryPatchCategory("Patch26_SpecialResources");
        TryPatchCategory("Patch51_RecruitmentResourceGate");
        TryPatchCategory("Patch27_CareerSystem");
        TryPatchCategory("Patch29_CCBodyProperties");
        TryPatchCategory("Patch44_CCNameAutofill");
        TryPatchCategory("Patch33_EquipPresets");
        TryPatchCategory("Patch34_QuickActions");
        TryPatchCategory("Patch109_TelcharsMark");
        TryPatchCategory("Patch113_CoopRecruitAttribution");
        TryPatchCategory("Patch144_CoopUpgradeCharge");
        TryPatchCategory("Patch35_CompanionTactics");
        TryPatchCategory("Patch36_FiefManagement");
        SettlementNameplateWidget_DetermineTargetAlphaValue_Patch.Initialize(
            IoC.Resolve<INameplateFadeService>(), IoC.Resolve<INameplateRelationAlphaService>());
        TryPatchCategory("Patch38_SettlementNameplateFade");

        // Patch74 (#506): camp-type icon over the player nameplate. Same PatchShield-excluded
        // namespace as Patch38, so the postfix body is written to be unable to throw.
        TryPatchCategory("Patch74_FieldCampNameplateIcon");

        // Patch75 (#507): refuge clan-screen listing + click-to-manage encounter interception.
        TryPatchCategory("Patch75_Refuge");

        // Patch76 (#513): Sauron and the Nine are never taken prisoner; they escape as fugitives.
        // Two seams — the battle capture gate (Hero.CanBecomePrisoner, where vanilla's own
        // fall-through performs the escape) and the direct-capture chokepoint
        // (TakePrisonerAction.Apply, which covers a hero captured inside a settlement that changes
        // hands). Does NOT block death; that is deliberate.
        TryPatchCategory("Patch76_UncapturableHeroes");

        // Patch73 (#505): suppress the meeting conversation when the player clicks a supply
        // caravan (its component has no Leader, so vanilla would open a conversation with an
        // arbitrary troop; review round A / Codex round 1).
        TryPatchCategory("Patch73_SupplyLines");
        // Patch53_PartyIconScale: transpilers that rewrite the hardcoded 0.3f campaign-map scale literals of the
        // leader figure, its mount and the pack animal of a caravan into a call
        // to PartyIconScaleConfig.GetScale(), so all honour the MCM "Map Figure Scale" slider
        // (default 0.15 = half vanilla). See docs/features/party-icon-scale.md.
        Features.PartyIconScale.Hooks.Patch53_PartyIconScale.Initialize(IoC.Resolve<IModLogger>());
        Features.PartyIconScale.Hooks.Patch53_PartyIconScaleHumanVisual.Initialize(IoC.Resolve<IModLogger>());
        Features.PartyIconScale.Hooks.Patch53_PartyIconScalePackAnimal.Initialize(IoC.Resolve<IModLogger>());
        TryPatchCategory("Patch53_PartyIconScale");

        // NavalTravel PARKED 2026-06-26 (#296/#120) — see the model-registration comment in OnGameStart.
        // Patch54 (boat visual) + Patch57 (at-sea native-AV crash guard) are only meaningful while a party
        // can be at sea, which only the (now-unregistered) TaomPartyNavigationModel enables — so neither is
        // applied while the feature is parked. RE-ENABLE: uncomment both blocks with the model registration.
        // Patch54_NavalTravelBoatVisual — render an at-sea party as a boat (base game renders no ship at sea).
        // Features.NavalTravel.Hooks.Patch54_NavalTravelBoatVisual.Initialize(IoC.Resolve<Features.NavalTravel.INavalTravelService>(), IoC.Resolve<IModLogger>());
        // TryPatchCategory("Patch54_NavalTravelBoatVisual");
        //
        // Patch57_NavalAtSeaLandRescueGuard — prevent the native AV CTD on the hourly AI tick (the vanilla
        // AIMoveToNearestLandBehavior's native cross-region pathfind AVs on TAOM_Map's missing naval navmesh,
        // #120). Only fires for an at-sea party, which can't happen while the model is unregistered.
        // var navalRescueLogger = IoC.Resolve<IModLogger>();
        // Features.NavalTravel.Hooks.Patch57_NavalAtSeaLandRescueGuard.Initialize(IoC.Resolve<Features.NavalTravel.INavalTravelService>(), navalRescueLogger);
        // TryPatchCategory("Patch57_NavalAtSeaLandRescueGuard");

        // BattleLoadDiagnostics — phase-stamp the attack->battle-playable lifecycle so an
        // intermittent battle-load hang leaves a log whose last line names the stuck phase
        // (and, for the equipment phase, the agent + the item whose bo_ collision mesh is
        // missing). A background sampler logs the stack of a frozen thread.
        var battleLoadSvc = IoC.Resolve<Features.BattleLoadDiagnostics.IBattleLoadDiagnosticsService>();
        var equipSnapshotAdapter = IoC.Resolve<IEquipmentSnapshotAdapter>();
        var battleLoadStallMarker = IoC.Resolve<Features.BattleLoadDiagnostics.IBattleLoadStallMarker>();
        Features.BattleLoadDiagnostics.Hooks.PlayerEncounter_Start_Patch.Initialize(battleLoadSvc);
        Features.BattleLoadDiagnostics.Hooks.MissionState_OpenNew_Patch.Initialize(battleLoadSvc);
        Features.BattleLoadDiagnostics.Hooks.BattleSceneSelection_Patch.Initialize(battleLoadSvc);
        Features.BattleLoadDiagnostics.Hooks.Mission_Initialize_BattleLoad_Patch.Initialize(battleLoadSvc, battleLoadStallMarker);
        Features.BattleLoadDiagnostics.Hooks.Agent_EquipItemsFromSpawnEquipment_BattleLoad_Patch.Initialize(battleLoadSvc, equipSnapshotAdapter);
        // AgentEquipOk only proves the equip call returned; Mission.BuildAgent keeps working on the
        // same agent for another ~14 native lines. This stamps its return, so an Ok with no
        // BuildDone localizes a CTD to that tail (2026-08-02 Dunland tournament).
        Features.BattleLoadDiagnostics.Hooks.Mission_BuildAgent_BattleLoad_Patch.Initialize(battleLoadSvc);
        // OpenNew->Initialize window probes (2026-07-16 Nan Angren player CTD): the OpenNew stamp
        // is a Prefix, so a crash in OpenNew's body, in LoadMission, or in the native resource
        // clear all produced an identical log tail. These name the segment that died.
        Features.BattleLoadDiagnostics.Hooks.MissionState_LoadMission_BattleLoad_Patch.Initialize(battleLoadSvc);
        Features.BattleLoadDiagnostics.Hooks.Utilities_ClearOldResourcesAndObjects_BattleLoad_Patch.Initialize(battleLoadSvc);
        Features.BattleLoadDiagnostics.Hooks.Mission_AfterStart_BattleLoad_Patch.Initialize(battleLoadSvc);
        // The MissionInitialize -> MissionAfterStartBegin gap measured 11.9 s of a 29 s load with no
        // instrumentation inside it. MissionState.cs:221-350 splits it into exactly three buckets:
        // the native InitializeMission call, the async IsLoadingFinished wait, and
        // FinishMissionLoading's pre-AfterStart work. FinishMissionLoading and TickLoading are both
        // PRIVATE — bound by string like the sibling LoadMission/BuildAgent patches. TickLoading is
        // a COUNTER hook only and never logs (720 lines in a 12 s wait at 60fps).
        Features.BattleLoadDiagnostics.Hooks.MissionState_FinishMissionLoading_BattleLoad_Patch.Initialize(battleLoadSvc);
        Features.BattleLoadDiagnostics.Hooks.MissionState_TickLoading_BattleLoad_Patch.Initialize(battleLoadSvc);
        // FinishMissionLoadingDone -> BattlePlayable was the LAST dark window, and a player bundle
        // (b18f3441) spent 290 s in it: MissionState.OnTick withholds the first Mission.Tick behind
        // Handler.RenderIsReady() (SceneView.ReadyToRender), which stays false while a cold shader
        // cache compiles. This marks that wait at 1 Hz.
        Features.BattleLoadDiagnostics.Hooks.MissionState_OnTick_RenderWait_Patch.Initialize(battleLoadSvc);
        // Exit-phase probes (issue #331 — 30s-2min hang exiting tournaments): stamp the
        // mission end -> map resume window so the dominant phase gap names the time sink.
        Features.BattleLoadDiagnostics.Hooks.Mission_EndMission_ExitPhase_Patch.Initialize(battleLoadSvc);
        Features.BattleLoadDiagnostics.Hooks.Mission_EndMissionInternal_ExitPhase_Patch.Initialize(battleLoadSvc);
        Features.BattleLoadDiagnostics.Hooks.Mission_ClearUnreferencedResources_ExitPhase_Patch.Initialize(battleLoadSvc);
        Features.BattleLoadDiagnostics.Hooks.MissionState_OnFinalize_ExitPhase_Patch.Initialize(battleLoadSvc);
        Features.BattleLoadDiagnostics.Hooks.MapState_OnActivate_ExitPhase_Patch.Initialize(battleLoadSvc);
        Features.BattleLoadDiagnostics.Hooks.MapState_OnTick_ExitPhase_Patch.Initialize(battleLoadSvc);
        // #425 quit-to-load disarm: the Load Game click precedes any teardown of the old Game,
        // which OnGameEnd cannot guarantee (Game.Destroy's two callers are OnStateStackEmpty and
        // MBInitialScreenBase.OnInitialize — neither is on the early in-campaign load path).
        Features.BattleLoadDiagnostics.Hooks.SandBoxSaveHelper_TryLoadSave_DisarmPatch.Initialize(battleLoadSvc);
        // Guarded like Patch60/61/62: this category binds several engine targets by string (two of
        // them private), so an engine bump can throw here. A DIAGNOSTICS category must never take
        // startup down with it — losing the stamps is survivable, losing the game is not.
        TryPatchCategory("Patch43_BattleLoadDiagnostics");

        // Patch91 battle-freeze probes (#634): a player's battle froze with the heap flat and no
        // exception, the shape of an agent tick that never finishes while the next frame waits in
        // Mission.WaitTickCompletion. The probes bracket the agent tick and the main thread's whole
        // mission frame; the watchdog photographs whichever is stuck past 10s. Guarded like Patch43: a
        // diagnostic must never take startup down. Inside the once-per-process patch guard; Start() is
        // idempotent regardless.
        TryPatchCategory("Patch91_MissionTickStall");
        IoC.Resolve<Features.BattleLoadDiagnostics.MissionTickStallWatchdog>().Start();
        TryPatchCategory("Patch91b_MissionTickRecovery");
        Features.MissionTickGuard.Hooks.MissionTickRecoveryWiring.VerifyAndArm(IoC.Resolve<IModLogger>());

        // Patch98 hitch probe (default on) and Patch97 tick profiler (default off): the probe brackets
        // the frame's phases, scene scripts and spawns for [Hitch] and [HitchDetail]; the profiler adds
        // per-type attribution. Installed here, once per process, by their MCM toggles: game init
        // precedes every mission, so nothing that calls Mission.OnPreTick has run yet. The installers
        // contain their own failures.
        Features.MissionPerf.Hooks.MissionTickProfilerInstaller.InstallIfEnabled(
            IoC.Resolve<Features.BattleLoadDiagnostics.IBattleLoadDiagnosticsSettingsProvider>(),
            IoC.Resolve<IModLogger>(),
            TryPatchCategory);

        // Exit-stall stack sampler (#331 round 2): OnGameInitializationFinished runs on the
        // game's main thread — the same thread the tournament-exit stall freezes — so this
        // is a valid capture point for the sampler's main-thread reference. (Verified against
        // 1.4.6/1.4.7: native tick → Module.OnApplicationTick → GameManager → Campaign init.
        // If a future engine bump moves game-init off the tick thread, the sampler would walk
        // the wrong thread — re-verify this call chain on engine bumps; accepted as-is per
        // Codex round-2 P3, no runtime invariant check.)
        var exitStallSampler = IoC.Resolve<Features.BattleLoadDiagnostics.ExitStallSampler>();
        exitStallSampler.SetMainThread(System.Threading.Thread.CurrentThread);
        exitStallSampler.Start();

        // Patch60 — release the tournament UI movie/layer at OnEndMission time. The engine's
        // MissionGauntletTournamentView leaks both (nulls without release, unlike the practice
        // view), deferring the Tournament-movie teardown into ScreenBase.HandleFinalize under
        // the exit loading screen, where an in-flight prize tableau render stalls it ~108s (#331).
        // ADR-013: the patch only serves a tournament screen a dedicated server never shows, and its type initializer
        // names SandBox.GauntletUI, which may not resolve there.
        if (!ClientComposition.IsDedicatedServer())
            ApplyTournamentExitMovieRelease();

        // Patch69 — winner-panel crash guard. Vanilla TournamentVM.OnTournamentEnd dereferences
        // hero.MapFaction.Color / character.Culture.Color without a null check; a clanless hero
        // with no home settlement and no party has a null MapFaction, so winning a tournament
        // NREs the panel (bundle d7d9f7d3, Erebor, 2026-08-06). The roster guard substitutes such
        // entrants at GetParticipantCharacters — never removes them, because vanilla's own
        // TournamentMatch.AddParticipant NREs on a short roster. The end guard is containment plus
        // the bracket dump that names any null site the roster guard does not cover.
        // Both categories fail independently: a diagnostic must never cost a working tournament.
        TryPatchCategory("Patch69_TournamentRosterGuard");
        TryPatchCategory("Patch69_TournamentEndGuard");
        FeatureModuleHooks.RunPhase(ApplyPhase.GameInit, TryPatchCategory);
        _patches.EndPhase("GameInit");
        _patches.WriteHeldCategoryLines(Features.LoadTimeStamps.LoadTimeStampsHooks.DetailEnabled);
        ReportPatchFailures(new TextObject("{=taom_patch_apply_phase_game_init}game initialization"));
        onceStamp?.Mark("patch_categories");

        // Manual patches for PRIVATE engine methods (AccessTools-resolved targets; can't use
        // [HarmonyPatch] attribute binding + PatchCategory). Extracted verbatim to
        // ManualPatchApplicator (ADR-002); apply order unchanged, each fail-safes with a warning.
        ManualPatchApplicator.ApplyAll(_harmony);
        onceStamp?.Mark("manual_patches");

        // PatchShield pass after TAOM's batch. TAOM.Dependencies runs its second pass in its own
        // OnGameInitializationFinished, which the engine calls before this one, so that pass never saw the batch
        // above: those methods stayed unshielded for the first game of each session, and the next game start's pass
        // attached them. Install attaches only methods it has not seen and checks the co-op and flag skips itself.
        // The attach cost is not measured for this pass. It moves to the first load, so a session of one game pays it once, at that load. The diag line
        // marks the pass like passes 1 and 2. A fault here must never stop the game loading.
        try { TAOM.Dependencies.Foundation.DiagLog.Log("TAOM", "OnGameInitializationFinished: → PatchShield.Install (pass after TAOM GameInit batch)"); TAOM.Dependencies.Foundation.PatchShield.Install(); }
        catch (System.Exception ex) { IoC.Resolve<IModLogger>().LogWarning($"[PatchShield] pass after TAOM's game-initialization batch failed: {ex.Message}"); }
        onceStamp?.Mark("patch_shield");

        // Harmony census — LAST, so it sees every patch TAOM and every other mod has applied.
        // Only runs when a co-op module is active: it is the substitute for decompiling that mod
        // (which its licence forbids and TAOM does not do), and solo players should not pay the
        // registry walk. Reads HarmonyLib's own public registry — owner ids, patch kinds and
        // reflection metadata — never a method body.
        try
        {
            var coopIds = Dependencies.Foundation.CoopPresence.ActiveCoopModuleIds;
            if (coopIds.Count > 0)
            {
                Features.CoopInterop.Diagnostics.HarmonyCensusWriter.Write(
                    new Features.CoopInterop.Diagnostics.HarmonyCensusReportBuilder(),
                    coopIds,
                    IoC.Resolve<IModLogger>());

                // Same gate, same reason. MCM settings live in a per-user file outside the save
                // and no co-op mod syncs them, so two peers can hold different values and
                // simulate differently with nothing said — the "No MCM settings parity" entry in
                // docs/features/coop-interop.md. One code per group in each peer's log turns the
                // documented "compare settings manually" workaround into comparing a few short
                // strings. Never throws; see SettingsFingerprintLog.
                //
                // All four settings classes, not just TaomSettings: every property on the three
                // diagnostics pages is excluded today so this changes no hash, but it means a
                // simulation-affecting setting added to one of them later is covered the day it
                // lands instead of silently missing from every peer's fingerprint.
                Features.CoopInterop.SettingsFingerprintLog.WriteAcross(
                    IoC.Resolve<IModLogger>(), Features.CoopInterop.TaomSettingsPages.All());
            }
        }
        catch (System.Exception ex)
        {
            IoC.Resolve<IModLogger>().LogWarning($"[HarmonyCensus] wiring failed: {ex.GetType().Name}: {ex.Message}");
        }
        onceStamp?.End();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ApplyKingdomVoteDeadlockFix()
    {
        TAOM.Features.Diplomacy.Hooks.KingdomVoteDeadlockBinding.Initialize(
            IoC.Resolve<TAOM.Features.Diplomacy.IKingdomVoteDeadlockService>(), IoC.Resolve<IModLogger>());
        TAOM.Features.Diplomacy.Hooks.KingdomDecisionsVM_RefreshWith_Patch.Initialize(IoC.Resolve<IModLogger>());
        TAOM.Features.Diplomacy.Hooks.KingdomDecisionsVM_HandleDecision_Patch.Initialize(IoC.Resolve<IModLogger>());
        TAOM.Features.Diplomacy.Hooks.DecisionItemBaseVM_ExecuteFinalSelection_Patch.Initialize(IoC.Resolve<IModLogger>());
        // Seam D (#550): a window built on an election that concluded inside the view model's own
        // constructor (the player is not their clan's leader) is closed through vanilla ExecuteDone.
        TAOM.Features.Diplomacy.Hooks.KingdomDecisionsVM_RefreshWith_AutoResolved_Patch.Initialize(IoC.Resolve<IModLogger>());
        // Seam E: ExecuteDone runs once and only on a concluded window, because seam D closes before
        // the popup widget's five-second timer and nothing else ever disarms that timer.
        TAOM.Features.Diplomacy.Hooks.DecisionItemBaseVM_ExecuteDone_Patch.Initialize(IoC.Resolve<IModLogger>());
        TryPatchCategory("Patch80_KingdomVoteDeadlock");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ApplyTournamentExitMovieRelease()
    {
        var tournamentExitLogger = IoC.Resolve<IModLogger>();
        Features.Arena.Hooks.Patch60_TournamentExitMovieRelease.Initialize(tournamentExitLogger);
        TryPatchCategory("Patch60_TournamentExitMovieRelease");
    }

    public override void OnMissionBehaviorInitialize(Mission mission)
    {
        base.OnMissionBehaviorInitialize(mission);

        // BattleLoadDiagnostics phase-6: "battle playable" marker on first tick + closes
        // the loading window so phase-5 stops logging.
        //
        // Registered UNCONDITIONALLY (TAOM convention, and latch rule 3 in
        // .claude/rules/harmony-patches.md: verify "unconditional" at the OUTERMOST gate). This
        // behavior is the loading window's ONLY closer; the opener runs in Mission.Initialize's
        // prefix. The 2026-07-06 RCA deferred this one as "the same synchronous call chain", and
        // the three-bucket measurement disproves that premise: the two evaluations are separated by
        // a tick boundary AND a measured ~11.9 s native load (MissionState.cs:221-350). A toggle
        // flipped inside that window latched the loading window open until the next
        // Mission.Initialize, and the stall watchdog then fired at 300 s and wrote a spurious
        // bundle. This changeset makes toggling MCM mid-session an EXPECTED operator action during
        // the commit-attribution matrix, so the window is no longer theoretical.
        //
        // Registered in the finally around ALL of TAOM's mission wiring: the mission-start guard
        // (Patch103) survives a throw out of this method, the first mission's patch application
        // included, and starts the mission, so the closer must exist whatever the wiring did. It is
        // registered last, so it ticks first: a TAOM behavior that throws in every tick cannot keep
        // the window open (2026-10-08 reviews). No catch: the throw still reaches the guard.
        //
        // Safe to register while disabled: BattleLoadPhaseBehavior already self-gates its logging
        // (LogBattlePlayable returns early when disabled) while Close()/ClearInflight() are
        // unconditional state transitions. Steady-state cost is one `if (_playableLogged) return;`
        // per mission tick.
        try
        {
            AddTaomMissionBehaviors(mission);
        }
        finally
        {
            // One closer per mission: with the guard off, a throw makes the engine load the same Mission
            // again, and a second closer would stamp BattlePlayable twice (Codex pass 2).
            var loadDiagnostics = IoC.Resolve<Features.BattleLoadDiagnostics.IBattleLoadDiagnosticsService>();
            if (loadDiagnostics != null
                && mission.GetMissionBehavior<Features.BattleLoadDiagnostics.Hooks.BattleLoadPhaseBehavior>() == null)
                mission.AddMissionBehavior(new Features.BattleLoadDiagnostics.Hooks.BattleLoadPhaseBehavior(
                    loadDiagnostics, IoC.Resolve<Features.BattleLoadDiagnostics.IBattleLoadStallMarker>()));
        }
    }

    // TAOM's mission wiring: the first mission's patch application, then every TAOM mission behavior.
    // Runs inside OnMissionBehaviorInitialize's try, so the loading window's closer exists whatever
    // this throws.
    private void AddTaomMissionBehaviors(Mission mission)
    {
        // Apply Formation.SetMovementOrder patches (Patch31_SmartCavalryAI + Patch35
        // CancelStanceOnMove) and the MovementOrder hooks (MarshalThrowerPatch,
        // MarshalThrowerTimer) only once Mission.Current is non-null — MovementOrder's
        // type initializer constructs static fields whose ctor reads
        // Mission.Current.CurrentTime. Applying earlier crashes JIT prep with NRE.
        if (!_missionTimePatchesApplied)
        {
            _missionTimePatchesApplied = true;
            // One category per feature, so a class that fails after a game update turns off only its own
            // feature. SmartCavalry before Companion Tactics, as when they shared one category (assembly
            // order): both put a postfix on Formation.SetMovementOrder. Marshal's Word's thrower category
            // targets MovementOrder members and is applied by its module in the FirstMission phase below.
            TryPatchCategory("Patch_MissionTime_SmartCavalryAI");
            TryPatchCategory("Patch_MissionTime_CompanionTactics");
            FeatureModuleHooks.RunPhase(ApplyPhase.FirstMission, TryPatchCategory);
            _patches.EndPhase("Mission");
            _patches.WriteHeldCategoryLines(Features.LoadTimeStamps.LoadTimeStampsHooks.DetailEnabled);
            ReportPatchFailures(new TextObject("{=taom_patch_apply_phase_mission_start}mission start"));
        }

        // ADR-013 decision 3: no mission is expected on a dedicated server until a staged run proves it. If one opens,
        // say so and add no TAOM behavior. The caller's finally still adds the loading-window closer.
        if (IoC.Resolve<Features.CoopInterop.IDedicatedServerProvider>().IsDedicatedServer)
        {
            IoC.Resolve<IModLogger>().LogError("[CoopMission] a mission opened on the dedicated server: TAOM added no feature mission behaviors, only the loading-window closer (ADR-013)");
            return;
        }

        // [BattleLoad] TAOM-behavior bracket. Mission.AfterStart calls this for EVERY submodule,
        // so the Begin->Done pair fences OUR behaviors off from other mods' — a crash between
        // MissionAfterStartBegin and TaomBehaviorsBegin is not ours, which is what lets a player
        // report exonerate TAOM instead of merely accusing it.
        var battleLoadDiagSvc = IoC.Resolve<Features.BattleLoadDiagnostics.IBattleLoadDiagnosticsService>();
        try { battleLoadDiagSvc?.LogTaomBehaviorsBegin(); } catch { /* diagnostic only */ }
        int taomBehaviorCount = 0;

        // Read once per mission. IsSessionActive does no type scan unless a co-op module is enabled.
        var coopSessionActive = IoC.Resolve<Features.CoopInterop.ICoopSessionProvider>()?.IsSessionActive == true;
        var isBoardMission = Features.BoardIsSet.Hooks.BoardMissionPolicy.IsBoard(mission);

        // Stamps the name BEFORE handing the behavior to the engine: the ctors here are trivial,
        // but AddMissionBehavior does real engine registration, so a fault there leaves the
        // culprit's name as the last line rather than forcing source archaeology on the order.
        void AddBuiltTaomBehavior(MissionBehavior behavior)
        {
            if (!Features.BoardIsSet.Hooks.BoardMissionPolicy.ShouldAdd(behavior.GetType(), isBoardMission))
                return;

            // Co-op (#967, C7): an Unsafe behavior is not added in a session. Agent ownership is unknown here (co-op
            // registers agents after they are built), so an AgentOwner behavior checks it live or relies on the
            // invariant its row in docs/features/coop-interop.md names.
            if (!Features.CoopInterop.Missions.CoopMissionRolePolicy.ShouldAdd(behavior.GetType(), coopSessionActive))
            {
                try { IoC.Resolve<IModLogger>()?.LogInfo($"[CoopMission] skipped {behavior.GetType().Name} (Unsafe in a co-op session)"); } catch { /* diagnostic only */ }
                return;
            }

            try { battleLoadDiagSvc?.LogTaomBehaviorAdded(behavior.GetType().Name); } catch { /* diagnostic only */ }
            mission.AddMissionBehavior(behavior);
            taomBehaviorCount++;
        }

        // #785: every hand-wired registration builds its behavior in a factory, so a throw while building one
        // (a service that is not registered, a config that fails to load) drops only that behavior and the rest
        // are still added. The throw is logged and reported to the mission-start guard, which writes its error
        // line and shows the player its short notice. A factory that returns null adds nothing. The engine add
        // stays outside the isolation: Mission.AddMissionBehavior lists the behavior before it calls OnCreated,
        // so a throw there must still reach the mission-start guard.
        void AddTaomBehavior<T>(System.Func<T?> create) where T : MissionBehavior
        {
            var behavior = MissionBehaviorBuild.Isolated(create,
                message => IoC.Resolve<IModLogger>()?.LogError(message),
                (ownerType, ownerAssembly, ex) => IoC.Resolve<Features.MissionStartGuard.IMissionStartGuardService>()?.Report(
                    Features.MissionStartGuard.Models.StartCall.OnMissionBehaviorInitialize, ownerType, ownerAssembly, ex));
            if (behavior != null)
                AddBuiltTaomBehavior(behavior);
        }

        // Deployment fallback guard for the shader-precompile walk: added ONLY to the walk's own battle.
        // TryClaimMission is true for the first mission initialized while an item is Starting/Running and
        // false for any other mission (a battle the player starts mid-walk makes the walk stand down
        // instead). Must be added HERE (the engine's mission-init hook, with the mission handed in
        // directly): an AddMissionBehavior from the game manager's OnLoadFinished no-ops because
        // Mission.Current is not yet the battle mission at that point.
        if (Features.ShaderPrecompilation.ShaderPrecompileRunner.TryClaimMission(mission))
            AddTaomBehavior(() => new Features.ShaderPrecompilation.ShaderPrecompilePlayerAgentGuard(IoC.Resolve<IModLogger>()));

        // Behaviors tick in REVERSE registration order (Mission.OnTick walks MissionBehaviors from the
        // end), so AdvancedCombatBehavior registered AFTER the tree logic ticks its bone checks before
        // the trees each frame: a bite a tree starts is first checked next frame, the order that shipped
        // while the trees ticked on the async thread. The two share no store, so their deletion and
        // removal callbacks may run in either order (#595, Codex review 109).
        AddTaomBehavior(() => new BehaviorTreeMissionLogic());
        AddTaomBehavior(() => new AdvancedCombatBehavior());
        AddTaomBehavior(() => new WargMissionBehavior());
        AddTaomBehavior(() => new SpiderMissionBehavior());
        AddTaomBehavior(() => new Features.Elephant.ElephantMissionBehavior());
        AddTaomBehavior(() => new Features.Mumakil.MumakilMissionBehavior());
        AddTaomBehavior(() => new Features.WarRam.WarRamMissionBehavior());
        AddTaomBehavior(() => new Features.Elk.ElkMissionBehavior());
        AddTaomBehavior(() => new Features.Animalia.AnimaliaMissionBehavior());
        AddTaomBehavior(() => new Features.TrollBruteForce.TrollBruteForceMissionBehavior());
        AddTaomBehavior(() => new Features.DwarfAttacks.DwarfAttacksMissionBehavior());
        AddTaomBehavior(() => new SiegeDismountMissionBehavior());
        // Registered unconditionally; gates internally on its MCM toggle (off by default).
        AddTaomBehavior(() => new Features.SiegePropDiagnostics.Hooks.SiegePropDiagnosticsMissionBehavior());
        AddTaomBehavior(() => new MixedFormationsMissionBehavior());
        AddTaomBehavior(() => new SmartCavalryAIMissionBehavior());
        // Registered unconditionally per TAOM convention; gates internally on its MCM toggle and on
        // MountDespawnMissionGate, both re-read live so a mid-battle toggle takes effect at once.
        AddTaomBehavior(() => new Features.MountDespawn.Hooks.MountDespawnMissionBehavior(
            IoC.Resolve<Features.MountDespawn.IDeadMountDespawnService>(),
            IoC.Resolve<IModLogger>()));
        // Registered unconditionally per TAOM convention; self-filters in AfterStart on
        // Campaign.Current + enlisted battle state (the donor's mission.Mode gate at init
        // time never fired — Mode is still StartUp there).
        AddTaomBehavior(() => new Features.Enlistment.Hooks.EnlistmentMeritMissionBehavior(
            IoC.Resolve<Features.Enlistment.IEnlistmentStateQuery>(),
            IoC.Resolve<Features.Enlistment.Content.IBattleMeritAccumulator>(),
            IoC.Resolve<Features.Enlistment.Content.IEnlistmentContentStore>(),
            IoC.Resolve<Features.Enlistment.Content.IEnlistmentContentConfigProvider>().GetConfig().MeritScoring));
        // Registered unconditionally per the same convention; self-filters in AfterStart on
        // enlisted-battle state. Strips every battlefield role (#424) at every rank. The Order of
        // Battle screen that the #443 army join made reachable is closed by
        // TaomBattleInitializationModel (#576) through the same BattleCommandPolicy gate.
        AddTaomBehavior(() => new Features.Enlistment.Hooks.EnlistmentBattleRoleMissionBehavior(
            IoC.Resolve<Features.Enlistment.IEnlistmentStateQuery>(),
            IoC.Resolve<IModLogger>()));
        // The second half of the same engine branch (#441): the role strip above delivers
        // neither-role; this puts the soldier IN a formation so IsPlayerTroopInFormation
        // completes BehaviorComponent's soldier path. Same gate, all filtering inside.
        AddTaomBehavior(() => new Features.Enlistment.Hooks.EnlistmentBattleFormationMissionBehavior(
            IoC.Resolve<Features.Enlistment.IEnlistmentStateQuery>(),
            IoC.Resolve<Features.Enlistment.Content.IEnlistmentContentStore>(),
            IoC.Resolve<IModLogger>()));
        // Registered unconditionally; self-filters internally on Campaign.Current and co-op authority.
        AddTaomBehavior(() => new Features.FieldCommission.Hooks.FieldCommissionMissionLogic());
        // Added unconditionally per TAOM convention; gates internally on
        // Mission.Mode == Deployment (the bearer-freeze guard) and on a live BannerBearerLogic.
        AddTaomBehavior(() => new Features.BannerBearers.Hooks.BannerBearerAssignmentMissionLogic());
        // Added unconditionally; DreadMissionGate self-filters to campaign field battles, sieges,
        // sally-outs and Fords of War matches (no campaign), re-read every tick because
        // MissionTeamAIType is assigned after every OnBehaviorInitialize. No AddModel counterpart:
        // the aura drives CommonAIComponent morale directly and CALLS the registered
        // BattleMoraleModel rather than overriding it.
        AddTaomBehavior(() => new Features.DreadAura.Hooks.DreadAuraMissionLogic());
        // SignatureStrikes (#605): a configured hero's melee hit rings the enemies around the
        // impact. Registered unconditionally; SignatureMissionGate self-gates per mission.
        AddTaomBehavior(() => new Features.SignatureStrikes.Hooks.SignatureStrikesMissionLogic());
        // CultureDoctrine (#608): at EarlyStart, each AI team's vanilla tactic list becomes its
        // culture's. Registered unconditionally; the MCM toggle and Mission.IsFieldBattle are read
        // there, after MissionCombatantsLogic.EarlyStart has registered vanilla's set.
        AddTaomBehavior(() => new Features.CultureDoctrine.Hooks.CultureDoctrineMissionLogic());
        // [MissionPerf] frame-time heartbeat every 5 s; the measurement the doctrine A/B and any
        // later battle-AI change is judged against. Self-gates on its BattleLoadDiagnostics toggle.
        AddTaomBehavior(() => new Features.MissionPerf.Hooks.MissionPerfHeartbeatBehavior(IoC.Resolve<IModLogger>()));
        // [PerfContext] once per mission; while the probe or the profiler measures, a [TickProfile]
        // window (with script, spawn and clip-loading lines) on the same 5 s clock as [MissionPerf].
        AddTaomBehavior(() => new Features.MissionPerf.Hooks.MissionTickProfilerBehavior(
            IoC.Resolve<Features.BattleLoadDiagnostics.IBattleLoadDiagnosticsSettingsProvider>(),
            IoC.Resolve<IGraphicsOptionsAdapter>(),
            IoC.Resolve<IModLogger>()));

        // Feature modules' mission behaviors: after the feature behaviors above, before the kernel tail
        // below (MissionDiagnostic, the CrashReport dev trigger, CareerPerk). ModuleRunner isolates each
        // module, so these arrive already built.
        FeatureModuleHooks.AddMissionBehaviors(mission, AddBuiltTaomBehavior);

        // MissionDiagnostic: added LAST so it sees all behaviors added by TAOM AND
        // every other mod in the load chain. Dumps MissionBehaviors + MissionLogics
        // on first OnMissionTick to taom_debug_*.log so user-uploaded crash logs
        // contain enough data to identify mod-conflict bugs (BehaviorType=Logic +
        // !MissionLogic null-cast offenders) and action-set anomalies.
        AddTaomBehavior(() =>
        {
            var diagSvc = IoC.Resolve<Features.MissionDiagnostic.IMissionDiagnosticService>();
            var raceMgr = IoC.Resolve<Core.Domain.IRaceManager>();
            var diagLogger = IoC.Resolve<IModLogger>();
            return diagSvc != null && raceMgr != null && diagLogger != null
                ? new Features.MissionDiagnostic.Hooks.MissionDiagnosticBehavior(diagSvc, raceMgr, diagLogger)
                : null;
        });

        // Dev-trigger behavior watches the CrashReport MCM toggle and throws a tagged
        // TaomDevTriggerException on the next OnMissionTick when the player flips
        // "Throw On Next Mission Tick". QA only — no-op in normal play.
        AddTaomBehavior(() => new Features.CrashReport.DevTriggers.CrashReportDevTriggerMissionBehavior());

        AddTaomBehavior(() =>
        {
            var careerAbilityService = IoC.Resolve<Features.CareerSystem.Abilities.ICareerAbilityService>();
            if (careerAbilityService != null && Campaign.Current != null)
            {
                return new Features.CareerSystem.CareerPerkMissionBehavior(
                    IoC.Resolve<ICareerDataService>(),
                    careerAbilityService,
                    IoC.Resolve<Features.CareerSystem.Abilities.IAbilityActivationController>(),
                    IoC.Resolve<Features.CareerSystem.Abilities.IAbilityEffectExecutor>(),
                    IoC.Resolve<Features.CareerSystem.Abilities.ICareerAgentStatService>(),
                    IoC.Resolve<Features.CareerSystem.ICareerConfigProvider>(),
                    IoC.Resolve<IModLogger>());
            }

            return null;
        });

        try { battleLoadDiagSvc?.LogTaomBehaviorsDone(taomBehaviorCount); } catch { /* diagnostic only */ }
    }

    protected override void OnApplicationTick(float dt)
    {
        Core.Logging.Outcomes.Tick(); // the 10-minute [Session] heartbeat: one clock compare per tick
        Core.Diagnostics.SelfDisableNotice.Tick(); // #1185: a fix that turned itself off, shown once on the main thread
        _timeAccelerationService?.OnTick();
        _factionUiTicker?.Tick(dt);

        // Shader pre-compilation walk: tick the runner every frame (responsive state transitions),
        // and surface its status as a 1 Hz toast when a loading screen isn't already showing it.
        var runner = _shaderRunner;
        if (runner != null && runner.IsActive)
        {
            runner.Tick();
            _shaderTickAccumulator += dt;
            if (_shaderTickAccumulator >= 1f)
            {
                _shaderTickAccumulator = 0f;
                if (!LoadingWindow.IsLoadingWindowActive && !string.IsNullOrEmpty(runner.StatusLine))
                    InformationManager.DisplayMessage(new InformationMessage(runner.StatusLine));
            }
        }
    }

    protected override void OnSubModuleUnloaded()
    {
        base.OnSubModuleUnloaded();

        // Clean-shutdown marker. Written FIRST, while IoC and the logger are both still alive, and
        // on the durable path so it is flushed synchronously before the process can go away.
        //
        // The point is entirely in its ABSENCE. Until this existed, a deliberate quit and a silent
        // native CTD produced byte-identical log tails: the file simply stopped. That ambiguity is
        // what made the 2026-08-19 player report unanswerable, because a log that ends after 28
        // minutes at the main menu could equally have been someone closing the game. A log ending
        // without this line now means the process died, and one ending with it means it did not.
        //
        // Note the limit: this fires on module unload, so it covers quit-to-desktop, not a power cut.
        Core.Logging.Outcomes.WriteSummary("exit"); // #1071: the session summary, just before the marker; never throws
        try { IoC.Resolve<IModLogger>().LogInfo("[Shutdown] clean module unload"); }
        catch { /* shutdown diagnostics must never be the thing that breaks shutdown */ }

        // Detach the AppDomain.UnhandledException subscription BEFORE IoC disposal so
        // the hook doesn't hold a stale reference to a disposed CrashReportService
        // across game-restart-in-same-process. Deep-review INC 3 (2026-05-25).
        try { IoC.Resolve<TAOM.Features.CrashReport.Hooks.AppDomainExceptionHook>()?.Unsubscribe(); }
        catch { /* IoC may already be torn down — best-effort */ }

        _harmony?.UnpatchAll(CrashGuardHarmony.MainId);
        _guardHarmony?.UnpatchAll(CrashGuardHarmony.Id);
        IoC.Dispose();

        // Codex review #46 (2026-05-25) HIGH-01: clear the static service cache in
        // the patch helper so the next module load resolves a fresh service graph from
        // the new IoC container. Without this, Finalizers fire against a disposed
        // FileLogger after reload and silently drop every log line.
        TAOM.Features.CrashReport.Hooks.CrashReportPatchHelper.ResetForUnload();
        TAOM.Features.EconomyDiagnostics.Hooks.SettlementComponent_ChangeGold_Patch.ResetForUnload();
        TAOM.Features.Arena.Hooks.Patch69_TournamentRosterGuard.ResetForUnload();
        TAOM.Features.Arena.Hooks.Patch69_TournamentEndGuard.ResetForUnload();
        TAOM.Features.FieldCommission.Hooks.Patch71_HeroResetEquipmentsGuard.ResetForUnload();
        TAOM.Features.MapEventGuard.Hooks.Patch82_MapEventObserverInvariant.ResetForUnload();
        TAOM.Features.MapEventGuard.Hooks.Patch84_SiegeAftermathMenuGuard.ResetForUnload();
        TAOM.Features.ReturnToArmy.Hooks.Patch87_ReturnToArmy.ResetForUnload();
        TAOM.Features.LordPartyTemplates.Hooks.Patch88_LordPartyTemplate.ResetForUnload();
        TAOM.Features.Enlistment.Hooks.Patch85_EnlistedDetachDeferral.ResetForUnload();
        TAOM.Features.StaleCharacterRepair.Hooks.Patch83_StaleCharacterRepair.ResetForUnload();
        TAOM.Features.BanditManagement.Hooks.Patch86_HideoutBossFight.ResetForUnload();
        TAOM.Features.CreatureBandits.CreatureBanditLog.ResetForUnload();
        TAOM.Features.CreatureBandits.Diagnostics.CreatureBanditDiag.ResetForUnload();
        TAOM.Features.UncapturableHeroes.Hooks.Hero_CanBecomePrisoner_Patch.ResetForUnload();
        TAOM.Features.UncapturableHeroes.Hooks.TakePrisonerAction_Apply_Patch.ResetForUnload();
    }
}
