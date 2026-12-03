using System.Collections.Generic;
using DryIoc;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.Diplomacy.WarVotes.Hooks;

namespace TAOM.Features.Diplomacy.WarVotes;

/// <summary>Call-to-war votes run one for each campaign tick (#1697, docs/features/diplomacy.md "War votes"). No setting, no saved data.</summary>
internal sealed class WarVotesModule : TaomFeatureModule
{
    private static readonly PatchCategoryDecl[] Categories = { new(Patch187_WarVotes.Category, ApplyPhase.GameInit) };

    private static readonly CampaignBehaviorDecl[] Behaviors =
    {
        CampaignBehaviorDecl.Of(r => new WarVotesBehavior(r.Resolve<WarVoteQueue>(), r.Resolve<IModLogger>())),
    };

    public override string Id => "WarVotes";

    public override void RegisterServices(IRegistrator registrator) => registrator.Register<WarVoteQueue>(Reuse.Singleton);

    public override void InitializeStatics(IResolver resolver) =>
        Patch187_WarVotes.Initialize(resolver.Resolve<WarVoteQueue>(), resolver.Resolve<ICoopSessionProvider>());

    public override IReadOnlyList<PatchCategoryDecl> PatchCategories => Categories;

    public override IReadOnlyList<CampaignBehaviorDecl> CampaignBehaviors => Behaviors;
}
