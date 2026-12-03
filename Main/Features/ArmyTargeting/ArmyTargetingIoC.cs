using DryIoc;
using TAOM.Adapters;
using TAOM.Features.ArmyTargeting.Diagnostics;
using TAOM.Features.ArmyTargeting.Ladder;

namespace TAOM.Features.ArmyTargeting;

public static class ArmyTargetingIoC
{
    public static void RegisterArmyTargetingFeature(IContainer container)
    {
        container.Register<IArmyTargetingConfigProvider, ArmyTargetingConfigProvider>(Reuse.Singleton);
        container.Register<IArmyTargetingSettingsProvider, ArmyTargetingSettingsProvider>(Reuse.Singleton);
        // The War Chronicle's focus windows (#765): written by the chronicle, read on the scoring path.
        container.Register<ArmyTargetFocusRegistry>(Reuse.Singleton);
        container.Register<IArmyTargetingService, ArmyTargetingService>(Reuse.Singleton);
        // Singleton because it carries a day-scoped distance memo; a transient would rebuild the
        // per-faction fief list on every AI tick.
        container.Register<IMapReachAdapter, MapReachAdapter>(Reuse.Singleton);
        container.Register<ISiegeSituation, SiegeSituation>(Reuse.Singleton);
        // Singleton: it remembers one party's home siege for the hour, for every candidate of one think.
        container.Register<ITargetScoreContextFactory, TargetScoreContextFactory>(Reuse.Singleton);
        container.Register<ISiegeGatheringDiagnosticsService, SiegeGatheringDiagnosticsService>(Reuse.Singleton);
        container.Register<IFortValueProvider, FortValueProvider>(Reuse.Singleton);
        container.Register<TargetLadderService>(Reuse.Singleton);
        container.Register<IFortStanding, FortStanding>(Reuse.Singleton);
        container.Register<ITargetScorer, TargetScorer>(Reuse.Singleton);
        container.Register<ArmyCapLine>(Reuse.Singleton);
    }
}
