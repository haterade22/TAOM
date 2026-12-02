using System.Collections.Generic;
using DryIoc;
using TAOM.Composition;
using TAOM.Core.Logging;

namespace TAOM.Features.SiegeGateLink;

internal sealed class SiegeGateLinkModule : TaomFeatureModule
{
    private static readonly MissionBehaviorDecl[] Behaviors =
    {
        MissionBehaviorDecl.Of((_, resolver) => new SiegeGateLinkMissionBehavior(
            resolver.Resolve<SiegeGateLinkConfigProvider>(), resolver.Resolve<IModLogger>(), resolver.Resolve<IOutcomeLog>())),
    };

    public override string Id => "SiegeGateLink";
    public override void RegisterServices(IRegistrator registrator) => registrator.Register<SiegeGateLinkConfigProvider>(Reuse.Singleton);
    public override IReadOnlyList<MissionBehaviorDecl> MissionBehaviors => Behaviors;
}
