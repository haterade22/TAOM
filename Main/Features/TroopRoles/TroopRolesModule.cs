using System;
using System.Collections.Generic;
using DryIoc;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.BattleHud;
using TAOM.Features.CareerSystem.Abilities;
using TAOM.Features.CareerSystem.Hooks;
using TAOM.Features.CombatMechanics;
using TAOM.Features.CombatMechanics.Hooks;
using TAOM.Features.CultureDoctrine.Hooks;
using TAOM.Features.DreadAura;
using TAOM.Features.DreadAura.Hooks;
using TAOM.Features.RaceAbilities.Hooks;
using TAOM.Features.Stamina.Hooks;
using TAOM.Features.TrollSkills;
using TAOM.Features.TroopRoles.Hooks;
using TaleWorlds.CampaignSystem;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// Troop Roles (#1649, docs/features/troop-roles.md): every troop has a role, a weight and a function, and its traits
/// come from its role, its culture, its race and its own override, all read from troop_roles.json and
/// troop_roles_generated.json. One mission logic opens the gate, warms the profiles and runs the rally aura; the damage
/// effects reach the engine through the shared damage models, which call <see cref="TroopRoleHooks"/> (wired here, in
/// <see cref="InitializeStatics"/>), the stamina multipliers through <see cref="StaminaHooks.RoleMultipliers"/> and the stamina recovery auras (#1652 slice 7) through
/// <see cref="StaminaHooks.RegenBoost"/> (both set here, so Stamina never names this feature), the victim's factor of every fear drain through <see cref="CareerTroopHooks.VictimFearFactor"/>
/// (#1652 slice 4, every drain since #1719, set here for the same reason), and the armour piercing through the two strike magnitude models, which SubModule
/// adds by hand: the campaign one derives from a SandBox type, and a module that declares it would load SandBox in every
/// test that reads FeatureModules.All.
/// Formations by role: the troops of the player's team form up by their function (<see cref="PlayerFormationService"/>) through the
/// two spawn models, which SubModule also adds by hand (the campaign one derives from a SandBox type too), and a doctrine
/// may route troops by function (<see cref="FormationRoutingHooks.FunctionOf"/>, set here so CultureDoctrine never names
/// this feature). Patch179 keeps the Order of Battle screen from dealing the split out again; it lives in TAOM.Client,
/// and this module declares its category.
/// No save data: a role is read from data at every battle.
/// </summary>
internal sealed class TroopRolesModule : TaomFeatureModule
{
    internal const string PatchCategory = "Patch179_PlayerRoleFormations";

    private static readonly PatchCategoryDecl[] Categories =
    {
        new(PatchCategory, ApplyPhase.GameInit),
    };

    private static readonly MissionBehaviorDecl[] Missions =
    {
        MissionBehaviorDecl.Of((_, r) => new TroopRolesMissionLogic(r.Resolve<TroopRoleRuntime>(), r.Resolve<IOutcomeLog>())),
        MissionBehaviorDecl.Of((_, _) => new TroopRoleHitLogic()),
    };

    public override string Id => "TroopRoles";

    public override void RegisterServices(IRegistrator registrator)
    {
        registrator.Register<ITroopRolesConfigProvider, TroopRolesConfigProvider>(Reuse.Singleton);
        registrator.Register<TroopRoleSettingsProvider>(Reuse.Singleton);
        registrator.Register<TroopRoleResolver>(Reuse.Singleton);
        registrator.Register<TroopRoleService>(Reuse.Singleton);
        registrator.Register<ITroopNameAdapter, TroopNameAdapter>(Reuse.Singleton);
        registrator.Register<TroopRoleDescriber>(Reuse.Singleton);
        registrator.Register<TroopMarkBook>(Reuse.Singleton);
        registrator.Register<TroopRoleTelemetry>(Reuse.Singleton);
        registrator.Register<IEffectFeedAdapter, NullEffectFeedAdapter>(Reuse.Singleton);
        registrator.Register<TroopRoleRuntime>(Reuse.Singleton);
        registrator.Register<CareerShareReader>(Reuse.Singleton);
        registrator.Register<PlayerFormationService>(Reuse.Singleton);
        registrator.Register<SpawnAssignmentRuntime>(Reuse.Singleton);
    }

    public override void InitializeStatics(IResolver resolver)
    {
        var runtime = resolver.Resolve<TroopRoleRuntime>();
        var races = resolver.Resolve<IRaceCombatModifiersResolver>();
        runtime.RaceKnockDownFactorOf = race => races.Resolve(race).KnockdownResistanceMultiplier;
        var careers = resolver.Resolve<Lazy<ICareerAgentStatService>>();
        var dread = resolver.Resolve<Lazy<IDreadRegistry>>();
        var shares = resolver.Resolve<Lazy<CareerShareReader>>();
        runtime.CareerShareOf = agent => shares.Value.ShareOf(agent, runtime.Telemetry);
        runtime.MoraleLossOf = (victim, fear) => MoraleShock.LossOf(victim, fear, MissionGameModels.Current?.BattleMoraleModel, careers.Value, dread.Value);
        runtime.PersonalKnockDownFactorOf = victim =>
            RaceAbilityHooks.IsShruggingOff(victim) || (victim.IsHero && careers.Value.ShouldShrugOffBlow((victim.Character as CharacterObject)?.HeroObject?.StringId))
                ? null
                : CareerTroopHooks.KnockDownResistance(careers.Value, victim, RaceAbilityHooks.KnockDownResistance(victim, 1f));
        var trollSkills = resolver.Resolve<TrollSkillService>(IfUnresolved.ReturnDefault);
        if (trollSkills != null)
            runtime.IsKnockdownImmuneMonster = trollSkills.IsKnockdownImmune;
        var crushThrough = resolver.Resolve<ICrushThroughService>(IfUnresolved.ReturnDefault);
        if (crushThrough != null)
            runtime.IsMonsterCrushAttacker = crushThrough.IsMonsterAttacker;
        TroopRoleHooks.Runtime = runtime;
        StaminaHooks.RoleMultipliers = TroopRoleHooks.StaminaOf;
        StaminaHooks.RegenBoost = TroopRoleHooks.RegenBoostOf;
        CareerTroopHooks.VictimFearFactor = TroopRoleHooks.FearFactor;
        CombatMechanicsHooks.ShieldWallHoldsCharge = TroopRoleHooks.HoldsAgainstCharge;
        SpawnAssignmentHooks.Runtime = resolver.Resolve<SpawnAssignmentRuntime>();
        FormationRoutingHooks.FunctionOf = SpawnAssignmentHooks.FunctionNameOf;
    }

    public override IReadOnlyList<PatchCategoryDecl> PatchCategories => Categories;

    public override IReadOnlyList<MissionBehaviorDecl> MissionBehaviors => Missions;
}
