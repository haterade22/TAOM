using System.Collections.Generic;
using DryIoc;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.CulturalFeats;
using TAOM.Features.SiegeClock.Hooks;

namespace TAOM.Features.SiegeClock;

internal sealed class SiegeClockModule : TaomFeatureModule
{
    internal const string PatchCategory = "Patch182_SiegeClock";
    internal const string CoopPatchCategory = "Patch184_CoopSiegeClock";

    private static readonly PatchCategoryDecl[] Categories =
    {
        new(PatchCategory, ApplyPhase.GameInit),
        new(CoopPatchCategory, ApplyPhase.GameInit),
    };

    public override string Id => "SiegeClock";

    public override void RegisterServices(IRegistrator registrator) => SiegeClockIoC.RegisterSiegeClockFeature(registrator);

    public override void InitializeStatics(IResolver resolver)
    {
        var service = resolver.Resolve<SiegeClockService>();
        var logger = resolver.Resolve<IModLogger>();
        AssaultClockHook.Initialize(service);
        SettlementHelper_IsGarrisonStarving_Patch.Initialize(service, resolver.Resolve<HomelandStronghold>());
        BesiegerCamp_StartingAssaultOnBesiegedSettlementIsLogical_Patch.Initialize(logger);
        CoopSiegeAssaultReadiness_Evaluate_Patch.Initialize(logger);
    }

    public override IReadOnlyList<PatchCategoryDecl> PatchCategories => Categories;
}
