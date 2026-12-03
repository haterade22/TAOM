using System.Collections.Generic;
using DryIoc;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.StuckSaveGuard.Hooks;

namespace TAOM.Features.StuckSaveGuard;

/// <summary>The stuck save guard (#1695, docs/features/stuck-save-guard.md). No setting, no saved data.</summary>
internal sealed class StuckSaveModule : TaomFeatureModule
{
    private static readonly PatchCategoryDecl[] Categories =
    {
        new(Patch186_StuckSave.Category, ApplyPhase.GameInit),
    };

    public override string Id => "StuckSaveGuard";

    public override void RegisterServices(IRegistrator registrator) =>
        registrator.Register<StuckSaveService>(Reuse.Singleton);

    public override void InitializeStatics(IResolver resolver) =>
        Patch186_StuckSave.Initialize(resolver.Resolve<StuckSaveService>(), resolver.Resolve<IModLogger>());

    public override IReadOnlyList<PatchCategoryDecl> PatchCategories => Categories;
}
