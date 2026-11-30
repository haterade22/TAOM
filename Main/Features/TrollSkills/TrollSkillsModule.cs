using System.Collections.Generic;
using DryIoc;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.CareerSystem.Abilities;
using TAOM.Features.CombatMechanics;
using TAOM.Features.DreadAura;
using TAOM.Features.TrollSkills.Hooks;

namespace TAOM.Features.TrollSkills;

/// <summary>
/// Troll Skills (docs/features/troll-skills.md): a troll's kick is a Stomp that floors everyone around its foot, and the skill
/// key gives it a Roar and three Ground Slams, which AI trolls use by themselves. The same mission logic delivers Troll
/// Strikes' block follow-through. No Harmony patch, no GameModel and no save data: one mission logic per mission.
/// </summary>
internal sealed class TrollSkillsModule : TaomFeatureModule
{
    private static readonly MissionBehaviorDecl[] Missions =
    {
        MissionBehaviorDecl.Of((_, r) =>
        {
            var logger = r.Resolve<IModLogger>();
            return new TrollSkillsMissionLogic(
                new TrollSkillRunner(r.Resolve<TrollSkillService>(), r.Resolve<IAbilityInputAdapter>(), r.Resolve<ICareerAgentStatService>(), r.Resolve<IDreadRegistry>(), logger),
                new TrollFollowThroughRunner(r.Resolve<ITrollStrikeService>(), logger),
                logger);
        }),
    };

    public override string Id => "TrollSkills";

    public override void RegisterServices(IRegistrator registrator)
    {
        registrator.Register<ITrollSkillsConfigProvider, TrollSkillsConfigProvider>(Reuse.Singleton);
        registrator.Register<ITrollSkillsSettingsProvider, TrollSkillsSettingsProvider>(Reuse.Singleton);
        registrator.Register<TrollSkillService>(Reuse.Singleton);
    }

    public override IReadOnlyList<MissionBehaviorDecl> MissionBehaviors => Missions;
}
