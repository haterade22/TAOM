using DryIoc;
using System.Collections.Generic;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Core.Domain;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.BannerBearers;
using TAOM.Features.BannerColorPersistence;
using TAOM.Features.BannerInjection;
using TAOM.Features.DreadAura;
using TAOM.Features.SignatureStrikes;
using TAOM.Features.HeroRace;
using TAOM.Features.CharacterCreation;
using TAOM.Features.FactionMap;
using TAOM.Features.InitialChildGeneration;
using TAOM.Features.Diplomacy;
using TAOM.Features.Encyclopedia;
using TAOM.Features.RaceAge;
using TAOM.Features.Execution;
using TAOM.Features.AlignmentRecruitment;
using TAOM.Features.AlignmentDesertion;
using TAOM.Features.LordRetinue;
using TAOM.Features.MarriageAlignment;
using TAOM.Features.NazgulFamily;
using TAOM.Features.NavalTravel;
using TAOM.Features.StartupResources;
using TAOM.Features.TroopProgression;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.CustomBattles;
using TAOM.Features.TroopWeight;
using TAOM.Features.Warg;
using TAOM.Features.Spider;
using TAOM.Features.BattleBalance;
using TAOM.Features.MainMenuCustomizer;
using TAOM.Features.Messengers;
using TAOM.Features.ShaderPrecompilation;
using TAOM.Features.Siege;
using TAOM.Features.ArmyTargeting;
using TAOM.Features.TimeAcceleration;
using TAOM.Features.SpecialResources;
using TAOM.Features.CareerSystem;
using TAOM.Features.SettlementGuards;
using TAOM.Features.NamedCompanions;
using TAOM.Features.RevoltTuning;
using TAOM.Features.SettlementEconomy;
using TAOM.Features.CaravanTrade;
using TAOM.Features.FortProduction;
using TAOM.Features.SettlementFood;
using TAOM.Features.BanditManagement;
using TAOM.Features.CastleRecruitment;
using TAOM.Features.EliteEmissary;
using TAOM.Features.FieldCamp;
using TAOM.Features.SupplyLines;
using TAOM.Features.SiegeDismount;
using TAOM.Features.SiegePropDiagnostics;
using TAOM.Features.MixedFormations;
using TAOM.Features.MountDespawn;
using TAOM.Features.SmartCavalryAI;
using TAOM.Features.QuickActions;
using TAOM.Features.CompanionTactics;
using TAOM.Features.FiefManagement;
using TAOM.Features.EquipPresets;
using TAOM.Features.EditorCacheRebuild;
using TAOM.Features.CulturalFeats;
using TAOM.Features.CultureMarketplace;
using TAOM.Features.CultureConversion;
using TAOM.Features.MissionDiagnostic;
using TAOM.Features.CrashReport;
using TAOM.Features.BattleLoadDiagnostics;
using TAOM.Features.MapLoadDiagnostics;
using TAOM.Features.PreloadBodyGuard;
using TAOM.Features.SettlementNameplateFade;
using TAOM.Features.SettlementNameplateRelation;
using TAOM.Features.MenuLinkColors;
using TAOM.Features.LordSpawnGuard;
using TAOM.Features.EconomyDiagnostics;

namespace TAOM;

public static class IoC
{
    private static IContainer _container;

    // The feature-module runner (Main/Composition), built by Configure. SubModule's hooks reach it
    // through FeatureModuleHooks. Null only before Configure has run.
    internal static ModuleRunner? Modules { get; private set; }

    // The container as a resolver for feature-module factories. Null before Configure and after Dispose.
    internal static IResolver? Resolver => _container;

    public static void Configure()
    {
        var container = new Container();

        container.RegisterInstance<IContainer>(container);

        RegisterCoreServices(container);
        RegisterLoggingServices(container);

        Features.CoopInterop.CoopInteropIoC.RegisterCoopInteropFeature(container);
        Features.PlayerPossession.PlayerPossessionIoC.RegisterPlayerPossessionFeature(container);
        HeroRaceIoC.RegisterHeroRaceFeature(container);
        BannerInjectionIoC.RegisterBannerInjectionFeature(container);
        BannerColorPersistenceIoC.RegisterBannerColorPersistenceFeature(container);
        TroopProgressionIoC.RegisterTroopProgressionFeature(container);
        Features.Arena.ArenaIoC.RegisterArenaFeature(container);
        // FactionMap's culture-stage hooks are resolved in FactionMapIoC.InitializePatchStatics below,
        // after the client composition, because their graph holds adapters TAOM.Client replaces (ADR-013).
        Features.PlayerSwitcher.PlayerSwitcherIoC.RegisterPlayerSwitcherFeature(container);
        Features.FactionUI.FactionUIIoC.RegisterFactionUIFeature(container);
        FactionMapIoC.RegisterFactionMapFeature(container);
        CharacterCreationIoC.RegisterCharacterCreationFeature(container);
        InitialChildGenerationIoC.RegisterInitialChildGenerationFeature(container);
        Features.CampaignStartOptions.CampaignStartOptionsIoC.RegisterCampaignStartOptionsFeature(container);
        Features.FactionPower.FactionPowerIoC.RegisterFactionPowerFeature(container);
        DiplomacyIoC.RegisterDiplomacyFeature(container);
        Features.WarOfTheRingMomentum.WarOfTheRingMomentumIoC.RegisterWarOfTheRingMomentumFeature(container);
        RaceAgeIoC.RegisterRaceAgeFeature(container);
        ExecutionIoC.RegisterExecutionFeature(container);
        RecruitmentAlignmentIoC.RegisterAlignmentRecruitmentFeature(container);
        AlignmentDesertionIoC.RegisterAlignmentDesertionFeature(container);
        LordRetinueIoC.RegisterLordRetinueFeature(container);
        MarriageAlignmentIoC.RegisterMarriageAlignmentFeature(container);
        Features.PrisonerRecruitment.PrisonerRecruitmentIoC.RegisterPrisonerRecruitmentFeature(container);
        NazgulFamilyIoC.RegisterNazgulFamilyFeature(container);
        NavalTravelIoC.RegisterNavalTravelFeature(container);
        EncyclopediaIoC.RegisterEncyclopediaFeature(container);
        StartupResourcesIoC.RegisterStartupResourcesFeature(container);
        TroopWeightIoC.RegisterTroopWeightFeature(container);
        Features.AiPartySize.AiPartySizeIoC.RegisterAiPartySizeFeature(container);
        Features.CharacterAlert.CharacterAlertIoC.RegisterCharacterAlertFeature(container);
        AdvancedCombatIoC.RegisterAdvancedCombatFeature(container);
        WargIoC.RegisterWargFeature(container);
        SpiderIoC.RegisterSpiderFeature(container);
        Features.Elephant.ElephantIoC.RegisterElephantFeature(container);
        Features.Mumakil.MumakilIoC.RegisterMumakilFeature(container);
        Features.WarRam.WarRamIoC.RegisterWarRamFeature(container);
        Features.Elk.ElkIoC.RegisterElkFeature(container);
        Features.Animalia.AnimaliaIoC.RegisterAnimaliaFeature(container);
        Features.TrollBruteForce.TrollBruteForceIoC.RegisterTrollBruteForceFeature(container);
        Features.DwarfAttacks.DwarfAttacksIoC.RegisterDwarfAttacksFeature(container);
        Features.MonsterSize.MonsterSizeIoC.RegisterMonsterSizeFeature(container);
        Features.Arachnophobia.ArachnophobiaIoC.RegisterArachnophobiaFeature(container);
        CustomBattlesIoC.RegisterCustomBattlesFeature(container);
        BattleBalanceIoC.RegisterBattleBalanceFeature(container);
        Features.CombatMechanics.CombatMechanicsIoC.RegisterCombatMechanicsFeature(container);
        MainMenuCustomizerIoC.RegisterMainMenuCustomizerFeature(container);
        ShaderPrecompilationIoC.RegisterShaderPrecompilationFeature(container);
        SiegeDefenseIoC.RegisterSiegeDefenseFeature(container);
        ArmyTargetingIoC.RegisterArmyTargetingFeature(container);
        TimeAccelerationIoC.RegisterTimeAccelerationFeature(container);
        SpecialResourcesIoC.RegisterSpecialResourcesFeature(container);
        CareerSystemIoC.RegisterCareerSystemFeature(container);
        SettlementGuardsIoC.RegisterSettlementGuardsFeature(container);
        NamedCompanionIoC.RegisterNamedCompanionsFeature(container);
        RevoltTuningIoC.RegisterRevoltTuningFeature(container);
        SettlementFoodIoC.RegisterSettlementFoodFeature(container);
        FortProductionIoC.RegisterFortProductionFeature(container);
        SettlementEconomyIoC.RegisterSettlementEconomyFeature(container);
        CaravanTradeIoC.RegisterCaravanTradeFeature(container);
        EconomyDiagnosticsIoC.RegisterEconomyDiagnosticsFeature(container);
        BanditManagementIoC.RegisterBanditManagementFeature(container);
        CastleRecruitmentIoC.RegisterCastleRecruitmentFeature(container);
        EliteEmissaryIoC.RegisterEliteEmissaryFeature(container);
        SiegeDismountIoC.RegisterSiegeDismountFeature(container);
        SiegePropDiagnosticsIoC.RegisterSiegePropDiagnosticsFeature(container);
        MixedFormationsIoC.RegisterMixedFormationsFeature(container);
        MountDespawnIoC.RegisterMountDespawnFeature(container);
        SmartCavalryAIIoC.RegisterSmartCavalryAIFeature(container);
        BannerBearersIoC.RegisterBannerBearersFeature(container);
        DreadAuraIoC.RegisterDreadAuraFeature(container);
        SignatureStrikesIoC.RegisterSignatureStrikesFeature(container);
        Features.CultureDoctrine.CultureDoctrineIoC.RegisterCultureDoctrineFeature(container);
        QuickActionsIoC.RegisterQuickActionsFeature(container);
        MessengerIoC.RegisterMessengerFeature(container);
        EquipPresetsIoC.RegisterEquipPresetsFeature(container);
        Features.TelcharsMark.TelcharsMarkIoC.RegisterTelcharsMarkFeature(container);
        CompanionTacticsIoC.RegisterCompanionTacticsFeature(container);
        FiefManagementIoC.RegisterFiefManagementFeature(container);
        EditorCacheRebuildIoC.RegisterEditorCacheRebuildFeature(container);
        CulturalFeatsIoC.RegisterCulturalFeatsFeature(container);
        CultureMarketplaceIoC.RegisterCultureMarketplaceFeature(container);
        CultureConversionIoC.RegisterCultureConversionFeature(container);
        MissionDiagnosticIoC.RegisterMissionDiagnosticFeature(container);
        CrashReportIoC.RegisterCrashReportFeature(container);
        BattleLoadDiagnosticsIoC.RegisterBattleLoadDiagnosticsFeature(container);
        MapLoadDiagnosticsIoC.RegisterMapLoadDiagnosticsFeature(container);
        PreloadBodyGuardIoC.RegisterPreloadBodyGuardFeature(container);
        Features.SaveLoadDiagnostics.SaveLoadDiagnosticsIoC.RegisterSaveLoadDiagnosticsFeature(container);
        Features.BlowDiagnostics.BlowDiagnosticsIoC.RegisterBlowDiagnosticsFeature(container);
        Features.ImeGuard.ImeGuardIoC.RegisterImeGuardFeature(container);
        NameplateFadeIoC.RegisterSettlementNameplateFadeFeature(container);
        NameplateRelationIoC.RegisterSettlementNameplateRelationFeature(container);
        MenuLinkColorsIoC.RegisterMenuLinkColorsFeature(container);
        Features.LotrIssues.LotrIssuesIoC.RegisterLotrIssuesFeature(container);
        LordSpawnGuardIoC.RegisterLordSpawnGuardFeature(container);
        Features.LordPartyTemplates.LordPartyTemplatesIoC.RegisterLordPartyTemplatesFeature(container);
        Features.StaleCharacterRepair.StaleCharacterRepairIoC.RegisterStaleCharacterRepairFeature(container);
        Features.FiefGranting.FiefGrantingIoC.RegisterFiefGrantingFeature(container);
        Features.Enlistment.EnlistmentIoC.RegisterEnlistmentFeature(container);
        Features.Enlistment.Duties.DutiesIoC.RegisterEnlistmentDutiesFeature(container);
        // AFTER Enlistment: FieldCommission registers a NullEnlistmentStateQuery with
        // IfAlreadyRegistered.Keep — the real query must already be in the container.
        Features.FieldCommission.FieldCommissionIoC.RegisterFieldCommissionFeature(container);

        // AFTER Enlistment: FieldCampIoC eagerly resolves ICampService, whose constructor takes
        // IEnlistmentStateQuery (camping is suppressed while enlisted). SupplyLines first: the
        // camp service also takes ISupplyOrderService (break-camp cancels in-transit orders).
        SupplyLinesIoC.RegisterSupplyLinesFeature(container);
        FieldCampIoC.RegisterFieldCampFeature(container);

        // AFTER FieldCamp: Refuge registers a camp-overlay contributor and its service reads the
        // camp book at founding time.
        Features.Refuge.RefugeIoC.RegisterRefugeFeature(container);

        // AFTER Enlistment: UncapturableHeroes injects IInquiryAdapter for its escape toast, and
        // that adapter is registered in exactly one place (EnlistmentIoC) with no
        // IfAlreadyRegistered. Registering our own copy earlier with Keep would NOT help — Keep
        // only suppresses the registration that carries it, so ours would land first and
        // Enlistment's would be appended as a second unkeyed default.
        Features.UncapturableHeroes.UncapturableHeroesIoC.RegisterUncapturableHeroesFeature(container);

        // Feature modules (Main/Composition/FeatureModules.cs) register after every hand-wired
        // feature above, so a module sees the container as the last hand-wired feature did. A module
        // that throws is logged and skipped for the session, unless it owns save data.
        var modules = new ModuleRunner(FeatureModules.All, () => container.Resolve<IModLogger>());
        modules.RegisterServices(container);
        Modules = modules;

        // ADR-013: the client submodule's registrations, after every core one and before the first eager
        // Resolve below, replacing core's null adapters. Its constructor filled the slot before any
        // OnSubModuleLoad ran; on a dedicated server the slot is empty and this only logs.
        ClientComposition.Apply(container);

        _container = container;

        // Eager patch-static initialisation runs ONLY after the last registration above: an eager
        // Resolve inside a feature IoC materializes IEnumerable<T> contributor injections, so any
        // contributor registered later is silently invisible (round-A CRITICAL on the Refuge
        // camp-block). One block, at the end, for every patch that captures a service statically.
        FactionMapIoC.InitializePatchStatics(container);
        FieldCampIoC.InitializePatchStatics(container);
        Features.Refuge.RefugeIoC.InitializePatchStatics(container);
        Features.UncapturableHeroes.UncapturableHeroesIoC.InitializePatchStatics(container);
        NameplateRelationIoC.InitializeWidgetStatics(container);

        // Post-registration initialization
        CareerSystemIoC.InitializeCalculators(container.Resolve<Features.CareerSystem.Mutations.IMutationCalculatorRegistry>());

        // Feature-module statics: after every registration, hand-wired and module alike (the rule
        // the patch-static block above states).
        modules.InitializeStatics(container);
    }

    private static void RegisterCoreServices(IContainer container)
    {
        container.Register<IModulePathAdapter, ModulePathAdapter>(Reuse.Singleton);
        container.Register<IFaceGenAdapter, FaceGenAdapter>(Reuse.Singleton);
        container.Register<IPathService, PathService>(Reuse.Singleton);
        container.Register<IReflectionService, ReflectionService>(Reuse.Singleton);
        container.Register<IRaceManager, RaceManager>(Reuse.Singleton);
        container.Register<IHeroRosterAdapter, HeroRosterAdapter>(Reuse.Singleton);
        // Phase 9b #148 P2 — IVolunteerContextAdapter moved to TroopProgressionIoC for cohesion
        // (only consumer is TaomVolunteerModel inside that feature).
        container.Register<IMissionAdapterFactory, MissionAdapterFactory>(Reuse.Singleton);
        container.Register<IObjectManagerAdapter, ObjectManagerAdapter>(Reuse.Singleton);
        container.Register<ICampaignSessionAdapter, CampaignSessionAdapter>(Reuse.Singleton);
        // Shared by two features (#768): the AI party size MCM watcher and the career passive
        // refresh. Registered here so neither feature silently owns the other's dependency.
        container.Register<IPartySizeCacheInvalidator, PartySizeCacheInvalidator>(Reuse.Singleton);
        // ADR-013: the shader notice's window is WinForms; TAOM.Client replaces this null host. SubModule resolves
        // it right after Configure, so after the client composition.
        container.Register<Features.ShaderCompileNotice.IShaderCompileNoticeWindowHost,
            Features.ShaderCompileNotice.NullShaderCompileNoticeWindowHost>(Reuse.Singleton);
    }

    private static void RegisterLoggingServices(IContainer container)
    {
        container.Register<IModLogger, FileLogger>(Reuse.Singleton);
        container.Register<IOutcomeLog, OutcomeLog>(Reuse.Singleton);
    }

    public static T Resolve<T>()
    {
        return _container.Resolve<T>();
    }

    public static IEnumerable<T> ResolveAll<T>()
    {
        return _container.ResolveMany<T>();
    }

    public static void Dispose()
    {
        _container?.Dispose();
        _container = null;
    }
}
