using DryIoc;
using TAOM.Adapters;

namespace TAOM.Features.CharacterAlert;

public static class CharacterAlertIoC
{
    public static void RegisterCharacterAlertFeature(IContainer container)
    {
        container.Register<ICharacterAlertAdapter, CharacterAlertAdapter>(Reuse.Singleton);
        container.Register<CharacterAlertService>(Reuse.Singleton);
    }
}
