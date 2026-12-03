using System.Collections.Generic;
using DryIoc;
using TAOM.Composition;
using TAOM.Features.SaveLoadDiagnostics.Hooks;

namespace TAOM.Features.SaveLoadDiagnostics;

/// <summary>
/// The part of SaveLoadDiagnostics that came after the feature modules: the <c>SaveSerialized</c> line (#1713). The service and the older
/// Patch61 categories are still wired by hand in IoC.cs and SubModule.cs.
/// </summary>
internal sealed class SaveLoadDiagnosticsModule : TaomFeatureModule
{
    private static readonly PatchCategoryDecl[] Categories =
    {
        new(SaveContext_Save_Patch.Category, ApplyPhase.GameInit),
    };

    public override string Id => "SaveLoadDiagnostics";

    public override void InitializeStatics(IResolver resolver) =>
        SaveContext_Save_Patch.Initialize(resolver.Resolve<ISaveLoadDiagnosticsService>());

    public override IReadOnlyList<PatchCategoryDecl> PatchCategories => Categories;
}
