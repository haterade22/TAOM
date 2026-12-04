using DryIoc;
using TAOM.Adapters;
using TAOM.Composition;

namespace TAOM.Features.AgentCapacity;

/// <summary>
/// Raises the engine's agent capacity once, at the first main menu (docs/features/native-agent-capacity.md). No Harmony
/// patch and no mission behavior: the service rewrites engine code in memory before any game or mission exists. It
/// names no client-only assembly, so it runs on a dedicated server too, where the service's server gate turns it off.
/// </summary>
internal sealed class AgentCapacityModule : TaomFeatureModule
{
    public override string Id => "AgentCapacity";

    public override void RegisterServices(IRegistrator registrator)
    {
        registrator.Register<INativeImageAdapter, NativeImageAdapter>(Reuse.Singleton);
        registrator.Register<INativeCodeWriterAdapter, NativeCodeWriterAdapter>(Reuse.Singleton);
        registrator.Register<IAgentCapacityEnvironmentAdapter, AgentCapacityEnvironmentAdapter>(Reuse.Singleton);
        registrator.Register<IAgentCapacityMarkerAdapter, AgentCapacityMarkerAdapter>(Reuse.Singleton);
        registrator.Register<IAgentCapacitySettingsProvider, AgentCapacitySettingsProvider>(Reuse.Singleton);
        registrator.Register<AgentCapacityApplyService>(Reuse.Singleton);
    }

    public override void OnPhase(ApplyPhase phase, IResolver resolver)
    {
        if (phase == ApplyPhase.MainMenu)
            resolver.Resolve<AgentCapacityApplyService>().Apply();
    }
}
