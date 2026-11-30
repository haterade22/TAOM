using DryIoc;

namespace TAOM.Features.HordePlunder;

/// <summary>Registers Horde Plunder through <see cref="HordePlunderModule"/>.</summary>
public static class HordePlunderIoC
{
    public static void Register(IRegistrator registrator)
    {
        registrator.Register<IHordePlunderConfigProvider, HordePlunderConfigProvider>(Reuse.Singleton);
        registrator.Register<IHordePlunderSettingsProvider, HordePlunderSettingsProvider>(Reuse.Singleton);
        registrator.Register<HordePlunderService>(Reuse.Singleton);
    }
}
