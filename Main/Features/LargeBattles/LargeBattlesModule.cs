using System.Collections.Generic;
using DryIoc;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.LargeBattles.Hooks;

namespace TAOM.Features.LargeBattles;

/// <summary>
/// Large Battles (docs/features/large-battles.md). The category applies at the first main menu: the Custom Battle setup
/// screen is built before any game exists, so its size limit must be patched by then. No behavior, no save data.
/// </summary>
internal sealed class LargeBattlesModule : TaomFeatureModule
{
    private static readonly PatchCategoryDecl[] Categories =
    {
        new(Patch178_LargeBattles.Category, ApplyPhase.MainMenu),
    };

    public override string Id => "LargeBattles";

    public override void RegisterServices(IRegistrator registrator)
    {
        registrator.Register<ILargeBattlesSettingsProvider, LargeBattlesSettingsProvider>(Reuse.Singleton);
        registrator.Register<ILargeBattleAdapter, LargeBattleAdapter>(Reuse.Singleton);
        registrator.Register<LargeBattleService>(Reuse.Singleton);
    }

    public override void InitializeStatics(IResolver resolver) =>
        Patch178_LargeBattles.Initialize(resolver.Resolve<LargeBattleService>(), resolver.Resolve<IModLogger>());

    public override IReadOnlyList<PatchCategoryDecl> PatchCategories => Categories;
}
