using System.Collections.Generic;
using DryIoc;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.GarrisonStrength.Hooks;

namespace TAOM.Features.GarrisonStrength;

internal sealed class GarrisonStrengthModule : TaomFeatureModule
{
    internal const string PatchCategory = "Patch188_GarrisonStrength";

    private static readonly PatchCategoryDecl[] Categories =
    {
        new(PatchCategory, ApplyPhase.GameInit),
    };

    private static readonly CampaignBehaviorDecl[] Behaviors =
    {
        CampaignBehaviorDecl.Of(r => new GarrisonStrengthLifecycleBehavior(r.Resolve<GarrisonWeightTable>())),
    };

    public override string Id => "GarrisonStrength";

    public override void RegisterServices(IRegistrator registrator) => GarrisonStrengthIoC.RegisterGarrisonStrengthFeature(registrator);

    public override void InitializeStatics(IResolver resolver)
    {
        var service = resolver.Resolve<GarrisonStrengthService>();
        bool enabled = service.Enabled;
        GarrisonLines.Initialize(enabled ? resolver.Resolve<GarrisonModelBoundary>() : null);
        GarrisonTroopsCampaignBehavior_CalculateSettlementGarrisonPartySizeLimitWithFoodAndWage_Patch.Initialize(
            resolver.Resolve<IModLogger>(), enabled ? KeepFactorTranspiler.EngineFactor * service.MenPerWage : KeepFactorTranspiler.EngineFactor);
        FactionHelper_SettlementFoodPotentialEffectOnGarrisonSizeConstant_Patch.Initialize(enabled ? resolver.Resolve<GarrisonWeights>() : null);
    }

    public override IReadOnlyList<PatchCategoryDecl> PatchCategories => Categories;

    public override IReadOnlyList<CampaignBehaviorDecl> CampaignBehaviors => Behaviors;
}
