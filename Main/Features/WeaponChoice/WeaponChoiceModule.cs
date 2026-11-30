using System.Collections.Generic;
using DryIoc;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.WeaponChoice.Hooks;

namespace TAOM.Features.WeaponChoice;

/// <summary>
/// Weapon Choice (#1666, docs/features/weapon-choice.md): an AI foot soldier who carries a polearm
/// and a one or two handed weapon uses the one that fits the fight. No save data and no patch. The
/// favour reaches the engine through the two existing stat models
/// (<see cref="WeaponChoiceHooks.ApplyStats"/>), never a model of its own: a second stat model
/// would replace the first. The mission behaviour is added to every mission and gates itself.
/// </summary>
internal sealed class WeaponChoiceModule : TaomFeatureModule
{
    private static readonly MissionBehaviorDecl[] Missions =
    {
        MissionBehaviorDecl.Of((_, r) => new WeaponChoiceMissionBehavior(
            r.Resolve<WeaponChoiceSettingsProvider>(),
            r.Resolve<ChargeBoard>(),
            r.Resolve<IOutcomeLog>(),
            r.Resolve<IModLogger>())),
    };

    public override string Id => "WeaponChoice";

    public override void RegisterServices(IRegistrator registrator)
    {
        registrator.Register<WeaponChoiceSettingsProvider>(Reuse.Singleton);
        registrator.Register<ChargeBoard>(Reuse.Singleton);
    }

    public override void InitializeStatics(IResolver resolver)
    {
        WeaponChoiceHooks.Settings = resolver.Resolve<WeaponChoiceSettingsProvider>();
        WeaponChoiceHooks.Board = resolver.Resolve<ChargeBoard>();
    }

    public override IReadOnlyList<MissionBehaviorDecl> MissionBehaviors => Missions;
}
