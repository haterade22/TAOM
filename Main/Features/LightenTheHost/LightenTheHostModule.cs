using System;
using System.Collections.Generic;
using DryIoc;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.LightenTheHost.Hooks;

namespace TAOM.Features.LightenTheHost;

/// <summary>
/// Lighten the Host (docs/features/lighten-the-host.md): lowers five of the player's graphics options for
/// a big field battle and restores them after. A fresh session per mission; the restorer, store and
/// adapter are singletons. On the first main menu a crash file from a battle that never ended is
/// restored. The module is listed before BattleCorpses, so that restore runs before the ragdoll advisor
/// reads the Number of Ragdolls option on the same main menu.
/// </summary>
internal sealed class LightenTheHostModule : TaomFeatureModule
{
    private static readonly MissionBehaviorDecl[] Missions =
    {
        MissionBehaviorDecl.Of((_, r) => new LightenTheHostMissionBehavior(
            new LightenTheHostSession(
                r.Resolve<IHostGraphicsOptionsAdapter>(),
                r.Resolve<ILightenTheHostStore>(),
                r.Resolve<LightenTheHostRestorer>(),
                r.Resolve<ILightenTheHostSettingsProvider>(),
                r.Resolve<IModLogger>()),
            r.Resolve<ICoopSessionProvider>(),
            r.Resolve<IDedicatedServerProvider>(),
            r.Resolve<IModLogger>())),
    };

    public override string Id => "LightenTheHost";

    public override void RegisterServices(IRegistrator registrator)
    {
        registrator.Register<IHostGraphicsOptionsAdapter, HostGraphicsOptionsAdapter>(Reuse.Singleton);
        registrator.Register<ILightenTheHostStore, LightenTheHostFileStore>(Reuse.Singleton);
        registrator.Register<ILightenTheHostSettingsProvider, LightenTheHostSettingsProvider>(Reuse.Singleton);
        registrator.Register<LightenTheHostRestorer>(Reuse.Singleton);
    }

    public override IReadOnlyList<MissionBehaviorDecl> MissionBehaviors => Missions;

    public override void OnPhase(ApplyPhase phase, IResolver resolver)
    {
        if (phase != ApplyPhase.MainMenu) return;
        var logger = resolver.Resolve<IModLogger>();
        try
        {
            resolver.Resolve<LightenTheHostRestorer>().RecoverPrevious();
        }
        catch (Exception ex)
        {
            logger.LogError($"{LightenTheHostRules.Tag} start-up restore failed after {ex.GetType().Name}: {ex.Message}");
        }
    }
}
