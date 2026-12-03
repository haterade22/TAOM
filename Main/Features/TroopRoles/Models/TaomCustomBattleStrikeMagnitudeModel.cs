using TAOM.Features.TroopRoles.Hooks;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Models;

/// <summary>
/// Custom Battle's twin of TaomStrikeMagnitudeModel (#1649). Custom Battle installs DefaultStrikeMagnitudeModel
/// (CustomGame.InitializeGameModels), and the campaign model derives from SandBox's, which reads Campaign.Current, so
/// this extends the Custom Battle base. Registered by hand in SubModule.RegisterCustomBattleModels, not by TroopRolesModule.
/// </summary>
public class TaomCustomBattleStrikeMagnitudeModel : DefaultStrikeMagnitudeModel
{
    public override float CalculateAdjustedArmorForBlow(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseArmor, BasicCharacterObject attackerCharacter, BasicCharacterObject attackerCaptainCharacter, BasicCharacterObject victimCharacter, BasicCharacterObject victimCaptainCharacter, WeaponComponentData weaponComponent)
        => TroopRoleHooks.SunderArmor(attackInformation.VictimAgent, TroopRoleHooks.PierceArmor(attackerCharacter,
            base.CalculateAdjustedArmorForBlow(in attackInformation, in collisionData, baseArmor, attackerCharacter, attackerCaptainCharacter, victimCharacter, victimCaptainCharacter, weaponComponent)));
}
