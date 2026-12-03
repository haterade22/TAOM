using DryIoc;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Features.MissionPerf.AnimMemory;

namespace TAOM.Features.MotionMatrixFix;

/// <summary>
/// The dynamic shadow motion fix (docs/features/motion-matrix-fix.md). No Harmony patch: it rewrites two blocks (39 changed
/// bytes in a 139-byte site) of engine code, once, at the first main menu. MCM settings are null in OnSubModuleLoad, and
/// the engine joins all mesh registration of a frame before the next application tick, which this hook runs inside, so no
/// thread is inside the patched bytes while they change. It uses the shared native memory adapter, the one file that writes
/// native memory, and shares the engine signature cache.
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
