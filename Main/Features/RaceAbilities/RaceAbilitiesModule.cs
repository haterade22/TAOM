using DryIoc;
using TAOM.Composition;
using TAOM.Features.RaceAbilities.Hooks;

namespace TAOM.Features.RaceAbilities;

/// <summary>
/// Shared combat-effect, sensor and visual infrastructure for Hero Abilities, Hero Auras, the Long Defeat and
/// the six shared stat, damage and morale models, which call <see cref="RaceAbilityHooks"/> (wired here, in
/// <see cref="InitializeStatics"/>).
/// </summary>
internal sealed class RaceAbilitiesModule : TaomFeatureModule
{
    public override string Id => "RaceAbilities";

    public override void RegisterServices(IRegistrator registrator)
    {
        registrator.Register<RaceAbilitySettingsProvider>(Reuse.Singleton);
        registrator.Register<RaceAbilityService>(Reuse.Singleton);
        registrator.Register<RaceAbilityRuntime>(Reuse.Singleton);
    }

    public override void InitializeStatics(IResolver resolver) =>
        RaceAbilityHooks.Runtime = resolver.Resolve<RaceAbilityRuntime>();
}
