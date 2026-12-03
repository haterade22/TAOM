using System.Collections.Generic;
using DryIoc;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.FirstUseHints.Hooks;

namespace TAOM.Features.FirstUseHints;

/// <summary>
/// The interface tour as a feature module (#882, docs/features/first-use-hints.md). The behavior is built with
/// <c>new</c> inside the declaration's factory, which the runner calls once per campaign start, so its constructor
/// resets the singleton service for every campaign. The module owns save data (the accept and the completed hints), so
/// a fault fails closed. The tutorial steps and the adapter that starts the vanilla tutorial system are in TAOM.Client
/// (ADR-013); core registers the null adapter.
/// </summary>
internal sealed class FirstUseHintsModule : TaomFeatureModule
{
    private static readonly CampaignBehaviorDecl[] Behaviors =
    {
        CampaignBehaviorDecl.Of(r => new FirstUseHintsBehavior(r.Resolve<FirstUseHintsService>(), r.Resolve<IModLogger>())),
    };

    public override string Id => "FirstUseHints";

    public override bool OwnsSaveData => true;

    public override void RegisterServices(IRegistrator registrator)
    {
        registrator.Register<IFirstUseHintsSettings, FirstUseHintsSettingsProvider>(Reuse.Singleton);
        registrator.Register<IFirstUseHintsAdapter, FirstUseHintsAdapter>(Reuse.Singleton);
        registrator.Register<ITutorialSystemAdapter, NullTutorialSystemAdapter>(Reuse.Singleton);
        registrator.Register<FirstUseHintsService>(Reuse.Singleton);
    }

    public override IReadOnlyList<CampaignBehaviorDecl> CampaignBehaviors => Behaviors;
}
