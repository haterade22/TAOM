using DryIoc;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Features.MissionPerf.AnimMemory;

namespace TAOM.Features.MotionMatrixFix;

/// <summary>
/// The dynamic shadow motion fix (docs/features/motion-matrix-fix.md). No Harmony patch: it rewrites 11 bytes of engine
/// code, once, at the first main menu, for the same reasons the skeleton buffer guard does (MCM settings are null in
/// OnSubModuleLoad, and nothing that draws meshes is running yet). It uses that feature's memory adapter, the one file that
/// writes native memory, and shares its engine signature cache.
/// </summary>
internal sealed class MotionMatrixFixModule : TaomFeatureModule
{
    public override string Id => "MotionMatrixFix";

    public override void RegisterServices(IRegistrator registrator)
    {
        registrator.Register<ISkeletonBufferMemoryAdapter, SkeletonBufferMemoryAdapter>(Reuse.Singleton, ifAlreadyRegistered: IfAlreadyRegistered.Keep);
        registrator.Register<IEngineSignatureCacheAdapter, EngineSignatureCacheAdapter>(Reuse.Singleton, ifAlreadyRegistered: IfAlreadyRegistered.Keep);
        registrator.Register<EngineSignatureCache>(Reuse.Singleton, ifAlreadyRegistered: IfAlreadyRegistered.Keep);
        registrator.Register<IMotionMatrixFixSettingsProvider, MotionMatrixFixSettingsProvider>(Reuse.Singleton);
        registrator.Register<IMotionMatrixFixService, MotionMatrixFixService>(Reuse.Singleton);
    }

    public override void OnPhase(ApplyPhase phase, IResolver resolver)
    {
        if (phase == ApplyPhase.MainMenu)
            resolver.Resolve<IMotionMatrixFixService>().Install();
    }
}
