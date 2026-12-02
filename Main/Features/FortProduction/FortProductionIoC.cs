using DryIoc;

namespace TAOM.Features.FortProduction;

public static class FortProductionIoC
{
    public static void RegisterFortProductionFeature(IContainer container)
    {
        container.Register<IFortProductionConfigProvider, FortProductionConfigProvider>(Reuse.Singleton);
        container.Register<FortProductionService>(Reuse.Singleton);
    }
}
