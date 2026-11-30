using System.Collections.Generic;
using DryIoc;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.AlignmentDesertion;
using TAOM.Features.WreckageRecovery.Hooks;

namespace TAOM.Features.WreckageRecovery;

/// <summary>
/// Wreckage Recovery (docs/features/wreckage-recovery.md, #1644): the "recover troops" result of a battle site returns
/// only wounded troops the main party can keep, no more of a type than fell wounded, judged by the party's surgeon.
/// One Patch178 category on <c>BattleWreckageCampaignBehavior</c>, applied at GameInit. No service, behavior, setting or
/// save data of its own; the troop rule is <see cref="IDesertionRecruitGuard"/>, the one every recruitment path reads.
/// </summary>
internal sealed class WreckageRecoveryModule : TaomFeatureModule
{
    internal const string PatchCategory = "Patch178_WreckageRecovery";

    private static readonly PatchCategoryDecl[] Categories =
    {
        new(PatchCategory, ApplyPhase.GameInit),
    };

    public override string Id => "WreckageRecovery";

    public override void InitializeStatics(IResolver resolver) =>
        WreckageRecoveryAccess.Initialize(resolver.Resolve<IDesertionRecruitGuard>(), resolver.Resolve<IModLogger>());

    public override IReadOnlyList<PatchCategoryDecl> PatchCategories => Categories;
}
