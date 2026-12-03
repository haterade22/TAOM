using System.Collections.Generic;
using DryIoc;
using TAOM.Composition;
using TAOM.Features.LadderQueue.Hooks;

namespace TAOM.Features.LadderQueue;

/// <summary>
/// Ladder queue slot search (docs/features/ladder-queue.md, #1693): the engine's search for a free place in a siege
/// queue scores each slot once. No setting, no behavior, no save data.
/// </summary>
internal sealed class LadderQueueModule : TaomFeatureModule
{
    internal const string PatchCategory = "Patch185_LadderQueue";

    private static readonly PatchCategoryDecl[] Categories =
    {
        new(PatchCategory, ApplyPhase.GameInit),
    };

    public override string Id => "LadderQueue";

    public override void RegisterServices(IRegistrator registrator) =>
        registrator.Register<SlotSearchReport>(Reuse.Singleton);

    public override void InitializeStatics(IResolver resolver) =>
        LadderQueueAddPatch.Initialize(resolver.Resolve<SlotSearchReport>());

    public override IReadOnlyList<PatchCategoryDecl> PatchCategories => Categories;
}
