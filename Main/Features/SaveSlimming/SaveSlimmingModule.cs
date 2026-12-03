using System.Collections.Generic;
using DryIoc;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.SaveSlimming.Hooks;

namespace TAOM.Features.SaveSlimming;

/// <summary>
/// Saves without the empty links between factions, and the save probe (#1713, docs/features/save-slimming.md). The only thing it adds
/// to a save is one metadata entry for a check, so <see cref="OwnsSaveData"/> is false and a fault never fails a campaign start.
/// </summary>
internal sealed class SaveSlimmingModule : TaomFeatureModule
{
    private static readonly PatchCategoryDecl[] Categories =
    {
        new(Patch190_SaveSlimming.Category, ApplyPhase.GameInit),
    };

    private static readonly CampaignBehaviorDecl[] Behaviors =
    {
        CampaignBehaviorDecl.Of(r => new SaveSlimmingBehavior(r.Resolve<SaveSlimmingService>(), r.Resolve<SaveProbeService>(), r.Resolve<ISaveProbeAdapter>(), r.Resolve<IModLogger>())),
    };

    public override string Id => "SaveSlimming";

    public override bool OwnsSaveData => false;

    public override void RegisterServices(IRegistrator registrator)
    {
        registrator.Register<IStanceStoreAdapter, StanceStoreAdapter>(Reuse.Singleton);
        registrator.Register<ISaveProbeAdapter, SaveProbeAdapter>(Reuse.Singleton);
        registrator.Register<SaveSlimmingService>(Reuse.Singleton);
        registrator.Register<SaveProbeService>(Reuse.Singleton);
    }

    public override void InitializeStatics(IResolver resolver) =>
        Patch190_SaveSlimming.Initialize(resolver.Resolve<SaveSlimmingService>(), resolver.Resolve<IModLogger>());

    public override IReadOnlyList<PatchCategoryDecl> PatchCategories => Categories;

    public override IReadOnlyList<CampaignBehaviorDecl> CampaignBehaviors => Behaviors;
}
