using DryIoc;

namespace TAOM.Features.SiegeClock;

public static class SiegeClockIoC
{
    public static void RegisterSiegeClockFeature(IRegistrator registrator)
    {
        registrator.Register<ISiegeClockConfigProvider, SiegeClockConfigProvider>(Reuse.Singleton);
        registrator.Register<SiegeClockService>(Reuse.Singleton);
    }
}
