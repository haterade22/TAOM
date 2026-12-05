using SandBox.GameComponents;
using TAOM.Features.CareerSystem.Abilities;
using TAOM.Features.CareerSystem.Hooks;
using TAOM.Features.TroopRoles.Hooks;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Models;

/// <summary>
/// Troop Roles (#1649): the armour a blow meets, less the attacker hero's career ArmorPenetration share (#1750), less the attacker's armour piercing share, then less what the victim's dents took (#1690). The campaign's strike model
/// (SandboxStrikeMagnitudeModel, which SandBoxSubModule adds) with one override. MissionCombatMechanicsHelper.ComputeBlowDamage
/// is its only caller and passes the attacker's own character (null for a mount, so a horse charge pierces nothing) and
/// skips the call for a fall and for a blow a shield took. Custom Battle's twin: TaomCustomBattleStrikeMagnitudeModel.
/// </summary>
public class TaomStrikeMagnitudeModel : SandboxStrikeMagnitudeModel
{
    private readonly ICareerAgentStatService? _career;

    public TaomStrikeMagnitudeModel(ICareerAgentStatService? career = null) => _career = career;

    public override float CalculateAdjustedArmorForBlow(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseArmor, BasicCharacterObject attackerCharacter, BasicCharacterObject attackerCaptainCharacter, BasicCharacterObject victimCharacter, BasicCharacterObject victimCaptainCharacter, WeaponComponentData weaponComponent)
        => TroopRoleHooks.SunderArmor(attackInformation.VictimAgent, TroopRoleHooks.PierceArmor(attackerCharacter, CareerTroopHooks.PierceArmor(_career, attackerCharacter,
            base.CalculateAdjustedArmorForBlow(in attackInformation, in collisionData, baseArmor, attackerCharacter, attackerCaptainCharacter, victimCharacter, victimCaptainCharacter, weaponComponent))));
}
