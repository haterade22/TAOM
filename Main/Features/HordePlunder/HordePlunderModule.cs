using System.Collections.Generic;
using DryIoc;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.HordePlunder.Hooks;

namespace TAOM.Features.HordePlunder;

/// <summary>
/// Horde Plunder (#1645, docs/features/horde-plunder.md). The module owns the services and the food-grant behavior. The
/// loot factor reaches <c>TaomRaidModel</c>, the War Spoils factor <c>SpecialResourceService</c> and the raid score factor
/// <c>ArmyTargetingService</c> through their constructors. No save data: the behavior saves nothing.
/// </summary>
internal sealed class HordePlunderModule : TaomFeatureModule
{
    private static readonly CampaignBehaviorDecl[] Behaviors =
    {
        CampaignBehaviorDecl.Of(r => new HordePlunderBehavior(
            r.Resolve<HordePlunderService>(), r.Resolve<ICoopSessionProvider>(), r.Resolve<IOutcomeLog>(),
            r.Resolve<IPlayerControlQuery>())),
    };

    public override string Id => "HordePlunder";

    public override void RegisterServices(IRegistrator registrator) => HordePlunderIoC.Register(registrator);

    public override IReadOnlyList<CampaignBehaviorDecl> CampaignBehaviors => Behaviors;
}
