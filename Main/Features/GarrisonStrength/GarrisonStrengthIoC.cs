using DryIoc;

namespace TAOM.Features.GarrisonStrength;

public static class GarrisonStrengthIoC
{
    public static void RegisterGarrisonStrengthFeature(IRegistrator registrator)
    {
        registrator.Register<IGarrisonStrengthConfigProvider, GarrisonStrengthConfigProvider>(Reuse.Singleton);
        registrator.Register<GarrisonStrengthService>(Reuse.Singleton);
        registrator.Register<GarrisonWeightTable>(Reuse.Singleton);
        registrator.Register<GarrisonRankReader>(Reuse.Singleton);
        registrator.Register<GarrisonWeights>(Reuse.Singleton);
        registrator.Register<GarrisonModelBoundary>(Reuse.Singleton);
    }
}
