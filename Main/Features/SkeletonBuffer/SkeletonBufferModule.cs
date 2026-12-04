// Adapted from yotthani's VanillaTuning (MIT, (c) 2026 yotthani), frame-buffer-guard and frame-buffer-watch.
using System.Collections.Generic;
using DryIoc;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Core.Diagnostics;
using TAOM.Core.Logging;
using TAOM.Features.MissionPerf.AnimMemory;
using TAOM.Features.SkeletonBuffer.Hooks;

namespace TAOM.Features.SkeletonBuffer;

/// <summary>
/// The skeleton buffer guard, helmet fit budget and watch (docs/features/skeleton-buffer-guard.md). The guard rewrites 13
/// bytes of engine code at each of up to two sites, once, at the first main menu; Patch191 (declared at GameInit, living
/// in TAOM.Client) gates helmet facegen scaling through the 2,100-mesh budget; and the watch is a mission behavior added
/// to every mission. MainMenu rather than ProcessLoad because MCM settings are still null during OnSubModuleLoad (see
/// SubModule.cs) and the toggle must be readable; at MainMenu nothing that draws skeletons is running, so no thread
/// is inside the bytes being replaced.
/// </summary>
internal sealed class SkeletonBufferModule : TaomFeatureModule
{
    internal const string PatchCategory = "Patch191_SkeletonBuffer";

    private static readonly PatchCategoryDecl[] Categories =
    {
        new(PatchCategory, ApplyPhase.GameInit),
    };

    private static readonly MissionBehaviorDecl[] Missions =
    {
        MissionBehaviorDecl.Of((_, r) => new SkeletonBufferWatchMissionBehavior(r.Resolve<SkeletonBufferWatchService>())),
    };

    public override string Id => "SkeletonBuffer";

    public override void RegisterServices(IRegistrator registrator)
    {
        registrator.Register<ISkeletonBufferMemoryAdapter, SkeletonBufferMemoryAdapter>(Reuse.Singleton, ifAlreadyRegistered: IfAlreadyRegistered.Keep);
        registrator.Register<ISkeletonBufferEngineAdapter, SkeletonBufferEngineAdapter>(Reuse.Singleton);
        registrator.Register<ISkeletonBufferSettingsProvider, SkeletonBufferSettingsProvider>(Reuse.Singleton);
        registrator.Register<IEngineSignatureCacheAdapter, EngineSignatureCacheAdapter>(Reuse.Singleton, ifAlreadyRegistered: IfAlreadyRegistered.Keep);
        registrator.Register<EngineSignatureCache>(Reuse.Singleton, ifAlreadyRegistered: IfAlreadyRegistered.Keep);
        registrator.Register<ISkeletonBufferGuardService, SkeletonBufferGuardService>(Reuse.Singleton);
        registrator.Register<HelmetFitBudget>(Reuse.Singleton);
        registrator.Register<SkeletonBufferWatchService>(Reuse.Singleton);
        registrator.RegisterMapping<IFrameTableSnapshotProvider, SkeletonBufferWatchService>();
    }

    public override void InitializeStatics(IResolver resolver)
    {
        SkeletonBufferPatchContext.Logger = resolver.Resolve<IModLogger>();
        SkeletonBufferPatchContext.Budget = resolver.Resolve<HelmetFitBudget>();
    }

    public override IReadOnlyList<PatchCategoryDecl> PatchCategories => Categories;

    public override IReadOnlyList<MissionBehaviorDecl> MissionBehaviors => Missions;

    public override void OnPhase(ApplyPhase phase, IResolver resolver)
    {
        if (phase == ApplyPhase.MainMenu)
            resolver.Resolve<ISkeletonBufferGuardService>().Install();
    }
}
